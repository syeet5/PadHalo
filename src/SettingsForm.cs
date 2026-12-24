using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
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
        public const int BaseDesignHeight = 679;
        private const int PreferencesDesignHeight = 736;

        private const int HitNone = -1;
        private const int HitClose = 0;
        private const int HitMap = 2;
        private const int HitExit = 4;
        private const int HitMinimize = 5;
        private const int HitSizeSlider = 25;
        private const int HitOpacitySlider = 26;
        private const int HitTrailSlider = 27;
        private const int HitLayoutBase = 10;
        private const int HitSizeBase = 20;
        private const int HitEditLayout = 30;
        private const int HitBaseColor = 40;
        private const int HitPressedColor = 41;
        private const int HitLanguageBase = 600;
        private const int HitScreenBase = 60;
        private const int HitDisplayBase = 200;
        private const int HitControllerBase = 300;
        private const int HitHudBase = 310;
        private const int HitControllerToggleBase = 330;
        private const int HitRenameControllerBase = 340;
        private const int HitCalibrateControllerBase = 350;
        private const int HitThemeBase = 360;
        private const int HitGitHub = 365;
        private const int HitLicense = 366;
        private const int HitFooterSettings = 367;
        private const int HitTriggerDisplayBase = 370;
        private const int HitBackToMain = 368;
        private const int HitOpenLog = 372;
        private const int HitUninstall = 373;
        private const int HitShortcuts = 374;
        private const int HitShortcutsToggle = 375;
        private const int HitUpdateCheck = 376;
        private const int HitDpadShapeBase = 380;
        private const int HitWorkspaceBase = 390;
        private const int HitUpdateIntervalBase = 400;

        private const float LanguageHeight = 32f;
        private const float ControllersTitleTop = 76f;
        private const float ControllerChipsTop = 100f;
        private const float ControllerChipHeight = 38f;
        private const float ControllerChipStride = 44f;
        private const float ControllerChipWidth = 412f;
        private const int ControllerChipColumns = 1;
        private const float SelectedToolbarHeight = 76f;
        private const float WorkspaceTabHeight = 38f;
        private const float ScreenChipHeight = 38f;
        private const float ScreenChipStride = 44f;
        private const float ScreenChipWidth = 132f;
        private const int ScreenChipColumns = 3;
        private const float MapTop = 470f;
        private const float MapMaxWidth = 360f;
        private const float MapMaxHeight = 150f;
        private const float PrefThemeTop = 170f;
        private const float PrefLanguageTop = 216f;
        private const float LanguageRowStride = 38f;
        private const float ShortcutCardHeight = 52f;
        private const float UpdateCardHeight = 142f;

        private static Color Accent { get { return UiTheme.Accent; } }
        private static Color AccentBright { get { return UiTheme.AccentBright; } }
        private static Color Ink { get { return UiTheme.Ink; } }
        private static Color InkSoft { get { return UiTheme.InkSoft; } }
        private static Color InkMuted { get { return UiTheme.InkMuted; } }
        private static Color WaitAmber { get { return UiTheme.WaitAmber; } }
        private static Color Danger { get { return UiTheme.Danger; } }
        private static Color OnAccentInk
        {
            get { return UiTheme.IsLight ? Color.FromArgb(250, 252, 250) : Color.FromArgb(7, 26, 22); }
        }
        private static Color OnAccentSoft
        {
            get { Color ink = OnAccentInk; return Color.FromArgb(190, ink.R, ink.G, ink.B); }
        }

        private static readonly Font FontBrand = new Font("Segoe UI", 22f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontSection = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontBody = new Font("Microsoft YaHei UI", 14.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontHero = new Font("Microsoft YaHei UI", 20f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontSmall = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font FontSmallBold = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontChip = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontSmallChip = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontSizeChip = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontTiny = new Font("Microsoft YaHei UI", 12f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font FontMapLabel = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold, GraphicsUnit.Pixel);

        private static readonly RectangleF CloseRect = new RectangleF(DesignWidth - 54f, 15f, 36f, 36f);
        private static readonly RectangleF MinimizeRect = new RectangleF(DesignWidth - 98f, 15f, 36f, 36f);

        private readonly Bitmap _logo;
        private float _dpiScale = 1f;
        private float _scale = 1f;
        private bool _overlayVisible = true;
        private bool _connected;
        private Color _baseColor = HudPalette.DefaultBaseColor;
        private Color _pressedColor = HudPalette.DefaultPressedColor;
        private int _opacity = 100;
        private TriggerDisplayMode _triggerDisplay = TriggerDisplayMode.Percent;
        private DpadShape _dpadShape = DpadShape.Chevron;
        private int _trailDurationMs = StickTrailHistory.DefaultDurationMs;
        private UiThemeMode _themeMode = UiThemeMode.Default;
        private bool _shortcutsEnabled = true;
        private UpdateCheckInterval _updateInterval = UpdateCheckInterval.EveryLaunch;
        private bool _updateChecking;
        private DateTime? _updateLastCheckedUtc;
        private string _updateLatestVersion = string.Empty;
        private UpdateCheckFailure _updateFailure = UpdateCheckFailure.None;
        private HudPosition _position = new HudPosition(1f, 1f);
        private HudLayoutPreset _layoutPreset = HudLayoutPreset.Xbox;
        private HudSize _layoutSize = HudSize.Medium;
        private AppLanguage _language = AppLanguage.SimplifiedChinese;
        private DisplayInfo[] _displays = new DisplayInfo[0];
        private ControllerViewState[] _controllers = new ControllerViewState[0];
        private HudMarkerState[] _hudMarkers = new HudMarkerState[0];
        private int _selectedSlot = -1;
        private int _connectedCount;
        private string _activeScreen = string.Empty;
        private int _hover = HitNone;
        private int _pressed = HitNone;
        private bool _draggingWindow;
        private bool _draggingMap;
        private bool _draggingSize;
        private bool _draggingOpacity;
        private bool _draggingTrail;
        private bool _showPreferences;
        private int _workspacePage;
        private int _dragMarkerIndex = -1;
        private RectangleF _dragMarkerRect = RectangleF.Empty;
        private Point _dragOffset;
        private PointF _mapGrabOffset;

        public event Action<int, HudPosition, bool> PositionRequested;
        public event Action<HudLayoutPreset> LayoutPresetRequested;
        public event Action<HudSize, bool> LayoutSizeRequested;
        public event Action EditLayoutRequested;
        public event Action<Color> BaseColorRequested;
        public event Action<Color> PressedColorRequested;
        public event Action<int, bool> OpacityRequested;
        public event Action<int, bool> TrailDurationRequested;
        public event Action<TriggerDisplayMode> TriggerDisplayRequested;
        public event Action<DpadShape> DpadShapeRequested;
        public event Action<UiThemeMode> ThemeRequested;
        public event Action<bool> ShortcutsEnabledRequested;
        public event Action<UpdateCheckInterval> UpdateIntervalRequested;
        public event Action CheckUpdatesRequested;
        public event Action OpenGitHubRequested;
        public event Action OpenLicenseRequested;
        public event Action OpenLogRequested;
        public event Action UninstallRequested;
        public event Action ShortcutsRequested;
        public event Action<AppLanguage> LanguageRequested;
        public event Action<string> ScreenToggleRequested;
        public event Action<int> ControllerSelectedRequested;
        public event Action<int, string> ControllerRenameRequested;
        public event Action<int, bool> ControllerShowRequested;
        public event Action<int> CalibrateControllerRequested;
        public event Action ExitRequested;

        public SettingsForm()
        {
            _logo = LoadLogo();
            _displays = DisplayCatalog.Capture();
            _activeScreen = PrimaryOrFirstDevice();
            _language = Loc.Current;
            _themeMode = UiTheme.Mode;

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = true;
            TopMost = false;
            Text = Loc.T("settings.title");
            Name = "PadHaloSettings";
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
            get
            {
                if (_showPreferences) return PreferencesDesignHeight + (int)((LanguageRows - 1) * LanguageRowStride);
                return BaseDesignHeight + (ControllerRows - 1) * (int)ControllerChipStride +
                       (ScreenRows - 1) * (int)ScreenChipStride;
            }
        }

        private int LanguageColumns
        {
            get { return 3; }
        }

        private int LanguageRows
        {
            get
            {
                int count = Loc.Languages != null ? Loc.Languages.Count : 0;
                return Math.Max(1, (count + LanguageColumns - 1) / LanguageColumns);
            }
        }

        private float PrefLanguageExtra
        {
            get { return (LanguageRows - 1) * LanguageRowStride; }
        }

        private float PrefShortcutsTop { get { return 264f + PrefLanguageExtra; } }
        private float PrefUpdateTop { get { return PrefShortcutsTop + 64f; } }
        private float PrefDividerTop { get { return PrefUpdateTop + UpdateCardHeight + 14f; } }
        private float PrefGitHubTop { get { return PrefDividerTop + 14f; } }
        private float PrefLicenseTop { get { return PrefGitHubTop + 58f; } }
        private float PrefActionsTop { get { return PrefLicenseTop + 76f; } }

        private int ControllerRows
        {
            get
            {
                int count = _controllers == null ? 0 : _controllers.Length;
                return Math.Max(1, (count + ControllerChipColumns - 1) / ControllerChipColumns);
            }
        }

        private float SelectedToolbarTop
        {
            get { return ControllerChipsTop + ControllerRows * ControllerChipStride + 4f; }
        }

        private float WorkspaceTabsTop
        {
            get { return SelectedToolbarTop + SelectedToolbarHeight + 12f; }
        }

        private float WorkspaceContentTop
        {
            get { return WorkspaceTabsTop + WorkspaceTabHeight + 18f; }
        }

        private float ScreensTitleTop
        {
            get { return WorkspaceContentTop; }
        }

        private float ScreenChipsTop
        {
            get { return ScreensTitleTop + 24f; }
        }

        private float LayoutTitleTop
        {
            get { return WorkspaceContentTop; }
        }

        private float LayoutChipsTop
        {
            get { return LayoutTitleTop + 23f; }
        }

        private float LayoutSecondRowTop
        {
            get { return LayoutChipsTop + 42f; }
        }

        private float DpadShapeRowTop
        {
            get { return LayoutSecondRowTop + 34f + 8f; }
        }

        private float ColorTitleTop
        {
            get { return DpadShapeRowTop + 34f + 14f; }
        }

        private float ColorCardsTop
        {
            get { return ColorTitleTop + 24f; }
        }

        private float OpacityRowTop
        {
            get { return ColorCardsTop + 58f + 8f; }
        }

        private float TrailRowTop
        {
            get { return OpacityRowTop + 44f; }
        }


        private float PositionTitleTop
        {
            get { return ScreenChipsTop + ScreenRows * ScreenChipStride + 8f; }
        }

        private float TriggerModeRowTop
        {
            get { return 122f; }
        }

        private float FooterTop
        {
            get { return DesignHeight - 108f; }
        }

        private float MapTopForLayout
        {
            get { return PositionTitleTop + 23f; }
        }

        private RectangleF GetExitRect()
        {
            return new RectangleF(DesignWidth - 24f - 82f, DesignHeight - 38f, 82f, 24f);
        }

        private RectangleF GetThemeRect(int index)
        {
            float gap = 5f;
            float start = 100f;
            float width = (DesignWidth - 24f - start - gap * 3f) / 4f;
            return new RectangleF(start + index * (width + gap), PrefThemeTop, width, 32f);
        }

        private RectangleF GetGitHubRect()
        {
            return new RectangleF(24f, PrefGitHubTop, DesignWidth - 48f, 48f);
        }

        private RectangleF GetShortcutsRect()
        {
            return new RectangleF(24f, PrefShortcutsTop, DesignWidth - 48f, ShortcutCardHeight);
        }

        private RectangleF GetShortcutToggleRect()
        {
            return new RectangleF(360f, PrefShortcutsTop + 6f, 68f, 40f);
        }

        private RectangleF GetUpdateRect()
        {
            return new RectangleF(24f, PrefUpdateTop, DesignWidth - 48f, UpdateCardHeight);
        }

        private RectangleF GetUpdateCheckRect()
        {
            RectangleF card = GetUpdateRect();
            return new RectangleF(card.Right - 16f - 118f, card.Y + 8f, 118f, 30f);
        }

        private RectangleF GetUpdateIntervalRect(int index)
        {
            RectangleF card = GetUpdateRect();
            const float gap = 5f;
            float width = (card.Width - 32f - gap * 3f) / 4f;
            return new RectangleF(card.X + 16f + index * (width + gap), card.Y + 77f, width, 32f);
        }

        private RectangleF GetFooterSettingsRect()
        {
            return new RectangleF(24f, DesignHeight - 40f, 100f, 28f);
        }

        private RectangleF GetLogActionRect()
        {
            return new RectangleF(24f, PrefActionsTop, 201f, 38f);
        }

        private RectangleF GetUninstallActionRect()
        {
            return new RectangleF(235f, PrefActionsTop, 201f, 38f);
        }

        private RectangleF GetLicenseRect()
        {
            return new RectangleF(24f, PrefLicenseTop, DesignWidth - 48f, 62f);
        }

        private RectangleF GetTriggerModeRect(int index)
        {
            return new RectangleF(140f + index * 132f, TriggerModeRowTop, 124f, 32f);
        }

        private RectangleF GetScreenChipRect(int index)
        {
            int column = index % ScreenChipColumns;
            int row = index / ScreenChipColumns;
            return new RectangleF(24f + column * (ScreenChipWidth + 8f),
                ScreenChipsTop + row * ScreenChipStride, ScreenChipWidth, ScreenChipHeight);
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

        private RectangleF GetDpadShapeRect(int index)
        {
            const float start = 112f;
            const float gap = 6f;
            float cellWidth = (DesignWidth - 24f - start - gap * 2f) / 3f;
            return new RectangleF(start + index * (cellWidth + gap), DpadShapeRowTop, cellWidth, 34f);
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
            int column = index % LanguageColumns;
            int row = index / LanguageColumns;
            float start = DesignWidth - 24f - (width * LanguageColumns + gap * (LanguageColumns - 1));
            return new RectangleF(start + column * (width + gap), PrefLanguageTop + row * LanguageRowStride,
                width, LanguageHeight);
        }

        private RectangleF GetSelectedToolbarRect()
        {
            return new RectangleF(24f, SelectedToolbarTop, ControllerChipWidth, SelectedToolbarHeight);
        }

        private RectangleF GetWorkspaceRailRect()
        {
            return new RectangleF(24f, WorkspaceTabsTop, ControllerChipWidth, WorkspaceTabHeight);
        }

        private RectangleF GetWorkspaceTabRect(int index)
        {
            RectangleF rail = GetWorkspaceRailRect();
            const float pad = 4f;
            const float gap = 4f;
            float width = (rail.Width - pad * 2f - gap) / 2f;
            return new RectangleF(rail.X + pad + index * (width + gap), rail.Y + pad, width, rail.Height - pad * 2f);
        }

        private RectangleF GetSelectedSwitchRect()
        {
            RectangleF bar = GetSelectedToolbarRect();
            return new RectangleF(bar.Right - 12f - 34f, bar.Y + (bar.Height - 20f) / 2f, 34f, 20f);
        }

        private RectangleF GetSelectedShowLabelRect()
        {
            RectangleF toggle = GetSelectedSwitchRect();
            return new RectangleF(toggle.X - 36f, toggle.Y - 3f, 32f, 26f);
        }

        private RectangleF GetSelectedCalibrateRect()
        {
            RectangleF bar = GetSelectedToolbarRect();
            return new RectangleF(bar.Right - 12f - 34f - 36f - 8f - 62f, bar.Y + 24f, 62f, 28f);
        }

        private RectangleF GetSelectedRenameRect()
        {
            RectangleF calibrate = GetSelectedCalibrateRect();
            return new RectangleF(calibrate.X - 6f - 62f, calibrate.Y, 62f, 28f);
        }

        private RectangleF GetColorRect(bool isBase)
        {
            return new RectangleF(isBase ? 24f : 235f, ColorCardsTop, 201f, 58f);
        }

        private RectangleF GetControllerRect(int index)
        {
            int column = index % ControllerChipColumns;
            int row = index / ControllerChipColumns;
            return new RectangleF(24f + column * (ControllerChipWidth + 10f),
                ControllerChipsTop + row * ControllerChipStride, ControllerChipWidth, ControllerChipHeight);
        }

        private RectangleF GetRenameRect()
        {
            return new RectangleF(DesignWidth - 24f - 92f, ControllersTitleTop - 3f, 92f, 24f);
        }

        private RectangleF GetControllerSwitchRect(int index)
        {
            RectangleF row = GetControllerRect(index);
            return new RectangleF(row.Right - 16f - 34f, row.Y + (row.Height - 20f) / 2f, 34f, 20f);
        }

        private RectangleF GetControllerRenameRect(int index)
        {
            RectangleF row = GetControllerRect(index);
            return new RectangleF(row.Right - 240f, row.Y + (row.Height - 24f) / 2f, 52f, 24f);
        }

        private RectangleF GetControllerCalibrateRect(int index)
        {
            RectangleF row = GetControllerRect(index);
            return new RectangleF(row.Right - 182f, row.Y + (row.Height - 24f) / 2f, 64f, 24f);
        }

        private RectangleF GetPositionTitleRect()
        {
            return new RectangleF(27f, PositionTitleTop, 180f, 18f);
        }

        private RectangleF GetSizeSliderRect()
        {
            return new RectangleF(268f, LayoutSecondRowTop, 124f, 34f);
        }

        private RectangleF GetOpacitySliderRect()
        {
            return new RectangleF(110f, OpacityRowTop, 282f, 34f);
        }

        private RectangleF GetTrailSliderRect()
        {
            return new RectangleF(110f, TrailRowTop, 282f, 34f);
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
                // The form paints and clips its own antialiased rounded card.
                // Disable DWM's second rounded outline so it cannot clip the
                // custom border and leave an extra arc at the four corners.
                int preference = 1;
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
            HudLayoutPreset layoutPreset, HudSize layoutSize,
            Color baseColor, Color pressedColor, int opacity = 100,
            TriggerDisplayMode triggerDisplay = TriggerDisplayMode.Percent,
            DpadShape dpadShape = DpadShape.Chevron,
            int stickTrailDurationMs = StickTrailHistory.DefaultDurationMs)
        {
            bool changed = _overlayVisible != overlayVisible ||
                           Math.Abs(_position.X - position.X) > 0.00001f ||
                           Math.Abs(_position.Y - position.Y) > 0.00001f ||
                           _connected != connected ||
                           _layoutPreset != layoutPreset ||
                           _layoutSize != layoutSize ||
                           _baseColor.ToArgb() != HudPalette.Opaque(baseColor).ToArgb() ||
                           _pressedColor.ToArgb() != HudPalette.Opaque(pressedColor).ToArgb() ||
                           _opacity != opacity || _triggerDisplay != triggerDisplay ||
                           _dpadShape != dpadShape ||
                           _trailDurationMs != Math.Max(0, Math.Min(StickTrailHistory.MaxDurationMs, stickTrailDurationMs));
            _overlayVisible = overlayVisible;
            _position = position;
            _connected = connected;
            _layoutPreset = layoutPreset;
            _layoutSize = layoutSize;
            _baseColor = HudPalette.Opaque(baseColor);
            _pressedColor = HudPalette.Opaque(pressedColor);
            _opacity = Math.Max(10, Math.Min(100, opacity));
            _triggerDisplay = triggerDisplay;
            _dpadShape = dpadShape;
            _trailDurationMs = Math.Max(0, Math.Min(StickTrailHistory.MaxDurationMs, stickTrailDurationMs));
            if (changed && IsHandleCreated)
            {
                Invalidate();
            }
        }

        public void UpdateConnection(bool connected)
        {
            UpdateConnection(connected ? Math.Max(1, _connectedCount) : 0);
        }

        public void UpdateConnection(int connectedCount)
        {
            if (_connected != (connectedCount > 0) || _connectedCount != connectedCount)
            {
                _connectedCount = Math.Max(0, connectedCount);
                _connected = _connectedCount > 0;
                if (IsHandleCreated)
                {
                    Invalidate();
                }
            }
        }

        public void UpdateControllers(ControllerViewState[] controllers, int selectedSlot)
        {
            int previousRows = ControllerRows;
            _controllers = controllers != null ? controllers : new ControllerViewState[0];
            bool found = false;
            for (int i = 0; i < _controllers.Length; i++)
            {
                if (_controllers[i].Slot == selectedSlot) { found = true; break; }
            }
            _selectedSlot = found ? selectedSlot : (_controllers.Length > 0 ? _controllers[0].Slot : -1);
            if (previousRows != ControllerRows)
            {
                ApplyPixelSizeAndCentre();
            }
            if (IsHandleCreated) Invalidate();
        }

        public void UpdateHudMarkers(HudMarkerState[] markers)
        {
            _hudMarkers = markers != null ? markers : new HudMarkerState[0];
            if (IsHandleCreated) Invalidate();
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

        public void UpdateLanguage(AppLanguage language)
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

        public void UpdatePreferences(bool shortcutsEnabled, UpdateCheckInterval updateInterval,
            bool updateChecking, DateTime? lastUpdateCheckUtc, string latestKnownVersion,
            UpdateCheckFailure updateFailure)
        {
            latestKnownVersion = latestKnownVersion ?? string.Empty;
            bool changed = _shortcutsEnabled != shortcutsEnabled ||
                           _updateInterval != updateInterval ||
                           _updateChecking != updateChecking ||
                           _updateLastCheckedUtc != lastUpdateCheckUtc ||
                           !string.Equals(_updateLatestVersion, latestKnownVersion, StringComparison.Ordinal) ||
                           _updateFailure != updateFailure;
            if (!changed) return;
            _shortcutsEnabled = shortcutsEnabled;
            _updateInterval = updateInterval;
            _updateChecking = updateChecking;
            _updateLastCheckedUtc = lastUpdateCheckUtc;
            _updateLatestVersion = latestKnownVersion;
            _updateFailure = updateFailure;
            if (IsHandleCreated) Invalidate();
        }

        private bool HasKnownNewerVersion()
        {
            return !string.IsNullOrEmpty(_updateLatestVersion) &&
                   UpdateChecker.IsNewerThanCurrent(_updateLatestVersion);
        }

        private string UpdateStatusText()
        {
            if (_updateChecking) return Loc.T("update.checking");
            if (HasKnownNewerVersion()) return Loc.F("update.status.available", _updateLatestVersion);
            if (_updateFailure != UpdateCheckFailure.None) return Loc.T("update.status.failed");
            if (_updateLastCheckedUtc.HasValue)
            {
                string checkedAt = _updateLastCheckedUtc.Value.ToLocalTime()
                    .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                return Loc.F("update.status.latest", checkedAt);
            }
            return Loc.T("update.status.notChecked");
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
            using (GraphicsPath shape = HudRenderer.RoundRect(0f, 0f, width, height, 18f * _scale))
            {
                Region oldRegion = Region;
                Region = new Region(shape);
                if (oldRegion != null) oldRegion.Dispose();
            }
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
                g.Clear(UiTheme.C(255,15,30,27));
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
                       full, UiTheme.C(255,21,35,32), UiTheme.C(255,10,18,19), 90f))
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
            if (_showPreferences)
            {
                DrawPreferencesPage(g);
                DrawPreferencesFooter(g);
                return;
            }
            DrawControllersSection(g);
            DrawSelectedControllerBar(g);
            DrawWorkspaceTabs(g);
            if (_workspacePage == 0)
            {
                DrawLayoutSection(g);
                DrawDpadShapeSection(g);
                DrawColorSection(g);
            }
            else
            {
                DrawScreenSection(g);
                DrawPositionSection(g);
            }
            DrawFooter(g);
        }

        private void DrawHeader(Graphics g)
        {
            if (_logo != null)
            {
                g.DrawImage(_logo, new RectangleF(24f, 15f, 38f, 38f));
            }
            DrawText(g, "PadHalo", FontBrand, Ink, new RectangleF(72f, 15f, 160f, 38f),
                StringAlignment.Near, StringAlignment.Center);

            string status;
            if (_connectedCount > 1) status = Loc.F("status.count", _connectedCount);
            else status = Loc.T(_connected ? "status.connected" : "status.waiting");
            Color dot = _connected ? Accent : WaitAmber;
            float statusRight = MinimizeRect.X - 12f;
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

            bool minimizeHover = _hover == HitMinimize;
            if (minimizeHover)
            {
                using (GraphicsPath minimizeBg = HudRenderer.RoundRect(MinimizeRect.X, MinimizeRect.Y,
                           MinimizeRect.Width, MinimizeRect.Height, 18f))
                using (SolidBrush fill = new SolidBrush(UiTheme.C(22,255,255,255)))
                {
                    g.FillPath(fill, minimizeBg);
                }
            }
            float mx = MinimizeRect.X + MinimizeRect.Width / 2f;
            float my = MinimizeRect.Y + MinimizeRect.Height / 2f;
            using (Pen minimizePen = new Pen(minimizeHover ? Ink : InkSoft, 1.6f))
            {
                minimizePen.StartCap = LineCap.Round;
                minimizePen.EndCap = LineCap.Round;
                g.DrawLine(minimizePen, mx - 5.3f, my + 1.8f, mx + 5.3f, my + 1.8f);
            }

            bool closeHover = _hover == HitClose;
            if (closeHover)
            {
                using (GraphicsPath closeBg = HudRenderer.RoundRect(CloseRect.X, CloseRect.Y, CloseRect.Width, CloseRect.Height, 18f))
                using (SolidBrush fill = new SolidBrush(UiTheme.C(22,255,255,255)))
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

            using (Pen divider = new Pen(UiTheme.C(25,208,233,224), 1f))
            {
                g.DrawLine(divider, 24f, 66f, DesignWidth - 24f, 66f);
            }
        }

        private void DrawLanguageSection(Graphics g)
        {
            DrawGlobeIcon(g, 27f, PrefLanguageTop + 7f, 18f, InkSoft);
            DrawText(g, Loc.T("section.language"), FontSection, InkSoft, new RectangleF(52f, PrefLanguageTop, 56f, LanguageHeight),
                StringAlignment.Near, StringAlignment.Center);
            for (int i = 0; i < Loc.Languages.Count; i++)
            {
                AppLanguage language = Loc.Languages[i];
                RectangleF rect = GetLanguageRect(i);
                bool selected = _language == language;
                bool hover = _hover == HitLanguageBase + i;
                DrawChoiceCell(g, rect, 9f, selected, hover, FontSmallChip);
                string label = FitText(g, language.NativeName, FontSmallChip, rect.Width - 12f);
                DrawText(g, label, FontSmallChip, selected ? Accent : (hover ? Ink : InkSoft), rect,
                    StringAlignment.Center, StringAlignment.Center);
            }
        }

        /// <summary>A small vector globe makes the language row recognizable without relying on text.</summary>
        private static void DrawGlobeIcon(Graphics g, float x, float y, float size, Color color)
        {
            float radius = size / 2f - 0.9f;
            float cx = x + size / 2f;
            float cy = y + size / 2f;
            using (Pen pen = new Pen(color, 1.25f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawEllipse(pen, cx - radius, cy - radius, radius * 2f, radius * 2f);
                g.DrawEllipse(pen, cx - radius * 0.48f, cy - radius, radius * 0.96f, radius * 2f);
                g.DrawLine(pen, cx - radius, cy, cx + radius, cy);
                g.DrawArc(pen, cx - radius * 0.86f, cy - radius * 0.84f,
                    radius * 1.72f, radius * 0.64f, 28f, 124f);
                g.DrawArc(pen, cx - radius * 0.86f, cy + radius * 0.2f,
                    radius * 1.72f, radius * 0.64f, 208f, 124f);
            }
        }

        private ControllerViewState GetSelectedController()
        {
            for (int i = 0; i < _controllers.Length; i++)
            {
                if (_controllers[i].Slot == _selectedSlot) return _controllers[i];
            }
            return null;
        }

        private void DrawControllersSection(Graphics g)
        {
            DrawText(g, Loc.T("controller.section"), FontSection, InkSoft,
                new RectangleF(27f, ControllersTitleTop, 210f, 18f), StringAlignment.Near, StringAlignment.Center);
            DrawText(g, Loc.T("controller.selectHint"), FontSmall, InkMuted,
                new RectangleF(DesignWidth - 24f - 210f, ControllersTitleTop, 210f, 18f),
                StringAlignment.Far, StringAlignment.Center);

            for (int i = 0; i < _controllers.Length; i++)
            {
                ControllerViewState view = _controllers[i];
                RectangleF rect = GetControllerRect(i);
                bool selected = view.Slot == _selectedSlot;
                bool hover = _hover == HitControllerBase + i;
                Color fillColor;
                Color edgeColor;
                if (selected)
                {
                    fillColor = Color.FromArgb(hover ? 38 : 25, Accent.R, Accent.G, Accent.B);
                    edgeColor = Color.FromArgb(view.Connected ? 170 : 96, Accent.R, Accent.G, Accent.B);
                }
                else if (!view.Connected)
                {
                    fillColor = hover ? UiTheme.C(188,25,36,34) : UiTheme.C(160,18,29,28);
                    edgeColor = hover ? UiTheme.C(72,150,172,164) : UiTheme.C(40,150,168,161);
                }
                else
                {
                    fillColor = hover ? UiTheme.C(230,31,49,45) : UiTheme.C(188,18,31,29);
                    edgeColor = hover ? UiTheme.C(102,178,208,199) : UiTheme.C(48,176,202,193);
                }
                using (GraphicsPath cell = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 11f))
                using (SolidBrush fill = new SolidBrush(fillColor))
                using (Pen edge = new Pen(edgeColor, selected ? 1.35f : 1f))
                {
                    g.FillPath(fill, cell);
                    g.DrawPath(edge, cell);
                }

                float dotX = rect.X + 16f;
                float dotY = rect.Y + rect.Height / 2f;
                Color dot = view.Connected ? Accent : UiTheme.C(255,106,130,123);
                using (SolidBrush halo = new SolidBrush(Color.FromArgb(view.Connected ? 30 : 14, dot.R, dot.G, dot.B)))
                using (SolidBrush solid = new SolidBrush(view.Connected ? Accent : UiTheme.C(255,104,126,120)))
                {
                    g.FillEllipse(halo, dotX - 7f, dotY - 7f, 14f, 14f);
                    g.FillEllipse(solid, dotX - 3.1f, dotY - 3.1f, 6.2f, 6.2f);
                }

                Color tagColor;
                if (!view.ShowHud) tagColor = UiTheme.C(255,88,114,108);
                else tagColor = view.Connected ? Accent : UiTheme.C(255,122,148,140);
                Color textColor;
                if (!view.Connected) textColor = selected ? InkSoft : InkMuted;
                else if (selected) textColor = Accent;
                else textColor = hover ? Ink : InkSoft;
                RectangleF tagRect = new RectangleF(rect.Right - 74f, rect.Y, 58f, rect.Height);
                DrawText(g, "HUD" + view.Order, FontMapLabel, tagColor, tagRect,
                    StringAlignment.Far, StringAlignment.Center);
                RectangleF nameRect = new RectangleF(rect.X + 30f, rect.Y, rect.Width - 30f - 86f, rect.Height);
                string displayName = FitText(g, view.DisplayName, FontSmallBold, nameRect.Width);
                DrawText(g, displayName, FontSmallBold, textColor, nameRect,
                    StringAlignment.Near, StringAlignment.Center);
            }
        }

        private int GetSelectedControllerIndex()
        {
            for (int i = 0; i < _controllers.Length; i++)
            {
                if (_controllers[i].Slot == _selectedSlot) return i;
            }
            return -1;
        }

        /// <summary>
        /// The master/detail boundary: controller cards above only choose a HUD;
        /// every control below this "editing HUDn" bar belongs to that HUD only.
        /// </summary>
        private void DrawSelectedControllerBar(Graphics g)
        {
            ControllerViewState selected = GetSelectedController();
            if (selected == null) return;
            int index = GetSelectedControllerIndex();
            RectangleF bar = GetSelectedToolbarRect();
            Color ink = OnAccentInk;
            Color soft = OnAccentSoft;

            // Primary surface: a filled, high-contrast card. Everything below
            // it is visibly a child of this selected HUD.
            using (GraphicsPath glow = HudRenderer.RoundRect(bar.X - 2f, bar.Y - 2f,
                       bar.Width + 4f, bar.Height + 4f, 18f))
            using (SolidBrush glowFill = new SolidBrush(Color.FromArgb(28, Accent.R, Accent.G, Accent.B)))
            {
                g.FillPath(glowFill, glow);
            }
            using (GraphicsPath path = HudRenderer.RoundRect(bar.X, bar.Y, bar.Width, bar.Height, 16f))
            using (SolidBrush fill = new SolidBrush(Accent))
            using (Pen edge = new Pen(AccentBright, 1.2f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }

            string badge = "HUD" + selected.Order;
            float badgeWidth = Math.Max(44f, g.MeasureString(badge, FontMapLabel).Width + 14f);
            RectangleF pill = new RectangleF(bar.X + 18f, bar.Y + 10f, badgeWidth, 21f);
            using (GraphicsPath pillPath = HudRenderer.RoundRect(pill.X, pill.Y, pill.Width, pill.Height, 10.5f))
            using (SolidBrush pillFill = new SolidBrush(Color.FromArgb(36, 0, 0, 0)))
            using (Pen pillEdge = new Pen(Color.FromArgb(108, ink.R, ink.G, ink.B), 1f))
            {
                g.FillPath(pillFill, pillPath);
                g.DrawPath(pillEdge, pillPath);
            }
            DrawText(g, badge, FontMapLabel, ink, pill, StringAlignment.Center, StringAlignment.Center);
            DrawText(g, Loc.T("controller.current"), FontSmallBold, soft,
                new RectangleF(pill.Right + 8f, pill.Y - 1f, 104f, 23f),
                StringAlignment.Near, StringAlignment.Center);

            RectangleF renameRect = GetSelectedRenameRect();
            float nameWidth = Math.Max(60f, renameRect.X - bar.X - 26f);
            string name = FitText(g, selected.DisplayName, FontHero, nameWidth);
            DrawText(g, name, FontHero, selected.Connected ? ink : soft,
                new RectangleF(bar.X + 18f, bar.Y + 31f, nameWidth + 4f, 34f),
                StringAlignment.Near, StringAlignment.Center);

            DrawHeroActionButton(g, renameRect, Loc.T("controller.rename"),
                index >= 0 && _hover == HitRenameControllerBase + index, false);
            DrawHeroActionButton(g, GetSelectedCalibrateRect(), Loc.T("cal.calibrate"),
                index >= 0 && _hover == HitCalibrateControllerBase + index, true);

            RectangleF sw = GetSelectedSwitchRect();
            bool switchHover = index >= 0 && _hover == HitControllerToggleBase + index;
            DrawText(g, Loc.T("controller.showLabel"), FontTiny, switchHover ? ink : soft,
                GetSelectedShowLabelRect(), StringAlignment.Far, StringAlignment.Center);
            bool on = selected.ShowHud;
            using (GraphicsPath track = HudRenderer.RoundRect(sw.X, sw.Y, sw.Width, sw.Height, 10f))
            using (SolidBrush trackFill = new SolidBrush(on
                       ? Color.FromArgb(selected.Connected ? (switchHover ? 255 : 238) : 160, ink.R, ink.G, ink.B)
                       : Color.FromArgb(switchHover ? 78 : 48, 0, 0, 0)))
            {
                g.FillPath(trackFill, track);
            }
            if (!on)
            {
                using (GraphicsPath outline = HudRenderer.RoundRect(sw.X + 0.5f, sw.Y + 0.5f,
                           sw.Width - 1f, sw.Height - 1f, 9.5f))
                using (Pen edge = new Pen(Color.FromArgb(96, ink.R, ink.G, ink.B), 1f))
                {
                    g.DrawPath(edge, outline);
                }
            }
            float swKnobX = on ? sw.X + sw.Width - 10f : sw.X + 10f;
            using (SolidBrush knob = new SolidBrush(on ? Accent : Color.FromArgb(228, ink.R, ink.G, ink.B)))
            {
                g.FillEllipse(knob, swKnobX - 7f, sw.Y + sw.Height / 2f - 7f, 14f, 14f);
            }
        }

        private static void DrawHeroActionButton(Graphics g, RectangleF rect, string text, bool hover, bool primary)
        {
            Color ink = OnAccentInk;
            using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 9f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(hover ? 66 : (primary ? 44 : 26), 0, 0, 0)))
            using (Pen edge = new Pen(Color.FromArgb(hover ? 180 : (primary ? 125 : 72), ink.R, ink.G, ink.B), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            DrawText(g, text, FontTiny, hover ? ink : Color.FromArgb(235, ink.R, ink.G, ink.B), rect,
                StringAlignment.Center, StringAlignment.Center);
        }

        /// <summary>Category navigation belongs to the selected HUD, below its primary card.</summary>
        private void DrawWorkspaceTabs(Graphics g)
        {
            RectangleF rail = GetWorkspaceRailRect();
            using (GraphicsPath railPath = HudRenderer.RoundRect(rail.X, rail.Y, rail.Width, rail.Height, 12f))
            using (SolidBrush railFill = new SolidBrush(Color.FromArgb(32, Accent.R, Accent.G, Accent.B)))
            using (Pen railEdge = new Pen(Color.FromArgb(62, Accent.R, Accent.G, Accent.B), 1f))
            {
                g.FillPath(railFill, railPath);
                g.DrawPath(railEdge, railPath);
            }
            string[] keys = { "workspace.appearance", "workspace.placement" };
            for (int i = 0; i < 2; i++)
            {
                RectangleF tab = GetWorkspaceTabRect(i);
                bool selected = _workspacePage == i;
                bool hover = _hover == HitWorkspaceBase + i;
                if (selected)
                {
                    using (GraphicsPath path = HudRenderer.RoundRect(tab.X, tab.Y, tab.Width, tab.Height, 9f))
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(UiTheme.IsLight ? 30 : 38,
                               Accent.R, Accent.G, Accent.B)))
                    using (Pen edge = new Pen(Accent, 1.2f))
                    {
                        g.FillPath(fill, path);
                        g.DrawPath(edge, path);
                    }
                }
                else if (hover)
                {
                    using (GraphicsPath path = HudRenderer.RoundRect(tab.X, tab.Y, tab.Width, tab.Height, 9f))
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(32, Accent.R, Accent.G, Accent.B)))
                    {
                        g.FillPath(fill, path);
                    }
                }
                Color text = selected ? Accent : (hover ? Ink : InkSoft);
                DrawText(g, Loc.T(keys[i]), FontSmallChip, text, tab,
                    StringAlignment.Center, StringAlignment.Center);
            }
        }

        private static void DrawControllerRowButton(Graphics g, RectangleF rect, string text, bool hover, bool primary)
        {
            using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 8f))
            using (SolidBrush fill = new SolidBrush(primary
                       ? Color.FromArgb(hover ? 72 : 34, Accent.R, Accent.G, Accent.B)
                       : Color.FromArgb(hover ? 54 : 20, Accent.R, Accent.G, Accent.B)))
            using (Pen edge = new Pen(Color.FromArgb(hover ? 228 : (primary ? 150 : 82), Accent.R, Accent.G, Accent.B), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            DrawText(g, text, FontTiny, hover || primary ? Accent : InkSoft, rect,
                StringAlignment.Center, StringAlignment.Center);
        }

        private void DrawScreenSection(Graphics g)
        {
            DrawText(g, Loc.T("section.screens"), FontSection, InkSoft, new RectangleF(27f, ScreensTitleTop, 200f, 18f),
                StringAlignment.Near, StringAlignment.Center);
            ControllerViewState selected = GetSelectedController();
            for (int i = 0; i < _displays.Length; i++)
            {
                DisplayInfo display = _displays[i];
                RectangleF rect = GetScreenChipRect(i);
                bool on = selected != null && Array.IndexOf(selected.EnabledScreens, display.DeviceName) >= 0;
                bool hover = _hover == HitScreenBase + i;
                Color fillColor = on
                    ? Color.FromArgb(hover ? 58 : 40, Accent.R, Accent.G, Accent.B)
                    : (hover ? UiTheme.C(230,31,49,45) : UiTheme.C(188,18,31,29));
                Color edgeColor = on
                    ? Color.FromArgb(218, Accent.R, Accent.G, Accent.B)
                    : (hover ? UiTheme.C(92,178,208,199) : UiTheme.C(43,180,207,198));
                using (GraphicsPath cell = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 11f))
                using (SolidBrush fill = new SolidBrush(fillColor))
                using (Pen edge = new Pen(edgeColor, on ? 1.35f : 1f))
                {
                    g.FillPath(fill, cell);
                    g.DrawPath(edge, cell);
                }
                DrawText(g, display.Label, FontSmallChip, on ? Accent : (hover ? Ink : InkSoft),
                    new RectangleF(rect.X + 14f, rect.Y, rect.Width - 56f, rect.Height),
                    StringAlignment.Near, StringAlignment.Center);

                const float trackWidth = 30f;
                const float trackHeight = 18f;
                float trackX = rect.Right - 11f - trackWidth;
                float trackY = rect.Y + (rect.Height - trackHeight) / 2f;
                using (GraphicsPath track = HudRenderer.RoundRect(trackX, trackY, trackWidth, trackHeight, 9f))
                using (SolidBrush trackFill = new SolidBrush(on
                           ? (hover ? AccentBright : Accent)
                           : (hover ? UiTheme.C(255,72,92,86) : UiTheme.C(255,48,66,61))))
                {
                    g.FillPath(trackFill, track);
                }
                if (!on)
                {
                    using (GraphicsPath track = HudRenderer.RoundRect(trackX + 0.5f, trackY + 0.5f,
                               trackWidth - 1f, trackHeight - 1f, 8.5f))
                    using (Pen trackEdge = new Pen(UiTheme.C(76,160,190,180), 1f))
                    {
                        g.DrawPath(trackEdge, track);
                    }
                }
                float knobX = on ? trackX + trackWidth - 9f : trackX + 9f;
                using (SolidBrush knob = new SolidBrush(on ? UiTheme.C(255,10,26,22) : UiTheme.C(255,183,203,196)))
                {
                    g.FillEllipse(knob, knobX - 6.5f, trackY + trackHeight / 2f - 6.5f, 13f, 13f);
                }
            }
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
                fillColor = hover ? UiTheme.C(230,31,49,45) : UiTheme.C(188,18,31,29);
                borderColor = hover ? UiTheme.C(92,178,208,199) : UiTheme.C(43,180,207,198);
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
                : (hover ? UiTheme.C(255,71,91,85) : UiTheme.C(255,50,67,62));
            using (GraphicsPath pill = HudRenderer.RoundRect(trackX, trackY, trackWidth, trackHeight, 13f))
            using (SolidBrush fill = new SolidBrush(track))
            {
                g.FillPath(fill, pill);
            }
            if (!on)
            {
                using (GraphicsPath pill = HudRenderer.RoundRect(trackX + 0.5f, trackY + 0.5f, trackWidth - 1f, trackHeight - 1f, 12.5f))
                using (Pen edge = new Pen(UiTheme.C(75,160,190,180), 1f))
                {
                    g.DrawPath(edge, pill);
                }
            }
            float knobX = on ? trackX + trackWidth - 13f : trackX + 13f;
            using (SolidBrush knob = new SolidBrush(on ? UiTheme.C(255,10,26,22) : UiTheme.C(255,189,207,200)))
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
            HudSize[] sizeSteps = HudGeometry.SizeSteps;
            int sizeIndex = Array.IndexOf(sizeSteps, _layoutSize);
            if (sizeIndex < 0) sizeIndex = 1;
            RectangleF sizeSlider = GetSizeSliderRect();
            DrawSlider(g, sizeSlider, sizeIndex, sizeSteps.Length, _hover == HitSizeSlider || _draggingSize);
            DrawText(g, HudGeometry.SizePercent(_layoutSize) + "%", FontSmallChip, Accent,
                new RectangleF(394f, LayoutSecondRowTop, 42f, 34f), StringAlignment.Far, StringAlignment.Center);
        }

        private void DrawColorSection(Graphics g)
        {
            string heading = Loc.T("section.colors");
            ControllerViewState selected = GetSelectedController();
            if (selected != null) heading += " · HUD" + selected.Order;
            DrawText(g, heading, FontSection, InkSoft, new RectangleF(27f, ColorTitleTop, 200f, 18f),
                StringAlignment.Near, StringAlignment.Center);
            DrawColorCard(g, GetColorRect(true), true, _baseColor, Loc.T("colors.one"), Loc.T("colors.base"));
            DrawColorCard(g, GetColorRect(false), false, _pressedColor, Loc.T("colors.two"), Loc.T("colors.pressed"));

            DrawText(g, Loc.T("layout.opacity"), FontSection, InkSoft,
                new RectangleF(27f, OpacityRowTop, 78f, 34f), StringAlignment.Near, StringAlignment.Center);
            int opacityIndex = Math.Max(0, Math.Min(18, (_opacity - 10 + 2) / 5));
            DrawSlider(g, GetOpacitySliderRect(), opacityIndex, 19,
                _hover == HitOpacitySlider || _draggingOpacity);
            DrawText(g, _opacity + "%", FontSmallChip, Accent,
                new RectangleF(394f, OpacityRowTop, 42f, 34f), StringAlignment.Far, StringAlignment.Center);

            DrawText(g, Loc.T("trail.label"), FontSection, InkSoft,
                new RectangleF(27f, TrailRowTop, 82f, 34f), StringAlignment.Near, StringAlignment.Center);
            int trailIndex = Math.Max(0, Math.Min(StickTrailHistory.MaxDurationMs / StickTrailHistory.StepMs,
                _trailDurationMs / StickTrailHistory.StepMs));
            DrawSlider(g, GetTrailSliderRect(), trailIndex, StickTrailHistory.MaxDurationMs / StickTrailHistory.StepMs + 1,
                _hover == HitTrailSlider || _draggingTrail);
            string trailValue = _trailDurationMs <= 0
                ? Loc.T("trail.off")
                : (_trailDurationMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + Loc.T("trail.unit");
            DrawText(g, trailValue, FontSmallChip, _trailDurationMs > 0 ? Accent : InkMuted,
                new RectangleF(390f, TrailRowTop, 46f, 34f), StringAlignment.Far, StringAlignment.Center);

        }

        private void DrawDpadShapeSection(Graphics g)
        {
            DrawText(g, Loc.T("section.dpad"), FontSection, InkSoft,
                new RectangleF(27f, DpadShapeRowTop, 78f, 34f), StringAlignment.Near, StringAlignment.Center);
            string[] shapes = { "dpad.chevron", "dpad.pentagon", "dpad.keycap" };
            for (int i = 0; i < 3; i++)
            {
                RectangleF rect = GetDpadShapeRect(i);
                bool selected = _dpadShape == (DpadShape)i;
                bool hover = _hover == HitDpadShapeBase + i;
                DrawChoiceCell(g, rect, 9f, selected, hover, FontSmallChip);
                DrawText(g, Loc.T(shapes[i]), FontSmallChip,
                    selected ? Accent : (hover ? Ink : InkSoft), rect, StringAlignment.Center, StringAlignment.Center);
            }
        }

        private static void DrawSlider(Graphics g, RectangleF rect, int stepIndex, int stepCount, bool hover)
        {
            const float trackInset = 9f;
            float trackX = rect.X + trackInset;
            float trackRight = rect.Right - trackInset;
            float trackWidth = Math.Max(1f, trackRight - trackX);
            float centerY = rect.Y + rect.Height / 2f;
            using (GraphicsPath track = HudRenderer.RoundRect(trackX, centerY - 2.5f, trackWidth, 5f, 2.5f))
            using (SolidBrush fill = new SolidBrush(UiTheme.C(255,48,70,65)))
            {
                g.FillPath(fill, track);
            }
            float fraction = stepCount > 1 ? (float)stepIndex / (stepCount - 1) : 0f;
            float thumbX = trackX + trackWidth * fraction;
            if (thumbX > trackX + 1f)
            {
                using (Pen active = new Pen(Accent, 3.2f))
                {
                    active.StartCap = LineCap.Round;
                    active.EndCap = LineCap.Round;
                    g.DrawLine(active, trackX, centerY, thumbX, centerY);
                }
            }
            for (int i = 0; i < stepCount; i++)
            {
                float px = trackX + trackWidth * i / (stepCount - 1);
                bool activeTick = i <= stepIndex;
                using (SolidBrush tick = new SolidBrush(activeTick
                           ? UiTheme.C(255,15,34,29)
                           : UiTheme.C(255,112,143,135)))
                {
                    g.FillEllipse(tick, px - 1.15f, centerY - 1.15f, 2.3f, 2.3f);
                }
            }
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(hover ? 60 : 26, Accent.R, Accent.G, Accent.B)))
            using (SolidBrush knob = new SolidBrush(hover ? AccentBright : Accent))
            using (SolidBrush center = new SolidBrush(UiTheme.C(255,10,26,22)))
            {
                g.FillEllipse(halo, thumbX - 10f, centerY - 10f, 20f, 20f);
                g.FillEllipse(knob, thumbX - 7f, centerY - 7f, 14f, 14f);
                g.FillEllipse(center, thumbX - 2.3f, centerY - 2.3f, 4.6f, 4.6f);
            }
        }

        private void DrawColorCard(Graphics g, RectangleF rect, bool isBase, Color color,
            string title, string role)
        {
            int hit = isBase ? HitBaseColor : HitPressedColor;
            bool hover = _hover == hit;
            using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 13f))
            using (SolidBrush fill = new SolidBrush(hover ? UiTheme.C(235,24,41,37) : UiTheme.C(210,19,34,31)))
            using (Pen edge = new Pen(hover ? Color.FromArgb(180, Accent.R, Accent.G, Accent.B) : UiTheme.C(47,165,200,190), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }

            RectangleF swatch = new RectangleF(rect.X + 13f, rect.Y + 12f, 34f, 34f);
            using (GraphicsPath swatchPath = HudRenderer.RoundRect(swatch.X, swatch.Y, swatch.Width, swatch.Height, 9f))
            using (SolidBrush swatchFill = new SolidBrush(color))
            using (Pen swatchEdge = new Pen(UiTheme.C(170,255,255,255), 1.1f))
            {
                g.FillPath(swatchFill, swatchPath);
                g.DrawPath(swatchEdge, swatchPath);
            }
            using (Pen shine = new Pen(UiTheme.C(46,255,255,255), 1f))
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
                       UiTheme.C(255,9,19,19), UiTheme.C(255,6,13,15), 90f))
            using (Pen mapEdge = new Pen(UiTheme.C(54,163,203,192), 1f))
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
                           ? UiTheme.C(255,17,37,34)
                           : (hoverDisplay ? UiTheme.C(255,19,33,31) : UiTheme.C(255,10,23,23))))
                using (Pen screenEdge = new Pen(selected
                           ? Color.FromArgb(205, Accent.R, Accent.G, Accent.B)
                           : (hoverDisplay ? UiTheme.C(130,178,208,199) : UiTheme.C(65,155,194,184)),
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
                        using (Pen thirds = new Pen(UiTheme.C(30,210,235,225), 1f))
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

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < _hudMarkers.Length; i++)
                {
                    HudMarkerState state = _hudMarkers[i];
                    bool selected = state.Slot == _selectedSlot;
                    if ((pass == 0 && selected) || (pass == 1 && !selected)) continue;
                    RectangleF marker = (_draggingMap && _dragMarkerIndex == i && _dragMarkerRect.Width > 0f)
                        ? _dragMarkerRect : GetMarkerRect(state);
                    if (marker.Width <= 0f || marker.Height <= 0f) continue;
                    bool dragging = _draggingMap && _dragMarkerIndex == i;
                    bool hot = _hover == HitHudBase + i || dragging;
                    using (GraphicsPath markerPath = HudRenderer.RoundRect(marker.X, marker.Y, marker.Width, marker.Height, 6f))
                    using (SolidBrush markerFill = new SolidBrush(Color.FromArgb(
                               dragging ? 78 : (hot ? 58 : (selected ? 38 : 26)), Accent.R, Accent.G, Accent.B)))
                    using (Pen markerEdge = new Pen(hot || selected ? AccentBright : Color.FromArgb(194, Accent.R, Accent.G, Accent.B),
                               hot ? 1.6f : (selected ? 1.4f : 1.05f)))
                    {
                        g.FillPath(markerFill, markerPath);
                        g.DrawPath(markerEdge, markerPath);
                    }
                    DrawText(g, state.Label, FontSmallBold, hot || selected ? Ink : Accent, marker,
                        StringAlignment.Center, StringAlignment.Center);
                }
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
                    using (SolidBrush labelFill = new SolidBrush(UiTheme.C(232,7,18,18)))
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

        private void DrawTriggerDisplaySection(Graphics g)
        {
            DrawText(g, Loc.T("trigger.display"), FontSection, InkSoft,
                new RectangleF(27f, TriggerModeRowTop, 108f, 32f), StringAlignment.Near, StringAlignment.Center);
            for (int i = 0; i < 2; i++)
            {
                RectangleF rect = GetTriggerModeRect(i);
                bool selected = (int)_triggerDisplay == i;
                bool hover = _hover == HitTriggerDisplayBase + i;
                DrawChoiceCell(g, rect, 9f, selected, hover, FontSmallChip);
                DrawText(g, Loc.T(i == 0 ? "trigger.percent" : "trigger.raw"), FontSmallChip,
                    selected ? Accent : (hover ? Ink : InkSoft), rect, StringAlignment.Center, StringAlignment.Center);
            }
        }

        private void DrawFooter(Graphics g)
        {
            DrawNavPill(g, Loc.T("footer.settings"), HitFooterSettings, true);
            DrawExitLabel(g);
        }

        private void DrawPreferencesFooter(Graphics g)
        {
            DrawNavPill(g, Loc.T("footer.back"), HitBackToMain, false);
            DrawExitLabel(g);
        }

        private void DrawNavPill(Graphics g, string text, int hit, bool globe)
        {
            RectangleF current = GetFooterSettingsRect();
            bool hover = _hover == hit;
            bool pressed = _pressed == hit;
            using (GraphicsPath active = HudRenderer.RoundRect(current.X, current.Y, current.Width, current.Height, 10f))
            using (SolidBrush activeFill = new SolidBrush(Color.FromArgb(pressed ? 86 : (hover ? 62 : 28),
                       Accent.R, Accent.G, Accent.B)))
            {
                g.FillPath(activeFill, active);
            }
            Color ink = hover || pressed ? AccentBright : Accent;
            if (globe)
            {
                float textWidth = g.MeasureString(text, FontSmallBold).Width;
                float contentWidth = 14f + 5f + textWidth;
                float startX = current.X + (current.Width - contentWidth) / 2f;
                DrawGlobeIcon(g, startX, current.Y + (current.Height - 14f) / 2f, 14f, ink);
                DrawText(g, text, FontSmallBold, ink,
                    new RectangleF(startX + 19f, current.Y, textWidth + 4f, current.Height),
                    StringAlignment.Near, StringAlignment.Center);
            }
            else
            {
                DrawText(g, text, FontSmallBold, ink, current,
                    StringAlignment.Center, StringAlignment.Center);
            }
        }

        private void DrawExitLabel(Graphics g)
        {
            RectangleF exitRect = GetExitRect();
            bool exitHover = _hover == HitExit;
            DrawText(g, Loc.T("action.exit"), FontTiny, exitHover ? Danger : InkMuted, exitRect,
                StringAlignment.Far, StringAlignment.Center);
        }

        private void DrawPreferencesPage(Graphics g)
        {
            DrawText(g, Loc.T("prefs.title"), FontBody, Ink,
                new RectangleF(27f, 82f, DesignWidth - 54f, 28f), StringAlignment.Near, StringAlignment.Center);
            DrawTriggerDisplaySection(g);
            DrawText(g, Loc.T("theme.label"), FontSection, InkSoft,
                new RectangleF(24f, PrefThemeTop, 74f, 32f), StringAlignment.Near, StringAlignment.Center);
            string[] themeKeys = { "theme.default", "theme.dark", "theme.light", "theme.system" };
            for (int i = 0; i < 4; i++)
            {
                RectangleF rect = GetThemeRect(i);
                bool selected = _themeMode == (UiThemeMode)i;
                bool hover = _hover == HitThemeBase + i;
                DrawChoiceCell(g, rect, 9f, selected, hover, FontSmallChip);
                DrawText(g, Loc.T(themeKeys[i]), FontSmallChip,
                    selected ? Accent : (hover ? Ink : InkSoft), rect, StringAlignment.Center, StringAlignment.Center);
            }
            DrawLanguageSection(g);
            DrawShortcutSettingsCard(g);
            DrawUpdateSection(g);
            using (Pen divider = new Pen(Color.FromArgb(25, Accent.R, Accent.G, Accent.B), 1f))
            {
                g.DrawLine(divider, 24f, PrefDividerTop, DesignWidth - 24f, PrefDividerTop);
            }

            RectangleF github = GetGitHubRect();
            bool githubHover = _hover == HitGitHub;
            using (GraphicsPath path = HudRenderer.RoundRect(github.X, github.Y, github.Width, github.Height, 12f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(githubHover ? 44 : 20, Accent.R, Accent.G, Accent.B)))
            using (Pen edge = new Pen(Color.FromArgb(githubHover ? 165 : 72, Accent.R, Accent.G, Accent.B), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            DrawText(g, Loc.T("footer.github"), FontSmallBold, githubHover ? AccentBright : Accent,
                new RectangleF(github.X + 16f, github.Y, 102f, github.Height), StringAlignment.Near, StringAlignment.Center);
            DrawText(g, "github.com/syeet5/PadHalo", FontSmall, InkSoft,
                new RectangleF(github.X + 124f, github.Y, github.Width - 140f, github.Height),
                StringAlignment.Far, StringAlignment.Center);

            RectangleF license = GetLicenseRect();
            bool licenseHover = _hover == HitLicense;
            using (GraphicsPath path = HudRenderer.RoundRect(license.X, license.Y, license.Width, license.Height, 12f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(licenseHover ? 40 : 18, Accent.R, Accent.G, Accent.B)))
            using (Pen edge = new Pen(Color.FromArgb(licenseHover ? 150 : 62, Accent.R, Accent.G, Accent.B), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            DrawText(g, Loc.T("footer.license"), FontSmallBold, licenseHover ? AccentBright : Accent,
                new RectangleF(license.X + 16f, license.Y + 6f, license.Width - 32f, 24f),
                StringAlignment.Near, StringAlignment.Center);
            DrawText(g, FitText(g, Loc.T("prefs.licenseHint"), FontSmall, license.Width - 32f), FontSmall, InkSoft,
                new RectangleF(license.X + 16f, license.Y + 29f, license.Width - 32f, 24f),
                StringAlignment.Near, StringAlignment.Center);

            DrawActionButton(g, GetLogActionRect(), Loc.T("prefs.openLog"), Accent,
                _hover == HitOpenLog, _pressed == HitOpenLog);
            DrawActionButton(g, GetUninstallActionRect(), Loc.T("prefs.uninstall"), Danger,
                _hover == HitUninstall, _pressed == HitUninstall);
        }

        private void DrawShortcutSettingsCard(Graphics g)
        {
            RectangleF rect = GetShortcutsRect();
            bool hover = _hover == HitShortcuts;
            using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 12f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(hover ? 44 : 20, Accent.R, Accent.G, Accent.B)))
            using (Pen edge = new Pen(Color.FromArgb(hover ? 165 : 72, Accent.R, Accent.G, Accent.B), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            Color keyColor = _shortcutsEnabled ? Accent : InkMuted;
            DrawKeyboardIcon(g, rect.X + 16f, rect.Y + 17f, 18f, keyColor);
            DrawText(g, Loc.T("prefs.shortcuts"), FontSmallBold,
                _shortcutsEnabled ? (hover ? AccentBright : Accent) : InkSoft,
                new RectangleF(rect.X + 44f, rect.Y + 3f, rect.Width - 130f, 24f),
                StringAlignment.Near, StringAlignment.Center);
            string hint = Loc.T(_shortcutsEnabled ? "prefs.shortcutsHint" : "prefs.shortcutsOff") + "  ›";
            float hintWidth = rect.Width - 44f - 84f;
            DrawText(g, FitText(g, hint, FontSmall, hintWidth), FontSmall, _shortcutsEnabled ? InkSoft : InkMuted,
                new RectangleF(rect.X + 44f, rect.Y + 24f, hintWidth, 22f),
                StringAlignment.Near, StringAlignment.Center);
            DrawSwitch(g, rect.Y + rect.Height / 2f, _shortcutsEnabled, _hover == HitShortcutsToggle);
        }

        private void DrawUpdateSection(Graphics g)
        {
            RectangleF card = GetUpdateRect();
            using (GraphicsPath path = HudRenderer.RoundRect(card.X, card.Y, card.Width, card.Height, 12f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(20, Accent.R, Accent.G, Accent.B)))
            using (Pen edge = new Pen(Color.FromArgb(72, Accent.R, Accent.G, Accent.B), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            DrawText(g, Loc.T("update.title"), FontSmallBold, Accent,
                new RectangleF(card.X + 16f, card.Y + 8f, card.Width - 162f, 28f),
                StringAlignment.Near, StringAlignment.Center);
            string checkLabel = Loc.T(_updateChecking ? "update.checking" : "update.check");
            DrawActionButton(g, GetUpdateCheckRect(), checkLabel, Accent,
                _hover == HitUpdateCheck, _pressed == HitUpdateCheck);

            string summary = Loc.F("update.versionAndSource", UpdateChecker.CurrentVersionText);
            DrawText(g, FitText(g, summary, FontSmall, card.Width - 32f), FontSmall, InkSoft,
                new RectangleF(card.X + 16f, card.Y + 34f, card.Width - 32f, 18f),
                StringAlignment.Near, StringAlignment.Center);
            DrawText(g, Loc.T("update.auto"), FontSmall, InkSoft,
                new RectangleF(card.X + 16f, card.Y + 56f, card.Width - 32f, 18f),
                StringAlignment.Near, StringAlignment.Center);

            for (int i = 0; i < 4; i++)
            {
                RectangleF rect = GetUpdateIntervalRect(i);
                bool selected = (int)_updateInterval == i;
                bool hover = _hover == HitUpdateIntervalBase + i;
                DrawChoiceCell(g, rect, 9f, selected, hover, FontSmallChip);
                string key = i == 0 ? "update.interval.never" :
                    i == 1 ? "update.interval.launch" :
                    i == 2 ? "update.interval.weekly" : "update.interval.monthly";
                string label = FitText(g, Loc.T(key), FontSmallChip, rect.Width - 8f);
                DrawText(g, label, FontSmallChip, selected ? Accent : (hover ? Ink : InkSoft), rect,
                    StringAlignment.Center, StringAlignment.Center);
            }

            Color statusColor = HasKnownNewerVersion() ? Accent : (_updateFailure != UpdateCheckFailure.None ? WaitAmber : InkSoft);
            string status = UpdateStatusText();
            DrawText(g, FitText(g, status, FontSmall, card.Width - 32f), FontSmall, statusColor,
                new RectangleF(card.X + 16f, card.Y + 114f, card.Width - 32f, 20f),
                StringAlignment.Near, StringAlignment.Center);
        }

        private static void DrawKeyboardIcon(Graphics g, float x, float y, float size, Color color)
        {
            using (Pen pen = new Pen(color, 1.25f))
            using (GraphicsPath body = HudRenderer.RoundRect(x + 0.5f, y + 3f, size - 1f, size - 6f, 2.6f))
            {
                g.DrawPath(pen, body);
                using (SolidBrush key = new SolidBrush(color))
                {
                    for (int row = 0; row < 2; row++)
                    {
                        for (int column = 0; column < 4; column++)
                        {
                            g.FillRectangle(key, x + 4f + column * 3f, y + 6f + row * 2.8f, 1.4f, 1.4f);
                        }
                    }
                    g.FillRectangle(key, x + 5f, y + 12.4f, size - 10f, 1.3f);
                }
            }
        }

        private static void DrawActionButton(Graphics g, RectangleF rect, string text, Color color,
            bool hover, bool pressed)
        {
            using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, 12f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(pressed ? 68 : (hover ? 44 : 16),
                       color.R, color.G, color.B)))
            using (Pen edge = new Pen(Color.FromArgb(hover || pressed ? 175 : 70, color.R, color.G, color.B), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            DrawText(g, text, FontSmallBold, hover || pressed ? color : (color == Danger ? Danger : Accent),
                rect, StringAlignment.Center, StringAlignment.Center);
        }

        public void ShowMainPage()
        {
            if (_showPreferences) ShowPreferences(false);
        }

        private void ShowPreferences(bool show)
        {
            if (_showPreferences == show) return;
            _showPreferences = show;
            _hover = HitNone;
            _pressed = HitNone;
            _draggingWindow = false;
            _draggingMap = false;
            _draggingSize = false;
            _draggingOpacity = false;
            Capture = false;
            Cursor = Cursors.Default;
            BackColor = UiTheme.BackColor;
            ApplyPixelSizeAndCentre();
            Invalidate();
        }

        private static void DrawCard(Graphics g, RectangleF rect, float radius, bool hover)
        {
            using (GraphicsPath path = HudRenderer.RoundRect(rect.X, rect.Y, rect.Width, rect.Height, radius))
            using (SolidBrush fill = new SolidBrush(hover ? UiTheme.C(234,23,40,36) : UiTheme.C(215,19,34,31)))
            using (Pen edge = new Pen(hover ? UiTheme.C(91,165,217,202) : UiTheme.C(47,165,200,190), 1f))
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

        private static string FitText(Graphics g, string text, Font font, float maxWidth)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (g.MeasureString(text, font).Width <= maxWidth) return text;
            string fitted = text;
            while (fitted.Length > 1 && g.MeasureString(fitted + "…", font).Width > maxWidth)
            {
                fitted = fitted.Substring(0, fitted.Length - 1);
            }
            return fitted + "…";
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

        private RectangleF GetMarkerRect(HudMarkerState state)
        {
            DisplayInfo display = state == null ? null : DisplayCatalog.Find(_displays, state.ScreenDeviceName);
            if (display == null) display = GetActiveDisplay();
            if (display == null || state == null) return RectangleF.Empty;
            RectangleF area = GetDisplayWorkRect(display);
            if (area.Width <= 0f || area.Height <= 0f) return RectangleF.Empty;
            float dpiScale = display.Dpi > 0 ? display.Dpi / 96f : _dpiScale;
            float sizeFactor = HudGeometry.SizeFactor(state.Size);
            float hudWidth = HudGeometry.DesignWidth * dpiScale * sizeFactor;
            float hudHeight = HudGeometry.DesignHeight * dpiScale * sizeFactor;
            float markerWidth = area.Width * hudWidth / display.WorkingArea.Width;
            float markerHeight = area.Height * hudHeight / display.WorkingArea.Height;
            markerWidth = Math.Min(markerWidth, area.Width);
            markerHeight = Math.Min(markerHeight, area.Height);
            float availableX = Math.Max(0f, area.Width - markerWidth);
            float availableY = Math.Max(0f, area.Height - markerHeight);
            return new RectangleF(area.X + availableX * state.Position.X, area.Y + availableY * state.Position.Y,
                markerWidth, markerHeight);
        }

        private int FindMarkerIndex(int slot, string screenDeviceName)
        {
            for (int i = 0; i < _hudMarkers.Length; i++)
            {
                if (_hudMarkers[i].Slot == slot &&
                    string.Equals(_hudMarkers[i].ScreenDeviceName, screenDeviceName, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private int GetSelectedMarkerIndexForDisplay(DisplayInfo display)
        {
            return display == null ? -1 : FindMarkerIndex(_selectedSlot, display.DeviceName);
        }

        private int FindMarkerAt(PointF logical)
        {
            for (int i = _hudMarkers.Length - 1; i >= 0; i--)
            {
                RectangleF rect = GetMarkerRect(_hudMarkers[i]);
                if (rect.Width > 0f && rect.Height > 0f && rect.Contains(logical)) return i;
            }
            return -1;
        }

        private HudMarkerState FindMarkerBySlot(int slot)
        {
            for (int i = 0; i < _hudMarkers.Length; i++)
            {
                if (_hudMarkers[i].Slot == slot) return _hudMarkers[i];
            }
            return null;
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
            if (_dragMarkerIndex < 0 || _dragMarkerIndex >= _hudMarkers.Length) return;
            HudMarkerState markerState = _hudMarkers[_dragMarkerIndex];
            DisplayInfo display = DisplayCatalog.Find(_displays, markerState.ScreenDeviceName);
            if (display == null) display = GetActiveDisplay();
            if (display == null) return;
            RectangleF area = GetDisplayWorkRect(display);
            RectangleF marker = GetMarkerRect(markerState);
            if (marker.Width <= 0f || marker.Height <= 0f) return;
            // While dragging, the map marker is positioned in pixels directly
            // under the pointer. Only the final rectangle is converted to a
            // normalised HUD position when the mouse is released.
            float left = Math.Max(area.Left, Math.Min(area.Right - marker.Width, logical.X - _mapGrabOffset.X));
            float top = Math.Max(area.Top, Math.Min(area.Bottom - marker.Height, logical.Y - _mapGrabOffset.Y));
            RectangleF nextRect = new RectangleF(left, top, marker.Width, marker.Height);
            if (nextRect == _dragMarkerRect) return;
            _dragMarkerRect = nextRect;
            Invalidate();
            Update();
            // The square is already at the pointer; the real HUD still follows
            // live. The full UI/settings synchronisation is deferred to release.
            Action<int, HudPosition, bool> live = PositionRequested;
            if (live != null)
            {
                live(markerState.Slot, NormalizeDraggedMarker(display, _dragMarkerRect), false);
            }
        }

        private HudPosition NormalizeDraggedMarker(DisplayInfo display, RectangleF rect)
        {
            RectangleF area = GetDisplayWorkRect(display);
            float availableX = Math.Max(0f, area.Width - rect.Width);
            float availableY = Math.Max(0f, area.Height - rect.Height);
            float x = availableX > 0f ? (rect.X - area.X) / availableX : 0f;
            float y = availableY > 0f ? (rect.Y - area.Y) / availableY : 0f;
            return new HudPosition(x, y);
        }

        private void BeginMapDrag(PointF logical, int markerIndex)
        {
            if (markerIndex < 0 || markerIndex >= _hudMarkers.Length) return;
            HudMarkerState state = _hudMarkers[markerIndex];
            int originalSlot = state.Slot;
            string originalScreen = state.ScreenDeviceName;
            if (state.Slot != _selectedSlot)
            {
                SelectController(originalSlot);
                markerIndex = FindMarkerIndex(originalSlot, originalScreen);
                if (markerIndex < 0) return;
                state = _hudMarkers[markerIndex];
            }
            RectangleF marker = GetMarkerRect(state);
            if (marker.Width <= 0f || marker.Height <= 0f) return;
            if (marker.Contains(logical))
            {
                _mapGrabOffset = new PointF(logical.X - marker.X, logical.Y - marker.Y);
            }
            else
            {
                _mapGrabOffset = new PointF(marker.Width / 2f, marker.Height / 2f);
            }
            _draggingMap = true;
            _dragMarkerIndex = markerIndex;
            _dragMarkerRect = marker;
            _pressed = HitNone;
            _hover = HitHudBase + markerIndex;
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
            if (MinimizeRect.Contains(point)) return HitMinimize;
            if (CloseRect.Contains(point)) return HitClose;
            if (_showPreferences)
            {
                for (int i = 0; i < Loc.Languages.Count; i++)
                    if (GetLanguageRect(i).Contains(point)) return HitLanguageBase + i;
                for (int i = 0; i < 4; i++)
                    if (GetThemeRect(i).Contains(point)) return HitThemeBase + i;
                if (GetGitHubRect().Contains(point)) return HitGitHub;
                if (GetLicenseRect().Contains(point)) return HitLicense;
                if (GetShortcutToggleRect().Contains(point)) return HitShortcutsToggle;
                if (GetShortcutsRect().Contains(point)) return HitShortcuts;
                for (int i = 0; i < 4; i++)
                    if (GetUpdateIntervalRect(i).Contains(point)) return HitUpdateIntervalBase + i;
                if (GetUpdateCheckRect().Contains(point)) return _updateChecking ? HitNone : HitUpdateCheck;
                for (int i = 0; i < 2; i++)
                    if (GetTriggerModeRect(i).Contains(point)) return HitTriggerDisplayBase + i;
                if (GetLogActionRect().Contains(point)) return HitOpenLog;
                if (GetUninstallActionRect().Contains(point)) return HitUninstall;
                if (GetFooterSettingsRect().Contains(point)) return HitBackToMain;
                if (GetExitRect().Contains(point)) return HitExit;
                return HitNone;
            }
            for (int i = 0; i < _controllers.Length; i++)
            {
                if (GetControllerRect(i).Contains(point)) return HitControllerBase + i;
            }
            int selectedIndex = GetSelectedControllerIndex();
            if (selectedIndex >= 0)
            {
                if (GetSelectedSwitchRect().Contains(point) || GetSelectedShowLabelRect().Contains(point))
                    return HitControllerToggleBase + selectedIndex;
                if (GetSelectedRenameRect().Contains(point)) return HitRenameControllerBase + selectedIndex;
                if (GetSelectedCalibrateRect().Contains(point)) return HitCalibrateControllerBase + selectedIndex;
            }
            for (int i = 0; i < 2; i++)
            {
                if (GetWorkspaceTabRect(i).Contains(point)) return HitWorkspaceBase + i;
            }
            // Hit testing must mirror the active workspace page. The hidden
            // page's coordinates overlap visible controls (and, importantly,
            // the placement map markers). Testing both pages at once lets an
            // invisible HUD marker steal clicks from the appearance controls
            // and starts a placement drag while that page is not displayed.
            if (_workspacePage == 1)
            {
                for (int i = 0; i < _displays.Length; i++)
                {
                    if (GetScreenChipRect(i).Contains(point)) return HitScreenBase + i;
                }
                int markerHit = FindMarkerAt(point);
                if (markerHit >= 0) return HitHudBase + markerHit;
                int displayHit = FindDisplayAt(point);
                if (displayHit >= 0)
                {
                    DisplayInfo display = _displays[displayHit];
                    return GetSelectedMarkerIndexForDisplay(display) >= 0 ? HitMap : HitNone;
                }
            }
            else
            {
                if (GetColorRect(true).Contains(point)) return HitBaseColor;
                if (GetColorRect(false).Contains(point)) return HitPressedColor;
                for (int i = 0; i < 3; i++)
                {
                    if (GetDpadShapeRect(i).Contains(point)) return HitDpadShapeBase + i;
                }
                if (GetSizeSliderRect().Contains(point)) return HitSizeSlider;
                if (GetOpacitySliderRect().Contains(point)) return HitOpacitySlider;
                if (GetTrailSliderRect().Contains(point)) return HitTrailSlider;
                for (int i = 0; i < 4; i++)
                {
                    if (GetLayoutRect(i).Contains(point)) return HitLayoutBase + i;
                }
                if (GetEditorRect().Contains(point)) return HitEditLayout;
            }
            if (GetFooterSettingsRect().Contains(point)) return HitFooterSettings;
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
            if (_draggingSize)
            {
                SetSizeFromPoint(logical);
                return;
            }
            if (_draggingOpacity)
            {
                SetOpacityFromPoint(logical);
                return;
            }
            if (_draggingTrail)
            {
                SetTrailFromPoint(logical);
                return;
            }
            if (_draggingMap)
            {
                UpdateMapDrag(logical);
                return;
            }

            int hit = HitTest(logical);
            if (hit != _hover)
            {
                _hover = hit;
                if (hit == HitMap || (hit >= HitHudBase && hit < HitHudBase + _hudMarkers.Length))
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
                if (hit == HitSizeSlider || hit == HitOpacitySlider || hit == HitTrailSlider)
                {
                    if (GetSelectedController() == null) return;
                    if (hit == HitSizeSlider)
                    {
                        _draggingSize = true;
                        SetSizeFromPoint(logical);
                    }
                    else if (hit == HitOpacitySlider)
                    {
                        _draggingOpacity = true;
                        SetOpacityFromPoint(logical);
                    }
                    else
                    {
                        _draggingTrail = true;
                        SetTrailFromPoint(logical);
                    }
                    Capture = true;
                    Cursor = Cursors.Hand;
                    Invalidate();
                    return;
                }
                if (hit >= HitHudBase && hit < HitHudBase + _hudMarkers.Length)
                {
                    BeginMapDrag(logical, hit - HitHudBase);
                    return;
                }
                if (hit == HitMap)
                {
                    int displayHit = FindDisplayAt(logical);
                    int markerIndex = displayHit >= 0 ? GetSelectedMarkerIndexForDisplay(_displays[displayHit]) : -1;
                    if (markerIndex >= 0) BeginMapDrag(logical, markerIndex);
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
            if ((_draggingSize || _draggingOpacity || _draggingTrail) && e.Button == MouseButtons.Left)
            {
                bool commitSize = _draggingSize;
                bool commitOpacity = _draggingOpacity;
                bool commitTrail = _draggingTrail;
                _draggingSize = false;
                _draggingOpacity = false;
                _draggingTrail = false;
                Capture = false;
                Cursor = Cursors.Hand;
                Invalidate();
                // The thumb and percentage follow the pointer locally. Apply
                // the final value to the real HUD only when the mouse is released.
                if (commitSize)
                {
                    Action<HudSize, bool> sizeHandler = LayoutSizeRequested;
                    if (sizeHandler != null) sizeHandler(_layoutSize, true);
                }
                if (commitOpacity)
                {
                    Action<int, bool> opacityHandler = OpacityRequested;
                    if (opacityHandler != null) opacityHandler(_opacity, true);
                }
                if (commitTrail)
                {
                    Action<int, bool> trailHandler = TrailDurationRequested;
                    if (trailHandler != null) trailHandler(_trailDurationMs, true);
                }
                base.OnMouseUp(e);
                return;
            }
            if (_draggingMap && e.Button == MouseButtons.Left)
            {
                int draggedSlot = -1;
                DisplayInfo draggedDisplay = null;
                if (_dragMarkerIndex >= 0 && _dragMarkerIndex < _hudMarkers.Length)
                {
                    HudMarkerState draggedState = _hudMarkers[_dragMarkerIndex];
                    draggedSlot = draggedState.Slot;
                    draggedDisplay = DisplayCatalog.Find(_displays, draggedState.ScreenDeviceName);
                }
                RectangleF releasedRect = _dragMarkerRect;
                _draggingMap = false;
                _dragMarkerIndex = -1;
                _dragMarkerRect = RectangleF.Empty;
                Capture = false;
                PointF logical = ToLogical(e.Location);
                Action<int, HudPosition, bool> commit = PositionRequested;
                if (commit != null && draggedSlot >= 0 && draggedDisplay != null && releasedRect.Width > 0f)
                {
                    // Convert the final mouse-driven rectangle once, hand it to
                    // the real HUD, then let the refreshed normalised marker
                    // calibrate the visual square to the actual window position.
                    HudPosition finalPosition = NormalizeDraggedMarker(draggedDisplay, releasedRect);
                    commit(draggedSlot, finalPosition, true);
                }
                _hover = HitTest(logical);
                Cursor = (_hover == HitMap || (_hover >= HitHudBase && _hover < HitHudBase + _hudMarkers.Length))
                    ? Cursors.SizeAll : (_hover != HitNone ? Cursors.Hand : Cursors.Default);
                Invalidate();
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
            if (!_draggingWindow && !_draggingMap && !_draggingSize && !_draggingOpacity && !_draggingTrail && _hover != HitNone)
            {
                _hover = HitNone;
                Cursor = Cursors.Default;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        private void ActivateHit(int hit)
        {
            if (hit == HitMinimize)
            {
                _hover = HitNone;
                _pressed = HitNone;
                WindowState = FormWindowState.Minimized;
                return;
            }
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
            if (hit >= HitThemeBase && hit < HitThemeBase + 4)
            {
                UiThemeMode nextTheme = (UiThemeMode)(hit - HitThemeBase);
                if (_themeMode != nextTheme)
                {
                    _themeMode = nextTheme;
                    BackColor = UiTheme.BackColor;
                    Invalidate();
                    Action<UiThemeMode> themeHandler = ThemeRequested;
                    if (themeHandler != null) themeHandler(nextTheme);
                }
                return;
            }
            if (hit == HitGitHub)
            {
                Action repoHandler = OpenGitHubRequested;
                if (repoHandler != null) repoHandler();
                return;
            }
            if (hit == HitLicense)
            {
                Action licenseHandler = OpenLicenseRequested;
                if (licenseHandler != null) licenseHandler();
                return;
            }
            if (hit == HitShortcuts)
            {
                Action shortcutHandler = ShortcutsRequested;
                if (shortcutHandler != null) shortcutHandler();
                return;
            }
            if (hit == HitShortcutsToggle)
            {
                bool next = !_shortcutsEnabled;
                _shortcutsEnabled = next;
                Invalidate();
                Action<bool> enabledHandler = ShortcutsEnabledRequested;
                if (enabledHandler != null) enabledHandler(next);
                return;
            }
            if (hit == HitUpdateCheck)
            {
                Action checkHandler = CheckUpdatesRequested;
                if (checkHandler != null) checkHandler();
                return;
            }
            if (hit >= HitUpdateIntervalBase && hit < HitUpdateIntervalBase + 4)
            {
                UpdateCheckInterval next = (UpdateCheckInterval)(hit - HitUpdateIntervalBase);
                if (_updateInterval != next)
                {
                    _updateInterval = next;
                    Invalidate();
                    Action<UpdateCheckInterval> intervalHandler = UpdateIntervalRequested;
                    if (intervalHandler != null) intervalHandler(next);
                }
                return;
            }
            if (hit == HitFooterSettings)
            {
                ShowPreferences(true);
                return;
            }
            if (hit == HitBackToMain)
            {
                ShowPreferences(false);
                return;
            }
            if (hit == HitOpenLog)
            {
                Action logHandler = OpenLogRequested;
                if (logHandler != null) logHandler();
                return;
            }
            if (hit == HitUninstall)
            {
                Action uninstallHandler = UninstallRequested;
                if (uninstallHandler != null) uninstallHandler();
                return;
            }
            if (hit >= HitTriggerDisplayBase && hit < HitTriggerDisplayBase + 2)
            {
                TriggerDisplayMode nextDisplay = (TriggerDisplayMode)(hit - HitTriggerDisplayBase);
                if (_triggerDisplay != nextDisplay)
                {
                    _triggerDisplay = nextDisplay;
                    Invalidate();
                    Action<TriggerDisplayMode> displayHandler = TriggerDisplayRequested;
                    if (displayHandler != null) displayHandler(nextDisplay);
                }
                return;
            }
            if (hit >= HitDpadShapeBase && hit < HitDpadShapeBase + 3)
            {
                DpadShape nextShape = (DpadShape)(hit - HitDpadShapeBase);
                if (_dpadShape != nextShape)
                {
                    _dpadShape = nextShape;
                    Invalidate();
                    Action<DpadShape> shapeHandler = DpadShapeRequested;
                    if (shapeHandler != null) shapeHandler(nextShape);
                }
                return;
            }
            if (hit >= HitWorkspaceBase && hit < HitWorkspaceBase + 2)
            {
                int page = hit - HitWorkspaceBase;
                if (_workspacePage != page)
                {
                    _workspacePage = page;
                    _hover = HitNone;
                    _pressed = HitNone;
                    Cursor = Cursors.Default;
                    Invalidate();
                }
                return;
            }
            if (hit >= HitRenameControllerBase && hit < HitRenameControllerBase + _controllers.Length)
            {
                int slot = _controllers[hit - HitRenameControllerBase].Slot;
                SelectController(slot);
                RenameSelectedController();
                return;
            }
            if (hit >= HitCalibrateControllerBase && hit < HitCalibrateControllerBase + _controllers.Length)
            {
                int slot = _controllers[hit - HitCalibrateControllerBase].Slot;
                SelectController(slot);
                Action<int> calibrate = CalibrateControllerRequested;
                if (calibrate != null) calibrate(slot);
                return;
            }
            if (hit >= HitControllerToggleBase && hit < HitControllerToggleBase + _controllers.Length)
            {
                ControllerViewState toggled = _controllers[hit - HitControllerToggleBase];
                int slot = toggled.Slot;
                bool next = !toggled.ShowHud;
                SelectController(slot);
                Action<int, bool> showHandler = ControllerShowRequested;
                if (showHandler != null) showHandler(slot, next);
                return;
            }
            if (hit >= HitControllerBase && hit < HitControllerBase + _controllers.Length)
            {
                SelectController(_controllers[hit - HitControllerBase].Slot);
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
            if (hit >= HitLanguageBase && hit < HitLanguageBase + Loc.Languages.Count)
            {
                AppLanguage language = Loc.Languages[hit - HitLanguageBase];
                if (_language != language)
                {
                    _language = language;
                    Invalidate();
                    Action<AppLanguage> handler = LanguageRequested;
                    if (handler != null) handler(language);
                }
                return;
            }
            if (hit >= HitScreenBase && hit < HitScreenBase + _displays.Length)
            {
                if (GetSelectedController() == null) return;
                Action<string> toggle = ScreenToggleRequested;
                if (toggle != null) toggle(_displays[hit - HitScreenBase].DeviceName);
            }
        }

        private void SelectController(int slot)
        {
            if (_selectedSlot == slot) return;
            _selectedSlot = slot;
            Invalidate();
            Action<int> handler = ControllerSelectedRequested;
            if (handler != null) handler(slot);
        }

        private void SetSizeFromPoint(PointF logical)
        {
            HudSize[] steps = HudGeometry.SizeSteps;
            RectangleF rect = GetSizeSliderRect();
            float trackX = rect.X + 9f;
            float trackWidth = rect.Width - 18f;
            float fraction = trackWidth > 0f ? (logical.X - trackX) / trackWidth : 0f;
            fraction = Math.Max(0f, Math.Min(1f, fraction));
            int index = (int)Math.Round(fraction * (steps.Length - 1));
            HudSize next = steps[index];
            if (_layoutSize == next) return;
            _layoutSize = next;
            Invalidate();
            Update();
            Action<HudSize, bool> handler = LayoutSizeRequested;
            if (handler != null) handler(next, false);
        }

        private void SetOpacityFromPoint(PointF logical)
        {
            RectangleF rect = GetOpacitySliderRect();
            float trackX = rect.X + 9f;
            float trackWidth = rect.Width - 18f;
            float fraction = trackWidth > 0f ? (logical.X - trackX) / trackWidth : 0f;
            fraction = Math.Max(0f, Math.Min(1f, fraction));
            int index = (int)Math.Round(fraction * 18f);
            int next = Math.Max(10, Math.Min(100, 10 + index * 5));
            if (_opacity == next) return;
            _opacity = next;
            Invalidate();
            Update();
            Action<int, bool> handler = OpacityRequested;
            if (handler != null) handler(next, false);
        }

        private void SetTrailFromPoint(PointF logical)
        {
            RectangleF rect = GetTrailSliderRect();
            float trackX = rect.X + 9f;
            float trackWidth = rect.Width - 18f;
            float fraction = trackWidth > 0f ? (logical.X - trackX) / trackWidth : 0f;
            fraction = Math.Max(0f, Math.Min(1f, fraction));
            int index = (int)Math.Round(fraction * (StickTrailHistory.MaxDurationMs / StickTrailHistory.StepMs));
            int next = index * StickTrailHistory.StepMs;
            if (_trailDurationMs == next) return;
            _trailDurationMs = next;
            Invalidate();
            Update();
            Action<int, bool> handler = TrailDurationRequested;
            if (handler != null) handler(next, false);
        }

        private void RenameSelectedController()
        {
            ControllerViewState selected = GetSelectedController();
            if (selected == null) return;
            using (RenameControllerForm dialog = new RenameControllerForm(selected.CustomName))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                Action<int, string> handler = ControllerRenameRequested;
                if (handler != null) handler(selected.Slot, dialog.ControllerName);
            }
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
                if (_showPreferences)
                {
                    ShowPreferences(false);
                    e.Handled = true;
                    return;
                }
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
