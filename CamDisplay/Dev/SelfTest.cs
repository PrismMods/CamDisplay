#if DEBUG
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace CamDisplay
{
    /* DEBUG builds only: an in-game check of the whole mod, run when a "selftest" file sits in the
       data dir. PASS/FAIL lines go to CamDisplayLog.txt, then the game quits. Settings are put back
       as they were. Release builds (release.sh) do not contain this file's code. */
    internal sealed class SelfTest : MonoBehaviour
    {
        int _pass, _fail;

        internal static void MaybeStart()
        {
            if (!File.Exists(Path.Combine(Main.DataDir, "selftest"))) return;
            // Unattended runs happen while the Mac is locked and the game is never focused; without
            // this Unity pauses and the test never advances.
            Application.runInBackground = true;
            var go = new GameObject("CamDisplaySelfTest");
            DontDestroyOnLoad(go);
            go.AddComponent<SelfTest>();
        }

        void Check(bool ok, string what, string detail = "")
        {
            if (ok) _pass++; else _fail++;
            Log.Info((ok ? "PASS " : "FAIL ") + what + (ok || detail == "" ? "" : "  [" + detail + "]"));
        }

        // Synthetic pointer input on the layout editor's panel, as LayoutProbe drives it. Down and up
        // in one frame, so a real-mouse move between them cannot turn the click into a drag.
        static VisualElement EditorRoot() => FindObjectsByType<UIDocument>(FindObjectsSortMode.None)
            .FirstOrDefault(d => d.gameObject.name == "PrismLayoutEditor")?.rootVisualElement;

        static void Pointer(EventType type, Vector2 screen)
        {
            var root = EditorRoot();
            var layer = root?.Q("layout-layer");
            if (layer == null) return;
            float k = layer.layout.width / Screen.width;
            var ev = new Event { type = type, button = 0, clickCount = 1, mousePosition = new Vector2(screen.x * k, (Screen.height - screen.y) * k) };
            EventBase e = type == EventType.MouseDown ? PointerDownEvent.GetPooled(ev) : (EventBase)PointerUpEvent.GetPooled(ev);
            using (e) root.panel.visualTree.SendEvent(e);
        }

        IEnumerator Click(Vector2 at)
        {
            Pointer(EventType.MouseDown, at);
            Pointer(EventType.MouseUp, at);
            yield return null; yield return null;
        }

        // The side panel: the card holding the X field, laid out and on screen.
        static VisualElement PanelCard() => EditorRoot()?.Q<TextField>("layout-x")?.parent?.parent?.parent;
        static bool PanelShown()
        {
            var c = PanelCard();
            return c != null && c.resolvedStyle.display == DisplayStyle.Flex && c.worldBound.width > 0f && c.worldBound.height > 0f;
        }
        static string PanelState()
        {
            var c = PanelCard();
            if (c == null) return "no X field";
            var picked = c.panel?.Pick(c.worldBound.center);
            bool onTop = picked != null && (picked == c || c.Contains(picked));
            string order = string.Join(", ", FindObjectsByType<UIDocument>(FindObjectsSortMode.None)
                .Where(d => d.rootVisualElement != null && d.rootVisualElement.resolvedStyle.display == DisplayStyle.Flex)
                .Select(d => d.gameObject.name + "=" + (d.panelSettings != null ? d.panelSettings.sortingOrder : 0f)).ToArray());
            return c.resolvedStyle.display + " " + c.worldBound + " opacity " + c.resolvedStyle.opacity + " visibility " + c.resolvedStyle.visibility
                   + " children " + c.childCount + "/" + (c.childCount > 0 ? c[0].childCount : 0) + " picked-on-top " + onTop + " (" + picked?.name + ")"
                   + " panels [" + order + "]";
        }

        // Only CamDisplay has put anything in the shared layout editor.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static bool LoneTarget() => PrismBridge.Available && PrismLib.Layout.All().Count() == 1;

        // The animation setting (PrismLib "anim.duration"): described by PrismLib, and the bridge carries it to Facet.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static bool AnimListed()
        {
            foreach (var kv in PrismLib.Settings.Search("animation"))
                if (kv.Value.Id == PrismLib.Prism.AnimKey && kv.Key == "PrismLib") return true;
            return false;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static string AnimGet() => PrismLib.Config.Get(PrismLib.Prism.AnimKey);
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void AnimSet(string v) => PrismLib.Config.Set(PrismLib.Prism.AnimKey, v);
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int AnimRead() => PrismLib.Prism.AnimDuration;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int FacetAnim() => PrismLib.UI.Toolkit.Anim.Duration;

        IEnumerator AnimChecks()
        {
            if (!PrismBridge.Available) yield break;
            string was = AnimGet();
            Check(AnimListed(), "PrismLib lists the animation duration setting");
            AnimSet("240");
            yield return WaitFor(() => FacetAnim() == 240, 1f);
            Check(FacetAnim() == 240, "the animation setting reaches Facet within a second", "Anim.Duration " + FacetAnim());
            AnimSet("fast");
            Check(AnimRead() == 120, "an unparsable animation duration reads 120", AnimRead().ToString());
            AnimSet(was ?? "120");
            yield return WaitFor(() => FacetAnim() == AnimRead(), 1f);
        }

        // Smooth scrolling (PrismLib "scroll.smooth").
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static string ConfigPath() => PrismLib.Config.FilePath;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void SmoothSet(string v) => PrismLib.Config.Set(PrismLib.Prism.SmoothKey, v);
        // Config has no remove: after the file is put back, its cache must go too, or a missing key reads the test's value.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void DropConfigCache() => typeof(PrismLib.Config)
            .GetField("_values", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, null);
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static bool FacetSmooth() => PrismLib.UI.Toolkit.Anim.SmoothScroll;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void FacetSmooth(bool on) => PrismLib.UI.Toolkit.Anim.SmoothScroll = on;

        /* CamDisplay's OWN copy of scroll.smooth reaches Facet. Every Prism bridge copies the same value each frame, so
           waiting would pass without ours: Facet's flag is set the other way as a sentinel, then one TickAnim and a read
           in the same frame. The cases pin PrismLib's parse rule (only a trimmed "0"/"false" is off). The settings file
           goes back byte for byte, so a missing scroll.smooth stays missing. */
        void SmoothCheck()
        {
            if (!PrismBridge.Available) return;
            string path = ConfigPath();
            byte[] before = path != null && File.Exists(path) ? File.ReadAllBytes(path) : null;
            string[] stored = { "0", "1", "False", " 0 ", "garbage", "" };
            bool[] want = { false, true, false, false, true, true };
            bool ok = true;
            string got = "";
            try
            {
                for (int i = 0; i < stored.Length; i++)
                {
                    SmoothSet(stored[i]);
                    FacetSmooth(!want[i]);
                    PrismBridge.TickAnim();
                    ok &= FacetSmooth() == want[i];
                    got += "'" + stored[i] + "':" + FacetSmooth() + " ";
                }
            }
            finally
            {
                if (path != null)
                {
                    if (before != null) File.WriteAllBytes(path, before);
                    else if (File.Exists(path)) File.Delete(path);
                }
                DropConfigCache();
                PrismBridge.TickAnim();
            }
            Check(ok, "scroll.smooth reaches Facet in CamDisplay's own tick, read by PrismLib's rule", got);
            byte[] after = path != null && File.Exists(path) ? File.ReadAllBytes(path) : null;
            Check(before == null ? after == null : after != null && before.SequenceEqual(after),
                  "PrismLib's settings file is put back as it was", (before == null ? "absent" : before.Length + " bytes") + " -> " + (after == null ? "absent" : after.Length + " bytes"));
        }

        static RectTransform FeedRect() => GameObject.Find("CamDisplayFeed")?.GetComponent<RectTransform>();
        static bool Shown() { var r = FeedRect(); return r != null && r.gameObject.activeInHierarchy; }

        IEnumerator WaitFor(Func<bool> cond, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!cond() && Time.realtimeSinceStartup < end) yield return null;
        }

        /* The player's settings as they were before the run. Runs cut short (a check that threw, the
           game quit by another mod's test) left the test's crop, position and context switches in
           the player's file (seen 2026-11-07), so they are put back on every way out: the end of the
           run, a check that throws, and Main.Shutdown. */
        static string _restore;

        internal static void PutBack()
        {
            if (_restore == null) return;
            JsonUtility.FromJsonOverwrite(_restore, Main.Settings);
            _restore = null;
            Main.SaveSoon();
        }

        IEnumerator Start()
        {
            _restore = JsonUtility.ToJson(Main.Settings);
            // The checks need the camera, and a player may have it switched off.
            if (!Main.Settings.Enabled) { Main.Settings.Enabled = true; Main.SaveSoon(); Main.Feed?.Restart(Main.Settings); }
            // Stepped by hand so a check that throws ends the run with DONE instead of stalling it.
            var run = Run();
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); }
                catch (Exception e) { _fail++; Log.Error("SELFTEST aborted: a check threw", e); more = false; }
                if (!more) break;
                yield return run.Current;
            }
            PutBack();
            yield return new WaitForSecondsRealtime(1.5f);
            Log.Info("SELFTEST DONE pass=" + _pass + " fail=" + _fail);
            Application.Quit();
        }

        IEnumerator Run()
        {
            Log.Info("SELFTEST start, scene " + SceneWatch.Scene + ", screen " + Screen.width + "x" + Screen.height);
            Check(Main.Loader != null, "the mod loaded via " + Main.Loader);
            Check(PrismBridge.Available, "PrismLib is available and wired");
            yield return AnimChecks();
            SmoothCheck();
            for (int i = 0; i < 5; i++) yield return null;
            var getKey = typeof(Input).GetMethod("GetKey", new[] { typeof(KeyCode) });
            var info = HarmonyLib.Harmony.GetPatchInfo(getKey);
            Log.Info("  Input.GetKey patched by: " + (info == null ? "nobody" : string.Join(",", info.Owners)));
            Check(info != null && info.Postfixes.Count > 0, "the input gate is installed (by CamDisplay when standalone)",
                  info == null ? "no patches" : string.Join(",", info.Owners));

            // Feed
            yield return WaitFor(() => Main.Feed?.Texture != null, 15f);
            var t = Main.Feed?.Texture;
            Check(t != null && t.width > 16, "the camera feed is live", "status='" + Main.Feed?.Status + "'");
            Check(string.IsNullOrEmpty(Main.Feed?.Status), "no status message while the feed is fine", Main.Feed?.Status);

            // The Resolution dropdown lists the camera's own modes where macOS can be asked
            if (MacPatch.IsMac)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var modes = CamModes.From(MacCamModes.Ranges(Main.Feed?.Device));
                Log.Info("  modes of '" + Main.Feed?.Device + "' (" + sw.ElapsedMilliseconds + " ms): "
                         + string.Join(", ", modes.ConvertAll(CamModes.Name).ToArray()));
                var res = SettingsRows.Build().FirstOrDefault(r => r.Label == "Resolution");
                Check(modes.Count > 0 && res != null && res.Kind == PrismLib.UI.Toolkit.SettingControl.Dropdown
                      && res.Options.Length >= modes.Count && res.Options[0] == CamModes.Name(modes[0]),
                      "the Resolution dropdown lists the camera's own modes",
                      res == null ? "no row" : string.Join(", ", res.Options));
            }

            // Context: wait for a real scene, then the cam follows the per-context toggles
            yield return WaitFor(() => SceneWatch.Scene == "scnLevelSelect" || SceneWatch.Scene == "scnCLS", 20f);
            for (int i = 0; i < 30; i++) yield return null;
            var ctx = SceneWatch.Current();
            Log.Info("  " + SceneWatch.Describe() + " -> " + ctx);
            Check(ctx == CamContextKind.LevelSelect, "the level select is classified as level select", SceneWatch.Describe());
            Main.Settings.ShowInLevelSelect = false; Main.Settings.ShowInMenus = false; Main.SaveSoon();
            for (int i = 0; i < 10; i++) yield return null;
            Check(!Shown(), "hidden in " + ctx + " by default");
            Main.Settings.ShowInLevelSelect = true; Main.Settings.ShowInMenus = true; Main.SaveSoon();
            for (int i = 0; i < 10; i++) yield return null;
            Check(Shown(), "shown once that context is switched on");

            // Placement and flips reach the RawImage
            var box = CamGeometry.Box(Main.Settings, Screen.width, Screen.height, t.width, t.height);
            var rt = FeedRect();
            Check(rt != null && Mathf.Abs(rt.anchoredPosition.x - box[0]) < 1f && Mathf.Abs(rt.sizeDelta.y - box[3]) < 1f,
                  "the cam sits where the settings say", rt == null ? "no rect" : rt.anchoredPosition + " " + rt.sizeDelta);
            var img = rt.GetComponent<RawImage>();
            Check(img.uvRect.width < 0f && img.uvRect.height < 0f, "both flips are on by default (negative uv extents)", img.uvRect.ToString());

            // Layout target drives the settings and the view
            var target = PrismBridge.CamTarget();
            target.MoveTo(Screen.width / 2f, Screen.height / 2f);
            target.SetCrop(new[] { 0.1f, 0f, 0.2f, 0f });
            for (int i = 0; i < 5; i++) yield return null;
            Check(Mathf.Abs(rt.anchoredPosition.x - Screen.width / 2f) < 1f && Mathf.Abs(rt.anchoredPosition.y - Screen.height / 2f) < 1f,
                  "moving the layout target moves the cam", rt.anchoredPosition.ToString());
            Check(Mathf.Abs(img.uvRect.x - 0.9f) < 0.01f && Mathf.Abs(img.uvRect.width + 0.7f) < 0.01f, "crop reaches the uv rect, in displayed space under the flip", img.uvRect.ToString());
            yield return new WaitForSecondsRealtime(1.5f);
            string saved = File.ReadAllText(Path.Combine(Main.DataDir, "CamDisplay.json"));
            Check(saved.Contains("\"CropR\": 0.2"), "the change is written to CamDisplay.json within a second", saved.Length + " bytes");

            // Shared layout editor and settings window open without errors
            PrismBridge.OpenLayoutEditor();
            for (int i = 0; i < 10; i++) yield return null;
            Check(PrismBridge.EditorOpen, "the layout editor opens");
            // Read through the bar's userData, so the check names no PrismLib type and holds whichever mod hosts.
            var shown = FindObjectsByType<UIDocument>(FindObjectsSortMode.None)
                .FirstOrDefault(d => d.gameObject.name == "PrismLayoutEditor" && d.rootVisualElement != null
                                     && d.rootVisualElement.resolvedStyle.display != DisplayStyle.None);
            string filter = shown?.rootVisualElement.Q("layout-filter")?.userData as string;
            Check(filter == "CamDisplay", "the layout editor opens on CamDisplay's tab", filter ?? "null");
            PrismBridge.ToggleSettings();
            for (int i = 0; i < 10; i++) yield return null;
            Check(PrismBridge.SettingsOpen, "the settings window opens");
            Check(PrismBridge.SuiteOpen, "it is the suite menu, Quartz's frame");
            int rows = 0; foreach (var r in SettingsRows.Build()) rows++;
            Check(rows >= 10, "the settings window has its rows", rows + " rows");
            // Nothing in the settings window runs past its right edge, and the scroll view clips
            var doc = FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None)
                .FirstOrDefault(d => d.gameObject.name == "CamDisplay" || d.gameObject.name == "CamDisplayPanel");
            var win = doc != null ? doc.rootVisualElement.Children().FirstOrDefault() : null;
            if (win != null)
            {
                // A text element's box can stay narrow while its glyphs run on (a long value in a
                // fixed-width field), so measure the text itself against the room it has.
                var cut = win.Query<UnityEngine.UIElements.TextElement>().ToList()
                    .Where(t =>
                    {
                        if (string.IsNullOrEmpty(t.text)) return false;
                        // Under a hidden parent nothing draws (the suite rail's '›' knob waits for a hover), and its box reads as squeezed.
                        for (var a = (UnityEngine.UIElements.VisualElement)t; a != null; a = a.parent)
                            if (a.resolvedStyle.display != UnityEngine.UIElements.DisplayStyle.Flex) return false;
                        // Sticking out of the field (or row) that holds it, or squeezed below its own width.
                        var host = (UnityEngine.UIElements.VisualElement)t.GetFirstAncestorOfType<UnityEngine.UIElements.TextField>() ?? t.parent;
                        bool outside = host != null && host != t && t.worldBound.xMax > host.worldBound.xMax + 1f;
                        // A text field's text never wraps, whatever whiteSpace says.
                        bool singleLine = t.GetFirstAncestorOfType<UnityEngine.UIElements.TextField>() != null
                            || t.resolvedStyle.whiteSpace != UnityEngine.UIElements.WhiteSpace.Normal;
                        bool squeezed = singleLine
                            && t.MeasureTextSize(t.text, 0f, UnityEngine.UIElements.VisualElement.MeasureMode.Undefined, 0f, UnityEngine.UIElements.VisualElement.MeasureMode.Undefined).x > t.contentRect.width + 2f;
                        return outside || squeezed;
                    })
                    .Select(t => "'" + (t.text.Length > 24 ? t.text.Substring(0, 24) + "…" : t.text) + "'").ToList();
                Check(cut.Count == 0, "no text in the settings window is cut off", string.Join(", ", cut));
                var sv = win.Q<UnityEngine.UIElements.ScrollView>();
                Check(sv != null && sv.style.overflow.value == UnityEngine.UIElements.Overflow.Hidden, "the settings scroll view clips its rows",
                      sv == null ? "no scroll view" : sv.style.overflow.value.ToString());
            }
            else Check(false, "the settings window is found for the layout checks");

            // Escape closes the layout editor, and it opens again afterwards
            PrismLib.UI.Toolkit.Ui.CloseTop();   // what Escape does: the editor is the top window
            for (int i = 0; i < 3; i++) yield return null;
            Check(!PrismBridge.EditorOpen, "Escape closes the layout editor");
            PrismBridge.OpenLayoutEditor();
            for (int i = 0; i < 5; i++) yield return null;
            Check(PrismBridge.EditorOpen, "the layout editor opens again after Escape");

            // The side panel comes back after it was hidden by clicking empty space and the editor
            // was left and reopened (reported 2026-11-07: it never did)
            {
                var tx = Main.Feed?.Texture;
                var cb = CamGeometry.Box(Main.Settings, Screen.width, Screen.height, tx != null ? tx.width : 0, tx != null ? tx.height : 0);
                var cam = new Vector2(cb[0], cb[1]);
                var empty = new Vector2(cam.x < Screen.width / 2f ? Screen.width * 0.97f : Screen.width * 0.03f, Screen.height * 0.97f);
                yield return Click(cam);
                Check(PanelShown(), "clicking the cam in the editor shows the side panel", PanelState());
                yield return Click(empty);
                Check(!PanelShown(), "clicking empty space hides it", PanelState());
                yield return Click(cam);
                Check(PanelShown(), "clicking the cam again brings it back", PanelState());
                yield return Click(empty);
                var done = EditorRoot()?.Q<UnityEngine.UIElements.Button>("layout-done");
                if (done != null) using (var e = NavigationSubmitEvent.GetPooled()) { e.target = done; done.SendEvent(e); }
                for (int i = 0; i < 3; i++) yield return null;
                Check(!PrismBridge.EditorOpen, "Done closes the editor");
                PrismBridge.OpenLayoutEditor();
                for (int i = 0; i < 5; i++) yield return null;
                if (LoneTarget()) Check(PanelShown(), "the cam, the editor's only element, is selected when the editor opens", PanelState());
                yield return Click(cam);
                Check(PanelShown(), "after hiding the panel, leaving and reopening the editor, clicking the cam shows it again", PanelState());

                // Again the way a player does it: Done, then the settings window's button, at a player's pace
                yield return Click(empty);
                done = EditorRoot()?.Q<UnityEngine.UIElements.Button>("layout-done");
                if (done != null) using (var e = NavigationSubmitEvent.GetPooled()) { e.target = done; done.SendEvent(e); }
                PrismBridge.SettingsPage("display");   // the suite menu keeps Edit layout on its Display page
                yield return new WaitForSecondsRealtime(0.8f);
                var open = FindObjectsByType<UIDocument>(FindObjectsSortMode.None).FirstOrDefault(d => d.gameObject.name == "CamDisplay" || d.gameObject.name == "CamDisplayPanel")?
                    .rootVisualElement.Query<UnityEngine.UIElements.Button>().ToList().FirstOrDefault(b => b.text == "Edit layout" || b.text == "Open layout editor");
                Check(open != null, "the settings window has its Edit layout button");
                if (open != null) using (var e = NavigationSubmitEvent.GetPooled()) { e.target = open; open.SendEvent(e); }
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Click(cam);
                yield return new WaitForSecondsRealtime(0.8f);
                Log.Info("  side panel after the settings button: " + PanelState());
                Check(PanelShown(), "reopened from the settings window, clicking the cam shows the side panel", PanelState());
            }

            // The suite menu steps aside for Edit layout and comes back when the editor closes; the plain window stayed.
            bool suite = PrismBridge.SuiteOpen || !PrismBridge.SettingsOpen;
            PrismBridge.CloseLayoutEditor();
            for (int i = 0; i < 10; i++) yield return null;
            Check(PrismBridge.SettingsOpen, suite ? "the settings window comes back when the layout editor closes" : "the settings window is still open");
            if (PrismBridge.SettingsOpen) PrismBridge.ToggleSettings();
            for (int i = 0; i < 5; i++) yield return null;
            Check(!PrismBridge.SettingsOpen, "its hotkey closes the settings window");

            // A scene change (every level retry is one) must not stop the feed: restarting costs a
            // main-thread Play() right at the countdown.
            float t0 = Time.realtimeSinceStartup;
            int restarts = Main.Feed.Restarts;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            yield return new WaitForSecondsRealtime(1f);
            yield return WaitFor(() => Main.Feed?.Texture != null, 10f);
            Check(Main.Feed?.Texture != null, "the feed is live after a scene change",
                  "after " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s, status '" + Main.Feed?.Status + "'");
            // Unity stops the camera on every scene change (DontUnloadUnusedAsset did not prevent it),
            // so the restart has to land in the load transition, a frame or two after the change.
            Check(Main.Feed.Restarts == restarts + 1 && Main.Feed.LastRestartLag >= 0 && Main.Feed.LastRestartLag <= 2,
                  "one restart, within 2 frames of the scene change", (Main.Feed.Restarts - restarts) + " restart(s), lag " + Main.Feed.LastRestartLag + " frames");

            // A camera that never delivers frames says so
            Main.Feed.OpenForTest("No Such Camera");
            yield return WaitFor(() => (Main.Feed.Status ?? "").Contains("not delivering"), 9f);
            Check((Main.Feed.Status ?? "").Contains("not delivering"), "a camera that sends no frames shows a status", "'" + Main.Feed.Status + "'");
            Main.Feed.Restart(Main.Settings);
            yield return WaitFor(() => Main.Feed?.Texture != null, 10f);
            Check(Main.Feed.Texture != null && string.IsNullOrEmpty(Main.Feed.Status), "the real camera comes back with a clear status", "'" + Main.Feed.Status + "'");

            // Frame time with the cam on vs off, here in a menu (the dense-level check is manual)
            Main.Settings.ShowInLevelSelect = Main.Settings.ShowInMenus = false; Main.SaveSoon();
            float off = 0; yield return Measure(v => off = v);
            Main.Settings.ShowInLevelSelect = Main.Settings.ShowInMenus = true; Main.SaveSoon();
            float on = 0; yield return Measure(v => on = v);
            Log.Info("  p99 frame time: cam off " + off.ToString("0.00") + " ms, on " + on.ToString("0.00") + " ms");
            Check(on - off <= 0.5f, "showing the cam costs at most 0.5 ms of p99 frame time here", "off " + off + " on " + on);

            // The editor scene: hidden by default there
            Main.Settings.ShowInEditor = false; Main.SaveSoon();
            SceneManager.LoadScene("scnEditor");
            yield return WaitFor(() => SceneWatch.Scene == "scnEditor", 15f);
            for (int i = 0; i < 60; i++) yield return null;
            Log.Info("  " + SceneWatch.Describe() + " -> " + SceneWatch.Current());
            Check(SceneWatch.Current() == CamContextKind.Editor, "the level editor is classified as the editor", SceneWatch.Describe());
            Check(!Shown(), "and the cam is hidden there by default");

#if CAMDISPLAY_UMM
            // Off in UMM means off: no camera, no cam, no windows, nothing left registered
            yield return WaitFor(() => Main.Feed?.Texture != null, 10f);
            PrismBridge.OpenLayoutEditor();
            for (int i = 0; i < 5; i++) yield return null;
            LoaderUmm.Entry.Active = false;
            for (int i = 0; i < 10; i++) yield return null;
            Check(!Main.Feed.HasCamera, "turning CamDisplay off in UMM releases the camera");
            Check(!Shown(), "and hides the cam");
            Check(!PrismBridge.EditorOpen && !PrismBridge.SettingsOpen, "and closes its windows");
            Check(!LayoutHasCam(), "and takes the cam out of the shared layout editor");
            yield return new WaitForSecondsRealtime(3f);
            Check(!Main.Feed.HasCamera, "the camera stays off while CamDisplay is off");
            LoaderUmm.Entry.Active = true;
            yield return WaitFor(() => Main.Feed?.Texture != null, 10f);
            Check(Main.Feed.Texture != null && LayoutHasCam(), "turning it back on brings the camera and the layout target back");
#endif

            if (MacPatch.IsMac)
            {
                Check(MacPatch.Status() == "patched", "the running game reads as camera-patched", MacPatch.Status());
                Check(Launcher.Install() == "" && File.Exists(Launcher.Path), "the launcher is installed in the game folder");
                Check(Launcher.Line() == MacPatchPlan.LaunchLine(MacPatch.GameDir, MacPatchPlan.PickHelper(f => File.Exists(Path.Combine(MacPatch.GameDir, f)))), "the launch line wraps this install's loader script", Launcher.Line());
                PrismLib.UI.Toolkit.SettingRow copy = null; int mac = 0;
                foreach (var r in SettingsRows.Build()) if (r.Group == "macOS camera") { mac++; if (r.Label == "Copy launch options") copy = r; }
                Check(mac == 5, "the settings window has the macOS camera group", mac + " rows");
                if (copy != null) { copy.Set(null); }
                Check(GUIUtility.systemCopyBuffer == Launcher.Line(), "Copy puts the launch line on the clipboard");
                Check(MacPatch.ScheduleAfterExit("undo", "apply") == "", "undo + apply are queued for game exit (checked from outside after quit)");
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static bool LayoutHasCam()
        {
            if (!PrismBridge.Available) return false;
            foreach (var kv in PrismLib.Layout.All()) if (kv.Key == "CamDisplay") return true;
            return false;
        }

        IEnumerator Measure(Action<float> result)
        {
            for (int i = 0; i < 30; i++) yield return null;
            var ms = new float[600];
            for (int i = 0; i < ms.Length; i++) { yield return null; ms[i] = Time.unscaledDeltaTime * 1000f; }
            Array.Sort(ms);
            result(ms[(int)(ms.Length * 0.99f)]);
        }
    }
}
#endif
