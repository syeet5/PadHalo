using System;
using System.Collections.Generic;
using System.Drawing;

namespace PadHalo
{
    internal enum TriggerDisplayMode
    {
        Percent,
        Raw
    }

    /// <summary>
    /// Persisted per-controller preferences. Slots 0-3 are XInput and slots
    /// 4-19 are the legacy DirectInput/HID fallback. Order is the stable order
    /// in which controllers were first seen and determines the HUD1/HUD2 labels.
    /// </summary>
    internal sealed class ControllerProfile
    {
        public int Slot;
        public int Order = 1;
        public string CustomName = string.Empty;
        public string DetectedModel = string.Empty;
        public bool Inherited;
        public bool ShowHud = true;
        public bool HasPosition;
        public HudPosition Position = new HudPosition(1f, 1f);
        public readonly HashSet<string> DisplayScreens =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HudLayoutPreset Preset = HudLayoutPreset.Xbox;
        public HudSize Size = HudSize.Medium;
        public ControllerStyle CustomStyle = ControllerStyle.Xbox;
        public HudLayout Custom = HudLayout.CreateDefault();
        public Color BaseColor = HudPalette.DefaultBaseColor;
        public Color PressedColor = HudPalette.DefaultPressedColor;
        public DpadShape DpadShape = DpadShape.Chevron;
        public int StickTrailDurationMs = StickTrailHistory.DefaultDurationMs;
        public int Opacity = 100;
        public TriggerDisplayMode TriggerDisplay = TriggerDisplayMode.Percent;
        public PadCalibration Calibration = new PadCalibration();
        public readonly Dictionary<string, HudPosition> ScreenPositions =
            new Dictionary<string, HudPosition>(StringComparer.OrdinalIgnoreCase);
        private HudLayout _presetLayout;

        public string DisplayName
        {
            get
            {
                string custom = CustomName == null ? string.Empty : CustomName.Trim();
                if (custom.Length > 0) return custom;
                string model = DetectedModel == null ? string.Empty : DetectedModel.Trim();
                return model.Length > 0 ? model : Loc.F("controller.defaultName", Order);
            }
        }

        public ControllerStyle EffectiveStyle
        {
            get
            {
                if (Preset == HudLayoutPreset.Custom) return CustomStyle;
                return (ControllerStyle)(int)Preset;
            }
        }

        public HudLayout EffectiveLayout
        {
            get
            {
                if (Preset == HudLayoutPreset.Custom) return Custom;
                if (_presetLayout == null) _presetLayout = HudLayout.CreateDefault();
                return _presetLayout;
            }
        }

        public void CopyAppearanceFrom(ControllerProfile source)
        {
            if (source == null) return;
            Preset = source.Preset;
            Size = source.Size;
            CustomStyle = source.CustomStyle;
            Custom = source.Custom != null ? source.Custom.Clone() : HudLayout.CreateDefault();
            BaseColor = HudPalette.Opaque(source.BaseColor);
            PressedColor = HudPalette.Opaque(source.PressedColor);
            DpadShape = source.DpadShape;
            StickTrailDurationMs = Math.Max(0, Math.Min(StickTrailHistory.MaxDurationMs, source.StickTrailDurationMs));
            Opacity = Math.Max(10, Math.Min(100, source.Opacity));
            TriggerDisplay = source.TriggerDisplay;
            _presetLayout = null;
        }
    }

    /// <summary>Immutable row shown in the controller list in settings.</summary>
    internal sealed class ControllerViewState
    {
        public int Slot;
        public int Order;
        public string CustomName = string.Empty;
        public string DetectedModel = string.Empty;
        public bool Connected;
        public bool ShowHud;
        public string[] EnabledScreens = new string[0];

        public string DisplayName
        {
            get
            {
                string custom = CustomName == null ? string.Empty : CustomName.Trim();
                if (custom.Length > 0) return custom;
                string model = DetectedModel == null ? string.Empty : DetectedModel.Trim();
                return model.Length > 0 ? model : Loc.F("controller.defaultName", Order);
            }
        }
    }

    /// <summary>One HUD marker on the position map.</summary>
    internal sealed class HudMarkerState
    {
        public int Slot;
        public int Order;
        public string ScreenDeviceName = string.Empty;
        public HudPosition Position;
        public HudSize Size;
        public string Label = "HUD";
    }
}
