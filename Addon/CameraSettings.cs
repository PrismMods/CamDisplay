using System.Collections.Generic;
using System.Linq;
using Quartz.Addons;
using UnityEngine;

namespace CamDisplay
{
    // The addon's page in Quartz's menu: Quartz builds a control for every public field and saves them per profile.
    public sealed class CameraSettings
    {
        internal const string FirstFound = "Automatic";

        [Section("Camera")]
        [Choices(From = nameof(Cameras))]
        [Desc("Automatic uses the first camera found, and a virtual one only when there is no other.")]
        public string Camera = FirstFound;

        [Choices(From = nameof(Resolutions))]
        [Desc("Picture size and frames per second. Pick the smallest one if the game drops frames.")]
        public string Resolution = CamModes.Name(CamModes.Fallback[1]);

        [Name("Flip Left and Right")]
        [Desc("Both flips on suits a camera above the keyboard that faces you.")]
        public bool FlipSideways = true;

        [Name("Flip Top and Bottom")]
        public bool FlipUpsideDown = true;

        [Section("Crop")]
        [Name("Left (%)")] [Slider(0f, 90f, 1f)] public int CropLeft;
        [Name("Right (%)")] [Slider(0f, 90f, 1f)] public int CropRight;
        [Name("Top (%)")] [Slider(0f, 90f, 1f)] public int CropTop;
        [Name("Bottom (%)")] [Slider(0f, 90f, 1f)] public int CropBottom;

        [Section("On Screen")]
        [Name("Show the Camera")]
        [Desc("Shows the camera while you play a level. Move and resize it where you arrange Quartz's overlays. It hides while your key viewer shows the camera.")]
        public bool Show = true;
        [Name("Also in Menus")] public bool ShowInMenus;
        [Name("Also in Level Select")] public bool ShowInLevelSelect;
        [Name("Also in the Editor")] public bool ShowInEditor;

        [Ignore] public OverlayPlacement Place = new OverlayPlacement();

        public string[] Cameras()
        {
            var names = new List<string> { FirstFound };
            try { names.AddRange(WebCamTexture.devices.Select(d => d.name)); } catch { }
            if (!string.IsNullOrEmpty(Camera)) names.Add(Camera);   // unplugged now, still the one chosen
            return names.Distinct().ToArray();
        }

        public string[] Resolutions() => CamModes.Fallback.Select(CamModes.Name).ToArray();

        internal int[] Mode() => CamModes.Fallback.FirstOrDefault(m => CamModes.Name(m) == Resolution) ?? CamModes.Fallback[1];
    }
}
