using System;
using System.Collections.Generic;
using PrismLib.UI.Toolkit;
using UnityEngine;
using UnityEngine.UIElements;

namespace CamDisplay
{
    /* CamDisplay's settings in PrismLib.UI's suite shell, the frame Quartz's menu wears: a rail, search in the
       title bar, page headers and cards. The pages draw SettingsRows, so this window, the plain SettingsPanel
       fallback and Prism search all show the same settings. Named only behind PrismBridge's suite probe: a
       PrismLib.UI older than 1.0.0 that another mod loaded first has no SuiteAdapter. */
    internal sealed class CamSuite : SuiteAdapter
    {
        private const string MacGroup = "macOS camera";   // MacRows' group
        internal SuiteShell Shell;
        private static Facet.Host _host;   // Host.Create keeps the first host of a name: one for the session
        private static bool Geometry(string k) => k.StartsWith("window.", StringComparison.Ordinal);

        public override Facet.Host Host => _host ?? (_host = Facet.Host.Create("CamDisplay", o =>
        {
            o.Log = m => Log.Info(m);
            o.Language = () => "en";
            // The last page, kept in camdisplay.json beside the rest. Window geometry is not: Facet keeps a dragged
            // window in memory for the run, and each game start opens the menu centred.
            o.Read = k => Main.Settings != null && !Geometry(k) ? Main.Settings.UiRead(k) : null;
            o.Write = (k, v) => { if (Main.Settings != null && !Geometry(k) && Main.Settings.UiWrite(k, v)) Main.SaveSoon(); };
            o.Theme = Facet.Theme.FromAccent(Tokens.Accent);   // the shell dresses it in the suite look
            o.SansFonts = Suite.SansFonts();
        }));

        public override string WindowId => "CamDisplay";
        public override string Title => "CamDisplay";
        // No picture of its own yet. Without one the name and version fit over the narrow sidebar.
        public override Background? HeaderLogo => null;
        public override string Version => "v" + typeof(CamSuite).Assembly.GetName().Version.ToString(3);
        public override bool SidebarButton => false;
        // The size the user picked (2026-11-17): Celestine's is far too big for three short pages.
        public override Vector2 Size => First;
        private static readonly Vector2 First = new Vector2(780f, 500f);
        public override float RailWidth => 140f;   // three short names
        public override float Scale => Suite.FullSize;
        public override string HomePage => "camera";
        public override bool CanEditLayout => true;
        public override void OpenLayoutEditor() => PrismBridge.OpenLayoutEditor();
        public override bool LayoutEditorShowing => PrismBridge.EditorOpen || SharedEditorShown();

        public override IList<SuiteCategory> Categories() => new[]
        {
            Category("camera", "Camera", 0, null, ref _cameraIcon, CameraGlyph),
            Category("display", "Display", 0, null, ref _displayIcon, DisplayGlyph),
            Category("mac", "macOS", 2, () => MacPatch.IsMac, ref _macIcon, CommandGlyph),   // gone on Windows and Linux, icon and all
        };

        private static SuiteCategory Category(string key, string label, int group, Func<bool> visible, ref Texture2D icon, Func<Vector2, float> glyph)
        {
            IList<SuitePage> pages = new[] { new SuitePage { Key = key, Label = label } };
            if (icon == null) icon = Glyph(glyph);
            return new SuiteCategory { Key = key, Label = label, Group = group, Visible = visible, Pages = () => pages,
                                       Icon = Background.FromTexture2D(icon) };
        }

        /* Rail icons, so the collapsed rail shows more than the open entry's marker. CamDisplay ships no images: they
           are drawn white on clear for the rail's tint, 64 px stroked 3.5 px each side as Facet draws its own glyphs.
           Shapes are written y down (the texture's rows run bottom-up). */
        private static Texture2D _cameraIcon, _displayIcon, _macIcon;

        // A video camera: the body, and the lens cone to its right.
        private static float CameraGlyph(Vector2 p) => Min(Box(p, 25f, 32f, 17f, 13f, 4f),
            Seg(p, 47f, 27f, 58f, 20f), Seg(p, 58f, 20f, 58f, 44f), Seg(p, 58f, 44f, 47f, 37f));

        // A monitor on its stand.
        private static float DisplayGlyph(Vector2 p) => Min(Box(p, 32f, 26f, 25f, 17f, 4f),
            Seg(p, 32f, 43f, 32f, 52f), Seg(p, 21f, 54f, 43f, 54f));

        // ⌘, the Command key: a public-domain sign every Mac keyboard carries, where Apple's logo is its trademark. A square
        // whose sides run on into four loops.
        private static float CommandGlyph(Vector2 p) => Min(Seg(p, 24f, 16f, 24f, 48f), Seg(p, 40f, 16f, 40f, 48f),
            Seg(p, 16f, 24f, 48f, 24f), Seg(p, 16f, 40f, 48f, 40f),
            Loop(p, 16f, 16f, 1f, 1f), Loop(p, 48f, 16f, -1f, 1f), Loop(p, 16f, 48f, 1f, -1f), Loop(p, 48f, 48f, -1f, -1f));

