using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PadHalo
{
    /// <summary>
    /// Manual HUD mapping dialog. The user chooses the trigger thresholds and
    /// stick centers; live raw readings are previews only. Nothing here writes
    /// to the controller or changes the game's real input.
    /// </summary>
    internal sealed class CalibrationForm : Form
    {
        private enum Step { Triggers, Sticks, Buttons }

        private static Color Accent { get { return UiTheme.Accent; } }
        private static Color AccentBright { get { return UiTheme.AccentBright; } }
        private static Color Ink { get { return UiTheme.Ink; } }
        private static Color InkSoft { get { return UiTheme.InkSoft; } }
        private static Color InkMuted { get { return UiTheme.InkMuted; } }
        private static Color Amber { get { return UiTheme.WaitAmber; } }
        private static Color Panel { get { return UiTheme.Panel; } }
        private static Color Track { get { return UiTheme.Track; } }
        private static Color Border { get { return UiTheme.Border; } }

        private readonly int _slot;
        private readonly string _displayName;
        private readonly ControllerStyle _style;
        private readonly Func<PadState> _readRaw;
        private readonly PadCalibration _result;
        private readonly Timer _timer;
        private readonly Font _titleFont = new Font("Microsoft YaHei UI", 17f, FontStyle.Bold);
        private readonly Font _sectionFont = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
        private readonly Font _stepFont = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
        private readonly Font _bodyFont = new Font("Microsoft YaHei UI", 10f, FontStyle.Regular);
        private readonly Font _smallFont = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
        private readonly Font _labelFont = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold);

        private Step _step = Step.Triggers;
        private PadState _raw;
        private int _dragTrigger = -1;
        private int _dragStick = -1;
        private bool _draggingWindow;
        private Point _dragOffset;
        private int _bindIndex;
        private ushort _previousButtons;
        private bool _waitRelease;
        private int _hoverTab = -1;
        private int _hoverFooter = -1;

        public PadCalibration Calibration { get; private set; }

        public CalibrationForm(int slot, string displayName, ControllerStyle style,
            PadCalibration current, Func<PadState> readRaw)
        {
            _slot = slot;
            _displayName = displayName ?? string.Empty;
            _style = style;
            _result = (current ?? new PadCalibration()).Clone();
            Calibration = _result.Clone();
            _readRaw = readRaw;

            Text = Loc.F("cal.titleFormat", _displayName);
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(860, 690);
            BackColor = UiTheme.C(255,10,18,19);
            DoubleBuffered = true;
            ResizeRedraw = true;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _timer = new Timer();
            _timer.Interval = 16;
            _timer.Tick += delegate { Sample(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SetRoundedWindow();
        }

        private void SetRoundedWindow()
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
            using (GraphicsPath shape = HudRenderer.RoundRect(0f, 0f, ClientSize.Width, ClientSize.Height, 18f))
            {
                Region old = Region;
                Region = new Region(shape);
                if (old != null) old.Dispose();
            }
            int preference = 1;
            try { NativeMethods.DwmSetWindowAttribute(Handle, 33, ref preference, sizeof(int)); } catch { }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _raw = _readRaw();
            _timer.Start();
            Invalidate();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _timer.Stop();
            _timer.Dispose();
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose(); _sectionFont.Dispose(); _stepFont.Dispose();
                _bodyFont.Dispose(); _smallFont.Dispose(); _labelFont.Dispose();
            }
            base.Dispose(disposing);
        }

        private void SelectSection(Step step)
        {
            if (_step == step) return;
            _step = step;
            _dragTrigger = -1;
            _dragStick = -1;
            if (step == Step.Buttons)
            {
                _bindIndex = 0;
                _previousButtons = _raw.Buttons;
                _waitRelease = _raw.Buttons != 0;
            }
            _hoverFooter = -1;
            Invalidate();
        }

        private static RectangleF TabRect(int index, int width)
        {
            float gap = 12f;
            float pillWidth = (width - 72f - gap * 2f) / 3f;
            return new RectangleF(36f + index * (pillWidth + gap), 98f, pillWidth, 34f);
        }

        private RectangleF FooterRect(int index, int width)
        {
            // Leave a clear shelf below the footer for the rounded window edge
            // and DPI/shadow-inclusive screenshot margins.
            int bottom = ClientSize.Height - 112;
            string text = Loc.T(index == 0 ? "cal.cancel" : (index == 1 ? "cal.defaults" : "cal.apply"));
            int measured = TextRenderer.MeasureText(text, _stepFont,
                new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width;
            int buttonWidth = Math.Max(122, measured + 46);
            if (index == 0) return new RectangleF(36f, bottom, buttonWidth, 40f);
            if (index == 2) return new RectangleF(width - 36f - buttonWidth, bottom, buttonWidth, 40f);
            return new RectangleF(36f + Math.Max(122, measured + 46) + 12f, bottom, buttonWidth, 40f);
        }

        private void ResetDefaults()
        {
            PadCalibration defaults = new PadCalibration();
            _result.TriggersCalibrated = true;
            _result.LeftTriggerMin = defaults.LeftTriggerMin;
            _result.LeftTriggerMax = defaults.LeftTriggerMax;
            _result.RightTriggerMin = defaults.RightTriggerMin;
            _result.RightTriggerMax = defaults.RightTriggerMax;
            _result.SticksCalibrated = true;
            _result.LeftCenterX = 0; _result.LeftCenterY = 0;
            _result.RightCenterX = 0; _result.RightCenterY = 0;
            ApplyManualStickRanges(_result);
            ushort[] identity = PadCalibration.DefaultButtonMap();
            Array.Copy(identity, _result.ButtonMap, identity.Length);
            _dragTrigger = -1;
            _dragStick = -1;
            _previousButtons = _raw.Buttons;
            _waitRelease = _raw.Buttons != 0;
            Invalidate();
        }

        private void CancelDialog()
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private void Finish()
        {
            _result.TriggersCalibrated = true;
            _result.SticksCalibrated = true;
            ApplyManualStickRanges(_result);
            Calibration = _result.Clone();
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                CancelDialog();
                e.Handled = true;
            }
        }

        private static void ApplyManualStickRanges(PadCalibration calibration)
        {
            calibration.LeftNegX = Math.Max(1, 32768 + calibration.LeftCenterX);
            calibration.LeftPosX = Math.Max(1, 32767 - calibration.LeftCenterX);
            calibration.LeftNegY = Math.Max(1, 32768 + calibration.LeftCenterY);
            calibration.LeftPosY = Math.Max(1, 32767 - calibration.LeftCenterY);
            calibration.RightNegX = Math.Max(1, 32768 + calibration.RightCenterX);
            calibration.RightPosX = Math.Max(1, 32767 - calibration.RightCenterX);
            calibration.RightNegY = Math.Max(1, 32768 + calibration.RightCenterY);
            calibration.RightPosY = Math.Max(1, 32767 - calibration.RightCenterY);
        }

        private void Sample()
        {
            _raw = _readRaw();
            if (_step == Step.Buttons && _raw.Connected) SampleButtons();
            Invalidate();
        }

        private void SampleButtons()
        {
            ushort current = _raw.Buttons;
            if (_waitRelease)
            {
                _previousButtons = current;
                if (current == 0) _waitRelease = false;
                return;
            }
            ushort newlyPressed = (ushort)(current & ~_previousButtons);
            _previousButtons = current;
            if (newlyPressed == 0) return;
            for (int bit = 0; bit < 16; bit++)
            {
                ushort mask = (ushort)(1 << bit);
                if ((newlyPressed & mask) == 0) continue;
                if (PadCalibration.PhysicalName(mask) == "?") continue;
                ushort displaced = _result.ButtonMap[_bindIndex];
                for (int j = 0; j < _result.ButtonMap.Length; j++)
                {
                    if (j != _bindIndex && _result.ButtonMap[j] == mask)
                        _result.ButtonMap[j] = displaced;
                }
                _result.ButtonMap[_bindIndex] = mask;
                _waitRelease = true;
                break;
            }
        }

        private static void FillRound(Graphics g, float x, float y, float w, float h, float radius, Color color)
        {
            if (w <= 0f || h <= 0f) return;
            radius = Math.Min(radius, Math.Min(w, h) / 2f);
            using (GraphicsPath path = HudRenderer.RoundRect(x, y, w, h, radius))
            using (SolidBrush brush = new SolidBrush(color)) g.FillPath(brush, path);
        }

        private static void DrawString(Graphics g, string text, Font font, Color color, RectangleF rect,
            StringAlignment align, StringAlignment lineAlign)
        {
            using (SolidBrush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = align;
                format.LineAlignment = lineAlign;
                format.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(text, font, brush, rect, format);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            int width = ClientSize.Width;
            Rectangle full = new Rectangle(0, 0, width, ClientSize.Height);
            using (LinearGradientBrush background = new LinearGradientBrush(
                       full, UiTheme.C(255,21,35,32), UiTheme.C(255,10,18,19), 90f))
            {
                g.FillRectangle(background, full);
            }
            using (GraphicsPath border = HudRenderer.RoundRect(0.5f, 0.5f, width - 1f, ClientSize.Height - 1f, 18f))
            using (Pen pen = new Pen(Color.FromArgb(63, Accent.R, Accent.G, Accent.B), 1f))
            {
                g.DrawPath(pen, border);
            }
            DrawClose(g, width);
            DrawString(g, Loc.T("cal.title"), _titleFont, Ink, new RectangleF(38, 21, width - 120, 42),
                StringAlignment.Near, StringAlignment.Center);
            DrawString(g, Loc.T("cal.scopeHint"), _smallFont, InkSoft, new RectangleF(38, 65, width - 76, 24),
                StringAlignment.Near, StringAlignment.Center);
            DrawSteps(g, width);
            DrawInstructions(g, width);
            if (_step == Step.Triggers) DrawTriggers(g, width);
            else if (_step == Step.Sticks) DrawSticks(g, width);
            else DrawBindings(g, width);
            DrawFooter(g, width);
        }

        private void DrawFooter(Graphics g, int width)
        {
            string[] keys = { "cal.cancel", "cal.defaults", "cal.apply" };
            for (int i = 0; i < 3; i++)
            {
                RectangleF rect = FooterRect(i, width);
                bool hover = _hoverFooter == i;
                Color fill;
                Color edge;
                Color text;
                if (i == 2)
                {
                    fill = hover ? AccentBright : UiTheme.C(255,132,236,199);
                    edge = AccentBright;
                    text = UiTheme.C(255,8,27,22);
                }
                else if (i == 1)
                {
                    fill = hover ? UiTheme.C(255,38,76,65) : UiTheme.C(255,23,50,44);
                    edge = Color.FromArgb(hover ? 205 : 142, Accent.R, Accent.G, Accent.B);
                    text = hover ? AccentBright : Accent;
                }
                else
                {
                    fill = hover ? UiTheme.C(255,31,60,53) : UiTheme.C(255,20,41,37);
                    edge = Color.FromArgb(hover ? 120 : 76, 170, 208, 197);
                    text = hover ? Ink : UiTheme.C(255,185,217,206);
                }
                using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 14f))
                using (SolidBrush brush = new SolidBrush(fill))
                using (Pen pen = new Pen(edge, 1f))
                {
                    g.FillPath(brush, path);
                    g.DrawPath(pen, path);
                }
                DrawString(g, Loc.T(keys[i]), _stepFont, text, rect,
                    StringAlignment.Center, StringAlignment.Center);
            }
        }

        private void DrawClose(Graphics g, int width)
        {
            float x = width - 52f, y = 20f, size = 32f;
            FillRound(g, x, y, size, size, 16f, Color.FromArgb(24, Color.White));
            using (Pen pen = new Pen(InkSoft, 1.8f))
            {
                g.DrawLine(pen, x + 11f, y + 11f, x + 21f, y + 21f);
                g.DrawLine(pen, x + 21f, y + 11f, x + 11f, y + 21f);
            }
        }

        private void DrawSteps(Graphics g, int width)
        {
            string[] keys = { "cal.stepTriggers", "cal.stepSticks", "cal.stepButtons" };
            for (int i = 0; i < 3; i++)
            {
                RectangleF r = TabRect(i, width);
                float x = r.X, pillWidth = r.Width;
                bool active = (int)_step == i;
                bool visited = (int)_step > i;
                bool hover = _hoverTab == i;
                Color fill = active ? Color.FromArgb(42, Accent.R, Accent.G, Accent.B)
                    : (hover ? UiTheme.C(255,35,77,66) : (visited ? UiTheme.C(255,24,63,54) : Panel));
                Color edge = active || hover ? Accent : (visited ? UiTheme.C(255,91,149,131) : Border);
                using (GraphicsPath path = HudRenderer.RoundRect(x, 98f, pillWidth, 34f, 17f))
                using (SolidBrush brush = new SolidBrush(fill))
                using (Pen pen = new Pen(edge, active ? 1.4f : 1f))
                {
                    g.FillPath(brush, path); g.DrawPath(pen, path);
                }
                DrawString(g, Loc.T(keys[i]), _stepFont,
                    active || visited ? Accent : InkMuted, new RectangleF(x + 8, 98, pillWidth - 16, 34),
                    StringAlignment.Center, StringAlignment.Center);
            }
        }

        private void DrawInstructions(Graphics g, int width)
        {
            string text;
            Color color = Ink;
            if (!_raw.Connected)
            {
                text = Loc.T("cal.disconnected"); color = Amber;
            }
            else if (_step == Step.Triggers)
            {
                text = Loc.T("cal.triggerManualHelp");
            }
            else if (_step == Step.Sticks)
            {
                text = Loc.T("cal.sticksManualHelp");
            }
            else
            {
                string hint = Loc.T("cal.bindHint");
                if (_waitRelease && _raw.Buttons != 0) text = Loc.T("cal.bindRelease");
                else
                {
                    HudElement element = ElementForBinding(_bindIndex);
                    text = Loc.F("cal.bindHelp", HudText.ElementName(element, _style)) + "\n" + hint;
                }
            }
            DrawString(g, text, _bodyFont, color, new RectangleF(40, 138, width - 80, 77),
                StringAlignment.Near, StringAlignment.Center);
        }

        private static RectangleF TriggerSliderRect(int index, int width)
        {
            float panelWidth = (width - 64f - 20f) / 2f;
            int col = index / 2, row = index % 2;
            float panelX = 32f + col * (panelWidth + 20f);
            return new RectangleF(panelX + 128f, 283f + row * 58f, panelWidth - 128f - 62f, 34f);
        }

        private void DrawTriggers(Graphics g, int width)
        {
            float panelWidth = (width - 64f - 20f) / 2f;
            for (int col = 0; col < 2; col++)
            {
                float x = 32f + col * (panelWidth + 20f), top = 220f;
                using (GraphicsPath path = HudRenderer.RoundRect(x, top, panelWidth, 284f, 15f))
                using (SolidBrush fill = new SolidBrush(UiTheme.C(188,17,33,30)))
                using (Pen edge = new Pen(UiTheme.C(50,165,200,190), 1f))
                {
                    g.FillPath(fill, path); g.DrawPath(edge, path);
                }
                string label = col == 0 ? "LT" : "RT";
                int raw = col == 0 ? _raw.LeftTrigger : _raw.RightTrigger;
                DrawString(g, label, _sectionFont, Accent, new RectangleF(x + 18, 229, 66, 30),
                    StringAlignment.Near, StringAlignment.Center);
                DrawString(g, Loc.F("cal.rawNow", raw), _smallFont, InkSoft,
                    new RectangleF(x + 82, 229, panelWidth - 100, 30), StringAlignment.Far, StringAlignment.Center);
                int min = col == 0 ? _result.LeftTriggerMin : _result.RightTriggerMin;
                int max = col == 0 ? _result.LeftTriggerMax : _result.RightTriggerMax;
                int[] values = { min, max };
                string[] keys = { "cal.hudZero", "cal.hudFull" };
                for (int row = 0; row < 2; row++)
                {
                    RectangleF slider = TriggerSliderRect(col * 2 + row, width);
                    DrawString(g, Loc.T(keys[row]), _smallFont, InkSoft,
                        new RectangleF(x + 14, slider.Y, 110, slider.Height), StringAlignment.Near, StringAlignment.Center);
                    DrawTriggerSlider(g, slider, values[row], row == 0 ? UiTheme.C(255,123,217,187) : Accent);
                    DrawString(g, values[row].ToString(), _stepFont, Accent,
                        new RectangleF(slider.Right + 5, slider.Y, 52, slider.Height), StringAlignment.Far, StringAlignment.Center);
                }
                int mapped = MapTriggerPercent(raw, min, max);
                float barX = x + 24f, barWidth = panelWidth - 48f;
                FillRound(g, barX, 400f, barWidth, 24f, 12f, Track);
                float fillWidth = barWidth * mapped / 100f;
                if (fillWidth > 1f) FillRound(g, barX, 400f, fillWidth, 24f, 12f, UiTheme.C(255,93,224,181));
                DrawString(g, Loc.F("cal.hudPercent", mapped), _smallFont, Accent,
                    new RectangleF(x + 24, 432, panelWidth - 48, 28), StringAlignment.Center, StringAlignment.Center);
                DrawQuickButton(g, TriggerActionRect(col, 0, width), Loc.T("cal.useCurrentZero"));
                DrawQuickButton(g, TriggerActionRect(col, 1, width), Loc.T("cal.useCurrentFull"));
            }
        }

        private static int MapTriggerPercent(int raw, int min, int max)
        {
            if (max <= min) return 0;
            int value = (raw - min) * 100 / (max - min);
            return Math.Max(0, Math.Min(100, value));
        }

        private static RectangleF TriggerActionRect(int triggerIndex, int action, int width)
        {
            float panelWidth = (width - 64f - 20f) / 2f;
            float panelX = 32f + triggerIndex * (panelWidth + 20f);
            float buttonWidth = (panelWidth - 36f - 8f) / 2f;
            return new RectangleF(panelX + 18f + action * (buttonWidth + 8f), 464f, buttonWidth, 30f);
        }

        private static RectangleF StickActionRect(int stickIndex, int width)
        {
            return new RectangleF(StickCenterX(stickIndex, width) - 146f, 516f, 292f, 30f);
        }

        private void DrawQuickButton(Graphics g, RectangleF rect, string text)
        {
            using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 15f))
            using (SolidBrush fill = new SolidBrush(UiTheme.C(255,29,68,58)))
            using (Pen edge = new Pen(Color.FromArgb(96, Accent.R, Accent.G, Accent.B), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            DrawString(g, text, _smallFont, Accent, rect, StringAlignment.Center, StringAlignment.Center);
        }

        private static void DrawTriggerSlider(Graphics g, RectangleF rect, int value, Color color)
        {
            float x1 = rect.X + 9f, x2 = rect.Right - 9f, cy = rect.Y + rect.Height / 2f;
            using (Brush back = new SolidBrush(Track))
            using (Pen line = new Pen(back, 6f))
            {
                line.StartCap = LineCap.Round; line.EndCap = LineCap.Round;
                g.DrawLine(line, x1, cy, x2, cy);
            }
            float fraction = Math.Max(0f, Math.Min(1f, value / 255f));
            float knobX = x1 + (x2 - x1) * fraction;
            if (knobX > x1 + 1f)
            {
                using (Pen active = new Pen(color, 6f))
                {
                    active.StartCap = LineCap.Round; active.EndCap = LineCap.Round;
                    g.DrawLine(active, x1, cy, knobX, cy);
                }
            }
            using (SolidBrush knob = new SolidBrush(AccentBright)) g.FillEllipse(knob, knobX - 9f, cy - 9f, 18f, 18f);
            using (SolidBrush center = new SolidBrush(UiTheme.C(255,10,26,22))) g.FillEllipse(center, knobX - 3f, cy - 3f, 6f, 6f);
        }

        private const float StickRowY = 360f;
        private const float StickRadius = 92f;

        private static float StickCenterX(int index, int width)
        {
            return width / 2f + (index == 0 ? -182f : 182f);
        }

        private void DrawSticks(Graphics g, int width)
        {
            DrawStick(g, width, 0, _result.LeftCenterX, _result.LeftCenterY, _raw.LeftX, _raw.LeftY, Loc.T("cal.stickLeft"));
            DrawStick(g, width, 1, _result.RightCenterX, _result.RightCenterY, _raw.RightX, _raw.RightY, Loc.T("cal.stickRight"));
        }

        private void DrawStick(Graphics g, int width, int index, int centerX, int centerY,
            int rawX, int rawY, string label)
        {
            float cx = StickCenterX(index, width), cy = StickRowY, radius = StickRadius;
            using (Pen ring = new Pen(Border, 4f)) g.DrawEllipse(ring, cx - radius, cy - radius, radius * 2, radius * 2);
            using (Pen cross = new Pen(UiTheme.C(255,52,111,97), 1f))
            {
                g.DrawLine(cross, cx - radius + 8, cy, cx + radius - 8, cy);
                g.DrawLine(cross, cx, cy - radius + 8, cx, cy + radius - 8);
            }
            float chosenX = cx + centerX / 32768f * (radius - 9f);
            float chosenY = cy - centerY / 32768f * (radius - 9f);
            using (SolidBrush inside = new SolidBrush(Color.FromArgb(46, Accent.R, Accent.G, Accent.B)))
            using (Pen chosen = new Pen(AccentBright, 2.5f))
            {
                g.FillEllipse(inside, chosenX - 11f, chosenY - 11f, 22f, 22f);
                g.DrawEllipse(chosen, chosenX - 11f, chosenY - 11f, 22f, 22f);
            }
            using (Pen chosenCross = new Pen(AccentBright, 2f))
            {
                g.DrawLine(chosenCross, chosenX - 5f, chosenY, chosenX + 5f, chosenY);
                g.DrawLine(chosenCross, chosenX, chosenY - 5f, chosenX, chosenY + 5f);
            }
            if (_raw.Connected)
            {
                float liveX = cx + rawX / 32768f * (radius - 9f);
                float liveY = cy - rawY / 32768f * (radius - 9f);
                using (SolidBrush live = new SolidBrush(Amber)) g.FillEllipse(live, liveX - 4.5f, liveY - 4.5f, 9f, 9f);
            }
            DrawString(g, label, _sectionFont, Ink, new RectangleF(cx - radius - 20, 229, radius * 2 + 40, 30),
                StringAlignment.Center, StringAlignment.Center);
            DrawString(g, Loc.F("cal.centerValue", centerX, centerY), _smallFont, Accent,
                new RectangleF(cx - 174f, cy + radius + 9, 348, 24), StringAlignment.Center, StringAlignment.Center);
            DrawString(g, Loc.F("cal.rawStick", rawX, rawY), _smallFont, Amber,
                new RectangleF(cx - 174f, cy + radius + 32, 348, 24), StringAlignment.Center, StringAlignment.Center);
            DrawQuickButton(g, StickActionRect(index, width),
                Loc.T(index == 0 ? "cal.useCurrentLeftCenter" : "cal.useCurrentRightCenter"));
        }

        private static HudElement ElementForBinding(int index)
        {
            switch (index)
            {
                case 0: return HudElement.FaceBottom;
                case 1: return HudElement.FaceRight;
                case 2: return HudElement.FaceLeft;
                case 3: return HudElement.FaceTop;
                case 4: return HudElement.LeftShoulder;
                case 5: return HudElement.RightShoulder;
                case 6: return HudElement.Back;
                case 7: return HudElement.Start;
                case 8: return HudElement.LeftStick;
                case 9: return HudElement.RightStick;
                case 10: return HudElement.DPadUp;
                case 11: return HudElement.DPadDown;
                case 12: return HudElement.DPadLeft;
                default: return HudElement.DPadRight;
            }
        }

        private static RectangleF GetBindingRect(int index, int width)
        {
            float colWidth = (width - 120f - 20f) / 2f;
            int col = index / 7, row = index % 7;
            return new RectangleF(60f + col * (colWidth + 20f), 222f + row * 39f, colWidth, 31f);
        }

        private void DrawBindings(Graphics g, int width)
        {
            string[] names = PadCalibration.PhysicalNames;
            ushort[] map = _result.ButtonMap;
            for (int i = 0; i < PadCalibration.LogicalButtons.Length; i++)
            {
                RectangleF rect = GetBindingRect(i, width);
                bool current = i == _bindIndex;
                Color fill = current ? Color.FromArgb(39, Accent.R, Accent.G, Accent.B) : UiTheme.C(188,17,33,30);
                Color edge = current ? Accent : Border;
                using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 9f))
                using (SolidBrush brush = new SolidBrush(fill))
                using (Pen pen = new Pen(edge, current ? 1.4f : 1f))
                {
                    g.FillPath(brush, path); g.DrawPath(pen, path);
                }
                string bound = PadCalibration.PhysicalName(map[i]);
                DrawString(g, names[i], _stepFont, current ? Accent : InkSoft,
                    new RectangleF(rect.X + 12, rect.Y, 105, rect.Height), StringAlignment.Near, StringAlignment.Center);
                DrawString(g, "←  " + bound, _stepFont, current ? AccentBright : Ink,
                    new RectangleF(rect.X + 124, rect.Y, rect.Width - 136, rect.Height), StringAlignment.Far, StringAlignment.Center);
            }
            DrawString(g, Loc.F("cal.bindCount", PadCalibration.PhysicalNames[_bindIndex]), _smallFont, InkSoft,
                new RectangleF(60, 503, width - 120, 24), StringAlignment.Center, StringAlignment.Center);
        }

        private bool InClose(PointF point)
        {
            return point.X >= ClientSize.Width - 58 && point.X <= ClientSize.Width - 14 && point.Y >= 14 && point.Y <= 58;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            PointF point = e.Location;
            if (InClose(point)) { CancelDialog(); return; }
            if (point.Y < 62f)
            {
                _draggingWindow = true;
                _dragOffset = e.Location;
                Capture = true;
                return;
            }
            for (int tab = 0; tab < 3; tab++)
            {
                if (!TabRect(tab, ClientSize.Width).Contains(point)) continue;
                SelectSection((Step)tab);
                return;
            }
            for (int action = 0; action < 3; action++)
            {
                if (!FooterRect(action, ClientSize.Width).Contains(point)) continue;
                if (action == 0) CancelDialog();
                else if (action == 1) ResetDefaults();
                else Finish();
                return;
            }
            if (_step == Step.Triggers)
            {
                for (int trigger = 0; trigger < 2; trigger++)
                {
                    for (int action = 0; action < 2; action++)
                    {
                        if (!TriggerActionRect(trigger, action, ClientSize.Width).Contains(point)) continue;
                        if (!_raw.Connected) return;
                        int current = trigger == 0 ? _raw.LeftTrigger : _raw.RightTrigger;
                        if (action == 0)
                        {
                            if (trigger == 0) _result.LeftTriggerMin = Math.Min(current, _result.LeftTriggerMax - 1);
                            else _result.RightTriggerMin = Math.Min(current, _result.RightTriggerMax - 1);
                        }
                        else
                        {
                            if (trigger == 0) _result.LeftTriggerMax = Math.Max(current, _result.LeftTriggerMin + 1);
                            else _result.RightTriggerMax = Math.Max(current, _result.RightTriggerMin + 1);
                        }
                        Invalidate();
                        return;
                    }
                }
                for (int i = 0; i < 4; i++)
                {
                    RectangleF rect = TriggerSliderRect(i, ClientSize.Width);
                    rect.Inflate(8f, 10f);
                    if (!rect.Contains(point)) continue;
                    _dragTrigger = i;
                    Capture = true;
                    UpdateTriggerFromPoint(i, e.X);
                    return;
                }
            }
            else if (_step == Step.Sticks)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (!StickActionRect(i, ClientSize.Width).Contains(point)) continue;
                    if (!_raw.Connected) return;
                    if (i == 0) { _result.LeftCenterX = _raw.LeftX; _result.LeftCenterY = _raw.LeftY; }
                    else { _result.RightCenterX = _raw.RightX; _result.RightCenterY = _raw.RightY; }
                    ApplyManualStickRanges(_result);
                    Invalidate();
                    return;
                }
                for (int i = 0; i < 2; i++)
                {
                    float dx = e.X - StickCenterX(i, ClientSize.Width), dy = e.Y - StickRowY;
                    if (dx * dx + dy * dy > (StickRadius + 8f) * (StickRadius + 8f)) continue;
                    _dragStick = i;
                    Capture = true;
                    UpdateStickFromPoint(i, e.Location);
                    return;
                }
            }
            else
            {
                for (int i = 0; i < PadCalibration.LogicalButtons.Length; i++)
                {
                    if (!GetBindingRect(i, ClientSize.Width).Contains(point)) continue;
                    _bindIndex = i;
                    _previousButtons = _raw.Buttons;
                    _waitRelease = _raw.Buttons != 0;
                    Invalidate();
                    return;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_draggingWindow && e.Button == MouseButtons.Left)
            {
                Point cursor = Cursor.Position;
                Location = new Point(cursor.X - _dragOffset.X, cursor.Y - _dragOffset.Y);
                return;
            }
            if (_dragTrigger >= 0) { UpdateTriggerFromPoint(_dragTrigger, e.X); return; }
            if (_dragStick >= 0) { UpdateStickFromPoint(_dragStick, e.Location); return; }
            bool overInteractive = InClose(e.Location);
            int hoverTab = -1, hoverFooter = -1;
            for (int tab = 0; tab < 3; tab++)
            {
                if (TabRect(tab, ClientSize.Width).Contains(e.Location)) hoverTab = tab;
            }
            for (int action = 0; action < 3; action++)
            {
                if (FooterRect(action, ClientSize.Width).Contains(e.Location)) hoverFooter = action;
            }
            if (hoverTab != _hoverTab || hoverFooter != _hoverFooter)
            {
                _hoverTab = hoverTab;
                _hoverFooter = hoverFooter;
                Invalidate();
            }
            overInteractive = overInteractive || hoverTab >= 0 || hoverFooter >= 0;
            if (_step == Step.Triggers)
            {
                for (int trigger = 0; trigger < 2; trigger++)
                    for (int action = 0; action < 2; action++)
                        if (TriggerActionRect(trigger, action, ClientSize.Width).Contains(e.Location)) overInteractive = true;
                for (int i = 0; i < 4; i++)
                {
                    RectangleF rect = TriggerSliderRect(i, ClientSize.Width);
                    rect.Inflate(8f, 10f);
                    if (rect.Contains(e.Location)) overInteractive = true;
                }
            }
            else if (_step == Step.Sticks)
            {
                for (int i = 0; i < 2; i++)
                    if (StickActionRect(i, ClientSize.Width).Contains(e.Location)) overInteractive = true;
                for (int i = 0; i < 2; i++)
                {
                    float dx = e.X - StickCenterX(i, ClientSize.Width), dy = e.Y - StickRowY;
                    if (dx * dx + dy * dy <= (StickRadius + 8f) * (StickRadius + 8f)) overInteractive = true;
                }
            }
            else
            {
                for (int i = 0; i < PadCalibration.LogicalButtons.Length; i++)
                    if (GetBindingRect(i, ClientSize.Width).Contains(e.Location)) overInteractive = true;
            }
            Cursor = overInteractive ? Cursors.Hand : (e.Y < 62 ? Cursors.SizeAll : Cursors.Default);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hoverTab != -1 || _hoverFooter != -1)
            {
                _hoverTab = -1;
                _hoverFooter = -1;
                Invalidate();
            }
            Cursor = Cursors.Default;
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_draggingWindow)
            {
                _draggingWindow = false;
                Capture = false;
            }
            if (_dragTrigger >= 0)
            {
                _dragTrigger = -1;
                Capture = false;
            }
            if (_dragStick >= 0)
            {
                _dragStick = -1;
                Capture = false;
                ApplyManualStickRanges(_result);
            }
        }

        private void UpdateTriggerFromPoint(int index, int pointerX)
        {
            RectangleF rect = TriggerSliderRect(index, ClientSize.Width);
            float x1 = rect.X + 9f, x2 = rect.Right - 9f;
            float fraction = Math.Max(0f, Math.Min(1f, (pointerX - x1) / (x2 - x1)));
            int value = (int)Math.Round(fraction * 255f);
            if (index == 0) _result.LeftTriggerMin = Math.Min(value, _result.LeftTriggerMax - 1);
            else if (index == 1) _result.LeftTriggerMax = Math.Max(value, _result.LeftTriggerMin + 1);
            else if (index == 2) _result.RightTriggerMin = Math.Min(value, _result.RightTriggerMax - 1);
            else _result.RightTriggerMax = Math.Max(value, _result.RightTriggerMin + 1);
            Invalidate();
        }

        private void UpdateStickFromPoint(int index, Point point)
        {
            float dx = point.X - StickCenterX(index, ClientSize.Width);
            float dy = point.Y - StickRowY;
            float nx = dx / (StickRadius - 9f), ny = -dy / (StickRadius - 9f);
            float magnitude = (float)Math.Sqrt(nx * nx + ny * ny);
            if (magnitude > 1f) { nx /= magnitude; ny /= magnitude; }
            int x = nx <= -0.9999f ? -32768 : (int)Math.Round(nx * 32767.0);
            int y = ny <= -0.9999f ? -32768 : (int)Math.Round(ny * 32767.0);
            if (index == 0) { _result.LeftCenterX = x; _result.LeftCenterY = y; }
            else { _result.RightCenterX = x; _result.RightCenterY = y; }
            ApplyManualStickRanges(_result);
            Invalidate();
        }
    }
}
