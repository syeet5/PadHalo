using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PadHalo
{
    /// <summary>
    /// Owner-drawn editor for the global shortcut table. A new action only
    /// needs a ShortcutCatalog entry; this form renders and captures all rows
    /// generically from ShortcutCatalog.Actions.
    /// </summary>
    internal sealed class ShortcutEditorForm : Form
    {
        private const float DesignWidth = 460f;
        private const float DesignHeight = 448f;
        private const int HitNone = -1;
        private const int HitClose = 90;
        private const int HitRowBase = 100;
        private const int HitReset = 200;
        private const int HitClear = 201;
        private const int HitCancel = 202;
        private const int HitApply = 203;

        private static Color Accent { get { return UiTheme.Accent; } }
        private static Color AccentBright { get { return UiTheme.AccentBright; } }
        private static Color Ink { get { return UiTheme.Ink; } }
        private static Color InkSoft { get { return UiTheme.InkSoft; } }
        private static Color InkMuted { get { return UiTheme.InkMuted; } }
        private static Color Danger { get { return UiTheme.Danger; } }
        private static Color OnAccentInk
        {
            get { return UiTheme.IsLight ? Color.FromArgb(250, 252, 250) : Color.FromArgb(7, 26, 22); }
        }

        private readonly ShortcutSettings _draft;
        private ShortcutAction _selectedAction = ShortcutAction.ToggleHud;
        private ShortcutAction? _capturingAction;
        private string _message = string.Empty;
        private bool _messageIsError;
        private int _hover = HitNone;
        private bool _draggingWindow;
        private Point _dragOffset;
        private float _dpiScale = 1f;
        private float _scale = 1f;
        // Pixel units keep the owner-drawn dialog usable at every DPI. Using
        // point units here made Windows scale the glyphs without scaling the
        // fixed 460-pixel layout, clipping titles and buttons on 150% displays.
        private readonly Font _titleFont = new Font("Microsoft YaHei UI", 22f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _rowFont = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _hintFont = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _keyFont = new Font("Segoe UI", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _buttonFont = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel);

        public ShortcutSettings Shortcuts
        {
            get { return _draft.Clone(); }
        }

        public ShortcutEditorForm(ShortcutSettings current)
        {
            _draft = current != null ? current.Clone() : new ShortcutSettings();
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            Text = Loc.T("hotkey.title");
            BackColor = UiTheme.BackColor;
            DoubleBuffered = true;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            float systemScale = NativeMethods.GetDpiForSystem() / 96f;
            if (systemScale < 0.75f || systemScale > 4f) systemScale = 1f;
            _dpiScale = systemScale;
            ApplyPixelSizeAndCentre();
        }

        private void ApplyPixelSizeAndCentre()
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            float fitWidth = Math.Max(1f, area.Width - 16f) / DesignWidth;
            float fitHeight = Math.Max(1f, area.Height - 16f) / DesignHeight;
            _scale = Math.Min(_dpiScale, Math.Min(fitWidth, fitHeight));
            if (_scale < 0.35f) _scale = 0.35f;
            int width = Math.Max(1, (int)Math.Floor(DesignWidth * _scale));
            int height = Math.Max(1, (int)Math.Floor(DesignHeight * _scale));
            ClientSize = new Size(width, height);
            int x = area.Left + (area.Width - width) / 2;
            int y = area.Top + (area.Height - height) / 2;
            if (y < area.Top + 8) y = area.Top + 8;
            Location = new Point(x, y);
            ApplyRoundedRegion();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int preference = 1;
                NativeMethods.DwmSetWindowAttribute(Handle, 33, ref preference, sizeof(int));
            }
            catch { }
            try
            {
                uint dpi = NativeMethods.GetDpiForWindow(Handle);
                if (dpi > 0) _dpiScale = Math.Max(0.75f, Math.Min(4f, dpi / 96f));
                ApplyPixelSizeAndCentre();
            }
            catch { }
        }

        private void ApplyRoundedRegion()
        {
            using (GraphicsPath shape = HudRenderer.RoundRect(0f, 0f, ClientSize.Width, ClientSize.Height, 18f * _scale))
            {
                Region old = Region;
                Region = new Region(shape);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ApplyRoundedRegion();
            Activate();
            Focus();
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose(); _rowFont.Dispose(); _hintFont.Dispose();
                _keyFont.Dispose(); _buttonFont.Dispose();
            }
            base.Dispose(disposing);
        }

        private static RectangleF RowRect(int index)
        {
            return new RectangleF(28f, 98f + index * 51f, 404f, 46f);
        }

        private static RectangleF CloseRect { get { return new RectangleF(DesignWidth - 52f, 18f, 32f, 32f); } }
        private static RectangleF ResetRect { get { return new RectangleF(28f, 389f, 132f, 36f); } }
        private static RectangleF ClearRect { get { return new RectangleF(166f, 389f, 78f, 36f); } }
        private static RectangleF CancelRect { get { return new RectangleF(274f, 389f, 72f, 36f); } }
        private static RectangleF ApplyRect { get { return new RectangleF(352f, 389f, 80f, 36f); } }

        private PointF ToLogical(Point point)
        {
            return new PointF(point.X / _scale, point.Y / _scale);
        }

        private int HitTest(PointF point)
        {
            if (CloseRect.Contains(point)) return HitClose;
            if (ResetRect.Contains(point)) return HitReset;
            if (ClearRect.Contains(point)) return HitClear;
            if (CancelRect.Contains(point)) return HitCancel;
            if (ApplyRect.Contains(point)) return HitApply;
            for (int i = 0; i < ShortcutCatalog.Actions.Length; i++)
            {
                if (RowRect(i).Contains(point)) return HitRowBase + i;
            }
            return HitNone;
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
            PointF logical = ToLogical(e.Location);
            int hit = HitTest(logical);
            if (hit != _hover)
            {
                _hover = hit;
                Invalidate();
            }
            Cursor = hit != HitNone ? Cursors.Hand : (logical.Y < 78 ? Cursors.SizeAll : Cursors.Default);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (!_draggingWindow && _hover != HitNone)
            {
                _hover = HitNone;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            PointF logical = ToLogical(e.Location);
            int hit = HitTest(logical);
            if (hit == HitClose || hit == HitCancel)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }
            if (hit == HitApply)
            {
                ApplyAndClose();
                return;
            }
            if (hit == HitReset)
            {
                _draft.CopyFrom(new ShortcutSettings());
                _capturingAction = null;
                SetMessage(Loc.T("hotkey.resetDone"), false);
                Invalidate();
                return;
            }
            if (hit == HitClear)
            {
                _draft.Set(_selectedAction, new ShortcutBinding());
                _capturingAction = null;
                SetMessage(Loc.T("hotkey.cleared"), false);
                Invalidate();
                return;
            }
            if (hit >= HitRowBase && hit < HitRowBase + ShortcutCatalog.Actions.Length)
            {
                _selectedAction = ShortcutCatalog.Actions[hit - HitRowBase];
                _capturingAction = _selectedAction;
                SetMessage(Loc.F("hotkey.capture", Loc.T(ShortcutCatalog.TitleKey(_selectedAction))), false);
                Invalidate();
                Focus();
                return;
            }
            if (logical.Y < 78)
            {
                _draggingWindow = true;
                _dragOffset = e.Location;
                Capture = true;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_draggingWindow)
            {
                _draggingWindow = false;
                Capture = false;
                Cursor = Cursors.SizeAll;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_capturingAction.HasValue)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                HandleCaptureKey(e);
                return;
            }
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                ApplyAndClose();
                return;
            }
            base.OnKeyDown(e);
        }

        private void HandleCaptureKey(KeyEventArgs e)
        {
            Keys key = e.KeyCode;
            if (key == Keys.Escape)
            {
                _capturingAction = null;
                SetMessage(string.Empty, false);
                Invalidate();
                return;
            }
            ShortcutAction action = _capturingAction.Value;
            if ((key == Keys.Back || key == Keys.Delete) && e.Modifiers == Keys.None)
            {
                _draft.Set(action, new ShortcutBinding());
                _capturingAction = null;
                SetMessage(Loc.T("hotkey.cleared"), false);
                Invalidate();
                return;
            }
            if (ShortcutCatalog.IsModifierKey(key) || key == Keys.None || key == Keys.ProcessKey)
            {
                SetMessage(Loc.T("hotkey.needCombo"), false);
                Invalidate();
                return;
            }
            uint modifiers = ShortcutCatalog.NativeModifiers(e.Modifiers);
            uint virtualKey = (uint)key;
            if (!ShortcutCatalog.IsValidCombination(modifiers, virtualKey))
            {
                SetMessage(Loc.T("hotkey.needModifier"), true);
                Invalidate();
                return;
            }
            ShortcutBinding candidate = new ShortcutBinding(modifiers, virtualKey);
            for (int i = 0; i < ShortcutCatalog.Actions.Length; i++)
            {
                ShortcutAction other = ShortcutCatalog.Actions[i];
                if (other == action) continue;
                if (_draft.Get(other).IsSet && _draft.Get(other).SameAs(candidate))
                {
                    SetMessage(Loc.F("hotkey.conflict", Loc.T(ShortcutCatalog.TitleKey(other))), true);
                    Invalidate();
                    return;
                }
            }
            _draft.Set(action, candidate);
            _capturingAction = null;
            SetMessage(string.Empty, false);
            Invalidate();
        }

        private void SetMessage(string message, bool error)
        {
            _message = message ?? string.Empty;
            _messageIsError = error;
        }

        private void ApplyAndClose()
        {
            _capturingAction = null;
            // Defensive check for hand-edited or future bindings: never save duplicates.
            ShortcutAction[] actions = ShortcutCatalog.Actions;
            for (int i = 0; i < actions.Length; i++)
            {
                ShortcutBinding a = _draft.Get(actions[i]);
                if (!a.IsSet) continue;
                for (int j = i + 1; j < actions.Length; j++)
                {
                    ShortcutBinding b = _draft.Get(actions[j]);
                    if (b.IsSet && a.SameAs(b))
                    {
                        SetMessage(Loc.F("hotkey.conflict", Loc.T(ShortcutCatalog.TitleKey(actions[j]))), true);
                        Invalidate();
                        return;
                    }
                }
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.ScaleTransform(_scale, _scale);
            RectangleF full = new RectangleF(0f, 0f, DesignWidth, DesignHeight);
            using (LinearGradientBrush background = new LinearGradientBrush(
                       full, UiTheme.C(255,21,35,32), UiTheme.C(255,10,18,19), 90f))
            {
                g.FillRectangle(background, full);
            }
            using (GraphicsPath border = HudRenderer.RoundRect(0.5f, 0.5f, DesignWidth - 1f, DesignHeight - 1f, 18f))
            using (Pen pen = new Pen(Color.FromArgb(63, Accent.R, Accent.G, Accent.B), 1f))
            {
                g.DrawPath(pen, border);
            }

            DrawText(g, Loc.T("hotkey.title"), _titleFont, Ink, new RectangleF(28f, 18f, 340f, 36f),
                StringAlignment.Near, StringAlignment.Center);
            DrawText(g, FitText(g, Loc.T("hotkey.subtitle"), _hintFont, 398f), _hintFont, InkSoft,
                new RectangleF(28f, 60f, 398f, 24f),
                StringAlignment.Near, StringAlignment.Center);
            DrawCloseButton(g);

            ShortcutAction[] actions = ShortcutCatalog.Actions;
            for (int i = 0; i < actions.Length; i++)
                DrawRow(g, RowRect(i), i, actions[i]);

            string status = _message.Length > 0 ? _message : Loc.T("hotkey.footer");
            Color statusColor = _messageIsError ? Danger : (_capturingAction.HasValue ? Accent : InkMuted);
            DrawText(g, FitText(g, status, _hintFont, 404f), _hintFont, statusColor,
                new RectangleF(28f, 356f, 404f, 28f),
                StringAlignment.Near, StringAlignment.Center);

            DrawButton(g, ResetRect, Loc.T("hotkey.reset"), false, _hover == HitReset);
            DrawButton(g, ClearRect, Loc.T("hotkey.clear"), false, _hover == HitClear);
            DrawButton(g, CancelRect, Loc.T("action.cancel"), false, _hover == HitCancel);
            DrawButton(g, ApplyRect, Loc.T("action.ok"), true, _hover == HitApply);
        }

        private void DrawRow(Graphics g, RectangleF rect, int index, ShortcutAction action)
        {
            bool selected = _selectedAction == action;
            bool capturing = _capturingAction.HasValue && _capturingAction.Value == action;
            bool hover = _hover == HitRowBase + index;
            Color fill;
            Color edge;
            if (capturing)
            {
                fill = Color.FromArgb(UiTheme.IsLight ? 42 : 46, Accent.R, Accent.G, Accent.B);
                edge = Accent;
            }
            else if (selected)
            {
                fill = Color.FromArgb(UiTheme.IsLight ? 25 : 30, Accent.R, Accent.G, Accent.B);
                edge = Color.FromArgb(150, Accent.R, Accent.G, Accent.B);
            }
            else
            {
                fill = hover ? UiTheme.C(234,23,40,36) : UiTheme.C(215,19,34,31);
                edge = hover ? UiTheme.C(91,165,217,202) : UiTheme.C(47,165,200,190);
            }
            using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 11f))
            using (SolidBrush fillBrush = new SolidBrush(fill))
            using (Pen edgePen = new Pen(edge, capturing ? 1.5f : 1f))
            {
                g.FillPath(fillBrush, path);
                g.DrawPath(edgePen, path);
            }

            Color titleColor = capturing || selected ? Accent : Ink;
            DrawText(g, FitText(g, Loc.T(ShortcutCatalog.TitleKey(action)), _rowFont, 207f), _rowFont, titleColor,
                new RectangleF(rect.X + 15f, rect.Y + 4f, 207f, 22f), StringAlignment.Near, StringAlignment.Center);
            DrawText(g, FitText(g, Loc.T(ShortcutCatalog.HintKey(action)), _hintFont, 207f), _hintFont, InkSoft,
                new RectangleF(rect.X + 15f, rect.Y + 23f, 207f, 18f), StringAlignment.Near, StringAlignment.Center);

            ShortcutBinding binding = _draft.Get(action);
            RectangleF keyRect = new RectangleF(rect.Right - 174f, rect.Y + 8f, 160f, 30f);
            bool unbound = !binding.IsSet && !capturing;
            Color keyFill = UIKeyFill(capturing, selected, unbound);
            Color keyEdge = capturing ? Accent : (selected && !unbound
                ? Color.FromArgb(135, Accent.R, Accent.G, Accent.B)
                : (unbound ? UiTheme.C(70,160,190,180) : UiTheme.C(100,165,217,202)));
            using (GraphicsPath keyPath = HudRenderer.RoundRect(keyRect.X, keyRect.Y, keyRect.Width, keyRect.Height, 8f))
            using (SolidBrush keyFillBrush = new SolidBrush(keyFill))
            using (Pen keyPen = new Pen(keyEdge, capturing ? 1.3f : 1f))
            {
                g.FillPath(keyFillBrush, keyPath);
                g.DrawPath(keyPen, keyPath);
            }
            string keyText = capturing ? Loc.T("hotkey.capturing") : ShortcutCatalog.Format(binding);
            Color keyTextColor = capturing ? Accent : (unbound ? InkMuted : (selected ? Accent : InkSoft));
            DrawText(g, FitText(g, keyText, _keyFont, keyRect.Width - 14f), _keyFont, keyTextColor, keyRect,
                StringAlignment.Center, StringAlignment.Center);
        }

        private static Color UIKeyFill(bool capturing, bool selected, bool unbound)
        {
            if (capturing) return Color.FromArgb(UiTheme.IsLight ? 25 : 32, Accent.R, Accent.G, Accent.B);
            if (unbound) return UiTheme.C(185,17,31,28);
            return selected ? Color.FromArgb(UiTheme.IsLight ? 22 : 26, Accent.R, Accent.G, Accent.B)
                            : UiTheme.C(205,14,26,24);
        }

        private void DrawButton(Graphics g, RectangleF rect, string text, bool primary, bool hover)
        {
            Color fill = primary
                ? (hover ? AccentBright : Accent)
                : (hover ? UiTheme.C(234,25,45,40) : UiTheme.C(215,19,34,31));
            Color ink = primary ? OnAccentInk : (hover ? Ink : InkSoft);
            Color edge = primary ? AccentBright : (hover ? Color.FromArgb(120, Accent.R, Accent.G, Accent.B)
                                                        : UiTheme.C(69,110,150,140));
            using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 10f))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(edge, 1f))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
            DrawText(g, text, _buttonFont, ink, rect, StringAlignment.Center, StringAlignment.Center);
        }

        private void DrawCloseButton(Graphics g)
        {
            RectangleF r = CloseRect;
            bool hover = _hover == HitClose;
            if (hover)
            {
                using (GraphicsPath bg = HudRenderer.RoundRect(r.X, r.Y, r.Width, r.Height, 16f))
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(30, Accent.R, Accent.G, Accent.B)))
                    g.FillPath(brush, bg);
            }
            using (Pen pen = new Pen(hover ? Ink : InkSoft, 1.6f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
                g.DrawLine(pen, cx - 5f, cy - 5f, cx + 5f, cy + 5f);
                g.DrawLine(pen, cx + 5f, cy - 5f, cx - 5f, cy + 5f);
            }
        }

        private static void DrawText(Graphics g, string text, Font font, Color color, RectangleF rect,
            StringAlignment horizontal, StringAlignment vertical)
        {
            using (SolidBrush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.Alignment = horizontal;
                format.LineAlignment = vertical;
                format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                g.DrawString(text, font, brush, rect, format);
            }
        }

        private static string FitText(Graphics g, string text, Font font, float maxWidth)
        {
            if (string.IsNullOrEmpty(text) || g.MeasureString(text, font).Width <= maxWidth) return text;
            string result = text;
            while (result.Length > 1 && g.MeasureString(result + "…", font).Width > maxWidth)
                result = result.Substring(0, result.Length - 1);
            return result + "…";
        }
    }
}
