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
    /// Compact owner-drawn settings card. Language, display, controller layout,
    /// colors and a live map of the selected display all update the HUD at once.
    /// </summary>
    internal sealed class SettingsForm : Form
    {
        public const int DesignWidth = 460;
        public const int BaseDesignHeight = 672;

        private const int HitNone = -1;
        private const int HitClose = 0;
        private const int HitToggle = 1;
        private const int HitMap = 2;
        private const int HitExit = 4;
        private const int HitLayoutBase = 10;
        private const int HitSizeBase = 20;
        private const int HitEditLayout = 30;
        private const int HitBaseColor = 40;
        private const int HitPressedColor = 41;
        private const int HitLanguageBase = 50;
        private const int HitScreenBase = 60;
        private const int HitDisplayBase = 200;

        private const float LanguageTop = 76f;
        private const float LanguageHeight = 32f;
        private const float ScreensTitleTop = 120f;
        private const float ScreenChipsTop = 144f;
        private const float ScreenChipHeight = 30f;
        private const float ScreenChipStride = 34f;
        private const float ScreenChipWidth = 97f;
        private const int ScreenChipColumns = 4;
        private const float MapTop = 470f;
        private const float MapMaxWidth = 360f;
        private const float MapMaxHeight = 150f;

        private static readonly Color Accent = Color.FromArgb(143, 245, 211);
        private static readonly Color AccentBright = Color.FromArgb(171, 251, 225);
        private static readonly Color Ink = Color.FromArgb(239, 247, 243);
        private static readonly Color InkSoft = Color.FromArgb(163, 186, 179);
        private static readonly Color InkMuted = Color.FromArgb(112, 137, 130);
        private static readonly Color WaitAmber = Color.FromArgb(244, 198, 121);
        private static readonly Color Danger = Color.FromArgb(244, 171, 155);

        private static readonly Font FontBrand = new Font("Segoe UI", 22f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontSection = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontBody = new Font("Microsoft YaHei UI", 14.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontSmall = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font FontSmallBold = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontChip = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontSmallChip = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontSizeChip = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontTiny = new Font("Microsoft YaHei UI", 12f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font FontMapLabel = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold, GraphicsUnit.Pixel);

        private static readonly RectangleF CloseRect = new RectangleF(DesignWidth - 54f, 15f, 36f, 36f);

        private readonly Bitmap _logo;
        private float _dpiScale = 1f;
        private float _scale = 1f;
        private bool _overlayVisible = true;
        private bool _connected;
        private bool _hotkeyRegistered;
        private Color _baseColor = HudPalette.DefaultBaseColor;
        private Color _pressedColor = HudPalette.DefaultPressedColor;
        private HudPosition _position = new HudPosition(1f, 1f);
        private HudLayoutPreset _layoutPreset = HudLayoutPreset.Xbox;
        private HudSize _layoutSize = HudSize.Medium;
        private UiLanguage _language = UiLanguage.SimplifiedChinese;
        private DisplayInfo[] _displays = new DisplayInfo[0];
        private string _activeScreen = string.Empty;
        private int _hover = HitNone;
        private int _pressed = HitNone;
        private bool _draggingWindow;
        private bool _draggingMap;
        private Point _dragOffset;
        private PointF _mapGrabOffset;

        public event Action<bool> OverlayVisibilityRequested;
        public event Action<HudPosition, bool> PositionRequested;
        public event Action<HudLayoutPreset> LayoutPresetRequested;
        public event Action<HudSize> LayoutSizeRequested;
        public event Action EditLayoutRequested;
        public event Action<Color> BaseColorRequested;
        public event Action<Color> PressedColorRequested;
        public event Action<UiLanguage> LanguageRequested;
        public event Action<string> ScreenRequested;
        public event Action ExitRequested;

        public SettingsForm()
        {
            _logo = LoadLogo();
            _displays = DisplayCatalog.Capture();
            _activeScreen = PrimaryOrFirstDevice();
            _language = Loc.Current;

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = true;
            TopMost = true;
            Text = Loc.T("settings.title");
            Name = "PadHaloSettings";
            BackColor = Color.FromArgb(15, 25, 23);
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
            ApplyPixelSizeAndCentre();
        }

        private int ScreenRows
        {
            get
            {
                int count = Math.Max(1, _displays == null ? 1 : _displays.Length);
                return (count + ScreenChipColumns - 1) / ScreenChipColumns;
            }
        }

        public int DesignHeight
        {
            get { return BaseDesignHeight + (ScreenRows - 1) * (int)ScreenChipStride; }
        }

        private float ScreenCardTop
        {
            get { return ScreenChipsTop + ScreenRows * ScreenChipStride + 2f; }
        }

        private float LayoutTitleTop
        {
            get { return ScreenCardTop + 46f + 13f; }
        }

        private float LayoutChipsTop
        {
            get { return LayoutTitleTop + 23f; }
        }

        private float LayoutSecondRowTop
        {
            get { return LayoutChipsTop + 42f; }
        }

        private float ColorTitleTop
        {
            get { return LayoutSecondRowTop + 34f + 14f; }
        }

        private float ColorCardsTop
        {
            get { return ColorTitleTop + 24f; }
        }

        private float PositionTitleTop
        {
            get { return ColorCardsTop + 58f + 13f; }
        }

        private float MapTopForLayout
        {
            get { return PositionTitleTop + 23f; }
        }

        private RectangleF GetExitRect()
        {
            return new RectangleF(DesignWidth / 2f - 76f, DesignHeight - 42f, 152f, 28f);
        }

        private RectangleF GetScreenChipRect(int index)
        {
            int column = index % ScreenChipColumns;
            int row = index / ScreenChipColumns;
            return new RectangleF(24f + column * (ScreenChipWidth + 9f),
                ScreenChipsTop + row * ScreenChipStride, ScreenChipWidth, ScreenChipHeight);
        }

        private RectangleF GetScreenToggleRect()
        {
            return new RectangleF(24f, ScreenCardTop, DesignWidth - 48f, 46f);
        }

        private RectangleF GetLayoutRect(int index)
        {
            const float gap = 6f;
            float cellWidth = (DesignWidth - 48f - gap * 3f) / 4f;
            return new RectangleF(24f + index * (cellWidth + gap), LayoutChipsTop, cellWidth, 36f);
        }

        private RectangleF GetEditorRect()
        {
            return new RectangleF(24f, LayoutSecondRowTop, 174f, 34f);
        }

        private static RectangleF GetSizeRect(int index)
        {
            const float startX = 274f;
            const float gap = 4f;
            float cellWidth = (DesignWidth - 24f - startX - gap * 2f) / 3f;
            return new RectangleF(startX + index * (cellWidth + gap), 304f, cellWidth, 34f);
        }

        private RectangleF GetLanguageRect(int index)
        {
            const float width = 88f;
            const float gap = 6f;
            float start = DesignWidth - 24f - (width * 3f + gap * 2f);
            return new RectangleF(start + index * (width + gap), LanguageTop, width, LanguageHeight);
        }

        private RectangleF GetColorRect(bool isBase)
        {
            return new RectangleF(isBase ? 24f : 235f, ColorCardsTop, 201f, 58f);
        }

        private RectangleF GetPositionTitleRect()
        {
            return new RectangleF(27f, PositionTitleTop, 180f, 18f);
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
                int preference = 2;
                NativeMethods.DwmSetWindowAttribute(Handle, 33, ref preference, sizeof(int));
                uint dpi = NativeMethods.GetDpiForWindow(Handle);
                if (dpi > 0)
                {
                    float actualScale = dpi / 96f;
                    _dpiScale = Math.Max(0.75f, Math.Min(4f, actualScale));
                    ApplyPixelSizeAndCentre();
                }
            }
            catch
            {
            }
        }

        public void UpdateState(bool overlayVisible, HudPosition position, bool connected,
            bool hotkeyRegistered, HudLayoutPreset layoutPreset, HudSize layoutSize,
            Color baseColor, Color pressedColor)
        {
            bool changed = _overlayVisible != overlayVisible ||
                           Math.Abs(_position.X - position.X) > 0.00001f ||
                           Math.Abs(_position.Y - position.Y) > 0.00001f ||
                           _connected != connected ||
                           _hotkeyRegistered != hotkeyRegistered ||
                           _layoutPreset != layoutPreset ||
                           _layoutSize != layoutSize ||
                           _baseColor.ToArgb() != HudPalette.Opaque(baseColor).ToArgb() ||
                           _pressedColor.ToArgb() != HudPalette.Opaque(pressedColor).ToArgb();
            _overlayVisible = overlayVisible;
            _position = position;
            _connected = connected;
            _hotkeyRegistered = hotkeyRegistered;
            _layoutPreset = layoutPreset;
            _layoutSize = layoutSize;
            _baseColor = HudPalette.Opaque(baseColor);
            _pressedColor = HudPalette.Opaque(pressedColor);
            if (changed && IsHandleCreated)
            {
                Invalidate();
            }
        }

        public void UpdateConnection(bool connected)
        {
            if (_connected != connected)
            {
                _connected = connected;
                if (IsHandleCreated)
                {
                    Invalidate();
                }
            }
        }

        public void UpdateDisplays(DisplayInfo[] displays, string activeDevice)
        {
            int previousRows = ScreenRows;
            bool topologyChanged = !DisplayCatalog.SameTopology(_displays, displays);
            if (displays != null && displays.Length > 0)
            {
                _displays = displays;
            }
            bool activeChanged = !string.Equals(_activeScreen, activeDevice, StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(activeDevice) && DisplayCatalog.Find(_displays, activeDevice) != null)
            {
                _activeScreen = activeDevice;
            }
            if (DisplayCatalog.Find(_displays, _activeScreen) == null)
            {
                _activeScreen = PrimaryOrFirstDevice();
                activeChanged = true;
            }
            int rowsChanged = previousRows != ScreenRows ? 1 : 0;
            if (rowsChanged != 0)
            {
                ApplyPixelSizeAndCentre();
            }
            if ((topologyChanged || activeChanged || rowsChanged != 0) && IsHandleCreated)
            {
                Invalidate();
            }
        }

        public void UpdateLanguage(UiLanguage language)
        {
            _language = language;
            string title = Loc.T("settings.title");
            if (!string.Equals(Text, title, StringComparison.Ordinal))
            {
                Text = title;
            }
            if (IsHandleCreated)
            {
                Invalidate();
            }
        }

        private string PrimaryOrFirstDevice()
        {
            DisplayInfo primary = DisplayCatalog.PrimaryOrFirst(_displays);
            return primary != null ? primary.DeviceName : string.Empty;
        }

        private DisplayInfo GetActiveDisplay()
        {
            DisplayInfo active = DisplayCatalog.Find(_displays, _activeScreen);
            if (active != null) return active;
            return DisplayCatalog.PrimaryOrFirst(_displays);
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
            using (Graphics g = Graphics.FromImage(fallback))
            {
                g.Clear(Color.FromArgb(15, 30, 27));
                using (Pen pen = new Pen(Accent, 4f))
                {
                    g.DrawEllipse(pen, 12, 12, 40, 40);
                }
                return new Bitmap(fallback);
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ApplyPixelSizeAndCentre();
            Activate();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            DrawSurface(e.Graphics);
        }

        private void DrawSurface(Graphics g)
        {
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.ScaleTransform(_scale, _scale);

            RectangleF full = new RectangleF(0f, 0f, DesignWidth, DesignHeight);
            using (LinearGradientBrush background = new LinearGradientBrush(
                       full, Color.FromArgb(255, 21, 35, 32), Color.FromArgb(255, 10, 18, 19), 90f))
            {
                g.FillRectangle(background, full);
            }

            using (GraphicsPath glow = new GraphicsPath())
            {
                glow.AddEllipse(-80f, -110f, 310f, 240f);
                using (PathGradientBrush glowBrush = new PathGradientBrush(glow))
                {
                    glowBrush.CenterColor = Color.FromArgb(22, Accent.R, Accent.G, Accent.B);
                    glowBrush.SurroundColors = new Color[] { Color.FromArgb(0, Accent.R, Accent.G, Accent.B) };
                    g.FillPath(glowBrush, glow);
                }
            }

            using (GraphicsPath border = HudRenderer.RoundRect(0.5f, 0.5f, DesignWidth - 1f, DesignHeight - 1f, 18f))
            using (Pen borderPen = new Pen(Color.FromArgb(63, Accent.R, Accent.G, Accent.B), 1f))
            {
                g.DrawPath(borderPen, border);
            }

            DrawHeader(g);
            DrawLanguageSection(g);
            DrawScreenSection(g);
            DrawLayoutSection(g);
            DrawColorSection(g);
            DrawPositionSection(g);
            DrawExitButton(g);
        }

        private void DrawHeader(Graphics g)
        {
            if (_logo != null)
            {
                g.DrawImage(_logo, new RectangleF(24f, 15f, 38f, 38f));
            }
            DrawText(g, "PadHalo", FontBrand, Ink, new RectangleF(72f, 15f, 160f, 38f),
                StringAlignment.Near, StringAlignment.Center);

            string status = Loc.T(_connected ? "status.connected" : "status.waiting");
            Color dot = _connected ? Accent : WaitAmber;
            float statusRight = CloseRect.X - 12f;
            float textWidth = g.MeasureString(status, FontSmall).Width;
            RectangleF statusRect = new RectangleF(statusRight - textWidth - 2f, 15f, textWidth + 2f, 38f);
            DrawText(g, status, FontSmall, _connected ? InkSoft : InkMuted, statusRect,
                StringAlignment.Far, StringAlignment.Center);
            float dotX = statusRect.X - 11f;
            float dotY = 34f;
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(28, dot.R, dot.G, dot.B)))
            using (SolidBrush solid = new SolidBrush(dot))
            {
                g.FillEllipse(halo, dotX - 7f, dotY - 7f, 14f, 14f);
                g.FillEllipse(solid, dotX - 3.2f, dotY - 3.2f, 6.4f, 6.4f);
            }

            bool closeHover = _hover == HitClose;
            if (closeHover)
            {
                using (GraphicsPath closeBg = HudRenderer.RoundRect(CloseRect.X, CloseRect.Y, CloseRect.Width, CloseRect.Height, 18f))
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
                {
                    g.FillPath(fill, closeBg);
                }
            }
            float cx = CloseRect.X + CloseRect.Width / 2f;
            float cy = CloseRect.Y + CloseRect.Height / 2f;
            using (Pen closePen = new Pen(closeHover ? Ink : InkSoft, 1.6f))
            {
                closePen.StartCap = LineCap.Round;
                closePen.EndCap = LineCap.Round;
                g.DrawLine(closePen, cx - 5.3f, cy - 5.3f, cx + 5.3f, cy + 5.3f);
                g.DrawLine(closePen, cx + 5.3f, cy - 5.3f, cx - 5.3f, cy + 5.3f);
            }

            using (Pen divider = new Pen(Color.FromArgb(25, 208, 233, 224), 1f))
            {
                g.DrawLine(divider, 24f, 66f, DesignWidth - 24f, 66f);
            }
        }

        private void DrawLanguageSection(Graphics g)
        {
            DrawText(g, Loc.T("section.language"), FontSection, InkSoft, new RectangleF(27f, LanguageTop, 125f, LanguageHeight),
                StringAlignment.Near, StringAlignment.Center);
            string[] names = { "简体中文", "繁體中文", "English" };
            for (int i = 0; i < 3; i++)
            {
                UiLanguage language = (UiLanguage)i;
                RectangleF rect = GetLanguageRect(i);
                bool selected = _language == language;
                bool hover = _hover == HitLanguageBase + i;
                DrawChoiceCell(g, rect, 9f, selected, hover, FontSmallChip);
                DrawText(g, names[i], FontSmallChip, selected ? Accent : (hover ? Ink : InkSoft), rect,
                    StringAlignment.Center, StringAlignment.Center);
            }
        }

        private void DrawScreenSection(Graphics g)
        {
            DrawText(g, Loc.T("section.screens"), FontSection, InkSoft, new RectangleF(27f, ScreensTitleTop, 200f, 18f),
                StringAlignment.Near, StringAlignment.Center);
            for (int i = 0; i < _displays.Length; i++)
            {
                DisplayInfo display = _displays[i];
                RectangleF rect = GetScreenChipRect(i);
                bool selected = string.Equals(_activeScreen, display.DeviceName, StringComparison.OrdinalIgnoreCase);
                bool hover = _hover == HitScreenBase + i;
                DrawChoiceCell(g, rect, 9f, selected, hover, FontSmallChip);
                DrawText(g, display.Label, FontSmallChip, selected ? Accent : (hover ? Ink : InkSoft), rect,
                    StringAlignment.Center, StringAlignment.Center);
            }

            RectangleF card = GetScreenToggleRect();
            bool toggleHover = _hover == HitToggle || _pressed == HitToggle;
            DrawCard(g, card, 14f, toggleHover);
            DrawText(g, Loc.T("screen.showHere"), FontBody, Ink,
                new RectangleF(42f, card.Y, card.Width - 94f, card.Height), StringAlignment.Near, StringAlignment.Center);
            DrawSwitch(g, card.Y + card.Height / 2f, _overlayVisible, toggleHover);
        }

        private static void DrawChoiceCell(Graphics g, RectangleF rect, float radius, bool selected, bool hover, Font font)
        {
            Color fillColor;
            Color borderColor;
            Color textColor;
            float borderWidth;
            if (selected)
            {
                fillColor = Color.FromArgb(hover ? 58 : 40, Accent.R, Accent.G, Accent.B);
                borderColor = Color.FromArgb(218, Accent.R, Accent.G, Accent.B);
                textColor = Accent;
                borderWidth = 1.35f;
            }
            else
            {
                fillColor = hover ? Color.FromArgb(230, 31, 49, 45) : Color.FromArgb(188, 18, 31, 29);
                borderColor = hover ? Color.FromArgb(92, 178, 208, 199) : Color.FromArgb(43, 180, 207, 198);
                textColor = hover ? Ink : InkSoft;
                borderWidth = 1f;
            }
            using (GraphicsPath cell = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, radius))
            using (SolidBrush fill = new SolidBrush(fillColor))
            using (Pen edge = new Pen(borderColor, borderWidth))
            {
                g.FillPath(fill, cell);
                g.DrawPath(edge, cell);
            }
        }

        private static void DrawSwitch(Graphics g, float centerY, bool on, bool hover)
        {
            const float trackWidth = 46f;
            const float trackHeight = 26f;
            float trackX = DesignWidth - 24f - 18f - trackWidth;
            float trackY = centerY - trackHeight / 2f;
            Color track = on
                ? (hover ? AccentBright : Accent)
                : (hover ? Color.FromArgb(71, 91, 85) : Color.FromArgb(50, 67, 62));
            using (GraphicsPath pill = HudRenderer.RoundRect(trackX, trackY, trackWidth, trackHeight, 13f))
            using (SolidBrush fill = new SolidBrush(track))
            {
                g.FillPath(fill, pill);
            }
            if (!on)
            {
                using (GraphicsPath pill = HudRenderer.RoundRect(trackX + 0.5f, trackY + 0.5f, trackWidth - 1f, trackHeight - 1f, 12.5f))
                using (Pen edge = new Pen(Color.FromArgb(75, 160, 190, 180), 1f))
                {
                    g.DrawPath(edge, pill);
                }
            }
            float knobX = on ? trackX + trackWidth - 13f : trackX + 13f;
            using (SolidBrush knob = new SolidBrush(on ? Color.FromArgb(10, 26, 22) : Color.FromArgb(189, 207, 200)))
            {
                g.FillEllipse(knob, knobX - 9f, centerY - 9f, 18f, 18f);
            }
        }

        private void DrawLayoutSection(Graphics g)
        {
            DrawText(g, Loc.T("section.layout"), FontSection, InkSoft, new RectangleF(27f, LayoutTitleTop, 200f, 18f),
                StringAlignment.Near, StringAlignment.Center);

            for (int i = 0; i < 4; i++)
            {
                HudLayoutPreset preset = (HudLayoutPreset)i;
                RectangleF rect = GetLayoutRect(i);
                bool selected = _layoutPreset == preset;
                bool hover = _hover == HitLayoutBase + i;
                DrawChoiceCell(g, rect, 10f, selected, hover, FontChip);
                DrawText(g, HudText.LayoutName(preset), FontChip, selected ? Accent : (hover ? Ink : InkSoft), rect,
                    StringAlignment.Center, StringAlignment.Center);
            }

            RectangleF editor = GetEditorRect();
            bool editHover = _hover == HitEditLayout;
            using (GraphicsPath editBg = HudRenderer.RoundRect(editor.X, editor.Y, editor.Width, editor.Height, 10f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(
                       editHover ? 46 : (_layoutPreset == HudLayoutPreset.Custom ? 30 : 20),
                       Accent.R, Accent.G, Accent.B)))
            using (Pen edge = new Pen(Color.FromArgb(editHover ? 230 : 148, Accent.R, Accent.G, Accent.B), 1.1f))
            {
                g.FillPath(fill, editBg);
                g.DrawPath(edge, editBg);
            }
            DrawText(g, Loc.T("layout.edit"), FontSmallChip, Accent, editor,
                StringAlignment.Center, StringAlignment.Center);

            DrawText(g, Loc.T("layout.size"), FontSection, InkSoft,
                new RectangleF(206f, LayoutSecondRowTop, 60f, 34f), StringAlignment.Far, StringAlignment.Center);
            for (int i = 0; i < 3; i++)
            {
                HudSize size = (HudSize)i;
                RectangleF rect = GetSizeRectWithTop(LayoutSecondRowTop, i);
                bool selected = _layoutSize == size;
                bool hover = _hover == HitSizeBase + i;
                DrawChoiceCell(g, rect, 9f, selected, hover, FontSizeChip);
                DrawText(g, HudText.SizeName(size), FontSizeChip, selected ? Accent : (hover ? Ink : InkSoft),
                    rect, StringAlignment.Center, StringAlignment.Center);
            }
        }

        private static RectangleF GetSizeRectWithTop(float top, int index)
        {
            RectangleF original = GetSizeRect(index);
            return new RectangleF(original.X, top, original.Width, original.Height);
        }

        private void DrawColorSection(Graphics g)
        {
            DrawText(g, Loc.T("section.colors"), FontSection, InkSoft, new RectangleF(27f, ColorTitleTop, 180f, 18f),
                StringAlignment.Near, StringAlignment.Center);
            DrawColorCard(g, GetColorRect(true), true, _baseColor, Loc.T("colors.one"), Loc.T("colors.base"));
            DrawColorCard(g, GetColorRect(false), false, _pressedColor, Loc.T("colors.two"), Loc.T("colors.pressed"));
        }

        private void DrawColorCard(Graphics g, RectangleF rect, bool isBase, Color color,
            string title, string role)
        {
            int hit = isBase ? HitBaseColor : HitPressedColor;
            bool hover = _hover == hit;
            using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 13f))
            using (SolidBrush fill = new SolidBrush(hover ? Color.FromArgb(235, 24, 41, 37) : Color.FromArgb(210, 19, 34, 31)))
            using (Pen edge = new Pen(hover ? Color.FromArgb(180, Accent.R, Accent.G, Accent.B) : Color.FromArgb(47, 165, 200, 190), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }

            RectangleF swatch = new RectangleF(rect.X + 13f, rect.Y + 12f, 34f, 34f);
            using (GraphicsPath swatchPath = HudRenderer.RoundRect(swatch.X, swatch.Y, swatch.Width, swatch.Height, 9f))
            using (SolidBrush swatchFill = new SolidBrush(color))
            using (Pen swatchEdge = new Pen(Color.FromArgb(170, 255, 255, 255), 1.1f))
            {
                g.FillPath(swatchFill, swatchPath);
                g.DrawPath(swatchEdge, swatchPath);
            }
            using (Pen shine = new Pen(Color.FromArgb(46, 255, 255, 255), 1f))
            {
                g.DrawLine(shine, swatch.X + 6f, swatch.Y + 5f, swatch.X + 19f, swatch.Y + 5f);
            }

            DrawText(g, title, FontBody, Ink, new RectangleF(rect.X + 56f, rect.Y + 7f, rect.Width - 62f, 23f),
                StringAlignment.Near, StringAlignment.Center);
            DrawText(g, role + " · " + HudPalette.ToHex(color), FontSmall, InkSoft,
                new RectangleF(rect.X + 56f, rect.Y + 29f, rect.Width - 62f, 19f),
                StringAlignment.Near, StringAlignment.Center);
        }

        private void DrawPositionSection(Graphics g)
        {
            DrawText(g, Loc.T("section.position"), FontSection, InkSoft, GetPositionTitleRect(),
                StringAlignment.Near, StringAlignment.Center);

            RectangleF surface = GetMapSurfaceRect();
            if (surface.Width <= 0f || surface.Height <= 0f) return;
            using (GraphicsPath mapPath = HudRenderer.RoundRect(surface.X, surface.Y, surface.Width, surface.Height, 14f))
            using (LinearGradientBrush mapFill = new LinearGradientBrush(
                       new RectangleF(surface.X, surface.Y, surface.Width, surface.Height),
                       Color.FromArgb(255, 9, 19, 19), Color.FromArgb(255, 6, 13, 15), 90f))
            using (Pen mapEdge = new Pen(Color.FromArgb(54, 163, 203, 192), 1f))
            {
                g.FillPath(mapFill, mapPath);
                g.DrawPath(mapEdge, mapPath);
            }

            for (int i = 0; i < _displays.Length; i++)
            {
                DisplayInfo display = _displays[i];
                RectangleF rect = GetDisplayWorkRect(display);
                if (rect.Width <= 0f || rect.Height <= 0f) continue;
                bool selected = string.Equals(_activeScreen, display.DeviceName, StringComparison.OrdinalIgnoreCase);
                bool hoverDisplay = _hover == HitDisplayBase + i;
                using (GraphicsPath screenPath = HudRenderer.RoundRect(rect.X + 1f, rect.Y + 1f,
                           Math.Max(1f, rect.Width - 2f), Math.Max(1f, rect.Height - 2f), 10f))
                using (SolidBrush screenFill = new SolidBrush(selected
                           ? Color.FromArgb(255, 17, 37, 34)
                           : (hoverDisplay ? Color.FromArgb(255, 19, 33, 31) : Color.FromArgb(255, 10, 23, 23))))
                using (Pen screenEdge = new Pen(selected
                           ? Color.FromArgb(205, Accent.R, Accent.G, Accent.B)
                           : (hoverDisplay ? Color.FromArgb(130, 178, 208, 199) : Color.FromArgb(65, 155, 194, 184)),
                           selected ? 1.25f : 1f))
                {
                    g.FillPath(screenFill, screenPath);
                    g.DrawPath(screenEdge, screenPath);
                }

                // Alignment guides: a quiet dot grid everywhere, with a centre
                // cross and thirds drawn more clearly on the selected display.
                GraphicsState guidesState = g.Save();
                using (GraphicsPath clip = HudRenderer.RoundRect(rect.X + 2f, rect.Y + 2f,
                           Math.Max(1f, rect.Width - 4f), Math.Max(1f, rect.Height - 4f), 8f))
                {
                    g.SetClip(clip, CombineMode.Intersect);
                    using (SolidBrush dotBrush = new SolidBrush(Color.FromArgb(selected ? 36 : 24, 193, 224, 211)))
                    {
                        for (int ix = 1; ix < 8; ix++)
                        {
                            for (int iy = 1; iy < 5; iy++)
                            {
                                float dx = rect.X + rect.Width * ix / 8f;
                                float dy = rect.Y + rect.Height * iy / 5f;
                                g.FillEllipse(dotBrush, dx - 0.9f, dy - 0.9f, 1.8f, 1.8f);
                            }
                        }
                    }
                    if (selected)
                    {
                        using (Pen thirds = new Pen(Color.FromArgb(30, 210, 235, 225), 1f))
                        {
                            thirds.DashStyle = DashStyle.Custom;
                            thirds.DashPattern = new float[] { 2f, 5f };
                            for (int thirdIndex = 1; thirdIndex <= 2; thirdIndex++)
                            {
                                float x = rect.X + rect.Width * thirdIndex / 3f;
                                float y = rect.Y + rect.Height * thirdIndex / 3f;
                                g.DrawLine(thirds, x, rect.Top, x, rect.Bottom);
                                g.DrawLine(thirds, rect.Left, y, rect.Right, y);
                            }
                        }
                        using (Pen center = new Pen(Color.FromArgb(82, Accent.R, Accent.G, Accent.B), 1f))
                        {
                            center.DashStyle = DashStyle.Custom;
                            center.DashPattern = new float[] { 4f, 4f };
                            float cx = rect.X + rect.Width / 2f;
                            float cy = rect.Y + rect.Height / 2f;
                            g.DrawLine(center, cx, rect.Top, cx, rect.Bottom);
                            g.DrawLine(center, rect.Left, cy, rect.Right, cy);
                        }
                    }
                }
                g.Restore(guidesState);
            }

            RectangleF marker = GetMarkerRect();
            if (marker.Width > 0f && marker.Height > 0f)
            {
                bool hot = _hover == HitMap || _draggingMap;
                using (GraphicsPath markerPath = HudRenderer.RoundRect(marker.X, marker.Y, marker.Width, marker.Height, 6f))
                using (SolidBrush markerFill = new SolidBrush(Color.FromArgb(
                           _draggingMap ? 72 : (hot ? 52 : 30), Accent.R, Accent.G, Accent.B)))
                using (Pen markerEdge = new Pen(hot ? AccentBright : Accent, hot ? 1.55f : 1.2f))
                {
                    g.FillPath(markerFill, markerPath);
                    g.DrawPath(markerEdge, markerPath);
                }
                DrawText(g, "HUD", FontSmallBold, hot ? Ink : Accent, marker,
                    StringAlignment.Center, StringAlignment.Center);
            }

            // Keep display names legible even when the HUD marker sits in the
            // same corner: labels are the topmost small badges on the map.
            if (_displays.Length > 1)
            {
                for (int i = 0; i < _displays.Length; i++)
                {
                    DisplayInfo display = _displays[i];
                    RectangleF rect = GetDisplayWorkRect(display);
                    if (rect.Width <= 0f || rect.Height <= 0f) continue;
                    bool selected = string.Equals(_activeScreen, display.DeviceName, StringComparison.OrdinalIgnoreCase);
                    bool hoverDisplay = _hover == HitDisplayBase + i;
                    string label = display.Label;
                    float textWidth = g.MeasureString(label, FontMapLabel).Width;
                    float pillWidth = Math.Min(Math.Max(1f, rect.Width - 8f), textWidth + 12f);
                    RectangleF labelRect = new RectangleF(rect.X + 5f, rect.Y + 4f, pillWidth, 16f);
                    using (GraphicsPath labelPath = HudRenderer.RoundRect(labelRect.X, labelRect.Y,
                               labelRect.Width, labelRect.Height, 5f))
                    using (SolidBrush labelFill = new SolidBrush(Color.FromArgb(232, 7, 18, 18)))
                    using (Pen labelEdge = new Pen(Color.FromArgb(selected ? 150 : 75,
                               Accent.R, Accent.G, Accent.B), selected ? 1f : 0.8f))
                    {
                        g.FillPath(labelFill, labelPath);
                        g.DrawPath(labelEdge, labelPath);
                    }
                    DrawText(g, label, FontMapLabel, selected ? Accent : (hoverDisplay ? Ink : InkSoft), labelRect,
                        StringAlignment.Center, StringAlignment.Center);
                }
            }
        }

        private void DrawExitButton(Graphics g)
        {
            RectangleF exitRect = GetExitRect();
            bool exitHover = _hover == HitExit;
            if (exitHover)
            {
                using (GraphicsPath exitBg = HudRenderer.RoundRect(exitRect.X, exitRect.Y, exitRect.Width, exitRect.Height, 10f))
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(22, Danger.R, Danger.G, Danger.B)))
                {
                    g.FillPath(fill, exitBg);
                }
            }
            DrawText(g, Loc.T("action.exit"), FontTiny, exitHover ? Danger : InkMuted, exitRect,
                StringAlignment.Center, StringAlignment.Center);
        }

        private static void DrawCard(Graphics g, RectangleF rect, float radius, bool hover)
        {
            using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, radius))
            using (SolidBrush fill = new SolidBrush(hover ? Color.FromArgb(234, 23, 40, 36) : Color.FromArgb(215, 19, 34, 31)))
            using (Pen edge = new Pen(hover ? Color.FromArgb(91, 165, 217, 202) : Color.FromArgb(47, 165, 200, 190), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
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

        private RectangleF GetMapSurfaceRect()
        {
            Rectangle union = DisplayCatalog.UnionWorkAreas(_displays);
            if (union.Width <= 0 || union.Height <= 0)
            {
                return new RectangleF((DesignWidth - MapMaxWidth) / 2f, MapTopForLayout, MapMaxWidth, MapMaxHeight);
            }
            float factor = Math.Min(MapMaxWidth / union.Width, MapMaxHeight / union.Height);
            float width = union.Width * factor;
            float height = union.Height * factor;
            float left = (DesignWidth - width) / 2f;
            float top = MapTopForLayout + (MapMaxHeight - height) / 2f;
            return new RectangleF(left, top, width, height);
        }

        private RectangleF GetDisplayWorkRect(DisplayInfo display)
        {
            Rectangle union = DisplayCatalog.UnionWorkAreas(_displays);
            RectangleF surface = GetMapSurfaceRect();
            if (display == null || union.Width <= 0 || union.Height <= 0) return RectangleF.Empty;
            float factor = surface.Width / union.Width;
            return new RectangleF(
                surface.X + (display.WorkingArea.Left - union.Left) * factor,
                surface.Y + (display.WorkingArea.Top - union.Top) * factor,
                display.WorkingArea.Width * factor,
                display.WorkingArea.Height * factor);
        }

        private RectangleF GetMarkerRect()
        {
            DisplayInfo display = GetActiveDisplay();
            if (display == null) return RectangleF.Empty;
            RectangleF area = GetDisplayWorkRect(display);
            if (area.Width <= 0f || area.Height <= 0f) return RectangleF.Empty;
            float dpiScale = display.Dpi > 0 ? display.Dpi / 96f : _dpiScale;
            float sizeFactor = HudGeometry.SizeFactor(_layoutSize);
            float hudWidth = HudGeometry.DesignWidth * dpiScale * sizeFactor;
            float hudHeight = HudGeometry.DesignHeight * dpiScale * sizeFactor;
            float markerWidth = area.Width * hudWidth / display.WorkingArea.Width;
            float markerHeight = area.Height * hudHeight / display.WorkingArea.Height;
            markerWidth = Math.Min(markerWidth, area.Width);
            markerHeight = Math.Min(markerHeight, area.Height);
            float availableX = Math.Max(0f, area.Width - markerWidth);
            float availableY = Math.Max(0f, area.Height - markerHeight);
            return new RectangleF(area.X + availableX * _position.X, area.Y + availableY * _position.Y,
                markerWidth, markerHeight);
        }

        private int FindDisplayAt(PointF logical)
        {
            for (int i = 0; i < _displays.Length; i++)
            {
                RectangleF rect = GetDisplayWorkRect(_displays[i]);
                if (rect.Width > 0f && rect.Height > 0f && rect.Contains(logical)) return i;
            }
            return -1;
        }

        private void UpdateMapDrag(PointF logical)
        {
            DisplayInfo display = GetActiveDisplay();
            if (display == null) return;
            RectangleF area = GetDisplayWorkRect(display);
            RectangleF marker = GetMarkerRect();
            float availableX = Math.Max(0f, area.Width - marker.Width);
            float availableY = Math.Max(0f, area.Height - marker.Height);
            float left = logical.X - _mapGrabOffset.X;
            float top = logical.Y - _mapGrabOffset.Y;
            float x = availableX > 0f ? (left - area.X) / availableX : 0f;
            float y = availableY > 0f ? (top - area.Y) / availableY : 0f;
            HudPosition next = new HudPosition(x, y);
            if (Math.Abs(next.X - _position.X) < 0.0001f && Math.Abs(next.Y - _position.Y) < 0.0001f)
            {
                return;
            }
            _position = next;
            Invalidate();
            Action<HudPosition, bool> handler = PositionRequested;
            if (handler != null)
            {
                handler(_position, false);
            }
        }

        private void BeginMapDrag(PointF logical)
        {
            RectangleF marker = GetMarkerRect();
            if (marker.Contains(logical))
            {
                _mapGrabOffset = new PointF(logical.X - marker.X, logical.Y - marker.Y);
            }
            else
            {
                _mapGrabOffset = new PointF(marker.Width / 2f, marker.Height / 2f);
            }
            _draggingMap = true;
            _pressed = HitNone;
            _hover = HitMap;
            Capture = true;
            Cursor = Cursors.SizeAll;
            Invalidate();
            UpdateMapDrag(logical);
        }

        private PointF ToLogical(Point point)
        {
            return new PointF(point.X / _scale, point.Y / _scale);
        }

        private int HitTest(PointF point)
        {
            if (CloseRect.Contains(point)) return HitClose;
            if (GetScreenToggleRect().Contains(point)) return HitToggle;
            if (GetLanguageRect(0).Contains(point)) return HitLanguageBase;
            if (GetLanguageRect(1).Contains(point)) return HitLanguageBase + 1;
            if (GetLanguageRect(2).Contains(point)) return HitLanguageBase + 2;
            for (int i = 0; i < _displays.Length; i++)
            {
                if (GetScreenChipRect(i).Contains(point)) return HitScreenBase + i;
            }
            int displayHit = FindDisplayAt(point);
            if (displayHit >= 0)
            {
                DisplayInfo display = _displays[displayHit];
                if (string.Equals(_activeScreen, display.DeviceName, StringComparison.OrdinalIgnoreCase)) return HitMap;
                return HitDisplayBase + displayHit;
            }
            if (GetColorRect(true).Contains(point)) return HitBaseColor;
            if (GetColorRect(false).Contains(point)) return HitPressedColor;
            for (int i = 0; i < 4; i++)
            {
                if (GetLayoutRect(i).Contains(point)) return HitLayoutBase + i;
            }
            if (GetEditorRect().Contains(point)) return HitEditLayout;
            for (int i = 0; i < 3; i++)
            {
                if (GetSizeRectWithTop(LayoutSecondRowTop, i).Contains(point)) return HitSizeBase + i;
            }
            if (GetExitRect().Contains(point)) return HitExit;
            return HitNone;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_draggingWindow && e.Button == MouseButtons.Left)
            {
                Point cursor = Cursor.Position;
                Location = new Point(cursor.X - _dragOffset.X, cursor.Y - _dragOffset.Y);
                return;
            }

            PointF logical = ToLogical(e.Location);
            if (_draggingMap)
            {
                UpdateMapDrag(logical);
                return;
            }

            int hit = HitTest(logical);
            if (hit != _hover)
            {
                _hover = hit;
                if (hit == HitMap)
                {
                    Cursor = Cursors.SizeAll;
                }
                else if (hit != HitNone)
                {
                    Cursor = Cursors.Hand;
                }
                else
                {
                    Cursor = logical.Y < 66f ? Cursors.SizeAll : Cursors.Default;
                }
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
                if (hit == HitMap)
                {
                    BeginMapDrag(logical);
                    return;
                }
                if (hit == HitNone && logical.Y < 66f)
                {
                    _draggingWindow = true;
                    _dragOffset = e.Location;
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
                Cursor = Cursors.SizeAll;
            }
            if (_draggingMap && e.Button == MouseButtons.Left)
            {
                _draggingMap = false;
                Capture = false;
                PointF logical = ToLogical(e.Location);
                _hover = HitTest(logical);
                Cursor = _hover == HitMap ? Cursors.SizeAll : (_hover != HitNone ? Cursors.Hand : Cursors.Default);
                Invalidate();
                Action<HudPosition, bool> commit = PositionRequested;
                if (commit != null)
                {
                    commit(_position, true);
                }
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
            if (!_draggingWindow && !_draggingMap && _hover != HitNone)
            {
                _hover = HitNone;
                Cursor = Cursors.Default;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        private void ActivateHit(int hit)
        {
            if (hit == HitClose)
            {
                Close();
                return;
            }
            if (hit == HitExit)
            {
                Action exitHandler = ExitRequested;
                if (exitHandler != null) exitHandler();
                return;
            }
            if (hit == HitEditLayout)
            {
                Action editHandler = EditLayoutRequested;
                if (editHandler != null) editHandler();
                return;
            }
            if (hit == HitBaseColor)
            {
                PickColor(true);
                return;
            }
            if (hit == HitPressedColor)
            {
                PickColor(false);
                return;
            }
            if (hit >= HitLayoutBase && hit < HitLayoutBase + 4)
            {
                HudLayoutPreset preset = (HudLayoutPreset)(hit - HitLayoutBase);
                if (_layoutPreset != preset)
                {
                    _layoutPreset = preset;
                    Invalidate();
                    Action<HudLayoutPreset> handler = LayoutPresetRequested;
                    if (handler != null) handler(preset);
                }
                return;
            }
            if (hit >= HitSizeBase && hit < HitSizeBase + 3)
            {
                HudSize size = (HudSize)(hit - HitSizeBase);
                if (_layoutSize != size)
                {
                    _layoutSize = size;
                    Invalidate();
                    Action<HudSize> handler = LayoutSizeRequested;
                    if (handler != null) handler(size);
                }
                return;
            }
            if (hit >= HitLanguageBase && hit < HitLanguageBase + 3)
            {
                UiLanguage language = (UiLanguage)(hit - HitLanguageBase);
                if (_language != language)
                {
                    _language = language;
                    Invalidate();
                    Action<UiLanguage> handler = LanguageRequested;
                    if (handler != null) handler(language);
                }
                return;
            }
            if (hit >= HitScreenBase && hit < HitScreenBase + _displays.Length)
            {
                SelectScreen(_displays[hit - HitScreenBase]);
                return;
            }
            if (hit >= HitDisplayBase && hit < HitDisplayBase + _displays.Length)
            {
                SelectScreen(_displays[hit - HitDisplayBase]);
                return;
            }
            if (hit == HitToggle)
            {
                bool nextVisible = !_overlayVisible;
                _overlayVisible = nextVisible;
                Invalidate();
                Action<bool> handler = OverlayVisibilityRequested;
                if (handler != null) handler(nextVisible);
            }
        }

        private void SelectScreen(DisplayInfo display)
        {
            if (display == null) return;
            if (string.Equals(_activeScreen, display.DeviceName, StringComparison.OrdinalIgnoreCase)) return;
            _activeScreen = display.DeviceName;
            Invalidate();
            Action<string> handler = ScreenRequested;
            if (handler != null) handler(display.DeviceName);
        }

        private void PickColor(bool isBase)
        {
            using (ColorDialog dialog = new ColorDialog())
            {
                dialog.FullOpen = true;
                dialog.AnyColor = true;
                dialog.Color = isBase ? _baseColor : _pressedColor;
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                Color chosen = HudPalette.Opaque(dialog.Color);
                if (isBase)
                {
                    _baseColor = chosen;
                    Invalidate();
                    Action<Color> handler = BaseColorRequested;
                    if (handler != null) handler(chosen);
                }
                else
                {
                    _pressedColor = chosen;
                    Invalidate();
                    Action<Color> handler = PressedColorRequested;
                    if (handler != null) handler(chosen);
                }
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
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && !e.Alt && !e.Control)
            {
                bool nextVisible = !_overlayVisible;
                _overlayVisible = nextVisible;
                Invalidate();
                Action<bool> handler = OverlayVisibilityRequested;
                if (handler != null) handler(nextVisible);
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_logo != null)
                {
                    _logo.Dispose();
                }
                if (Icon != null)
                {
                    Icon.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}
