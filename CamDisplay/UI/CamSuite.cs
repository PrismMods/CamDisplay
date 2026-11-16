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

        public override Facet.Host Host => _host ?? (_host = Facet.Host.Create("CamDisplay", o =>
        {
            o.Log = m => Log.Info(m);
            o.Language = () => "en";
            // Window geometry and the last page, kept in camdisplay.json beside the rest.
            o.Read = k => Main.Settings != null ? Main.Settings.UiRead(k) : null;
            o.Write = (k, v) => { if (Main.Settings != null && Main.Settings.UiWrite(k, v)) Main.SaveSoon(); };
            o.Theme = Facet.Theme.FromAccent(Tokens.Accent);   // the shell dresses it in the suite look
        }));

        public override string WindowId => "CamDisplay";
        public override string Title => "CAMDISPLAY";
        public override string HomePage => "camera";
        public override bool CanEditLayout => true;
        public override void OpenLayoutEditor() => PrismBridge.OpenLayoutEditor();
        public override bool LayoutEditorShowing => PrismBridge.EditorOpen || SharedEditorShown();

        public override IList<SuiteCategory> Categories() => new[]
        {
            Category("camera", "Camera", 0, null),
            Category("display", "Display", 0, null),
            Category("mac", "macOS", 2, () => SettingsRows.Extra != null),
        };

        private static SuiteCategory Category(string key, string label, int group, Func<bool> visible)
        {
            IList<SuitePage> pages = new[] { new SuitePage { Key = key, Label = label } };
            return new SuiteCategory { Key = key, Label = label, Group = group, Visible = visible, Pages = () => pages };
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
                        "Your webcam, shown inside the game. Off releases the camera.",
                        c => Draw(c, rows.FindAll(r => r.Group == "Camera" && !IsEnabled(r))));
                    break;
                case "display":
                    Shell.FeatureFrame(panel, "Display", null, "How the cam looks and where it shows.", c =>
                    {
                        Draw(c, rows.FindAll(r => r.Group != "Camera" && r.Group != "Layout" && r.Group != MacGroup));
                        Shell.LayoutRow(Facet.Controls.Card(c, "Layout"), "cam-layout");
                    });
                    break;
                case "mac":
                    Shell.FeatureFrame(panel, "macOS camera", null, "Lets the game use the camera on a Mac.",
                        c => Draw(c, rows.FindAll(r => r.Group == MacGroup)));
                    break;
            }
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
                Set = r.Set, Min = r.Min, Max = r.Max, Options = r.Options, ActionLabel = r.ActionLabel,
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
