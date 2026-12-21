using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PadHalo
{
    /// <summary>An immutable snapshot of one Windows desktop display.</summary>
    internal sealed class DisplayInfo
    {
        public string DeviceName;
        public int Number;
        public bool Primary;
        public Rectangle Bounds;
        public Rectangle WorkingArea;
        public int Dpi;

        public string Label
        {
            get { return Loc.F("screen.name", Number); }
        }

        public float Scale
        {
            get { return (Dpi > 0 ? Dpi : 96) / 96f; }
        }
    }

    internal static class DisplayCatalog
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(NativeMethods.POINT point, uint flags);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

        public static DisplayInfo[] Capture()
        {
            Screen[] screens;
            try
            {
                screens = Screen.AllScreens;
            }
            catch
            {
                screens = new Screen[0];
            }

            List<Screen> ordered = new List<Screen>(screens);
            ordered.Sort(delegate(Screen a, Screen b)
            {
                int byNumber = DisplayNumber(a.DeviceName).CompareTo(DisplayNumber(b.DeviceName));
                if (byNumber != 0) return byNumber;
                return string.Compare(a.DeviceName, b.DeviceName, StringComparison.OrdinalIgnoreCase);
            });

            List<DisplayInfo> result = new List<DisplayInfo>();
            for (int i = 0; i < ordered.Count; i++)
            {
                Screen screen = ordered[i];
                DisplayInfo info = new DisplayInfo();
                info.DeviceName = screen.DeviceName ?? string.Empty;
                info.Number = i + 1;
                info.Primary = screen.Primary;
                info.Bounds = screen.Bounds;
                info.WorkingArea = screen.WorkingArea;
                info.Dpi = ReadDpi(screen);
                result.Add(info);
            }
            return result.ToArray();
        }

        public static bool SameTopology(DisplayInfo[] a, DisplayInfo[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null) return (a == null ? 0 : a.Length) == (b == null ? 0 : b.Length);
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (!string.Equals(a[i].DeviceName, b[i].DeviceName, StringComparison.OrdinalIgnoreCase) ||
                    a[i].Number != b[i].Number ||
                    a[i].Primary != b[i].Primary ||
                    a[i].Bounds != b[i].Bounds ||
                    a[i].WorkingArea != b[i].WorkingArea ||
                    a[i].Dpi != b[i].Dpi)
                {
                    return false;
                }
            }
            return true;
        }

        public static DisplayInfo Find(DisplayInfo[] displays, string deviceName)
        {
            if (displays != null && !string.IsNullOrEmpty(deviceName))
            {
                for (int i = 0; i < displays.Length; i++)
                {
                    if (string.Equals(displays[i].DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
                    {
                        return displays[i];
                    }
                }
            }
            return null;
        }

        public static DisplayInfo PrimaryOrFirst(DisplayInfo[] displays)
        {
            if (displays == null || displays.Length == 0) return null;
            for (int i = 0; i < displays.Length; i++)
            {
                if (displays[i].Primary) return displays[i];
            }
            return displays[0];
        }

        public static Rectangle UnionWorkAreas(DisplayInfo[] displays)
        {
            if (displays == null || displays.Length == 0) return Rectangle.Empty;
            Rectangle union = displays[0].WorkingArea;
            for (int i = 1; i < displays.Length; i++)
            {
                union = Rectangle.Union(union, displays[i].WorkingArea);
            }
            return union;
        }

        private static int DisplayNumber(string deviceName)
        {
            if (string.IsNullOrEmpty(deviceName)) return int.MaxValue;
            int marker = deviceName.LastIndexOf("DISPLAY", StringComparison.OrdinalIgnoreCase);
            if (marker < 0) return int.MaxValue;
            int value;
            string suffix = deviceName.Substring(marker + 7);
            return int.TryParse(suffix, out value) ? value : int.MaxValue;
        }

        private static int ReadDpi(Screen screen)
        {
            try
            {
                NativeMethods.POINT center = new NativeMethods.POINT();
                center.X = screen.Bounds.Left + screen.Bounds.Width / 2;
                center.Y = screen.Bounds.Top + screen.Bounds.Height / 2;
                IntPtr monitor = MonitorFromPoint(center, 2); // MONITOR_DEFAULTTONEAREST
                if (monitor != IntPtr.Zero)
                {
                    uint dpiX;
                    uint dpiY;
                    if (GetDpiForMonitor(monitor, 0, out dpiX, out dpiY) == 0 && dpiX > 0)
                    {
                        return (int)dpiX;
                    }
                }
            }
            catch
            {
            }
            uint system = NativeMethods.GetDpiForSystem();
            if (system >= 72 && system <= 768) return (int)system;
            return 96;
        }
    }
}
