using System;
using System.Collections.Generic;
using System.Drawing;

namespace PadHalo
{
    internal enum ControllerStyle
    {
        Xbox,
        Switch,
        PlayStation
    }

    internal enum HudLayoutPreset
    {
        Xbox,
        Switch,
        PlayStation,
        Custom
    }

    /// <summary>Per-HUD shape used for the four independent D-pad directions.</summary>
    internal enum DpadShape
    {
        Chevron,
        Pentagon,
        Keycap
    }

    internal enum HudSize
    {
        Small = 100,
        Medium = 120,
        Large = 140,
        ExtraLarge = 160,
        Huge = 180,
        Giant = 200,
        Colossal = 220,
        Ultra = 240,
        Maximum = 260
    }

    internal enum HudElement
    {
        LeftTrigger,
        RightTrigger,
        LeftShoulder,
        RightShoulder,
        Back,
        Start,
        LeftStick,
        RightStick,
        DPadUp,
        DPadDown,
        DPadLeft,
        DPadRight,
        FaceTop,
        FaceLeft,
        FaceRight,
        FaceBottom
    }

    internal struct ElementLayout
    {
        public bool Visible;
        public float X;
        public float Y;

        public ElementLayout(bool visible, float x, float y)
        {
            Visible = visible;
            X = x;
            Y = y;
        }
    }

    /// <summary>
    /// The editable geometry of one HUD. Coordinates live on a fixed 350×140
    /// design surface. A preset only differs in what its controls are called;
    /// custom also lets every element be hidden or moved on this surface.
    /// </summary>
    internal sealed class HudLayout
    {
        public const int Count = 16;
        private readonly ElementLayout[] _items = new ElementLayout[Count];

        public ElementLayout Get(HudElement element)
        {
            return _items[(int)element];
        }

        public void Set(HudElement element, ElementLayout value)
        {
            _items[(int)element] = value;
        }

        public void SetPosition(HudElement element, float x, float y)
        {
            int index = (int)element;
            _items[index].X = x;
            _items[index].Y = y;
        }

        public void SetVisible(HudElement element, bool visible)
        {
            _items[(int)element].Visible = visible;
        }

        public HudLayout Clone()
        {
            HudLayout copy = new HudLayout();
            Array.Copy(_items, copy._items, Count);
            return copy;
        }

