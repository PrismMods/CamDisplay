using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using PrismLib.UI.Toolkit;
using UnityEngine;

namespace CamDisplay
{
    /* CamDisplay's side of PrismLib. The rules from PrismLib/CLAUDE.md, both load-bearing on a
       machine where PrismLib.dll never arrived:
         - No PrismLib.dll type in a FIELD (held as object, cast at use): field types resolve when
           this class loads, before Ensure() can install the library.
         - Every method that names a PrismLib.dll type runs only after Available, and no file
           outside this one names one.
       PrismLib.UI types are fine anywhere: that assembly ships beside the mod.
       The editor's mod filter (Layout.RequestOpen(owner), Layout.RequestedOwner, LayoutEditor.Filter) is newer
       than Minimum: each is named only in a NoInlining helper behind a reflection probe, so an older copy that
       another mod loaded leaves the filter off with one log line. */
    internal static class PrismBridge
    {
        internal static bool Available { get; private set; }

        private static object _me, _editorClaim;
        private static string _version;
        private static bool _hooked;   // Layout events are subscribed once, however often we re-wire
        private static LayoutEditor _editor;
        private static SettingsPanel _settings;
        private static object _suite;   // SuiteShell, which an older PrismLib.UI lacks: named only in the NoInlining helpers
        private static bool? _suiteOk;
        private static float _nextDevicePoll;
        private static string _deviceKey = "";
        private static bool _editorAll;   // the editor shows every mod's targets (we host it)

        // Raise to the PrismLib release that first shipped the layout editor when CamDisplay ships.
        private static readonly Version Minimum = new Version(0, 3, 12);

