using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace PadHalo
{
    /// <summary>In-app reader for LICENSE.txt, reachable from the settings footer.</summary>
    internal sealed class LicenseForm : Form
    {
        private readonly RichTextBox _notice;
        private readonly Font _titleFont = new Font("Microsoft YaHei UI", 16f, FontStyle.Bold);
        private readonly Font _buttonFont = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
        private bool _dragging;
        private Point _dragOffset;
        private int _hoverAction = -1;

        public LicenseForm()
        {
            Text = Loc.T("license.title");
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = false;
            ClientSize = new Size(820, 700);
            BackColor = UiTheme.BackColor;
            ForeColor = UiTheme.Ink;
            DoubleBuffered = true;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _notice = new RichTextBox();
            _notice.BorderStyle = BorderStyle.None;
            _notice.ReadOnly = true;
            _notice.DetectUrls = true;
            _notice.ScrollBars = RichTextBoxScrollBars.Vertical;
            _notice.BackColor = UiTheme.Panel;
            _notice.ForeColor = UiTheme.Ink;
            _notice.Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Regular, GraphicsUnit.Point);
            _notice.Location = new Point(28, 76);
            _notice.Width = ClientSize.Width - 56;
            _notice.Height = 500;
            _notice.TabStop = false;
            _notice.Text = LoadNotice();
            _notice.LinkClicked += delegate(object sender, LinkClickedEventArgs e) { OpenUrl(e.LinkText); };
            Controls.Add(_notice);
        }

        private static string LoadNotice()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates =
            {
                Path.Combine(baseDir, "LICENSE.txt"),
                Path.GetFullPath(Path.Combine(baseDir, "..", "LICENSE.txt"))
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                try { if (File.Exists(candidates[i])) return File.ReadAllText(candidates[i]); } catch { }
            }
            return Loc.T("license.missing");
        }

        private static void OpenUrl(string url)
        {
            try
            {
                if (!string.IsNullOrEmpty(url))
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch { }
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
                _titleFont.Dispose(); _buttonFont.Dispose();
                _notice.Font.Dispose();
            }
            base.Dispose(disposing);
        }

        private RectangleF CloseRect
        {
            get { return new RectangleF(ClientSize.Width - 52f, 20f, 32f, 32f); }
        }

        private RectangleF RepoButtonRect
        {
            get { return new RectangleF(28f, ClientSize.Height - 104f, 170f, 36f); }
        }

        private RectangleF CloseButtonRect
        {
            get { return new RectangleF(ClientSize.Width - 28f - 112f, ClientSize.Height - 104f, 112f, 36f); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Rectangle full = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
            using (LinearGradientBrush background = new LinearGradientBrush(
                       full, UiTheme.C(255, 21, 35, 32), UiTheme.C(255, 10, 18, 19), 90f))
            {
                g.FillRectangle(background, full);
            }
            using (GraphicsPath border = HudRenderer.RoundRect(0.5f, 0.5f, ClientSize.Width - 1f, ClientSize.Height - 1f, 18f))
            using (Pen pen = new Pen(Color.FromArgb(63, UiTheme.Accent.R, UiTheme.Accent.G, UiTheme.Accent.B), 1f))
            {
                g.DrawPath(pen, border);
            }
            using (SolidBrush brush = new SolidBrush(UiTheme.Ink))
                g.DrawString(Loc.T("license.title"), _titleFont, brush, new PointF(28, 20));
            DrawClose(g);
            DrawButton(g, RepoButtonRect, Loc.T("license.github"), false, _hoverAction == 0);
            DrawButton(g, CloseButtonRect, Loc.T("license.close"), true, _hoverAction == 1);
        }

        private void DrawClose(Graphics g)
        {
            RectangleF r = CloseRect;
            using (GraphicsPath close = HudRenderer.RoundRect(r.X, r.Y, r.Width, r.Height, 16f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(24, Color.White))) g.FillPath(fill, close);
            using (Pen pen = new Pen(UiTheme.InkSoft, 1.8f))
            {
                g.DrawLine(pen, r.X + 11, r.Y + 11, r.X + 21, r.Y + 21);
                g.DrawLine(pen, r.X + 21, r.Y + 11, r.X + 11, r.Y + 21);
            }
        }

        private void DrawButton(Graphics g, RectangleF rect, string text, bool primary, bool hover)
        {
            Color fill = primary
                ? (hover ? UiTheme.AccentBright : UiTheme.Accent)
                : (hover ? UiTheme.C(255, 31, 60, 53) : UiTheme.C(255, 20, 41, 37));
            Color edge = primary ? UiTheme.AccentBright : Color.FromArgb(120, UiTheme.Accent.R, UiTheme.Accent.G, UiTheme.Accent.B);
            Color ink = primary ? Color.FromArgb(8, 27, 22) : UiTheme.Ink;
            using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 12f))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(edge, 1f))
            {
                g.FillPath(brush, path); g.DrawPath(pen, path);
            }
            using (SolidBrush brush = new SolidBrush(ink))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                g.DrawString(text, _buttonFont, brush, rect, format);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging && e.Button == MouseButtons.Left)
            {
                Point cursor = Cursor.Position;
                Location = new Point(cursor.X - _dragOffset.X, cursor.Y - _dragOffset.Y);
                return;
            }
            int hover = -1;
            if (RepoButtonRect.Contains(e.Location)) hover = 0;
            else if (CloseButtonRect.Contains(e.Location) || CloseRect.Contains(e.Location)) hover = 1;
            if (hover != _hoverAction) { _hoverAction = hover; Invalidate(); }
            Cursor = hover >= 0 ? Cursors.Hand : (e.Y < 66 ? Cursors.SizeAll : Cursors.Default);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (CloseRect.Contains(e.Location) || CloseButtonRect.Contains(e.Location)) { Close(); return; }
            if (RepoButtonRect.Contains(e.Location)) { OpenUrl("https://github.com/syeet5/PadHalo"); return; }
            if (e.Y < 66)
            {
                _dragging = true;
                _dragOffset = e.Location;
                Capture = true;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging) { _dragging = false; Capture = false; }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hoverAction != -1) { _hoverAction = -1; Invalidate(); }
            Cursor = Cursors.Default;
            base.OnMouseLeave(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
        }
    }
}