        public int VisibleCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Count; i++)
                {
                    if (_items[i].Visible) count++;
                }
                return count;
            }
        }

        public static HudLayout CreateDefault()
        {
            HudLayout layout = new HudLayout();
            for (int i = 0; i < Count; i++)
            {
                HudElement element = (HudElement)i;
                PointF anchor = HudGeometry.DefaultAnchor(element);
                layout._items[i] = new ElementLayout(true, anchor.X, anchor.Y);
            }
            return layout;
        }

        public void ResetToDefault()
        {
            for (int i = 0; i < Count; i++)
            {
                HudElement element = (HudElement)i;
                PointF anchor = HudGeometry.DefaultAnchor(element);
                _items[i] = new ElementLayout(true, anchor.X, anchor.Y);
            }
        }
    }

    internal sealed class HudConfiguration
    {
        public HudLayoutPreset Preset = HudLayoutPreset.Xbox;
        public HudSize Size = HudSize.Medium;
        public ControllerStyle CustomStyle = ControllerStyle.Xbox;
        public HudLayout Custom = HudLayout.CreateDefault();
        public bool SnapToGrid = false;
        public Color BaseColor = HudPalette.DefaultBaseColor;
        public Color PressedColor = HudPalette.DefaultPressedColor;
        public DpadShape DpadShape = DpadShape.Chevron;
        public int StickTrailDurationMs = StickTrailHistory.DefaultDurationMs;
        public readonly ShortcutSettings Shortcuts = new ShortcutSettings();
        public bool ShortcutsEnabled = true;
        public AppLanguage Language = AppLanguage.SimplifiedChinese;
        public UiThemeMode Theme = UiThemeMode.Default;
        public UpdateCheckInterval UpdateInterval = UpdateCheckInterval.EveryLaunch;
        public DateTime? LastUpdateCheckUtc;
        public string LatestKnownUpdateVersion = string.Empty;
        public string UpdateNotifiedVersion = string.Empty;
        public string ActiveScreen = string.Empty;
        public readonly Dictionary<string, HudPosition> ScreenPositions =
            new Dictionary<string, HudPosition>(StringComparer.OrdinalIgnoreCase);
        public readonly List<ControllerProfile> Controllers = new List<ControllerProfile>();
        public int NextControllerOrder = 1;
        private HudLayout _presetLayout;

        public ControllerProfile FindController(int slot)
        {
            for (int i = 0; i < Controllers.Count; i++)
            {
                if (Controllers[i].Slot == slot) return Controllers[i];
            }
            return null;
        }

        public ControllerProfile PrimaryProfile
        {
            get
            {
                ControllerProfile primary = null;
                for (int i = 0; i < Controllers.Count; i++)
                {
                    if (primary == null || Controllers[i].Order < primary.Order)
                    {
                        primary = Controllers[i];
                    }
                }
                return primary;
            }
        }

        public ControllerStyle EffectiveStyle
        {
            get
            {
                if (Preset == HudLayoutPreset.Custom)
                {
                    return CustomStyle;
                }
                return (ControllerStyle)(int)Preset;
            }
        }

        public HudLayout EffectiveLayout
        {
            get
            {
                if (Preset == HudLayoutPreset.Custom)
                {
                    return Custom;
                }
                if (_presetLayout == null)
                {
                    _presetLayout = HudLayout.CreateDefault();
                }
                return _presetLayout;
            }
        }

        public float SizeFactor
        {
            get { return HudGeometry.SizeFactor(Size); }
        }
    }

    internal static class HudPalette
    {
        public static readonly Color DefaultBaseColor = Color.FromArgb(255, 226, 236, 239);
        public static readonly Color DefaultPressedColor = Color.FromArgb(255, 143, 245, 211);

        public static Color Opaque(Color color)
        {
            return Color.FromArgb(255, color.R, color.G, color.B);
        }

        public static string ToHex(Color color)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
        }

        public static bool TryParseHex(string text, out Color color)
        {
            color = DefaultBaseColor;
            if (string.IsNullOrEmpty(text)) return false;
            string value = text.Trim();
            if (value.StartsWith("#", StringComparison.Ordinal)) value = value.Substring(1);
            if (value.Length != 6) return false;
            int rgb;
            if (!int.TryParse(value, System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out rgb))
            {
                return false;
            }
            color = Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
            return true;
        }
    }

    internal static class HudGeometry
    {
        public const float DesignWidth = 350f;
        public const float DesignHeight = 140f;

        public const float TriggerWidth = 85f;
        public const float TriggerHeight = 42f;
        public const float ShoulderWidth = 44f;
        public const float ShoulderHeight = 23f;
        public const float SmallButtonWidth = 24f;
        public const float SmallButtonHeight = 15f;
        public const float StickRadius = 25f;
        public const float StickTravel = 17f;
        public const float FaceRadius = 11.5f;
        public const float FaceOffset = 22f;
        public const float GridStep = 10f;

        public static float SizeFactor(HudSize size)
        {
            return SizePercent(size) / 100f;
        }

        public static int SizePercent(HudSize size)
        {
            int value = (int)size;
            return value >= 100 && value <= 260 ? value : 120;
        }

        public static HudSize[] SizeSteps
        {
            get
            {
                return new[] {
                    HudSize.Small, HudSize.Medium, HudSize.Large, HudSize.ExtraLarge,
                    HudSize.Huge, HudSize.Giant, HudSize.Colossal, HudSize.Ultra, HudSize.Maximum
                };
            }
        }

        public static PointF DefaultAnchor(HudElement element)
        {
            switch (element)
            {
                // Every anchor sits on the editor's 10-unit grid. Controls keep
                // their full size; the gaps around them are what got smaller.
                case HudElement.LeftTrigger: return new PointF(50f, 20f);
                case HudElement.RightTrigger: return new PointF(220f, 20f);
                case HudElement.LeftShoulder: return new PointF(100f, 20f);
                case HudElement.RightShoulder: return new PointF(210f, 20f);
                case HudElement.Back: return new PointF(150f, 30f);
                case HudElement.Start: return new PointF(180f, 30f);
                case HudElement.LeftStick: return new PointF(80f, 90f);
                case HudElement.RightStick: return new PointF(280f, 90f);
                case HudElement.DPadUp: return new PointF(140f, 70f);
                case HudElement.DPadDown: return new PointF(140f, 110f);
                case HudElement.DPadLeft: return new PointF(120f, 90f);
                case HudElement.DPadRight: return new PointF(160f, 90f);
                case HudElement.FaceTop: return new PointF(210f, 70f);
                case HudElement.FaceLeft: return new PointF(190f, 90f);
                case HudElement.FaceRight: return new PointF(230f, 90f);
                case HudElement.FaceBottom: return new PointF(210f, 110f);
                default: return new PointF(10f, 10f);
            }
        }

        /// <summary>Bounding box in design coordinates, used for editor hit tests.</summary>
        public static RectangleF GetBounds(HudElement element, ElementLayout item)
        {
            float x = item.X;
            float y = item.Y;
            switch (element)
            {
                case HudElement.LeftTrigger:
                case HudElement.RightTrigger:
                    return new RectangleF(x, y - 1f, TriggerWidth, TriggerHeight + 4f);
                case HudElement.LeftShoulder:
                case HudElement.RightShoulder:
                    return new RectangleF(x, y, ShoulderWidth, ShoulderHeight);
                case HudElement.Back:
                case HudElement.Start:
                    return new RectangleF(x, y, SmallButtonWidth, SmallButtonHeight);
                case HudElement.LeftStick:
                case HudElement.RightStick:
                    return new RectangleF(x - StickRadius, y - StickRadius, StickRadius * 2f, 66f);
                case HudElement.DPadUp:
                case HudElement.DPadDown:
                case HudElement.DPadLeft:
                case HudElement.DPadRight:
                    return new RectangleF(x - 9f, y - 9f, 18f, 18f);
                default:
                    return new RectangleF(x - 14f, y - 14f, 28f, 28f);
            }
        }

        public static bool IsValidPreset(HudLayoutPreset preset)
        {
            return Enum.IsDefined(typeof(HudLayoutPreset), preset);
        }
    }

    internal static class HudText
    {
        public static string LayoutName(HudLayoutPreset preset)
        {
            switch (preset)
            {
                case HudLayoutPreset.Xbox: return "Xbox";
                case HudLayoutPreset.Switch: return "Switch";
                case HudLayoutPreset.PlayStation: return "PlayStation";
                default: return Loc.T("layout.custom");
            }
        }

        public static string SizeName(HudSize size)
        {
            return HudGeometry.SizePercent(size) + "%";
        }

        public static string SizeHint(HudSize size)
        {
            return HudGeometry.SizePercent(size) + "%";
        }

        public static string TriggerLabel(ControllerStyle style, bool left)
        {
            if (style == ControllerStyle.Switch) return left ? "ZL" : "ZR";
            if (style == ControllerStyle.PlayStation) return left ? "L2" : "R2";
            return left ? "LT" : "RT";
        }

        public static string ShoulderLabel(ControllerStyle style, bool left)
        {
            if (style == ControllerStyle.Switch) return left ? "L" : "R";
            if (style == ControllerStyle.PlayStation) return left ? "L1" : "R1";
            return left ? "LB" : "RB";
        }

        public static string FaceLetter(ControllerStyle style, HudElement position)
        {
            if (style == ControllerStyle.Switch)
            {
                switch (position)
                {
                    case HudElement.FaceTop: return "X";
                    case HudElement.FaceLeft: return "Y";
                    case HudElement.FaceRight: return "A";
                    default: return "B";
                }
            }
            switch (position)
            {
                case HudElement.FaceTop: return "Y";
                case HudElement.FaceLeft: return "X";
                case HudElement.FaceRight: return "B";
                default: return "A";
            }
        }

        public static string ElementName(HudElement element, ControllerStyle style)
        {
            string separator = Loc.Current == AppLanguage.English ? " · " : "  ";
            switch (element)
            {
                case HudElement.LeftTrigger:
                    return TriggerLabel(style, true) + separator + Loc.T("el.triggerLeft");
                case HudElement.RightTrigger:
                    return TriggerLabel(style, false) + separator + Loc.T("el.triggerRight");
                case HudElement.LeftShoulder:
                    return ShoulderLabel(style, true) + separator + Loc.T("el.shoulderLeft");
                case HudElement.RightShoulder:
                    return ShoulderLabel(style, false) + separator + Loc.T("el.shoulderRight");
                case HudElement.Back:
                    if (style == ControllerStyle.Switch) return "−" + separator + Loc.T("el.minus");
                    if (style == ControllerStyle.PlayStation) return Loc.T("el.share");
                    if (Loc.Current == AppLanguage.English) return "View";
                    return "View" + separator + Loc.T("el.view");
                case HudElement.Start:
                    if (style == ControllerStyle.Switch) return "+" + separator + Loc.T("el.plus");
                    if (style == ControllerStyle.PlayStation)
                    {
                        if (Loc.Current == AppLanguage.English) return "Options";
                        return "Options" + separator + Loc.T("el.options");
                    }
                    if (Loc.Current == AppLanguage.English) return "Menu";
                    return "Menu" + separator + Loc.T("el.menu");
                case HudElement.LeftStick: return Loc.T("el.leftStick") + separator + "L3";
                case HudElement.RightStick: return Loc.T("el.rightStick") + separator + "R3";
                case HudElement.DPadUp: return Loc.T("el.dpad") + "  ↑";
                case HudElement.DPadDown: return Loc.T("el.dpad") + "  ↓";
                case HudElement.DPadLeft: return Loc.T("el.dpad") + "  ←";
                case HudElement.DPadRight: return Loc.T("el.dpad") + "  →";
                case HudElement.FaceTop:
                    return FaceName(style, "el.up", "Y", "X", "△");
                case HudElement.FaceLeft:
                    return FaceName(style, "el.left", "X", "Y", "□");
                case HudElement.FaceRight:
                    return FaceName(style, "el.right", "B", "A", "○");
                default:
                    return FaceName(style, "el.down", "A", "B", "×");
            }
        }

        private static string FaceName(ControllerStyle style, string positionKey, string xbox, string ns, string ps)
        {
            string separator = Loc.Current == AppLanguage.English ? " · " : "  ";
            string position = Loc.T(positionKey);
            if (style == ControllerStyle.Switch) return position + separator + ns;
            if (style == ControllerStyle.PlayStation) return position + separator + ps;
            return position + separator + xbox;
        }
    }
}
