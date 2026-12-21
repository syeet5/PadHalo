using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace PadHalo
{
    internal sealed class TrayApplicationContext : ApplicationContext
    {
        private readonly OverlayForm _form;
        private readonly InputReader _reader;
        private readonly NotifyIcon _tray;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly ToolStripMenuItem _settingsItem;
        private readonly ToolStripMenuItem _showItem;
        private readonly ToolStripMenuItem _exitItem;
        private readonly EventWaitHandle _openSettingsSignal;
        private readonly Thread _signalThread;

        private SettingsForm _settingsForm;
        private LayoutEditorForm _layoutEditor;
        private HudPosition _position;
        private HudConfiguration _configuration;
        private PadState _lastState;
        private bool _hasLastState;
        private bool _hidden;
        private bool _exiting;
        private volatile bool _disposed;
        private bool _hotkeyRegistered;
        private int _ticksUntilAnchorCheck;
        private int _ticksUntilDisplayCheck;
        private DisplayInfo[] _displays;

        public TrayApplicationContext(bool demo, EventWaitHandle openSettingsSignal, bool showSettings)
        {
            _openSettingsSignal = openSettingsSignal;
            bool hasSavedPosition;
            Settings.Load(out _position, out hasSavedPosition, out _configuration);
            Loc.Current = _configuration.Language;
            _displays = DisplayCatalog.Capture();
            DisplayInfo activeDisplay = DisplayCatalog.Find(_displays, _configuration.ActiveScreen);
            if (activeDisplay == null) activeDisplay = DisplayCatalog.PrimaryOrFirst(_displays);
            _reader = new InputReader(demo);
            _form = new OverlayForm();
            if (activeDisplay != null)
            {
                _configuration.ActiveScreen = activeDisplay.DeviceName;
                HudPosition storedPosition;
                if (_configuration.ScreenPositions.TryGetValue(activeDisplay.DeviceName, out storedPosition))
                {
                    _position = storedPosition;
                }
                else if (!hasSavedPosition || !activeDisplay.Primary)
                {
                    _position = _form.GetDefaultPosition(_configuration.Size, activeDisplay);
                }
                _form.SetDisplay(activeDisplay);
            }
            else if (!hasSavedPosition)
            {
                _position = _form.GetDefaultPosition(_configuration.Size, null);
            }
            _form.SetPosition(_position);
            _form.SetAppearance(_configuration.EffectiveStyle, _configuration.EffectiveLayout, _configuration.Size,
                _configuration.BaseColor, _configuration.PressedColor);
            _form.ToggleHotkeyPressed += OnToggleHotkey;

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.ShowImageMargin = false;

            _settingsItem = new ToolStripMenuItem(Loc.T("tray.openSettings"));
            _settingsItem.Click += OnOpenSettingsClick;
            menu.Items.Add(_settingsItem);

            _showItem = new ToolStripMenuItem(Loc.T("tray.showHud"));
            _showItem.Checked = true;
            _showItem.Click += OnToggleVisibility;
            menu.Items.Add(_showItem);

            menu.Items.Add(new ToolStripSeparator());
            _exitItem = new ToolStripMenuItem(Loc.T("action.exit"));
            _exitItem.Click += OnExit;
            menu.Items.Add(_exitItem);

            _tray = new NotifyIcon();
            _tray.Icon = LoadIcon();
            _tray.Text = Loc.T("tray.tooltip");
            _tray.ContextMenuStrip = menu;
            _tray.Visible = true;
            _tray.MouseClick += OnTrayClick;

            _lastState = _reader.Read();
            _hasLastState = true;
            _form.SetState(_lastState);
            _form.Show();
            _hotkeyRegistered = _form.EnableToggleHotkey();

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 16;
            _timer.Tick += OnTick;
            _timer.Start();

            _signalThread = new Thread(SettingsSignalLoop);
            _signalThread.IsBackground = true;
            _signalThread.Name = "PadHalo settings signal";
            _signalThread.Start();

            AppLog.Write("PadHalo started" + (demo ? " (demo state)" : "") + ". Connected=" + _lastState.Connected +
                ", layout=" + _configuration.Preset + ", size=" + _configuration.Size +
                ", language=" + _configuration.Language + ", screen=" + _configuration.ActiveScreen);

            if (showSettings)
            {
                OpenSettings();
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_disposed || _exiting)
            {
                return;
            }

            if (++_ticksUntilDisplayCheck >= 45)
            {
                _ticksUntilDisplayCheck = 0;
                RefreshDisplays();
            }

            PadState current = _reader.Read();
            bool changed = !_hasLastState || !SameDisplayedState(_lastState, current);
            _lastState = current;
            _hasLastState = true;

            if (!_hidden && changed)
            {
                _form.SetState(current);
            }
            if (changed && _layoutEditor != null && !_layoutEditor.IsDisposed && _layoutEditor.Visible)
            {
                _layoutEditor.UpdateInput(current);
            }

            SettingsForm settings = _settingsForm;
            if (settings != null && !settings.IsDisposed && settings.Visible)
            {
                settings.UpdateConnection(current.Connected);
            }

            bool appUiOpen = settings != null && !settings.IsDisposed && settings.Visible;
            if (_layoutEditor != null && !_layoutEditor.IsDisposed && _layoutEditor.Visible)
            {
                appUiOpen = true;
            }
            if (!_hidden && appUiOpen)
            {
                // Keep the HUD topmost relative to the desktop, but below the
                // app's own settings/editor while they are on screen.
                _ticksUntilAnchorCheck = 45;
            }
            else if (!_hidden && ++_ticksUntilAnchorCheck >= 45)
            {
                _ticksUntilAnchorCheck = 0;
                _form.ReassertTopMost();
                _form.EnsureAnchored();
            }
        }

        private static bool SameDisplayedState(PadState a, PadState b)
        {
            if (a.Connected != b.Connected)
            {
                return false;
            }
            if (!a.Connected)
            {
                return true;
            }
            return a.Buttons == b.Buttons &&
                   a.LeftTrigger == b.LeftTrigger &&
                   a.RightTrigger == b.RightTrigger &&
                   a.LeftX == b.LeftX &&
                   a.LeftY == b.LeftY &&
                   a.RightX == b.RightX &&
                   a.RightY == b.RightY;
        }

        private void SettingsSignalLoop()
        {
            while (!_disposed)
            {
                try
                {
                    if (!_openSettingsSignal.WaitOne(200))
                    {
                        continue;
                    }
                }
                catch (ObjectDisposedException)
                {
                    return;
                }

                if (_disposed)
                {
                    return;
                }
                try
                {
                    if (_form.IsHandleCreated)
                    {
                        _form.BeginInvoke(new Action(OpenSettings));
                    }
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (InvalidOperationException)
                {
                    // The handle is being torn down while the app exits.
                }
            }
        }

        private void OpenSettings()
        {
            if (_disposed || _exiting)
            {
                return;
            }
            try
            {
                if (_settingsForm == null || _settingsForm.IsDisposed)
                {
                    _settingsForm = new SettingsForm();
                    _settingsForm.OverlayVisibilityRequested += OnSettingsVisibilityRequested;
                    _settingsForm.PositionRequested += OnSettingsPositionRequested;
                    _settingsForm.LayoutPresetRequested += OnSettingsLayoutPresetRequested;
                    _settingsForm.LayoutSizeRequested += OnSettingsLayoutSizeRequested;
                    _settingsForm.EditLayoutRequested += OnSettingsEditLayoutRequested;
                    _settingsForm.BaseColorRequested += OnSettingsBaseColorRequested;
                    _settingsForm.PressedColorRequested += OnSettingsPressedColorRequested;
                    _settingsForm.LanguageRequested += OnSettingsLanguageRequested;
                    _settingsForm.ScreenRequested += OnSettingsScreenRequested;
                    _settingsForm.ExitRequested += OnSettingsExitRequested;
                }

                _settingsForm.UpdateState(!_hidden, _position, _lastState.Connected, _hotkeyRegistered,
                    _configuration.Preset, _configuration.Size,
                    _configuration.BaseColor, _configuration.PressedColor);
                _settingsForm.UpdateDisplays(_displays, _configuration.ActiveScreen);
                if (!_settingsForm.Visible)
                {
                    _settingsForm.Show();
                }
                if (_settingsForm.WindowState == FormWindowState.Minimized)
                {
                    _settingsForm.WindowState = FormWindowState.Normal;
                }
                _settingsForm.Activate();
                _settingsForm.BringToFront();
            }
            catch (Exception ex)
            {
                AppLog.Write("Could not open settings: " + ex);
                MessageBox.Show(Loc.F("err.openSettings", ex.Message, AppPaths.LogFile),
                    "PadHalo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnOpenSettingsClick(object sender, EventArgs e)
        {
            OpenSettings();
        }

        private void OnSettingsVisibilityRequested(bool visible)
        {
            SetOverlayVisible(visible);
        }

        private void OnSettingsPositionRequested(HudPosition position, bool committed)
        {
            _position = position;
            _form.SetPosition(position);
            SyncSettings();
            if (committed)
            {
                Settings.Save(_position, _configuration);
                AppLog.Write("Position changed to " +
                    _position.X.ToString("0.####", CultureInfo.InvariantCulture) + ", " +
                    _position.Y.ToString("0.####", CultureInfo.InvariantCulture));
            }
        }

        private void OnSettingsLayoutPresetRequested(HudLayoutPreset preset)
        {
            if (_configuration.Preset == preset) return;
            _configuration.Preset = preset;
            ApplyConfiguration(true);
            AppLog.Write("Layout preset changed to " + preset);
        }

        private void OnSettingsLayoutSizeRequested(HudSize size)
        {
            if (_configuration.Size == size) return;
            _configuration.Size = size;
            ApplyConfiguration(true);
            AppLog.Write("Layout size changed to " + size);
        }

        private void OnSettingsBaseColorRequested(Color color)
        {
            _configuration.BaseColor = HudPalette.Opaque(color);
            ApplyConfiguration(true);
            AppLog.Write("Color 1 (base) changed to " + HudPalette.ToHex(_configuration.BaseColor));
        }

        private void OnSettingsPressedColorRequested(Color color)
        {
            _configuration.PressedColor = HudPalette.Opaque(color);
            ApplyConfiguration(true);
            AppLog.Write("Color 2 (pressed) changed to " + HudPalette.ToHex(_configuration.PressedColor));
        }

        private void OnSettingsLanguageRequested(UiLanguage language)
        {
            if (_configuration.Language == language && Loc.Current == language)
            {
                return;
            }
            _configuration.Language = language;
            Loc.Current = language;
            UpdateLocalizedChrome();
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.UpdateLanguage(language);
            }
            if (_layoutEditor != null && !_layoutEditor.IsDisposed)
            {
                _layoutEditor.RefreshLanguage();
            }
            if (!_hidden)
            {
                _form.RefreshSurface();
            }
            Settings.Save(_position, _configuration);
            AppLog.Write("Language changed to " + language);
        }

        private void UpdateLocalizedChrome()
        {
            _settingsItem.Text = Loc.T("tray.openSettings");
            _showItem.Text = Loc.T("tray.showHud");
            _exitItem.Text = Loc.T("action.exit");
            _tray.Text = Loc.T("tray.tooltip");
        }

        private void OnSettingsScreenRequested(string deviceName)
        {
            DisplayInfo target = DisplayCatalog.Find(_displays, deviceName);
            if (target == null)
            {
                SyncSettings();
                return;
            }
            if (string.Equals(_configuration.ActiveScreen, target.DeviceName, StringComparison.OrdinalIgnoreCase))
            {
                SyncSettings();
                return;
            }
            MoveActiveScreen(target, "Screen selection changed");
        }

        private void RememberPosition()
        {
            if (!string.IsNullOrEmpty(_configuration.ActiveScreen))
            {
                _configuration.ScreenPositions[_configuration.ActiveScreen] = _position;
            }
        }

        private void MoveActiveScreen(DisplayInfo target, string reason)
        {
            if (target == null) return;
            RememberPosition();
            _configuration.ActiveScreen = target.DeviceName;
            HudPosition stored;
            if (_configuration.ScreenPositions.TryGetValue(target.DeviceName, out stored))
            {
                _position = stored;
            }
            else
            {
                _position = _form.GetDefaultPosition(_configuration.Size, target);
            }
            _form.SetDisplay(target);
            _form.SetPosition(_position);
            if (!_hidden)
            {
                _form.RefreshSurface();
            }
            SyncSettings();
            Settings.Save(_position, _configuration);
            AppLog.Write(reason + ": " + target.Label + " (" + target.DeviceName + "), work area=" +
                target.WorkingArea + ", dpi=" + target.Dpi);
        }

        private void RefreshDisplays()
        {
            DisplayInfo[] latest = DisplayCatalog.Capture();
            if (latest == null || latest.Length == 0 || DisplayCatalog.SameTopology(_displays, latest))
            {
                return;
            }
            string previousDevice = _configuration.ActiveScreen;
            DisplayInfo previous = DisplayCatalog.Find(_displays, previousDevice);
            _displays = latest;
            DisplayInfo target = DisplayCatalog.Find(latest, previousDevice);
            if (target == null) target = DisplayCatalog.PrimaryOrFirst(latest);
            if (target == null) return;
            if (previous == null ||
                !string.Equals(previous.DeviceName, target.DeviceName, StringComparison.OrdinalIgnoreCase))
            {
                MoveActiveScreen(target, "Display layout changed; overlay moved");
                return;
            }

            _form.SetDisplay(target);
            _form.SetPosition(_position);
            if (!_hidden) _form.RefreshSurface();
            SyncSettings();
            Settings.Save(_position, _configuration);
            AppLog.Write("Display layout changed: " + target.Label + " work area=" + target.WorkingArea +
                ", dpi=" + target.Dpi);
        }

        private void OnSettingsEditLayoutRequested()
        {
            OpenLayoutEditor();
        }

        private void ApplyConfiguration(bool save)
        {
            _form.SetAppearance(_configuration.EffectiveStyle, _configuration.EffectiveLayout, _configuration.Size,
                _configuration.BaseColor, _configuration.PressedColor);
            SyncSettings();
            if (save)
            {
                Settings.Save(_position, _configuration);
            }
        }

        private void OpenLayoutEditor()
        {
            if (_disposed || _exiting) return;
            try
            {
                if (_configuration.Preset != HudLayoutPreset.Custom)
                {
                    _configuration.CustomStyle = _configuration.EffectiveStyle;
                    _configuration.Preset = HudLayoutPreset.Custom;
                    ApplyConfiguration(true);
                    AppLog.Write("Editing custom layout for style " + _configuration.CustomStyle);
                }

                if (_layoutEditor == null || _layoutEditor.IsDisposed)
                {
                    _layoutEditor = new LayoutEditorForm();
                    _layoutEditor.LayoutChanged += OnEditorLayoutChanged;
                    _layoutEditor.SnapToGridChanged += OnEditorSnapToGridChanged;
                    _layoutEditor.FormClosed += OnEditorClosed;
                }
                _layoutEditor.RefreshLanguage();
                _layoutEditor.SetModel(_configuration.Custom, _configuration.CustomStyle,
                    _configuration.SnapToGrid, _lastState, _configuration.BaseColor, _configuration.PressedColor);
                if (!_layoutEditor.Visible)
                {
                    _layoutEditor.Show();
                }
                if (_layoutEditor.WindowState == FormWindowState.Minimized)
                {
                    _layoutEditor.WindowState = FormWindowState.Normal;
                }
                _layoutEditor.Activate();
                _layoutEditor.BringToFront();
            }
            catch (Exception ex)
            {
                AppLog.Write("Could not open layout editor: " + ex);
                MessageBox.Show(Loc.F("err.openEditor", ex.Message),
                    "PadHalo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnEditorLayoutChanged(HudLayout layout, ControllerStyle style, bool committed)
        {
            _configuration.CustomStyle = style;
            _configuration.Custom = layout.Clone();
            _configuration.Preset = HudLayoutPreset.Custom;
            _form.SetAppearance(style, _configuration.Custom, _configuration.Size,
                _configuration.BaseColor, _configuration.PressedColor);
            SyncSettings();
            if (committed)
            {
                Settings.Save(_position, _configuration);
                AppLog.Write("Custom layout saved: visible=" + layout.VisibleCount + ", style=" + style);
            }
        }

        private void OnEditorSnapToGridChanged(bool enabled)
        {
            _configuration.SnapToGrid = enabled;
            Settings.Save(_position, _configuration);
            AppLog.Write("Snap to grid " + (enabled ? "enabled" : "disabled"));
        }

        private void OnEditorClosed(object sender, FormClosedEventArgs e)
        {
            _layoutEditor = null;
            if (!_exiting && _settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible)
            {
                _settingsForm.Activate();
            }
        }

        private void OnSettingsExitRequested()
        {
            OnExit(this, EventArgs.Empty);
        }

        private void OnTrayClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                OpenSettings();
            }
        }

        private void OnToggleVisibility(object sender, EventArgs e)
        {
            SetOverlayVisible(_hidden);
        }

        private void OnToggleHotkey()
        {
            SetOverlayVisible(_hidden);
        }

        private void SetOverlayVisible(bool visible)
        {
            if (_disposed || _exiting)
            {
                return;
            }
            if (visible == !_hidden)
            {
                SyncSettings();
                return;
            }

            if (visible)
            {
                _hidden = false;
                _showItem.Checked = true;
                _lastState = _reader.Read();
                _hasLastState = true;
                _form.Show();
                _form.SetState(_lastState);
                _form.RefreshSurface();
                AppLog.Write("Overlay shown");
            }
            else
            {
                _hidden = true;
                _showItem.Checked = false;
                _form.Hide();
                AppLog.Write("Overlay hidden");
            }
            SyncSettings();
        }

        private void SyncSettings()
        {
            SettingsForm settings = _settingsForm;
            if (settings != null && !settings.IsDisposed)
            {
                settings.UpdateState(!_hidden, _position, _lastState.Connected, _hotkeyRegistered,
                    _configuration.Preset, _configuration.Size,
                    _configuration.BaseColor, _configuration.PressedColor);
                settings.UpdateDisplays(_displays, _configuration.ActiveScreen);
            }
        }

        private void OnExit(object sender, EventArgs e)
        {
            if (_exiting || _disposed)
            {
                return;
            }
            _exiting = true;
            AppLog.Write("PadHalo exiting");
            _timer.Stop();
            _tray.Visible = false;
            if (_layoutEditor != null && !_layoutEditor.IsDisposed)
            {
                _layoutEditor.Close();
            }
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.Close();
            }
            if (!_form.IsDisposed)
            {
                _form.Close();
            }
            ExitThread();
        }

        private static Icon LoadIcon()
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            using (Stream stream = assembly.GetManifestResourceStream("PadHalo.app.ico"))
            {
                if (stream != null)
                {
                    return new Icon(stream, SystemInformation.SmallIconSize);
                }
            }
            return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true;
                if (_timer != null)
                {
                    _timer.Stop();
                    _timer.Dispose();
                }
                if (_tray != null)
                {
                    _tray.Visible = false;
                    _tray.Dispose();
                }
                if (_settingsForm != null && !_settingsForm.IsDisposed)
                {
                    _settingsForm.Dispose();
                }
                if (_layoutEditor != null && !_layoutEditor.IsDisposed)
                {
                    _layoutEditor.Dispose();
                }
                if (_form != null && !_form.IsDisposed)
                {
                    _form.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}
