using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PadHalo
{
    internal sealed class OverlayForm : Form
    {
        private const int LogicalMargin = 22;
        private const int ToggleHotkeyId = 0x5048;
        private const uint ToggleHotkeyKey = 0x48; // H

        private PadState _state;
        private bool _hasState;
        private ControllerStyle _style = ControllerStyle.Xbox;
        private HudLayout _layout = HudLayout.CreateDefault();
        private HudSize _layoutSize = HudSize.Medium;
        private Color _baseColor = HudPalette.DefaultBaseColor;
        private Color _pressedColor = HudPalette.DefaultPressedColor;
        private HudPosition _position = new HudPosition(1f, 1f);
        private DisplayInfo _display;
        private int _x;
        private int _y;
        private int _w;
        private int _h;
        private bool _hotkeyWanted;
        private bool _hotkeyRegistered;

        public event Action ToggleHotkeyPressed;

        public OverlayForm()
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Text = "PadHalo";
            Name = "PadHaloOverlay";
            TabStop = false;
            ControlBox = false;
            MaximizeBox = false;
            MinimizeBox = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
            UpdateStyles();
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED |
                              NativeMethods.WS_EX_TRANSPARENT |
                              NativeMethods.WS_EX_TOOLWINDOW |
                              NativeMethods.WS_EX_NOACTIVATE |
                              NativeMethods.WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (_hotkeyWanted)
            {
                RegisterToggleHotkey();
            }
            if (_hasState)
            {
                UpdateSurface();
            }
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (_hotkeyRegistered)
            {
                NativeMethods.UnregisterHotKey(Handle, ToggleHotkeyId);
                _hotkeyRegistered = false;
            }
            base.OnHandleDestroyed(e);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ReassertTopMost();
            if (_hasState)
            {
                UpdateSurface();
            }
            AppLog.Write("Overlay shown, size=" + _w + "x" + _h + ", at " + _x + "," + _y);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Intentionally empty: content is supplied by UpdateLayeredWindow.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            // Intentionally empty: content is supplied by UpdateLayeredWindow.
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x0084;
            const int HTTRANSPARENT = -1;
            if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == ToggleHotkeyId)
            {
                Action handler = ToggleHotkeyPressed;
                if (handler != null)
                {
                    handler();
                }
                return;
            }
            if (m.Msg == WM_NCHITTEST)
            {
                m.Result = new IntPtr(HTTRANSPARENT);
                return;
            }
            base.WndProc(ref m);
        }

        /// <summary>Registers Ctrl+Alt+H for a quick show/hide without leaving the game.</summary>
        public bool EnableToggleHotkey()
        {
            _hotkeyWanted = true;
            if (!IsHandleCreated)
            {
                return false;
            }
            return RegisterToggleHotkey();
        }

        private bool RegisterToggleHotkey()
        {
            if (_hotkeyRegistered)
            {
                return true;
            }
            bool ok = NativeMethods.RegisterHotKey(
                Handle, ToggleHotkeyId,
                NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT,
                ToggleHotkeyKey);
            _hotkeyRegistered = ok;
            AppLog.Write(ok ? "Toggle hotkey registered: Ctrl+Alt+H" : "Toggle hotkey unavailable");
            return ok;
        }

        public void SetState(PadState state)
        {
            _state = state;
            _hasState = true;
            if (IsHandleCreated && Visible)
            {
                UpdateSurface();
            }
        }

        public void SetAppearance(ControllerStyle style, HudLayout layout, HudSize layoutSize,
            Color baseColor, Color pressedColor)
        {
            _style = style;
            _layout = layout != null ? layout.Clone() : HudLayout.CreateDefault();
            _layoutSize = layoutSize;
            _baseColor = HudPalette.Opaque(baseColor);
            _pressedColor = HudPalette.Opaque(pressedColor);
            if (IsHandleCreated && Visible && _hasState)
            {
                UpdateSurface();
            }
        }

        /// <summary>Binds all geometry and DPI calculations to one physical display.</summary>
        public void SetDisplay(DisplayInfo display)
        {
            if (display == null) return;
            bool changed = _display == null ||
                           !string.Equals(_display.DeviceName, display.DeviceName, StringComparison.OrdinalIgnoreCase) ||
                           _display.WorkingArea != display.WorkingArea ||
                           _display.Dpi != display.Dpi;
            _display = display;
            if (changed && IsHandleCreated && Visible && _hasState)
            {
                UpdateSurface();
            }
        }

        /// <summary>Default resting place: bottom-right with a small breathing margin.</summary>
        public HudPosition GetDefaultPosition(HudSize layoutSize, DisplayInfo display)
        {
            if (display == null) display = DisplayCatalog.PrimaryOrFirst(DisplayCatalog.Capture());
            int dpi = display != null && display.Dpi > 0 ? display.Dpi : (int)NativeMethods.GetDpiForSystem();
            if (dpi <= 0) dpi = 96;
            float scale = dpi / 96f * HudGeometry.SizeFactor(layoutSize);
            int width = Math.Max(1, (int)Math.Round(HudRenderer.DesignWidth * scale));
            int height = Math.Max(1, (int)Math.Round(HudRenderer.DesignHeight * scale));
            int margin = (int)Math.Round(LogicalMargin * dpi / 96f);
            Rectangle area = display != null ? display.WorkingArea : Screen.PrimaryScreen.WorkingArea;
            int travelX = area.Width - width;
            int travelY = area.Height - height;
            float x = travelX > 0 ? (float)(travelX - margin) / travelX : 0f;
            float y = travelY > 0 ? (float)(travelY - margin) / travelY : 0f;
            return new HudPosition(x, y);
        }

        public void SetPosition(HudPosition position)
        {
            bool changed = Math.Abs(position.X - _position.X) > 0.00001f ||
                           Math.Abs(position.Y - _position.Y) > 0.00001f;
            _position = position;
            if (changed && IsHandleCreated && Visible)
            {
                UpdateSurface();
            }
        }

        /// <summary>Re-renders after being hidden, without activating the window.</summary>
        public void RefreshSurface()
        {
            if (!IsHandleCreated)
            {
                return;
            }
            ReassertTopMost();
            if (_hasState)
            {
                UpdateSurface();
            }
        }

        public void ReassertTopMost()
        {
            if (!IsHandleCreated)
            {
                return;
            }
            NativeMethods.SetWindowPos(
                Handle,
                NativeMethods.HWND_TOPMOST,
                0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE |
                NativeMethods.SWP_NOSIZE |
                NativeMethods.SWP_NOACTIVATE |
                NativeMethods.SWP_SHOWWINDOW);
        }

        /// <summary>Keeps anchors accurate if the work area or display scaling changes.</summary>
        public void EnsureAnchored()
        {
            if (!IsHandleCreated || !Visible)
            {
                return;
            }

            float pixelScale;
            int width;
            int height;
            GetSurfaceMetrics(out pixelScale, out width, out height);
            Point position = ComputePosition(width, height);
            if (position.X != _x || position.Y != _y || width != _w || height != _h)
            {
                UpdateSurface();
            }
        }

        private void UpdateSurface()
        {
            if (!IsHandleCreated || !_hasState)
            {
                return;
            }

            float pixelScale;
            int width;
            int height;
            GetSurfaceMetrics(out pixelScale, out width, out height);
            Point position = ComputePosition(width, height);

            using (Bitmap bitmap = HudRenderer.Render(_state, _style, _layout, pixelScale, _baseColor, _pressedColor))
            {
                PushBitmap(bitmap, position.X, position.Y);
            }
            _x = position.X;
            _y = position.Y;
            _w = width;
            _h = height;
        }

        private void GetSurfaceMetrics(out float pixelScale, out int width, out int height)
        {
            float dpiScale;
            if (_display != null && _display.Dpi > 0)
            {
                dpiScale = _display.Dpi / 96f;
            }
            else
            {
                uint dpi = NativeMethods.GetDpiForWindow(Handle);
                if (dpi == 0) dpi = 96;
                dpiScale = dpi / 96f;
            }
            pixelScale = dpiScale * HudGeometry.SizeFactor(_layoutSize);
            width = Math.Max(1, (int)Math.Round(HudRenderer.DesignWidth * pixelScale));
            height = Math.Max(1, (int)Math.Round(HudRenderer.DesignHeight * pixelScale));
        }

        private Point ComputePosition(int width, int height)
        {
            Rectangle area = _display != null ? _display.WorkingArea : Screen.PrimaryScreen.WorkingArea;
            int travelX = Math.Max(0, area.Width - width);
            int travelY = Math.Max(0, area.Height - height);
            int x = area.Left + (int)Math.Round(travelX * (double)_position.X);
            int y = area.Top + (int)Math.Round(travelY * (double)_position.Y);
            return new Point(x, y);
        }

        private void PushBitmap(Bitmap bitmap, int x, int y)
        {
            IntPtr screenDc = IntPtr.Zero;
            IntPtr memoryDc = IntPtr.Zero;
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr previous = IntPtr.Zero;
            try
            {
                screenDc = NativeMethods.GetDC(IntPtr.Zero);
                memoryDc = NativeMethods.CreateCompatibleDC(screenDc);
                hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
                previous = NativeMethods.SelectObject(memoryDc, hBitmap);

                NativeMethods.POINT destination = new NativeMethods.POINT();
                destination.X = x;
                destination.Y = y;
                NativeMethods.SIZE size = new NativeMethods.SIZE();
                size.Width = bitmap.Width;
                size.Height = bitmap.Height;
                NativeMethods.POINT source = new NativeMethods.POINT();

                NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
                blend.BlendOp = NativeMethods.AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = NativeMethods.AC_SRC_ALPHA;

                bool ok = NativeMethods.UpdateLayeredWindow(
                    Handle, screenDc, ref destination, ref size, memoryDc, ref source,
                    0, ref blend, NativeMethods.ULW_ALPHA);
                if (!ok)
                {
                    int error = Marshal.GetLastWin32Error();
                    AppLog.Write("UpdateLayeredWindow failed: " +
                                 new Win32Exception(error).Message + " (" + error + ")");
                }
            }
            finally
            {
                if (previous != IntPtr.Zero && memoryDc != IntPtr.Zero)
                {
                    NativeMethods.SelectObject(memoryDc, previous);
                }
                if (hBitmap != IntPtr.Zero)
                {
                    NativeMethods.DeleteObject(hBitmap);
                }
                if (memoryDc != IntPtr.Zero)
                {
                    NativeMethods.DeleteDC(memoryDc);
                }
                if (screenDc != IntPtr.Zero)
                {
                    NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
                }
            }
        }
    }
}