        // A corner loop of radius 8, open on the quarter facing the sign's centre (sx, sy point to it), where the sides cross.
        private static float Loop(Vector2 p, float cx, float cy, float sx, float sy)
        {
            float dx = p.x - cx, dy = p.y - cy;
            return dx * sx > 0f && dy * sy > 0f ? float.MaxValue : Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - 8f);
        }

        private static float Min(params float[] d)
        {
            float m = float.MaxValue;
            foreach (var v in d) if (v < m) m = v;
            return m;
        }

        // Distance to a rounded rectangle's outline (centre, half extents, corner radius).
        private static float Box(Vector2 p, float cx, float cy, float hx, float hy, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x - cx) - (hx - r), Mathf.Abs(p.y - cy) - (hy - r));
            return Mathf.Abs(new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r);
        }

        private static float Seg(Vector2 p, float ax, float ay, float bx, float by)
        {
            var a = new Vector2(ax, ay);
            var ab = new Vector2(bx, by) - a;
            return Vector2.Distance(p, a + Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) * ab);
        }

        private static Texture2D Glyph(Func<Vector2, float> distance)
        {
            const int s = 64;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(4f - distance(new Vector2(x + 0.5f, s - y - 0.5f))));
            t.SetPixels(px);
            t.Apply(false, false);
            return t;
        }

        public override void BuildPage(VisualElement panel, SuitePage page)
        {
            var rows = new List<SettingRow>(SettingsRows.Build());
            switch (page.Key)
            {
                case "camera":
                    // The Enabled row is the page header's switch, as on Quartz's feature pages.
                    var on = rows.Find(IsEnabled);
                    Shell.FeatureFrame(panel, "Camera",
                        on == null ? null : Facet.Bind.To(() => Convert.ToBoolean(on.Get()), v => on.Set(v)),
                        null,
                        c => Draw(c, rows.FindAll(r => r.Group == "Camera" && !IsEnabled(r))));
                    break;
                case "display":
                    Shell.FeatureFrame(panel, "Display", null, null, c =>
                    {
                        Draw(c, rows.FindAll(r => r.Group != "Camera" && r.Group != "Layout" && r.Group != MacGroup));
                        Shell.LayoutRow(Facet.Controls.Card(c, "Layout"), "cam-layout");
                    });
                    break;
                case "mac":
                    Shell.FeatureFrame(panel, "macOS camera", null, null,
                        c => Draw(c, rows.FindAll(r => r.Group == MacGroup)));
                    break;
            }
        }

        /* The first open's rect, before the player has moved it: Size at the menu's scale, centred. Facet panels
           scale with the screen from 1920x1080 at match 0.5, so the panel is the screen over the square root of both
           ratios; Window clamps the rect to a smaller panel. */
        internal static Rect FirstRect()
        {
            float k = Mathf.Sqrt(Screen.width / 1920f * (Screen.height / 1080f));
            float pw = Screen.width / k, ph = Screen.height / k, w = First.x * Suite.FullSize, h = First.y * Suite.FullSize;
            return new Rect((pw - w) / 2f, (ph - h) / 2f, w, h);
        }

        private static bool IsEnabled(SettingRow r) => r.Group == "Camera" && r.Label == "Enabled";

        private static void Draw(VisualElement into, List<SettingRow> rows) =>
            Facet.Form.Build(into, rows.ConvertAll(ToField), o => o.Cards = true);

        // SettingsPanel's conversion, for the kinds CamDisplay uses. Facet reads a null getter as broken: Info reads "".
        private static Facet.Field ToField(SettingRow r)
        {
            var get = r.Get;
            Func<object> info = () => get() ?? "";
            return new Facet.Field
            {
                Group = r.Group, Label = r.Label, Tooltip = r.Tooltip, Kind = (Facet.FieldKind)r.Kind,
                Get = get != null && r.Kind == SettingControl.Info ? info : get,
                Set = r.Kind == SettingControl.Key ? null : r.Set, Capture = r.Capture, Min = r.Min, Max = r.Max, Options = r.Options, ActionLabel = r.ActionLabel,
            };
        }

        /* The layout editor another mod hosts: its document is named by PrismLib.UI. Asked only while Edit layout
           waits for it. ponytail: a full scan per call; cache the roots like Quartz's LayoutEditorProbe if it shows. */
        private static bool SharedEditorShown()
        {
            foreach (var d in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                if (d.name == "PrismLayoutEditor" && d.rootVisualElement != null
                    && d.rootVisualElement.style.display.value != DisplayStyle.None) return true;
            return false;
        }
    }
}
