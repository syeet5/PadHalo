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

        private PadState _state;
        private bool _hasState;
        private ControllerStyle _style = ControllerStyle.Xbox;
        private HudLayout _layout = HudLayout.CreateDefault();
        private HudSize _layoutSize = HudSize.Medium;
        private Color _baseColor = HudPalette.DefaultBaseColor;
        private Color _pressedColor = HudPalette.DefaultPressedColor;
        private int _opacity = 100;
        private TriggerDisplayMode _triggerDisplay = TriggerDisplayMode.Percent;
        private DpadShape _dpadShape = DpadShape.Chevron;
        private StickTrailFrame _trailFrame;
        private Bitmap _cachedSurface;
        private HudPosition _position = new HudPosition(1f, 1f);
        private DisplayInfo _display;
        private int _x;
        private int _y;
        private int _w;
        private int _h;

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
                              NativeMethods.WS_EX_NOACTIVATE |
                              NativeMethods.WS_EX_TOPMOST;
                // OBS (and most other window-capture pickers) excludes
                // WS_EX_TOOLWINDOW windows from its list. The overlay is still
                // an owned, click-through, non-activating window without that
                // flag, but now it can be selected by title in Window Capture.
                cp.ExStyle &= ~NativeMethods.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            EnableScreenRecordingCapture();
            if (_hasState)
            {
                UpdateSurface();
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            EnableScreenRecordingCapture();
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
            if (m.Msg == WM_NCHITTEST)
            {
                m.Result = new IntPtr(HTTRANSPARENT);
                return;
            }
            base.WndProc(ref m);
        }

        public void SetState(PadState state, StickTrailFrame trailFrame = null)
        {
            _state = state;
            _trailFrame = trailFrame;
            _hasState = true;
            if (IsHandleCreated && Visible)
            {
                UpdateSurface();
            }
        }

        /// <summary>
        /// Keeps the layered HUD eligible for Windows Graphics Capture (OBS
        /// Window Capture, Game Bar, etc.) and for desktop/display capture.
        /// The default is already capturable; an explicit WDA_NONE also clears
        /// any stale capture-exclusion affinity on a recycled window handle.
        /// </summary>
        private void EnableScreenRecordingCapture()
        {
            if (!IsHandleCreated) return;
            try { NativeMethods.SetWindowDisplayAffinity(Handle, NativeMethods.WDA_NONE); }
            catch { }
        }

        /// <summary>Stable, descriptive name used by OBS / recorder window pickers.</summary>
        public void SetCaptureTitle(string title)
        {
            if (string.IsNullOrEmpty(title) || string.Equals(Text, title, StringComparison.Ordinal)) return;
            Text = title;
            EnableScreenRecordingCapture();
        }

        public void SetAppearance(ControllerStyle style, HudLayout layout, HudSize layoutSize,
            Color baseColor, Color pressedColor, TriggerDisplayMode triggerDisplay = TriggerDisplayMode.Percent,
            DpadShape dpadShape = DpadShape.Chevron)
        {
            _style = style;
            _layout = layout != null ? layout.Clone() : HudLayout.CreateDefault();
            _layoutSize = layoutSize;
            _baseColor = HudPalette.Opaque(baseColor);
            _pressedColor = HudPalette.Opaque(pressedColor);
            _triggerDisplay = triggerDisplay;
            _dpadShape = dpadShape;
            if (IsHandleCreated && Visible && _hasState)
            {
                UpdateSurface();
            }
        }

        /// <summary>Whole-window opacity, 10–100 percent. Lower values let the game show through.</summary>
        public void SetOpacity(int opacity)
        {
            opacity = Math.Max(10, Math.Min(100, opacity));
            if (_opacity == opacity) return;
            _opacity = opacity;
            if (IsHandleCreated && Visible && _hasState)
            {
                RepushSurface();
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
            return GetDefaultPosition(layoutSize, display, 0);
        }

        /// <summary>
        /// Default resting place for the Nth HUD. Additional HUDs stack upward
        /// from the same margin, wrapping to a new column if they run out of room.
        /// </summary>
        public HudPosition GetDefaultPosition(HudSize layoutSize, DisplayInfo display, int stackIndex)
        {
            if (display == null) display = DisplayCatalog.PrimaryOrFirst(DisplayCatalog.Capture());
            int dpi = display != null && display.Dpi > 0 ? display.Dpi : (int)NativeMethods.GetDpiForSystem();
            if (dpi <= 0) dpi = 96;
            float scale = dpi / 96f * HudGeometry.SizeFactor(layoutSize);
            int width = Math.Max(1, (int)Math.Round(HudRenderer.DesignWidth * scale));
            int height = Math.Max(1, (int)Math.Round(HudRenderer.DesignHeight * scale));
            int margin = (int)Math.Round(LogicalMargin * dpi / 96f);
            int gap = (int)Math.Round(12f * dpi / 96f);
            Rectangle area = display != null ? display.WorkingArea : Screen.PrimaryScreen.WorkingArea;
            int travelX = Math.Max(0, area.Width - width);
            int travelY = Math.Max(0, area.Height - height);
            int pixelX = area.Right - margin - width;
            int pixelY = area.Bottom - margin - height;
            int minX = area.Left + margin;
            int minY = area.Top + margin;
            if (pixelX < minX) pixelX = area.Left;
            if (pixelY < minY) pixelY = area.Top;
            for (int i = 0; i < stackIndex; i++)
            {
                if (pixelY - height - gap >= minY)
                {
                    pixelY -= height + gap;
                }
                else
                {
                    pixelY = area.Bottom - margin - height;
                    pixelX -= width + gap;
                }
            }
            if (pixelX < minX) pixelX = minX;
            if (pixelY < minY) pixelY = minY;
            float x = travelX > 0 ? (float)(pixelX - area.Left) / travelX : 0f;
            float y = travelY > 0 ? (float)(pixelY - area.Top) / travelY : 0f;
            return new HudPosition(x, y);
        }

        public void SetPosition(HudPosition position)
        {
            bool changed = Math.Abs(position.X - _position.X) > 0.00001f ||
                           Math.Abs(position.Y - _position.Y) > 0.00001f;
            _position = position;
            if (changed && IsHandleCreated && Visible)
            {
                RepushSurface();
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
                if (width != _w || height != _h || _cachedSurface == null) UpdateSurface();
                else RepushSurface();
            }
        }

        /// <summary>
        /// Position and whole-HUD opacity only change the DWM destination/blend
        /// parameters. Reuse the last bitmap instead of drawing the entire HUD again.
        /// </summary>
        private void RepushSurface()
        {
            if (!IsHandleCreated || !Visible || !_hasState) return;
            if (_cachedSurface == null)
            {
                UpdateSurface();
                return;
            }
            Point position = ComputePosition(_cachedSurface.Width, _cachedSurface.Height);
            PushBitmap(_cachedSurface, position.X, position.Y);
            _x = position.X;
            _y = position.Y;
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

            Bitmap bitmap = HudRenderer.Render(_state, _style, _layout, pixelScale, _baseColor, _pressedColor,
                _triggerDisplay, _dpadShape, _trailFrame);
            try
            {
                PushBitmap(bitmap, position.X, position.Y);
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
            if (_cachedSurface != null) _cachedSurface.Dispose();
            _cachedSurface = bitmap;
            _x = position.X;
            _y = position.Y;
            _w = width;
            _h = height;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _cachedSurface != null)
            {
                _cachedSurface.Dispose();
                _cachedSurface = null;
            }
            base.Dispose(disposing);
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
                blend.SourceConstantAlpha = (byte)Math.Round(_opacity * 255f / 100f);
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
