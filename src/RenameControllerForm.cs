using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PadHalo
{
    /// <summary>Small localized dialog for a controller's optional custom name.</summary>
    internal sealed class RenameControllerForm : Form
    {
        private static Color Accent { get { return UiTheme.Accent; } }
        private static Color AccentBright { get { return UiTheme.AccentBright; } }
        private static Color Ink { get { return UiTheme.Ink; } }
        private static Color InkSoft { get { return UiTheme.InkSoft; } }
        private static Color InkMuted { get { return UiTheme.InkMuted; } }
        private readonly TextBox _nameBox;
        private readonly Button _okButton;
        private readonly Button _cancelButton;
        private readonly Font _titleFont = new Font("Microsoft YaHei UI", 16f, FontStyle.Bold);
        private readonly Font _labelFont = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
        private bool _draggingWindow;
        private Point _dragOffset;

        public string ControllerName
        {
            get { return (_nameBox.Text ?? string.Empty).Trim(); }
        }

        public RenameControllerForm(string currentName)
        {
            Text = Loc.T("controller.renameTitle");
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.None;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            TopMost = false;
            BackColor = UiTheme.C(255,10,18,19);
            ForeColor = Ink;
            ClientSize = new Size(400, 210);
            Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Regular, GraphicsUnit.Point);
            DoubleBuffered = true;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _nameBox = new TextBox();
            _nameBox.MaxLength = 32;
            _nameBox.Text = currentName ?? string.Empty;
            _nameBox.Location = new Point(32, 95);
            _nameBox.Width = 336;
            _nameBox.AutoSize = false;
            _nameBox.Height = 32;
            _nameBox.Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Regular, GraphicsUnit.Point);
            _nameBox.BackColor = UiTheme.C(255,11,28,25);
            _nameBox.ForeColor = Ink;
            _nameBox.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(_nameBox);

            _okButton = new Button();
            _okButton.Text = Loc.T("action.ok");
            _okButton.DialogResult = DialogResult.OK;
            _okButton.FlatStyle = FlatStyle.Flat;
            _okButton.FlatAppearance.BorderSize = 1;
            _okButton.FlatAppearance.BorderColor = Accent;
            _okButton.BackColor = UiTheme.C(255,132,236,199);
            _okButton.ForeColor = UiTheme.C(255,8,27,22);
            _okButton.FlatAppearance.MouseOverBackColor = AccentBright;
            _okButton.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _okButton.Location = new Point(166, 151);
            _okButton.Size = new Size(94, 34);
            _okButton.Cursor = Cursors.Hand;
            Controls.Add(_okButton);

            _cancelButton = new Button();
            _cancelButton.Text = Loc.T("action.cancel");
            _cancelButton.DialogResult = DialogResult.Cancel;
            _cancelButton.FlatStyle = FlatStyle.Flat;
            _cancelButton.FlatAppearance.BorderSize = 1;
            _cancelButton.FlatAppearance.BorderColor = UiTheme.C(255,68,113,102);
            _cancelButton.BackColor = UiTheme.C(255,20,41,37);
            _cancelButton.ForeColor = UiTheme.C(255,185,217,206);
            _cancelButton.FlatAppearance.MouseOverBackColor = UiTheme.C(255,31,60,53);
            _cancelButton.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _cancelButton.Location = new Point(272, 151);
            _cancelButton.Size = new Size(96, 34);
            _cancelButton.Cursor = Cursors.Hand;
            Controls.Add(_cancelButton);
            using (GraphicsPath a = HudRenderer.RoundRect(0, 0, _okButton.Width, _okButton.Height, 10f))
                _okButton.Region = new Region(a);
            using (GraphicsPath b = HudRenderer.RoundRect(0, 0, _cancelButton.Width, _cancelButton.Height, 10f))
                _cancelButton.Region = new Region(b);

            AcceptButton = _okButton;
            CancelButton = _cancelButton;
            _okButton.Click += delegate
            {
                DialogResult = DialogResult.OK;
                Close();
            };
            _cancelButton.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            using (GraphicsPath shape = HudRenderer.RoundRect(0f, 0f, ClientSize.Width, ClientSize.Height, 18f))
            {
                Region old = Region;
                Region = new Region(shape);
                if (old != null) old.Dispose();
            }
            int preference = 1;
            try { NativeMethods.DwmSetWindowAttribute(Handle, 33, ref preference, sizeof(int)); } catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose(); _labelFont.Dispose(); Font.Dispose();
                _nameBox.Font.Dispose(); _okButton.Font.Dispose(); _cancelButton.Font.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _nameBox.Focus();
            _nameBox.SelectAll();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Rectangle full = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
            using (LinearGradientBrush background = new LinearGradientBrush(
                       full, UiTheme.C(255,21,35,32), UiTheme.C(255,10,18,19), 90f))
            {
                g.FillRectangle(background, full);
            }
            using (GraphicsPath border = HudRenderer.RoundRect(0.5f, 0.5f, ClientSize.Width - 1f, ClientSize.Height - 1f, 18f))
            using (Pen pen = new Pen(Color.FromArgb(63, Accent.R, Accent.G, Accent.B), 1f))
            {
                g.DrawPath(pen, border);
            }
            using (SolidBrush brush = new SolidBrush(Ink))
                g.DrawString(Loc.T("controller.renameTitle"), _titleFont, brush, new PointF(30, 20));
            using (SolidBrush brush = new SolidBrush(InkSoft))
                g.DrawString(Loc.T("controller.nameLabel"), _labelFont, brush, new PointF(32, 66));
            float x = ClientSize.Width - 52f, y = 20f;
            using (GraphicsPath close = HudRenderer.RoundRect(x, y, 32f, 32f, 16f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(24, Color.White))) g.FillPath(fill, close);
            using (Pen pen = new Pen(InkSoft, 1.8f))
            {
                g.DrawLine(pen, x + 11, y + 11, x + 21, y + 21);
                g.DrawLine(pen, x + 21, y + 11, x + 11, y + 21);
            }
        }

        private bool InClose(Point point)
        {
            return point.X >= ClientSize.Width - 58 && point.Y >= 14 && point.Y <= 58;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (InClose(e.Location))
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }
            if (e.Y < 62)
            {
                _draggingWindow = true;
                _dragOffset = e.Location;
                Capture = true;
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
            Cursor = InClose(e.Location) ? Cursors.Hand : (e.Y < 62 ? Cursors.SizeAll : Cursors.Default);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_draggingWindow)
            {
                _draggingWindow = false;
                Capture = false;
            }
        }
    }
}
