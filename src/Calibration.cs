using System;
using System.Collections.Generic;
using System.Globalization;

namespace PadHalo
{
    /// <summary>
    /// Per-profile, display-only calibration. Raw XInput states are never
    /// changed: Apply() returns a copy used only by this controller's HUD(s).
    /// </summary>
    internal sealed class PadCalibration
    {
        public bool TriggersCalibrated;
        public int LeftTriggerMin = 0;
        public int LeftTriggerMax = 255;
        public int RightTriggerMin = 0;
        public int RightTriggerMax = 255;

        public bool SticksCalibrated;
        public int LeftCenterX;
        public int LeftCenterY;
        public int LeftPosX = 32767;
        public int LeftNegX = 32767;
        public int LeftPosY = 32767;
        public int LeftNegY = 32767;
        public int RightCenterX;
        public int RightCenterY;
        public int RightPosX = 32767;
        public int RightNegX = 32767;
        public int RightPosY = 32767;
        public int RightNegY = 32767;

        // Logical HUD buttons in the order used by the binding wizard.
        public static readonly ushort[] LogicalButtons = new ushort[]
        {
            PadButtons.A, PadButtons.B, PadButtons.X, PadButtons.Y,
            PadButtons.LeftShoulder, PadButtons.RightShoulder,
            PadButtons.Back, PadButtons.Start,
            PadButtons.LeftThumb, PadButtons.RightThumb,
            PadButtons.DPadUp, PadButtons.DPadDown, PadButtons.DPadLeft, PadButtons.DPadRight
        };

        // Physical XInput button names in the same order. A binding stores one
        // raw bit; this array is only for the wizard's readable table.
        public static readonly string[] PhysicalNames = new string[]
        {
            "A", "B", "X", "Y", "LB", "RB", "Back", "Start", "L3", "R3",
            "D-Up", "D-Down", "D-Left", "D-Right"
        };

        public ushort[] ButtonMap = DefaultButtonMap();

        public static ushort[] DefaultButtonMap()
        {
            return new ushort[] { 0x1000, 0x2000, 0x4000, 0x8000, 0x0100, 0x0200, 0x0020, 0x0010,
                                  0x0040, 0x0080, 0x0001, 0x0002, 0x0004, 0x0008 };
        }

        public PadCalibration Clone()
        {
            PadCalibration copy = (PadCalibration)MemberwiseClone();
            copy.ButtonMap = new ushort[ButtonMap.Length];
            Array.Copy(ButtonMap, copy.ButtonMap, ButtonMap.Length);
            return copy;
        }

        public PadState Apply(PadState raw)
        {
            PadState shown = raw;
            if (!raw.Connected) return shown;
            if (TriggersCalibrated)
            {
                shown.LeftTrigger = MapTrigger(raw.LeftTrigger, LeftTriggerMin, LeftTriggerMax);
                shown.RightTrigger = MapTrigger(raw.RightTrigger, RightTriggerMin, RightTriggerMax);
            }
            if (SticksCalibrated)
            {
                shown.LeftX = MapAxis(raw.LeftX, LeftCenterX, LeftNegX, LeftPosX);
                shown.LeftY = MapAxis(raw.LeftY, LeftCenterY, LeftNegY, LeftPosY);
                shown.RightX = MapAxis(raw.RightX, RightCenterX, RightNegX, RightPosX);
                shown.RightY = MapAxis(raw.RightY, RightCenterY, RightNegY, RightPosY);
            }
            if (ButtonMap != null && ButtonMap.Length == LogicalButtons.Length)
            {
                ushort mapped = 0;
                for (int i = 0; i < LogicalButtons.Length; i++)
                {
                    ushort physical = ButtonMap[i];
                    if (physical != 0 && (raw.Buttons & physical) != 0) mapped |= LogicalButtons[i];
                }
                shown.Buttons = mapped;
            }
            return shown;
        }

        private static byte MapTrigger(byte raw, int min, int max)
        {
            if (max <= min) return raw;
            int value = (raw - min) * 255 / (max - min);
            if (value < 0) value = 0;
            if (value > 255) value = 255;
            return (byte)value;
        }

        private static short MapAxis(short raw, int center, int negativeRange, int positiveRange)
        {
            double delta = raw - center;
            double range = delta >= 0 ? positiveRange : negativeRange;
            if (range <= 0) return raw;
            double normalized = delta / range;
            if (normalized > 1.0) normalized = 1.0;
            if (normalized < -1.0) normalized = -1.0;
            int value = (int)Math.Round(normalized * 32767.0);
            if (value < -32768) value = -32768;
            if (value > 32767) value = 32767;
            return (short)value;
        }

        public static string PhysicalName(ushort bit)
        {
            if (bit == 0) return "—";
            ushort[] values = DefaultButtonMap();
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] == bit) return PhysicalNames[i];
            }
            return "?";
        }

        public static string ButtonMapText(ushort[] map)
        {
            if (map == null) return string.Empty;
            string[] parts = new string[map.Length];
            for (int i = 0; i < map.Length; i++) parts[i] = map[i].ToString(CultureInfo.InvariantCulture);
            return string.Join(",", parts);
        }

        public static ushort[] ParseButtonMap(string text)
        {
            ushort[] map = DefaultButtonMap();
            if (string.IsNullOrEmpty(text)) return map;
            string[] parts = text.Split(',');
            ushort[] allowed = DefaultButtonMap();
            for (int i = 0; i < map.Length && i < parts.Length; i++)
            {
                ushort value;
                if (!ushort.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) continue;
                for (int k = 0; k < allowed.Length; k++)
                {
                    if (allowed[k] == value) { map[i] = value; break; }
                }
            }
            return map;
        }
    }
}