        internal static void Init(string version)
        {
            _version = version;
            try
            {
                if (!PrismLib.Bootstrap.PrismBootstrap.Ensure(Log.Info, Minimum, Main.ModsRoot, Main.BundlePath)) return;
                Wire(version);
                Available = true;
            }
            catch (Exception e) { Log.Info("PrismLib unavailable, running without the shared editor registry: " + e.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Wire(string version)
        {
            Version v;
            Version.TryParse((version ?? "0.0.0").Split('-')[0], out v);
            var me = PrismLib.Prism.Register("CamDisplay", v ?? new Version(0, 0, 0));
            _me = me;
            PrismLib.Keys.KeyName = i => ((KeyCode)i).ToString();
            me.BindKey("Settings", (int)KeyCode.C, PrismLib.KeyMods.Alt, "Open CamDisplay settings");   // or what the player chose
            me.DescribeLayout(new[] { ToLayoutTarget(CamTarget()) });
            _editorClaim = me.ClaimState(PrismLib.StateKey.LayoutEditor, "shared layout editor");
            if (_editorClaim != null && !_hooked)
            {
                _hooked = true;
                // _editorClaim stays set after Claims.ReleaseAll, so ask who holds the claim now: a stale
                // handler would open a second editor beside the new host's.
                PrismLib.Layout.OpenRequested += () =>
                {
                    if (_editorClaim != null && PrismLib.Claims.OwnerOf(PrismLib.StateKey.LayoutEditor) == "CamDisplay")
                        OpenEditor(true, HostFocus());
                };
                PrismLib.Layout.Changed += () => { if (_editor != null && _editor.Visible) _editor.Reload(); };
            }
            me.AddLog("CamDisplay", () => ReadTail(), Log.Path);
            Describe(me);
        }

        /* Alt+C until the player chooses another, in the Prism family (Alt+T Topaz, Alt+P Prism settings, Alt+D debug):
           the game and its editor use Ctrl chords (Ctrl+S saves the level), never Alt, and Topaz lets Alt chords through
           its menu's key block. PrismLib keeps the choice. */
        private const string SettingsSlot = "keys.CamDisplay.Settings";
        internal static readonly PrismLib.Bootstrap.PrismShortcut SettingsKey =
            new PrismLib.Bootstrap.PrismShortcut("Alt+C", () => Available ? Chosen(SettingsSlot) : null);
        [MethodImpl(MethodImplOptions.NoInlining)] private static string Chosen(string slot) => PrismLib.Config.Get(slot);

        // Keys.Choose is newer than a PrismLib another mod may have loaded: there the shortcut stays as it is.
        internal static void ChooseSettingsKey(string chord)
        {
            if (Available) try { Choose(SettingsSlot, chord); } catch (Exception e) { Log.Info("shortcut not changed: " + e.Message); }
        }
        [MethodImpl(MethodImplOptions.NoInlining)] private static void Choose(string slot, string chord) => PrismLib.Keys.Choose(slot, chord);

        // Mirror the rows into PrismLib's registry so cross-mod search finds them.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Describe(object handle)
        {
            var me = (PrismLib.ModHandle)handle;
            var list = new List<PrismLib.SettingEntry>();
            int order = 0;
            foreach (var r in SettingsRows.Build())
            {
                PrismLib.SettingKind kind;
                switch (r.Kind)
                {
                    case SettingControl.Bool: kind = PrismLib.SettingKind.Bool; break;
                    case SettingControl.Choice: kind = PrismLib.SettingKind.Enum; break;
                    case SettingControl.Action: kind = PrismLib.SettingKind.Action; break;
                    case SettingControl.Key: kind = PrismLib.SettingKind.Shortcut; break;
                    default: kind = PrismLib.SettingKind.Text; break;
                }
                // Beside every other mod's in Prism · Settings, where "this window" would be that one.
                bool menu = r.Kind == SettingControl.Key;
                list.Add(new PrismLib.SettingEntry
                {
                    Id = "camdisplay." + (r.Group + "." + r.Label).ToLowerInvariant().Replace(' ', '-'),
                    Kind = kind, Label = menu ? "CamDisplay menu" : r.Label, Tooltip = r.Tooltip, Page = menu ? "Shortcuts" : r.Page, Group = menu ? null : r.Group,
                    Keywords = new[] { "cam", "camera", "hand cam", "webcam" }, Order = order++,
                    Get = r.Get ?? (() => null), Set = r.Set, Options = r.Options, ActionLabel = r.ActionLabel,
                });
            }
            me.DescribeSettings(list);
        }

        /// The suite window (Quartz's frame, CamSuite) when this PrismLib.UI has it, else the plain SettingsPanel.
        internal static void ToggleSettings()
        {
            try
            {
                if (SuiteOk())
                {
                    try { ToggleSuite(); return; }
                    catch (Exception e) { _suiteOk = false; Log.Error("suite settings window; using the plain one", e); }
                }
                if (_settings == null) _settings = new SettingsPanel("CamDisplay", SettingsRows.Build);
                _settings.Toggle();
                if (_settings.Visible) _settings.Reload();
            }
            catch (Exception e) { Log.Error("settings window", e); }
        }

        // SuiteShell came with PrismLib.UI 1.0.0; an older copy another mod loaded first keeps the plain window.
        private static bool SuiteOk()
        {
            if (_suiteOk == null)
            {
                _suiteOk = typeof(SettingsPanel).Assembly.GetType("PrismLib.UI.Toolkit.SuiteShell") != null;
                if (_suiteOk == false) Log.Info("this PrismLib.UI has no suite shell: settings use the plain window");
            }
            return _suiteOk.Value;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ToggleSuite()
        {
            var s = (SuiteShell)_suite;
            if (s == null)
            {
                var a = new CamSuite();
                s = new SuiteShell(a);
                a.Shell = s;   // before Prebuild: it builds the first page
                s.Prebuild();
                if (s.Surface == null) { s.Dispose(); throw new InvalidOperationException("the window did not build"); }
                if (s.FreshGeometry) s.Window.Rect = CamSuite.FirstRect();   // kept, clamped, when the window first lays out
                _suite = s;
            }
            if (!s.Hide()) s.Open();
        }
        [MethodImpl(MethodImplOptions.NoInlining)] private static bool SuiteVisible() => ((SuiteShell)_suite).Visible;
        [MethodImpl(MethodImplOptions.NoInlining)] private static void SuiteTick() => ((SuiteShell)_suite).Tick();
        [MethodImpl(MethodImplOptions.NoInlining)] private static void SuiteChanged() => ((SuiteShell)_suite).Changed();
        [MethodImpl(MethodImplOptions.NoInlining)] private static void SuiteHide() => ((SuiteShell)_suite).Hide();
        [MethodImpl(MethodImplOptions.NoInlining)] private static void SuiteGo(string key) => ((SuiteShell)_suite).Go(key);

        /// The self-test's way to a suite page; nothing with the plain window.
        internal static void SettingsPage(string key) { if (_suite != null) SuiteGo(key); }

        internal static bool SettingsOpen => (_settings != null && _settings.Visible) || (_suite != null && SuiteVisible());
        internal static bool SuiteOpen => _suite != null && SuiteVisible();

        /// Redraw the open window and the search mirror (device list, status line).
        internal static void RefreshSettings()
        {
            try { if (_settings != null && _settings.Visible) _settings.Reload(); } catch (Exception e) { Log.Error("settings reload", e); }
            try { if (_suite != null) SuiteChanged(); } catch (Exception e) { Log.Error("settings refresh", e); }
            if (Available) { try { Describe(_me); } catch { } }
        }

        // PrismLib's animation duration and smooth scrolling -> every Facet window. Each copy is newer than a
        // PrismLib or PrismLib.UI another mod may have loaded, so each has its own guard: a miss stops only that
        // copy for the session (an old PrismLib without AnimDuration must not stop the smooth copy).
        private static bool _animGone, _smoothGone, _sizesGone, _loadGone;
        internal static void TickAnim()
        {
            if (!Available) return;
            if (!_animGone) { try { SetAnim(AnimMs()); } catch (Exception) { _animGone = true; } }
            if (!_smoothGone) { try { SetSmooth(SmoothOn(SmoothRaw())); } catch (Exception) { _smoothGone = true; } }
            if (!_sizesGone) { try { CopySizes(); } catch (Exception) { _sizesGone = true; } }
            if (!_loadGone) { try { CopyLoading(); } catch (Exception) { _loadGone = true; } }
        }
        [MethodImpl(MethodImplOptions.NoInlining)] private static int AnimMs() => PrismLib.Prism.AnimDuration;
        [MethodImpl(MethodImplOptions.NoInlining)] private static void SetAnim(int ms) => PrismLib.UI.Toolkit.Anim.Duration = ms;
        // Through Config, never Prism.SmoothScroll, which a published 0.3.12 lacks (the key const compiles to its literal).
        [MethodImpl(MethodImplOptions.NoInlining)] private static string SmoothRaw() => PrismLib.Config.Get(PrismLib.Prism.SmoothKey);
        [MethodImpl(MethodImplOptions.NoInlining)] private static void SetSmooth(bool on) => PrismLib.UI.Toolkit.Anim.SmoothScroll = on;
        // Null when never set, which WindowSizes reads as its default list.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CopySizes()
        {
            PrismLib.UI.Toolkit.WindowSizes.List = PrismLib.Config.Get(PrismLib.Prism.WindowSizesKey);
            PrismLib.UI.Toolkit.WindowSizes.Ratio = PrismLib.Config.Get(PrismLib.Prism.WindowRatioKey);
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CopyLoading()
        {
            PrismLib.UI.Toolkit.LoadBar.Logo = PrismLib.Prism.LoadingLogo;
            PrismLib.UI.Toolkit.LoadBar.Bar = PrismLib.Prism.LoadingBar;
        }
        // PrismLib's rule: off only for a trimmed "0" or "false" (any case); missing, empty or anything else is on,
        // so not Config.GetBool, which reads garbage as off.
        private static bool SmoothOn(string stored)
        {
            string v = (stored ?? "").Trim();
            return v != "0" && !v.Equals("false", StringComparison.OrdinalIgnoreCase);
        }

        internal static void Tick()
        {
            TickAnim();
            try { _editor?.Tick(); } catch (Exception e) { Log.Error("layout editor tick", e); }
            // Hidden too: after Edit layout the shell brings itself back.
            try { if (_suite != null) SuiteTick(); } catch (Exception e) { Log.Error("settings tick", e); }
            try { if (_settings != null && _settings.Visible) _settings.Tick(); } catch (Exception e) { Log.Error("settings tick", e); }
            if (!SettingsOpen) return;
            // A camera plugged in or out while the window is open: every 2 s is plenty.
            if (Time.unscaledTime < _nextDevicePoll || Main.Feed == null) return;
            _nextDevicePoll = Time.unscaledTime + 2f;
            string key = string.Join("|", Main.Feed.Devices());
            if (key != _deviceKey) { _deviceKey = key; RefreshSettings(); }
        }

        /// Open the layout editor: ours if we host it (or PrismLib is missing), else ask the host.
        internal static void OpenLayoutEditor()
        {
            if (Available && _editorClaim == null) { RequestOpenShared(); return; }
            OpenEditor(Available, "CamDisplay");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RequestOpenShared()
        {
            try
            {
                if (RequestFor()) { RequestOpenForImpl("CamDisplay"); return; }
                FilterOffLog("this PrismLib has no Layout.RequestOpen(owner)");
            }
            catch (Exception e) { FilterOffLog(e.Message); }
            PrismLib.Layout.RequestOpen();
        }

        /// `focus`: the owner whose tab the editor opens on, null for All.
        private static void OpenEditor(bool all, string focus)
        {
            if (_editor == null || _editorAll != all)
            {
                _editor?.Dispose();
                _editorAll = all;
                _editor = all ? new LayoutEditor(AllTargets) : new LayoutEditor(OwnTargets);
                _editor.Closed += () => Log.Info("layout editor closed");
            }
            try
            {
                if (FilterUi()) SetFilterImpl(_editor, focus);
                else FilterOffLog("this PrismLib.UI has no LayoutEditor.Filter");
            }
            catch (Exception e) { FilterOffLog(e.Message); }
            _editor.Visible = true;
        }

        // ── The mod filter: newer than Minimum, so probed ───────────────────

        private static bool _filterLogged;   // survives Reactivate: a re-wire adds no second line

        private static void FilterOffLog(string why)
        {
            if (_filterLogged) return;
            _filterLogged = true;
            Log.Info("layout filter off: " + why);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool FilterUi() => typeof(LayoutEditor).GetProperty("Filter") != null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SetFilterImpl(LayoutEditor e, string owner) => e.Filter = owner;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool RequestFor() => typeof(PrismLib.Layout).GetMethod("RequestOpen", new[] { typeof(string) }) != null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RequestOpenForImpl(string owner) => PrismLib.Layout.RequestOpen(owner);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string RequestedOwnerImpl() => PrismLib.Layout.RequestedOwner;

        /// The owner a request being raised named; null (All) for a request naming none or an older PrismLib.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string HostFocus()
        {
            try
            {
                if (RequestFor()) return RequestedOwnerImpl();
                FilterOffLog("this PrismLib has no Layout.RequestOpen(owner)");
            }
            catch (Exception e) { FilterOffLog(e.Message); }
            return null;
        }

        internal static bool EditorOpen => _editor != null && _editor.Visible;

        internal static void CloseLayoutEditor() { if (_editor != null) _editor.Visible = false; }

        private static IEnumerable<EditTarget> OwnTargets() { yield return CamTarget(); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static IEnumerable<EditTarget> AllTargets()
        {
            var list = new List<EditTarget>();
            foreach (var kv in PrismLib.Layout.All()) list.Add(ToEditTarget(kv.Key, kv.Value));
            return list;
        }

        internal static void Shutdown()
        {
            if (!Available) return;
            try { Unwire(); } catch { }
        }

        /// CamDisplay switched off: close its windows and take everything out of PrismLib.
        internal static void Deactivate()
        {
            try { if (_editor != null) _editor.Visible = false; } catch { }
            try { if (_settings != null) _settings.Visible = false; } catch { }
            try { if (_suite != null) SuiteHide(); } catch { }
            if (Available) { try { Unwire(); } catch (Exception e) { Log.Error("unwire", e); } }
            _editorClaim = null;
        }

        /// Switched back on: register again (Prism.Register hands back the same handle).
        internal static void Reactivate()
        {
            if (!Available) return;
            try { Wire(_version); } catch (Exception e) { Log.Error("rewire", e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Unwire()
        {
            PrismLib.Claims.ReleaseAll("CamDisplay");
            PrismLib.Keys.Unregister("CamDisplay");
            PrismLib.Layout.Unregister("CamDisplay");
            PrismLib.Settings.Unregister("CamDisplay");
            PrismLib.Diagnostics.Unregister("CamDisplay");
        }

        // ── The hand cam as a layout target ─────────────────────────────────

        /// Every editor hook for the cam, written once; the registry copy is made from this.
        internal static EditTarget CamTarget()
        {
            Func<CamSettings> S = () => Main.Settings;
            return new EditTarget
            {
                Owner = "CamDisplay", Id = "cam", Label = "Hand cam",
                GetBox = () =>
                {
                    var t = Main.Feed?.Texture;
                    return CamGeometry.Box(S(), Screen.width, Screen.height, t != null ? t.width : 0, t != null ? t.height : 0);
                },
                MoveTo = (x, y) => { CamGeometry.MoveTo(S(), x, y, Screen.width, Screen.height); Main.SaveSoon(); },
                GetScale = () => S().Scale,
                SetScale = v => { S().Scale = Mathf.Clamp(v, 0.1f, 4f); Main.SaveSoon(); },
                MinScale = 0.1f, MaxScale = 4f,
                GetRotation = () => S().Rotation,
                SetRotation = v => { S().Rotation = v; Main.SaveSoon(); },
                GetAnchor = () => S().Anchor,
                SetAnchor = a => { CamGeometry.Reanchor(S(), a, Screen.width, Screen.height); Main.SaveSoon(); },
                GetAnchorClosest = () => S().AnchorClosest,
                SetAnchorClosest = c => { S().AnchorClosest = c; Main.SaveSoon(); },
                GetCrop = () => new[] { S().CropL, S().CropB, S().CropR, S().CropT },
                SetCrop = c =>
                {
                    var s = S();
                    s.CropL = c[0]; s.CropB = c[1]; s.CropR = c[2]; s.CropT = c[3];
                    s.Sanitize();
                    Main.SaveSoon();
                },
            };
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static PrismLib.LayoutTarget ToLayoutTarget(EditTarget e) => new PrismLib.LayoutTarget
        {
            Id = e.Id, Label = e.Label, GetBox = e.GetBox, MoveTo = e.MoveTo,
            GetScale = e.GetScale, SetScale = e.SetScale, MinScale = e.MinScale, MaxScale = e.MaxScale,
            GetRotation = e.GetRotation, SetRotation = e.SetRotation,
            GetAnchor = e.GetAnchor, SetAnchor = e.SetAnchor,
            GetAnchorClosest = e.GetAnchorClosest, SetAnchorClosest = e.SetAnchorClosest,
            GetCrop = e.GetCrop, SetCrop = e.SetCrop,
        };

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static EditTarget ToEditTarget(string owner, PrismLib.LayoutTarget t) => new EditTarget
        {
            Owner = owner, Id = t.Id, Label = t.Label, GetBox = t.GetBox, MoveTo = t.MoveTo,
            GetScale = t.GetScale, SetScale = t.SetScale, MinScale = t.MinScale, MaxScale = t.MaxScale,
            GetRotation = t.GetRotation, SetRotation = t.SetRotation,
            GetAnchor = t.GetAnchor, SetAnchor = t.SetAnchor,
            GetAnchorClosest = t.GetAnchorClosest, SetAnchorClosest = t.SetAnchorClosest,
            GetCrop = t.GetCrop, SetCrop = t.SetCrop,
        };

        private static IEnumerable<string> ReadTail()
        {
            try { return System.IO.File.ReadAllLines(Log.Path); } catch { return new string[0]; }
        }
    }
}
