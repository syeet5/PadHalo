using System;
using System.Drawing;
using Microsoft.Win32;

namespace PadHalo
{
    internal enum UiThemeMode
    {
        Default,
        Dark,
        Light,
        System
    }

    /// <summary>
    /// Palette for PadHalo's own windows only. The HUD uses the controller's
    /// chosen base/pressed colours and is unaffected by this UI theme.
    /// </summary>
    internal static class UiTheme
    {
        public static UiThemeMode Mode = UiThemeMode.Default;
        private static bool _systemLight;
        private static DateTime _systemChecked = DateTime.MinValue;

        private static UiThemeMode Effective
        {
            get
            {
                if (Mode != UiThemeMode.System) return Mode;
                if ((DateTime.UtcNow - _systemChecked).TotalSeconds > 1.0)
                {
                    _systemChecked = DateTime.UtcNow;
                    try
                    {
                        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                                   @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                        {
                            object value = key == null ? null : key.GetValue("AppsUseLightTheme");
                            _systemLight = value is int && (int)value != 0;
                        }
                    }
                    catch { _systemLight = false; }
                }
                return _systemLight ? UiThemeMode.Light : UiThemeMode.Dark;
            }
        }

        public static bool IsLight
        {
            get { return Effective == UiThemeMode.Light; }
        }

        public static Color Accent
        {
            get
            {
                switch (Effective)
                {
                    case UiThemeMode.Dark: return Color.FromArgb(118, 214, 255);
                    case UiThemeMode.Light: return Color.FromArgb(0, 126, 106);
                    default: return Color.FromArgb(143, 245, 211);
                }
            }
        }

        public static Color AccentBright
        {
            get
            {
                switch (Effective)
                {
                    case UiThemeMode.Dark: return Color.FromArgb(163, 234, 255);
                    case UiThemeMode.Light: return Color.FromArgb(0, 149, 123);
                    default: return Color.FromArgb(171, 251, 225);
                }
            }
        }

        public static Color Ink
        {
            get
            {
                switch (Effective)
                {
                    case UiThemeMode.Dark: return Color.FromArgb(240, 245, 250);
                    case UiThemeMode.Light: return Color.FromArgb(18, 37, 33);
                    default: return Color.FromArgb(239, 247, 243);
                }
            }
        }

        public static Color InkSoft
        {
            get
            {
                switch (Effective)
                {
                    case UiThemeMode.Dark: return Color.FromArgb(165, 180, 194);
                    case UiThemeMode.Light: return Color.FromArgb(64, 91, 84);
                    default: return Color.FromArgb(163, 186, 179);
                }
            }
        }

        public static Color InkMuted
        {
            get
            {
                switch (Effective)
                {
                    case UiThemeMode.Dark: return Color.FromArgb(112, 130, 146);
                    case UiThemeMode.Light: return Color.FromArgb(95, 121, 113);
                    default: return Color.FromArgb(112, 137, 130);
                }
            }
        }

        public static Color WaitAmber
        {
            get
            {
                switch (Effective)
                {
                    case UiThemeMode.Dark: return Color.FromArgb(244, 198, 121);
                    case UiThemeMode.Light: return Color.FromArgb(151, 85, 0);
                    default: return Color.FromArgb(244, 198, 121);
                }
            }
        }

        public static Color Danger
        {
            get
            {
                switch (Effective)
                {
                    case UiThemeMode.Dark: return Color.FromArgb(255, 143, 143);
                    case UiThemeMode.Light: return Color.FromArgb(178, 44, 38);
                    default: return Color.FromArgb(244, 171, 155);
                }
            }
        }

        public static Color Panel { get { return C(255, 17, 33, 30); } }
        public static Color Track { get { return C(255, 37, 59, 53); } }
        public static Color Border { get { return C(255, 55, 103, 93); } }
        public static Color Field { get { return C(255, 8, 18, 19); } }
        public static Color BackColor { get { return C(255, 10, 18, 19); } }

        /// <summary>
        /// Remaps the original dark-green literal colours used by the custom
        /// painted forms. Default is untouched; Dark neutralises them; Light
        /// converts dark surfaces to pale panels and light-grey controls to
        /// readable dark controls. Hues follow the accent chosen by the theme.
        /// </summary>
        public static Color C(int alpha, int red, int green, int blue)
        {
            UiThemeMode mode = Effective;
            if (mode == UiThemeMode.Default) return Color.FromArgb(alpha, red, green, blue);
            Color original = Color.FromArgb(red, green, blue);
            double hue = original.GetHue(), sat = original.GetSaturation(), light = original.GetBrightness();
            if (sat < 0.025)
            {
                hue = mode == UiThemeMode.Dark ? 210.0 : 162.0;
            }
            else if (mode == UiThemeMode.Dark && light < 0.38)
            {
                hue = 210.0;
            }
            if (mode == UiThemeMode.Light)
            {
                if (light > 0.965) return Color.FromArgb(alpha, red, green, blue);
                if (light < 0.36)
                {
                    double targetL = 0.928 - light * 0.19;
                    double targetS = Math.Min(0.24, sat * (0.30 + light * 0.55));
                    return FromHsl(alpha, hue, targetS, targetL);
                }
                double darkL = Math.Max(0.24, Math.Min(0.54, 0.72 - light * 0.54));
                double darkS = Math.Min(0.30, sat * 0.72);
                return FromHsl(alpha, hue, darkS, darkL);
            }
            // Dark: keep contrast hierarchy but move green-tinted surfaces to
            // cool neutral dark panels.
            if (light < 0.40)
            {
                double targetL = Math.Max(0.035, Math.Min(0.32, light * 0.92));
                return FromHsl(alpha, hue, Math.Min(0.24, sat * 0.55), targetL);
            }
            return FromHsl(alpha, hue, Math.Min(sat, 0.22), Math.Min(0.88, light));
        }

        private static Color FromHsl(int alpha, double hue, double saturation, double lightness)
        {
            double c = (1.0 - Math.Abs(2.0 * lightness - 1.0)) * saturation;
            double h = ((hue % 360.0) + 360.0) % 360.0 / 60.0;
            double x = c * (1.0 - Math.Abs(h % 2.0 - 1.0));
            double r = 0, g = 0, b = 0;
            if (h < 1) { r = c; g = x; }
            else if (h < 2) { r = x; g = c; }
            else if (h < 3) { g = c; b = x; }
            else if (h < 4) { g = x; b = c; }
            else if (h < 5) { r = x; b = c; }
            else { r = c; b = x; }
            double m = lightness - c / 2.0;
            return Color.FromArgb(alpha,
                Math.Max(0, Math.Min(255, (int)Math.Round((r + m) * 255.0))),
                Math.Max(0, Math.Min(255, (int)Math.Round((g + m) * 255.0))),
                Math.Max(0, Math.Min(255, (int)Math.Round((b + m) * 255.0))));
        }
    }
}
