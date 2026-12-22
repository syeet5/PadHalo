using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace PadHalo
{
    /// <summary>
    /// Visual custom-layout editor: the live HUD is previewed on a large design
    /// surface; buttons can be dragged freely, and each of the 16 elements can
    /// be switched on or off from the checklist.
    /// </summary>
    internal sealed class LayoutEditorForm : Form
    {
        public const int DesignWidth = 920;
        public const int DesignHeight = 556;

        private const float CanvasX = 32f;
        private const float CanvasY = 94f;
        private const float CanvasWidth = 560f;
        private const float CanvasHeight = CanvasWidth * HudGeometry.DesignHeight / HudGeometry.DesignWidth;
        private const float PreviewScale = CanvasWidth / HudGeometry.DesignWidth;

        private const float PanelX = 610f;
        private const float PanelY = 88f;
        private const float PanelWidth = 278f;
        private const float ListStartY = 195f;
        private const float RowHeight = 21.25f;

        private const int HitElementBase = 0;
        private const int HitCheckBase = 100;
        private const int HitStyleBase = 200;
        private const int HitReset = 300;
        private const int HitDone = 301;
        private const int HitClose = 302;
        private const int HitSnapToggle = 303;
        private const int HitNone = -1;

        private static Color Accent { get { return UiTheme.Accent; } }
        private static Color AccentBright { get { return UiTheme.AccentBright; } }
        private static Color Ink { get { return UiTheme.Ink; } }
        private static Color InkSoft { get { return UiTheme.InkSoft; } }
        private static Color InkMuted { get { return UiTheme.InkMuted; } }
        private static Color Danger { get { return UiTheme.Danger; } }

        private static readonly Font FontTitle = new Font("Microsoft YaHei UI", 22f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontSubtitle = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font FontSection = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontBody = new Font("Microsoft YaHei UI", 14.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontSmall = new Font("Microsoft YaHei UI", 12f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font FontCheck = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font FontChip = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontPrimary = new Font("Microsoft YaHei UI", 15.5f, FontStyle.Bold, GraphicsUnit.Pixel);

        private static readonly RectangleF CloseRect = new RectangleF(DesignWidth - 56f, 15f, 36f, 36f);
        private static readonly RectangleF ResetRect = new RectangleF(32f, 474f, 164f, 44f);
        private static readonly RectangleF DoneRect = new RectangleF(412f, 474f, 180f, 44f);
        private static readonly RectangleF SnapRowRect = new RectangleF(32f, 374f, 300f, 44f);

        private readonly Bitmap _logo;
        private float _dpiScale = 1f;
        private float _scale = 1f;
        private HudLayout _layout = HudLayout.CreateDefault();
        private ControllerStyle _style = ControllerStyle.Xbox;
        private bool _snapToGrid;
        private Color _baseColor = HudPalette.DefaultBaseColor;
        private Color _pressedColor = HudPalette.DefaultPressedColor;
        private TriggerDisplayMode _triggerDisplay = TriggerDisplayMode.Percent;
        private DpadShape _dpadShape = DpadShape.Chevron;
        private PadState _state;
        private int _hover = HitNone;
        private int _pressed = HitNone;
        private bool _draggingWindow;
        private bool _draggingElement;
        private int _dragElement = -1;
        private Point _dragWindowOffset;
        private PointF _dragDesignOffset;

        /// <summary>committed=false while dragging, true when a change should be saved.</summary>
        public event Action<HudLayout, ControllerStyle, bool> LayoutChanged;
        public event Action<bool> SnapToGridChanged;

        public LayoutEditorForm()
        {
            _logo = LoadLogo();
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = true;
            TopMost = false;
            Text = Loc.T("editor.title");
            Name = "PadHaloLayoutEditor";
            BackColor = UiTheme.C(255,15,25,23);
            DoubleBuffered = true;
            ResizeRedraw = true;
            KeyPreview = true;
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
            }

            float systemScale = NativeMethods.GetDpiForSystem() / 96f;
            if (systemScale < 0.75f || systemScale > 4f)
            {
                systemScale = 1f;
            }
            _dpiScale = systemScale;
            _scale = _dpiScale;
            ApplyPixelSizeAndCentre();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int preference = 1;
                NativeMethods.DwmSetWindowAttribute(Handle, 33, ref preference, sizeof(int));
                uint dpi = NativeMethods.GetDpiForWindow(Handle);
                if (dpi > 0)
                {
                    _dpiScale = Math.Max(0.75f, Math.Min(4f, dpi / 96f));
                    ApplyPixelSizeAndCentre();
                }
            }
            catch
            {
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ApplyPixelSizeAndCentre();
            Activate();
            Invalidate();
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
            Size = new Size(width, height);
            int x = area.Left + (area.Width - width) / 2;
            int y = area.Top + (area.Height - height) / 2;
            if (y < area.Top + 8) y = area.Top + 8;
            Location = new Point(x, y);
            using (GraphicsPath shape = HudRenderer.RoundRect(0f, 0f, width, height, 18f * _scale))
            {
                Region oldRegion = Region;
                Region = new Region(shape);
                if (oldRegion != null) oldRegion.Dispose();
            }
        }

        public void RefreshLanguage()
        {
            string title = Loc.T("editor.title");
            if (!string.Equals(Text, title, StringComparison.Ordinal))
            {
                Text = title;
            }
            if (IsHandleCreated)
            {
                Invalidate();
            }
        }

        public void SetModel(HudLayout layout, ControllerStyle style, bool snapToGrid, PadState state,
            Color baseColor, Color pressedColor, TriggerDisplayMode triggerDisplay = TriggerDisplayMode.Percent,
            DpadShape dpadShape = DpadShape.Chevron)
        {
            _layout = layout != null ? layout.Clone() : HudLayout.CreateDefault();
            _style = style;
            _snapToGrid = snapToGrid;
            _state = state;
            _baseColor = HudPalette.Opaque(baseColor);
            _pressedColor = HudPalette.Opaque(pressedColor);
            _triggerDisplay = triggerDisplay;
            _dpadShape = dpadShape;
            if (IsHandleCreated) Invalidate();
        }

        public void UpdateInput(PadState state)
        {
            _state = state;
            if (IsHandleCreated && Visible) Invalidate();
        }

        private static Bitmap LoadLogo()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PadHalo.app.ico"))
            {
                if (stream != null)
                {
                    using (Icon icon = new Icon(stream, new Size(64, 64)))
                    {
                        Icon selected = new Icon(icon, new Size(64, 64));
                        try
                        {
                            return selected.ToBitmap();
                        }
                        finally
                        {
                            selected.Dispose();
                        }
                    }
                }
            }
            using (Bitmap fallback = new Bitmap(64, 64, PixelFormat.Format32bppArgb))
            {
                return fallback;
            }
        }

        private static RectangleF GetCanvasRect()
        {
            return new RectangleF(CanvasX, CanvasY, CanvasWidth, CanvasHeight);
        }

        private static RectangleF GetStyleRect(int index)
        {
            const float gap = 4f;
            float innerWidth = PanelWidth - 40f;
            float cellWidth = (innerWidth - gap * 2f) / 3f;
            return new RectangleF(PanelX + 20f + index * (cellWidth + gap), 150f, cellWidth, 30f);
        }

        private static RectangleF GetCheckRowRect(int index)
        {
            return new RectangleF(PanelX + 18f, ListStartY + index * RowHeight, PanelWidth - 36f, RowHeight);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.ScaleTransform(_scale, _scale);

            RectangleF full = new RectangleF(0f, 0f, DesignWidth, DesignHeight);
            using (LinearGradientBrush background = new LinearGradientBrush(
                       full, UiTheme.C(255,21,35,32), UiTheme.C(255,10,18,19), 90f))
            {
                g.FillRectangle(background, full);
            }
            using (GraphicsPath border = HudRenderer.RoundRect(0.5f, 0.5f, DesignWidth - 1f, DesignHeight - 1f, 18f))
            using (Pen borderPen = new Pen(Color.FromArgb(63, Accent.R, Accent.G, Accent.B), 1f))
            {
                g.DrawPath(borderPen, border);
            }

            DrawHeader(g);
            DrawCanvas(g);
            DrawHelpAndButtons(g);
            DrawSidePanel(g);
        }

        private void DrawHeader(Graphics g)
        {
            if (_logo != null)
            {
                g.DrawImage(_logo, new RectangleF(32f, 17f, 40f, 40f));
            }
            DrawText(g, Loc.T("editor.title"), FontTitle, Ink, new RectangleF(84f, 15f, 520f, 36f),
                StringAlignment.Near, StringAlignment.Center);

            bool hover = _hover == HitClose;
            if (hover)
            {
                using (GraphicsPath bg = HudRenderer.RoundRect(CloseRect.X, CloseRect.Y, CloseRect.Width, CloseRect.Height, 18f))
                using (SolidBrush fill = new SolidBrush(UiTheme.C(22,255,255,255)))
                {
                    g.FillPath(fill, bg);
                }
            }
            float cx = CloseRect.X + CloseRect.Width / 2f;
            float cy = CloseRect.Y + CloseRect.Height / 2f;
            using (Pen pen = new Pen(hover ? Ink : InkSoft, 1.6f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, cx - 5.3f, cy - 5.3f, cx + 5.3f, cy + 5.3f);
                g.DrawLine(pen, cx + 5.3f, cy - 5.3f, cx - 5.3f, cy + 5.3f);
            }
            using (Pen divider = new Pen(UiTheme.C(25,208,233,224), 1f))
            {
                g.DrawLine(divider, 32f, 72f, DesignWidth - 32f, 72f);
            }
        }

        private void DrawCanvas(Graphics g)
        {
            RectangleF canvas = GetCanvasRect();
            using (GraphicsPath canvasPath = HudRenderer.RoundRect(canvas.X, canvas.Y, canvas.Width, canvas.Height, 14f))
            using (LinearGradientBrush fill = new LinearGradientBrush(
                       new RectangleF(canvas.X, canvas.Y, canvas.Width, canvas.Height),
                       UiTheme.C(255,10,21,21), UiTheme.C(255,6,14,16), 90f))
            using (Pen edge = new Pen(Color.FromArgb(78, Accent.R, Accent.G, Accent.B), 1.1f))
            {
                g.FillPath(fill, canvasPath);

                GraphicsState saved = g.Save();
                g.SetClip(canvasPath, CombineMode.Intersect);
                float gridStep = HudGeometry.GridStep * PreviewScale;
                float step = gridStep;
                using (Pen grid = new Pen(UiTheme.C(12,183,216,204), 1f))
                using (Pen majorGrid = new Pen(UiTheme.C(22,183,216,204), 1f))
                {
                    int index = 1;
                    for (float x = canvas.X + step; x < canvas.Right; x += step, index++)
                    {
                        g.DrawLine(index % 2 == 0 ? majorGrid : grid, x, canvas.Top, x, canvas.Bottom);
                    }
                    index = 1;
                    for (float y = canvas.Y + step; y < canvas.Bottom; y += step, index++)
                    {
                        g.DrawLine(index % 2 == 0 ? majorGrid : grid, canvas.Left, y, canvas.Right, y);
                    }
                }

                // Reference lines: thirds in a quiet tone and the centre axes
                // more visibly, so the grid can be read at a glance.
                float right = canvas.Right;
                float bottom = canvas.Bottom;
                using (Pen thirds = new Pen(UiTheme.C(30,210,235,225), 1f))
                {
                    thirds.DashStyle = DashStyle.Custom;
                    thirds.DashPattern = new float[] { 2f, 5f };
                    for (int i = 1; i <= 2; i++)
                    {
                        float x = canvas.X + canvas.Width * i / 3f;
                        float y = canvas.Y + canvas.Height * i / 3f;
                        g.DrawLine(thirds, x, canvas.Top, x, bottom);
                        g.DrawLine(thirds, canvas.Left, y, right, y);
                    }
                }
                using (Pen centerLine = new Pen(Color.FromArgb(92, Accent.R, Accent.G, Accent.B), 1.1f))
                {
                    centerLine.DashStyle = DashStyle.Custom;
                    centerLine.DashPattern = new float[] { 4f, 4f };
                    float centerX = canvas.X + canvas.Width / 2f;
                    float centerY = canvas.Y + canvas.Height / 2f;
                    g.DrawLine(centerLine, centerX, canvas.Top, centerX, bottom);
                    g.DrawLine(centerLine, canvas.Left, centerY, right, centerY);
                }

                PadState shown = _state;
                if (!shown.Connected)
                {
                    shown = new PadState();
                    shown.Connected = true;
                }
                using (Bitmap preview = HudRenderer.Render(shown, _style, _layout, _scale * PreviewScale,
                           _baseColor, _pressedColor, _triggerDisplay, _dpadShape))
                {
                    g.DrawImage(preview, canvas.X, canvas.Y, canvas.Width, canvas.Height);
                }
                g.Restore(saved);
                g.DrawPath(edge, canvasPath);
            }

            if (_draggingElement && _dragElement >= 0)
            {
                ElementLayout item = _layout.Get((HudElement)_dragElement);
                float ax = canvas.X + item.X * PreviewScale;
                float ay = canvas.Y + item.Y * PreviewScale;
                using (Pen guide = new Pen(Color.FromArgb(150, Accent.R, Accent.G, Accent.B), 1f))
                {
                    guide.DashStyle = DashStyle.Custom;
                    guide.DashPattern = new float[] { 3f, 3f };
                    g.DrawLine(guide, ax, canvas.Top, ax, canvas.Bottom);
                    g.DrawLine(guide, canvas.Left, ay, canvas.Right, ay);
                }
                using (SolidBrush marker = new SolidBrush(Color.FromArgb(220, Accent.R, Accent.G, Accent.B)))
                {
                    g.FillEllipse(marker, ax - 2.2f, ay - 2.2f, 4.4f, 4.4f);
                }
            }

            if (_layout.VisibleCount == 0)
            {
                DrawText(g, Loc.T("editor.empty"), FontBody, InkMuted, canvas,
                    StringAlignment.Center, StringAlignment.Center);
            }

            int hoverElement = _draggingElement ? _dragElement : (_hover >= HitElementBase && _hover < HitElementBase + HudLayout.Count ? _hover : -1);
            if (hoverElement >= 0 && _layout.Get((HudElement)hoverElement).Visible)
            {
                RectangleF bounds = HudGeometry.GetBounds((HudElement)hoverElement, _layout.Get((HudElement)hoverElement));
                RectangleF r = new RectangleF(canvas.X + bounds.X * PreviewScale, canvas.Y + bounds.Y * PreviewScale,
                    bounds.Width * PreviewScale, bounds.Height * PreviewScale);
                r.Inflate(2f, 2f);
                using (GraphicsPath outline = HudRenderer.RoundRect(r.X, r.Y, r.Width, r.Height, 5f))
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(_draggingElement ? 18 : 8, Accent.R, Accent.G, Accent.B)))
                using (Pen pen = new Pen(Color.FromArgb(_draggingElement ? 220 : 150, Accent.R, Accent.G, Accent.B), 1.2f))
                {
                    g.FillPath(fill, outline);
                    g.DrawPath(pen, outline);
                }
            }

        }

        private void DrawHelpAndButtons(Graphics g)
        {
            bool snapHover = _hover == HitSnapToggle;
            using (GraphicsPath rowPath = HudRenderer.RoundRect(SnapRowRect.X, SnapRowRect.Y,
                       SnapRowRect.Width, SnapRowRect.Height, 12f))
            using (SolidBrush rowFill = new SolidBrush(snapHover ? UiTheme.C(210,25,42,38) : UiTheme.C(150,17,31,28)))
            using (Pen rowEdge = new Pen(snapHover ? UiTheme.C(95,165,217,202) : UiTheme.C(38,165,200,190), 1f))
            {
                g.FillPath(rowFill, rowPath);
                g.DrawPath(rowEdge, rowPath);
            }
            DrawText(g, Loc.T("editor.snap"), FontBody, _snapToGrid ? Accent : (snapHover ? Ink : InkSoft),
                new RectangleF(SnapRowRect.X + 18f, SnapRowRect.Y, SnapRowRect.Width - 94f, SnapRowRect.Height),
                StringAlignment.Near, StringAlignment.Center);
            const float trackWidth = 46f;
            const float trackHeight = 24f;
            float trackX = SnapRowRect.Right - 18f - trackWidth;
            float trackY = SnapRowRect.Y + (SnapRowRect.Height - trackHeight) / 2f;
            using (GraphicsPath track = HudRenderer.RoundRect(trackX, trackY, trackWidth, trackHeight, 12f))
            using (SolidBrush fill = new SolidBrush(_snapToGrid
                       ? (snapHover ? AccentBright : Accent)
                       : (snapHover ? UiTheme.C(255,71,91,85) : UiTheme.C(255,50,67,62))))
            {
                g.FillPath(fill, track);
            }
            if (!_snapToGrid)
            {
                using (GraphicsPath track = HudRenderer.RoundRect(trackX + 0.5f, trackY + 0.5f, trackWidth - 1f, trackHeight - 1f, 11.5f))
                using (Pen edge = new Pen(UiTheme.C(75,160,190,180), 1f))
                {
                    g.DrawPath(edge, track);
                }
            }
            float knobCx = _snapToGrid ? trackX + trackWidth - 13f : trackX + 13f;
            using (SolidBrush knob = new SolidBrush(_snapToGrid ? UiTheme.C(255,10,26,22) : UiTheme.C(255,189,207,200)))
            {
                g.FillEllipse(knob, knobCx - 9f, trackY + trackHeight / 2f - 9f, 18f, 18f);
            }

            bool resetHover = _hover == HitReset;
            using (GraphicsPath path = HudRenderer.RoundRect(ResetRect.X, ResetRect.Y, ResetRect.Width, ResetRect.Height, 12f))
            using (SolidBrush fill = new SolidBrush(resetHover ? UiTheme.C(235,30,48,44) : UiTheme.C(180,18,31,29)))
            using (Pen edge = new Pen(resetHover ? UiTheme.C(120,188,215,205) : UiTheme.C(55,180,207,198), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            DrawText(g, Loc.T("editor.reset"), FontChip, resetHover ? Ink : InkSoft, ResetRect,
                StringAlignment.Center, StringAlignment.Center);

            bool doneHover = _hover == HitDone;
            using (GraphicsPath path = HudRenderer.RoundRect(DoneRect.X, DoneRect.Y, DoneRect.Width, DoneRect.Height, 12f))
            using (SolidBrush fill = new SolidBrush(doneHover ? AccentBright : Accent))
            {
                g.FillPath(fill, path);
            }
            DrawText(g, Loc.T("editor.done"), FontPrimary, UiTheme.C(255,8,25,21), DoneRect,
                StringAlignment.Center, StringAlignment.Center);
        }

        private void DrawSidePanel(Graphics g)
        {
            RectangleF panel = new RectangleF(PanelX, PanelY, PanelWidth, 452f);
            using (GraphicsPath path = HudRenderer.RoundRect(panel.X, panel.Y, panel.Width, panel.Height, 14f))
            using (SolidBrush fill = new SolidBrush(UiTheme.C(210,18,32,29)))
            using (Pen edge = new Pen(UiTheme.C(46,165,200,190), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            DrawText(g, Loc.T("editor.buttonsShown"), FontBody, Ink, new RectangleF(630f, 100f, 176f, 24f),
                StringAlignment.Near, StringAlignment.Center);
            DrawText(g, _layout.VisibleCount + " / " + HudLayout.Count, FontSmall, InkMuted,
                new RectangleF(806f, 100f, 64f, 24f), StringAlignment.Far, StringAlignment.Center);

            DrawText(g, Loc.T("editor.iconStyle"), FontSection, InkSoft, new RectangleF(630f, 126f, 160f, 20f),
                StringAlignment.Near, StringAlignment.Center);
            for (int i = 0; i < 3; i++)
            {
                ControllerStyle style = (ControllerStyle)i;
                RectangleF rect = GetStyleRect(i);
                bool selected = _style == style;
                bool hover = _hover == HitStyleBase + i;
                Color fillColor = selected
                    ? Color.FromArgb(hover ? 58 : 42, Accent.R, Accent.G, Accent.B)
                    : (hover ? UiTheme.C(230,31,49,45) : UiTheme.C(190,13,24,23));
                Color textColor = selected ? Accent : (hover ? Ink : InkSoft);
                using (GraphicsPath cell = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 8f))
                using (SolidBrush fill = new SolidBrush(fillColor))
                using (Pen border = new Pen(selected ? Color.FromArgb(210, Accent.R, Accent.G, Accent.B) : UiTheme.C(40,170,200,190), selected ? 1.2f : 1f))
                {
                    g.FillPath(fill, cell);
                    g.DrawPath(border, cell);
                }
                DrawText(g, HudText.LayoutName((HudLayoutPreset)style), FontChip, textColor, rect,
                    StringAlignment.Center, StringAlignment.Center);
            }
            using (Pen divider = new Pen(UiTheme.C(25,208,233,224), 1f))
            {
                g.DrawLine(divider, PanelX + 20f, 188f, PanelX + PanelWidth - 20f, 188f);
            }

            for (int i = 0; i < HudLayout.Count; i++)
            {
                HudElement element = (HudElement)i;
                RectangleF row = GetCheckRowRect(i);
                bool visible = _layout.Get(element).Visible;
                bool hover = _hover == HitCheckBase + i;
                if (hover)
                {
                    using (GraphicsPath rowBg = HudRenderer.RoundRect(row.X, row.Y + 1f, row.Width, row.Height - 2f, 7f))
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(22, Accent.R, Accent.G, Accent.B)))
                    {
                        g.FillPath(fill, rowBg);
                    }
                }
                float cy = row.Y + row.Height / 2f;
                RectangleF box = new RectangleF(row.X + 3f, cy - 7f, 14f, 14f);
                using (GraphicsPath boxPath = HudRenderer.RoundRect(box.X, box.Y, box.Width, box.Height, 4f))
                using (SolidBrush boxFill = new SolidBrush(visible ? Accent : UiTheme.C(205,14,26,24)))
                using (Pen boxEdge = new Pen(visible ? Accent : Color.FromArgb(hover ? 155 : 95, 197, 222, 214), 1.2f))
                {
                    g.FillPath(boxFill, boxPath);
                    g.DrawPath(boxEdge, boxPath);
                }
                if (visible)
                {
                    using (Pen tick = new Pen(UiTheme.C(255,9,29,23), 1.8f))
                    {
                        tick.StartCap = LineCap.Round;
                        tick.EndCap = LineCap.Round;
                        tick.LineJoin = LineJoin.Round;
                        g.DrawLines(tick, new PointF[] {
                            new PointF(box.X + 3.2f, cy - 0.1f),
                            new PointF(box.X + 6.1f, cy + 2.8f),
                            new PointF(box.X + 11.1f, cy - 3.1f) });
                    }
                }
                DrawText(g, HudText.ElementName(element, _style), FontCheck,
                    visible ? Ink : InkMuted, new RectangleF(row.X + 25f, row.Y, row.Width - 25f, row.Height),
                    StringAlignment.Near, StringAlignment.Center);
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

        private PointF ToLogical(Point point)
        {
            return new PointF(point.X / _scale, point.Y / _scale);
        }

        private PointF ToDesign(PointF logical)
        {
            return new PointF((logical.X - CanvasX) / PreviewScale, (logical.Y - CanvasY) / PreviewScale);
        }

        private int FindElementAt(PointF logical)
        {
            RectangleF canvas = GetCanvasRect();
            if (!canvas.Contains(logical)) return -1;
            PointF design = ToDesign(logical);
            for (int i = HudLayout.Count - 1; i >= 0; i--)
            {
                HudElement element = (HudElement)i;
                ElementLayout item = _layout.Get(element);
                if (!item.Visible) continue;
                if (HudGeometry.GetBounds(element, item).Contains(design)) return i;
            }
            return -1;
        }

        private int HitTest(PointF logical)
        {
            if (CloseRect.Contains(logical)) return HitClose;
            if (SnapRowRect.Contains(logical)) return HitSnapToggle;
            if (ResetRect.Contains(logical)) return HitReset;
            if (DoneRect.Contains(logical)) return HitDone;
            for (int i = 0; i < 3; i++)
            {
                if (GetStyleRect(i).Contains(logical)) return HitStyleBase + i;
            }
            for (int i = 0; i < HudLayout.Count; i++)
            {
                if (GetCheckRowRect(i).Contains(logical)) return HitCheckBase + i;
            }
            int element = FindElementAt(logical);
            if (element >= 0) return HitElementBase + element;
            return HitNone;
        }

        private void ClampAndMove(PointF designPoint)
        {
            if (_dragElement < 0) return;
            HudElement element = (HudElement)_dragElement;
            float nx = designPoint.X - _dragDesignOffset.X;
            float ny = designPoint.Y - _dragDesignOffset.Y;
            ElementLayout item = _layout.Get(element);
            if (_snapToGrid)
            {
                nx = (float)Math.Round(nx / HudGeometry.GridStep) * HudGeometry.GridStep;
                ny = (float)Math.Round(ny / HudGeometry.GridStep) * HudGeometry.GridStep;
            }
            RectangleF bounds = HudGeometry.GetBounds(element, new ElementLayout(true, nx, ny));
            if (_snapToGrid)
            {
                // If snapping itself crosses an edge, choose the nearest valid
                // grid coordinate rather than leaving the element outside.
                if (bounds.Left < 0f) nx = (float)Math.Ceiling((nx - bounds.Left) / HudGeometry.GridStep) * HudGeometry.GridStep;
                if (bounds.Top < 0f) ny = (float)Math.Ceiling((ny - bounds.Top) / HudGeometry.GridStep) * HudGeometry.GridStep;
                if (bounds.Right > HudGeometry.DesignWidth) nx = (float)Math.Floor((nx + HudGeometry.DesignWidth - bounds.Right) / HudGeometry.GridStep) * HudGeometry.GridStep;
                if (bounds.Bottom > HudGeometry.DesignHeight) ny = (float)Math.Floor((ny + HudGeometry.DesignHeight - bounds.Bottom) / HudGeometry.GridStep) * HudGeometry.GridStep;
                bounds = HudGeometry.GetBounds(element, new ElementLayout(true, nx, ny));
            }
            if (bounds.Left < 0f) nx -= bounds.Left;
            if (bounds.Top < 0f) ny -= bounds.Top;
            if (bounds.Right > HudGeometry.DesignWidth) nx -= bounds.Right - HudGeometry.DesignWidth;
            if (bounds.Bottom > HudGeometry.DesignHeight) ny -= bounds.Bottom - HudGeometry.DesignHeight;
            if (Math.Abs(nx - item.X) < 0.01f && Math.Abs(ny - item.Y) < 0.01f) return;
            _layout.SetPosition(element, nx, ny);
            Invalidate();
            RaiseChanged(false);
        }

        private void RaiseChanged(bool committed)
        {
            Action<HudLayout, ControllerStyle, bool> handler = LayoutChanged;
            if (handler != null)
            {
                handler(_layout.Clone(), _style, committed);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_draggingWindow && e.Button == MouseButtons.Left)
            {
                Point cursor = Cursor.Position;
                Location = new Point(cursor.X - _dragWindowOffset.X, cursor.Y - _dragWindowOffset.Y);
                return;
            }
            PointF logical = ToLogical(e.Location);
            if (_draggingElement)
            {
                ClampAndMove(ToDesign(logical));
                return;
            }
            int hit = HitTest(logical);
            if (hit != _hover)
            {
                _hover = hit;
                Cursor = hit >= HitElementBase && hit < HitElementBase + HudLayout.Count
                    ? Cursors.SizeAll
                    : (hit != HitNone ? Cursors.Hand : (logical.Y < 84f ? Cursors.SizeAll : Cursors.Default));
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                PointF logical = ToLogical(e.Location);
                int hit = HitTest(logical);
                if (hit >= HitElementBase && hit < HitElementBase + HudLayout.Count)
                {
                    _dragElement = hit;
                    _draggingElement = true;
                    ElementLayout item = _layout.Get((HudElement)_dragElement);
                    PointF design = ToDesign(logical);
                    _dragDesignOffset = new PointF(design.X - item.X, design.Y - item.Y);
                    _hover = hit;
                    Capture = true;
                    Cursor = Cursors.SizeAll;
                    Invalidate();
                    return;
                }
                if (hit == HitNone && logical.Y < 84f)
                {
                    _draggingWindow = true;
                    _dragWindowOffset = e.Location;
                    Capture = true;
                    Cursor = Cursors.SizeAll;
                    return;
                }
                if (hit != HitNone)
                {
                    _pressed = hit;
                    Invalidate();
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_draggingWindow)
            {
                _draggingWindow = false;
                Capture = false;
                Cursor = Cursors.Default;
            }
            if (_draggingElement && e.Button == MouseButtons.Left)
            {
                _draggingElement = false;
                _dragElement = -1;
                Capture = false;
                Cursor = Cursors.SizeAll;
                Invalidate();
                RaiseChanged(true);
                base.OnMouseUp(e);
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                PointF logical = ToLogical(e.Location);
                int hit = HitTest(logical);
                int pressed = _pressed;
                _pressed = HitNone;
                Invalidate();
                if (pressed != HitNone && pressed == hit)
                {
                    ActivateHit(hit);
                }
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (!_draggingElement && !_draggingWindow && _hover != HitNone)
            {
                _hover = HitNone;
                Cursor = Cursors.Default;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        private void ActivateHit(int hit)
        {
            if (hit == HitClose || hit == HitDone)
            {
                Close();
                return;
            }
            if (hit == HitReset)
            {
                _layout.ResetToDefault();
                Invalidate();
                RaiseChanged(true);
                return;
            }
            if (hit == HitSnapToggle)
            {
                _snapToGrid = !_snapToGrid;
                Invalidate();
                Action<bool> handler = SnapToGridChanged;
                if (handler != null)
                {
                    handler(_snapToGrid);
                }
                return;
            }
            if (hit >= HitStyleBase && hit < HitStyleBase + 3)
            {
                _style = (ControllerStyle)(hit - HitStyleBase);
                Invalidate();
                RaiseChanged(true);
                return;
            }
            if (hit >= HitCheckBase && hit < HitCheckBase + HudLayout.Count)
            {
                HudElement element = (HudElement)(hit - HitCheckBase);
                _layout.SetVisible(element, !_layout.Get(element).Visible);
                Invalidate();
                RaiseChanged(true);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_logo != null) _logo.Dispose();
                if (Icon != null) Icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
