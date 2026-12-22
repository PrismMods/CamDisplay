using System;
using System.Linq;
using Quartz.Addons;
using Quartz.Core;
using Quartz.Resource;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CamDisplay
{
    // What the files shared with the mod read of its Main.
    internal static class Main
    {
        internal static string DataDir;
    }

    /* The camera inside Quartz: an overlay of its own and a picture for the key viewer, both from one
       WebCamTexture. Install this or the CamDisplay mod, not both: two openings of one camera fight. */
    public sealed class CamDisplayAddon : QuartzAddon
    {
        public override string Id => "CamDisplay";
        public override string Version => typeof(CamDisplayAddon).Assembly.GetName().Version.ToString(3);
        public override string Author => "PrismMods";
        public override string Repo => "PrismMods/CamDisplay";

        private readonly CamSettings _cam = new CamSettings { Enabled = false };
        private CameraSettings _s;
        private CamFeed _feed;
        private RectTransform _box;
        private RawImage _picture;
        private AddonNote _note;
        private Rect _uv;
        private (bool, bool, int, int, int, int) _look;
        private string _resolution;
        private bool _drawn, _twin;
        private int _tw, _th;
        // The key viewer asks for the picture every frame it draws it.
        // ponytail: once it has, the camera stays open until the addon is switched off, since starting one stalls the game for a second.
        private int _askedAt = -100;
        private bool _asked;

        public override void OnLoad()
        {
            Main.DataDir = Context.DataPath;
            Log.Sink = Context.Msg;
            _s = Context.GetSettings<CameraSettings>();
            Context.RegisterTranslations(typeof(CamDisplayAddon), "CamDisplay.ko-KR.json");
            Context.RegisterSettingsTab("CamDisplay");
            Context.RegisterKeyViewerImage("camera", "Camera", KeyViewerPicture, () => _uv);

            _box = Context.CreateOverlay("camera", "Camera", _s.Place);
            var go = new GameObject("Picture");
            go.transform.SetParent(_box, false);
            go.transform.SetAsFirstSibling();
            _picture = go.AddComponent<RawImage>();
            _picture.raycastTarget = false;
            _picture.rectTransform.anchorMin = Vector2.zero;
            _picture.rectTransform.anchorMax = Vector2.one;
            _picture.rectTransform.sizeDelta = Vector2.zero;
            _box.gameObject.SetActive(false);

            _feed = new CamFeed();
            _note = new AddonNote();
            _feed.StatusChanged += () => _note.Say(_cam.Enabled ? T(_feed.Status) : "", 15f);
            if (MacPatch.IsMac) MacActions();
        }

        public override void OnEnable() => _twin = AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name is "CamDisplay" or "CamDisplayUmm");

        public override void OnDisable()
        {
            _feed.Stop();
            _cam.Enabled = _asked = false;
            _box.gameObject.SetActive(false);
            _note.Tick(false);
        }

        public override void OnUnload() => _note?.Destroy();

        private Texture KeyViewerPicture()
        {
            _askedAt = Time.frameCount;
            _asked = true;
            return _feed.Texture;
        }

        public override void OnTick()
        {
            var where = SceneWatch.Current();
            _note.Tick(where == CamContextKind.Menu || where == CamContextKind.LevelSelect);
            Follow();
            _feed.Tick();

            var tex = _feed.Texture;
            bool arranging = AddonContext.Arranging;
            bool inKeyViewer = Time.frameCount - _askedAt <= 2;
            bool on = _s.Show && !inKeyViewer && (arranging || tex != null && CamContext.ShouldShow(where, _cam));
            if (_box.gameObject.activeSelf != on) _box.gameObject.SetActive(on);
            if (on) Draw(tex);
        }

        // Quartz's page writes the settings' fields directly, so changes are found by comparing.
        private void Follow()
        {
            _cam.ShowInMenus = _s.ShowInMenus;
            _cam.ShowInLevelSelect = _s.ShowInLevelSelect;
            _cam.ShowInEditor = _s.ShowInEditor;

            var look = (_s.FlipSideways, _s.FlipUpsideDown, _s.CropLeft, _s.CropRight, _s.CropTop, _s.CropBottom);
            if (_uv.width == 0f || !look.Equals(_look))
            {
                _look = look;
                _cam.FlipH = _s.FlipSideways; _cam.FlipV = _s.FlipUpsideDown;
                _cam.CropL = _s.CropLeft / 100f; _cam.CropR = _s.CropRight / 100f;
                _cam.CropT = _s.CropTop / 100f; _cam.CropB = _s.CropBottom / 100f;
                _cam.Sanitize();
                var uv = CamGeometry.Uv(_cam);
                _uv = new Rect(uv[0], uv[1], uv[2], uv[3]);
                _drawn = false;
            }

            bool want = _s.Show || _asked;
            string camera = _s.Camera == CameraSettings.FirstFound ? "" : _s.Camera ?? "";
            if (want == _cam.Enabled && camera == _cam.Camera && _s.Resolution == _resolution) return;
            _resolution = _s.Resolution;
            _cam.Enabled = want;
            _cam.Camera = camera;
            var mode = _s.Mode();
            _cam.Width = mode[0]; _cam.Height = mode[1]; _cam.Fps = mode[2];
            if (_twin && want) _note.Say(T("The CamDisplay mod is installed too. Remove the mod or this addon: the camera works with only one of them."), 60f);
            else _feed.Restart(_cam);
        }

        private void Draw(Texture tex)
        {
            int w = tex != null ? tex.width : 0, h = tex != null ? tex.height : 0;
            if (_drawn && ReferenceEquals(tex, _picture.texture) && w == _tw && h == _th) return;
            _drawn = true; _tw = w; _th = h;
            _picture.texture = tex;
            _picture.color = tex != null ? Color.white : new Color(0f, 0f, 0f, 0.6f);   // a place to drag while there is no picture yet
            _picture.uvRect = _uv;
            var box = CamGeometry.Box(_cam, 1920f, 1080f, w, h);
            _box.sizeDelta = new Vector2(box[2], box[3]);
        }

        private void MacActions()
        {
            CamFeed.DeniedText = () => MacPatch.NeedsPatch()
                ? "macOS blocks the camera. In Quartz's menu, open Addons and press Set Up on This Mac under CamDisplay."
                : "macOS denied the camera. Check that Steam's launch options start with CamDisplayLaunch, and that the game is on under System Settings, Privacy & Security, Camera.";
            Context.RegisterAction(T("Set Up on This Mac"), () =>
            {
                string e = Launcher.Install();
                if (e == "") e = MacPatch.ScheduleAfterExit("apply");
                if (e == "") GUIUtility.systemCopyBuffer = Launcher.Line();
                _note.Say(e == ""
                    ? T("Almost done. The launch options are copied.\n1. In Steam, right-click the game and open Properties.\n2. Paste into Launch Options, replacing what is there.\n3. Quit the game, then start it from Steam and allow the camera.\nIf Tab and F1-F12 stop hitting afterwards, add the game again under System Settings, Privacy & Security, Input Monitoring.")
                    : T("Could not prepare the camera: ") + e, float.MaxValue);
            });
            Context.RegisterAction(T("Undo Mac Setup"), () =>
            {
                string e = MacPatch.ScheduleAfterExit("undo");
                _note.Say(e == "" ? T("The game goes back to how it was when you quit it.") : T("Could not undo the camera setup: ") + e, float.MaxValue);
            });
        }

        // The English text is the key.
        private static string T(string text) => string.IsNullOrEmpty(text) ? "" : MainCore.Tr.Get(text, text);
    }

    // A line of text at the bottom of the screen, over Quartz's menu: Quartz gives addons no other place to answer a button.
    internal sealed class AddonNote
    {
        private readonly GameObject _canvas, _panel;
        private readonly TextMeshProUGUI _text;
        private readonly LayoutElement _width;
        private float _left;

        internal AddonNote()
        {
            _canvas = UnityUtils.CreateOverlayCanvas("CamDisplayNote", null, short.MaxValue - 1, out _);
            UnityEngine.Object.DontDestroyOnLoad(_canvas);
            _panel = new GameObject("Panel");
            _panel.transform.SetParent(_canvas.transform, false);
            var back = _panel.AddComponent<Image>();
            back.color = new Color(0.07f, 0.07f, 0.09f, 0.94f);
            back.raycastTarget = false;
            var rt = back.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 40f);
            var group = _panel.AddComponent<HorizontalLayoutGroup>();
            group.padding = new RectOffset(24, 24, 16, 16);
            group.childControlWidth = group.childControlHeight = true;
            var fit = _panel.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var line = new GameObject("Text");
            line.transform.SetParent(_panel.transform, false);
            _text = line.AddComponent<TextMeshProUGUI>();
            _text.fontSize = 24f;
            _text.raycastTarget = false;
            _width = line.AddComponent<LayoutElement>();
            _panel.SetActive(false);
        }

        /// Shown for that many seconds of menu time, so it waits out a level. "" clears it.
        internal void Say(string text, float seconds)
        {
            if (text == "" && _left == float.MaxValue) return;   // an answer to a button outlives a camera status
            _left = text == "" ? 0f : seconds;
            if (FontManager.Current != null) _text.font = FontManager.Current;
            _text.text = text;
            _width.preferredWidth = Mathf.Min(1200f, _text.GetPreferredValues(text, float.MaxValue, float.MaxValue).x);
        }

        internal void Tick(bool inMenus)
        {
            bool on = inMenus && _left > 0f;
            if (_panel.activeSelf != on) _panel.SetActive(on);
            if (on && _left != float.MaxValue) _left -= Time.unscaledDeltaTime;
        }

        internal void Destroy() => UnityEngine.Object.Destroy(_canvas);
    }
}
