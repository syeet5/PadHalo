using System;
using System.Collections.Generic;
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
        private readonly InputReader _reader;
        private readonly NotifyIcon _tray;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly ToolStripMenuItem _settingsItem;
        private readonly ToolStripMenuItem _showItem;
        private readonly ToolStripMenuItem _exitItem;
        private readonly EventWaitHandle _openSettingsSignal;
        private readonly Thread _signalThread;
        private readonly Dictionary<string, OverlayForm> _overlays =
            new Dictionary<string, OverlayForm>(StringComparer.OrdinalIgnoreCase);
        private readonly GlobalHotkeyManager _hotkeys;
        private readonly StickTrailHistory[] _trails = new StickTrailHistory[InputReader.Capacity];

        private SettingsForm _settingsForm;
        private LayoutEditorForm _layoutEditor;
        private HudConfiguration _configuration;
        private ControllerProfile _selectedProfile;
        private PadState[] _lastStates = new PadState[InputReader.Capacity];
        private DisplayInfo[] _displays;
        private HudPosition _legacyPosition = new HudPosition(1f, 1f);
        private bool _hasLegacyPosition;
        private bool _hasLastStates;
        private OverlayForm _hotkeyForm;
        private bool _hidden;
        private bool _exiting;
        private bool _deleteLocalDataOnExit;
        private volatile bool _disposed;
        private bool _lastSystemLight;
        private int _ticksUntilAnchorCheck;
        private int _ticksUntilDisplayCheck;
        private int _answeredPromptMask;
        private bool _prompting;
        private bool _updateChecking;
        private UpdateCheckFailure _updateFailure = UpdateCheckFailure.None;

        public TrayApplicationContext(bool demo, EventWaitHandle openSettingsSignal, bool showSettings)
        {
            _openSettingsSignal = openSettingsSignal;
            Settings.Load(out _legacyPosition, out _hasLegacyPosition, out _configuration);
            bool installerUpdatePreferenceApplied = UpdatePolicy.ApplyInstallerPreference(_configuration);
            Loc.Current = _configuration.Language;
            UiTheme.Mode = _configuration.Theme;
            _lastSystemLight = UiTheme.IsLight;
            _displays = DisplayCatalog.Capture();
            DisplayInfo activeDisplay = DisplayCatalog.Find(_displays, _configuration.ActiveScreen);
            if (activeDisplay == null) activeDisplay = DisplayCatalog.PrimaryOrFirst(_displays);
            if (activeDisplay != null) _configuration.ActiveScreen = activeDisplay.DeviceName;

            _reader = new InputReader(demo);
            for (int i = 0; i < _trails.Length; i++) _trails[i] = new StickTrailHistory();
            _lastStates = _reader.ReadAll();
            _hasLastStates = true;
            EnsureControllerProfilesFor(_lastStates);
            RefreshDetectedModels();
            _selectedProfile = _configuration.PrimaryProfile;
            if (_selectedProfile == null && _configuration.Controllers.Count > 0)
            {
                _selectedProfile = _configuration.Controllers[0];
            }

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

            // Hidden owner for the click-through overlays. Global hotkeys have
            // their own decoupled message window in GlobalHotkeyManager.
            _hotkeyForm = new OverlayForm();
            SyncAllOverlays();
            _hotkeys = new GlobalHotkeyManager();
            _hotkeys.Pressed += OnGlobalHotkeyPressed;
            _hotkeys.Apply(_configuration.Shortcuts, _configuration.ShortcutsEnabled);

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 16;
            _timer.Tick += OnTick;
            _timer.Start();

            _signalThread = new Thread(SettingsSignalLoop);
            _signalThread.IsBackground = true;
            _signalThread.Name = "PadHalo settings signal";
            _signalThread.Start();

            AppLog.Write("PadHalo started" + (demo ? " (demo state)" : "") + ". Connected=" + CountConnected(_lastStates) +
                ", controllers=" + _configuration.Controllers.Count + ", language=" + _configuration.Language +
                ", screen=" + _configuration.ActiveScreen);
            if (_configuration.Controllers.Count > 0 || installerUpdatePreferenceApplied)
            {
                Settings.Save(_configuration);
            }
            if (showSettings) OpenSettings();
            StartScheduledUpdateCheckIfDue();
        }

        private DisplayInfo ActiveDisplayInfo()
        {
            DisplayInfo active = DisplayCatalog.Find(_displays, _configuration.ActiveScreen);
            if (active != null) return active;
            return DisplayCatalog.PrimaryOrFirst(_displays);
        }

        private DisplayInfo PrimaryDisplayInfo()
        {
            return DisplayCatalog.PrimaryOrFirst(_displays);
        }

        private static string OverlayKey(int slot, string deviceName)
        {
            return slot.ToString(CultureInfo.InvariantCulture) + "|" + (deviceName ?? string.Empty);
        }

        private int CountConnected(PadState[] states)
        {
            int count = 0;
            if (states == null) return 0;
            for (int i = 0; i < states.Length; i++)
            {
                if (states[i].Connected) count++;
            }
            return count;
        }

        private ControllerProfile EffectiveProfile(ControllerProfile profile)
        {
            if (profile == null) return null;
            if (profile.Inherited)
            {
                ControllerProfile primary = _configuration.PrimaryProfile;
                if (primary != null) return primary;
            }
            return profile;
        }

        // ------------------------------------------------------------------
        // Controller profiles (XInput slots 0-3)
        // ------------------------------------------------------------------
        private bool EnsureControllerProfilesFor(PadState[] states)
        {
            bool changed = false;
            for (int slot = 0; slot < states.Length; slot++)
            {
                if (!states[slot].Connected) continue;
                ControllerProfile existing = _configuration.FindController(slot);
                if (existing != null) continue;
                if (_configuration.PrimaryProfile == null)
                {
                    BindPrimaryProfile(slot);
                }
                else
                {
                    AddExtraProfile(slot);
                }
                changed = true;
            }
            return changed;
        }

        private void BindPrimaryProfile(int slot)
        {
            ControllerProfile profile = new ControllerProfile();
            profile.Slot = slot;
            profile.Order = 1;
            profile.Inherited = false;
            // v1.4 stored the single controller's appearance in the global fields.
            profile.Preset = _configuration.Preset;
            profile.Size = _configuration.Size;
            profile.CustomStyle = _configuration.CustomStyle;
            profile.Custom = _configuration.Custom != null ? _configuration.Custom.Clone() : HudLayout.CreateDefault();
            profile.BaseColor = HudPalette.Opaque(_configuration.BaseColor);
            profile.PressedColor = HudPalette.Opaque(_configuration.PressedColor);
            profile.DpadShape = _configuration.DpadShape;
            profile.DetectedModel = _reader.GetModelName(slot);
            if (!_hasLegacyPosition)
            {
                profile.Preset = _reader.RecommendPreset(slot);
            }
            foreach (KeyValuePair<string, HudPosition> pair in _configuration.ScreenPositions)
            {
                profile.ScreenPositions[pair.Key] = pair.Value;
            }
            DisplayInfo active = ActiveDisplayInfo();
            if (active != null)
            {
                profile.DisplayScreens.Add(active.DeviceName);
                HudPosition stored;
                if (profile.ScreenPositions.TryGetValue(active.DeviceName, out stored))
                {
                    profile.Position = stored;
                    profile.HasPosition = true;
                }
                else if (_hasLegacyPosition)
                {
                    profile.Position = _legacyPosition;
                    profile.HasPosition = true;
                }
            }
            profile.ShowHud = profile.DisplayScreens.Count > 0;
            _configuration.Controllers.Add(profile);
            _configuration.NextControllerOrder = Math.Max(2, _configuration.NextControllerOrder);
            if (_selectedProfile == null) _selectedProfile = profile;
            AppLog.Write("Bound primary controller profile: slot=" + slot + ", HUD1, layout=" + profile.Preset +
                ", model=" + profile.DetectedModel);
        }

        private void AddExtraProfile(int slot)
        {
            int maxOrder = 0;
            for (int i = 0; i < _configuration.Controllers.Count; i++)
            {
                if (_configuration.Controllers[i].Order > maxOrder) maxOrder = _configuration.Controllers[i].Order;
            }
            ControllerProfile primary = _configuration.PrimaryProfile;
            ControllerProfile profile = new ControllerProfile();
            profile.Slot = slot;
            profile.Order = Math.Max(Math.Max(2, _configuration.NextControllerOrder), maxOrder + 1);
            profile.Inherited = true;
            profile.ShowHud = false;
            profile.DetectedModel = _reader.GetModelName(slot);
            if (primary != null) profile.CopyAppearanceFrom(primary);
            HudLayoutPreset recommended = _reader.RecommendPreset(slot);
            if (profile.Preset != recommended)
            {
                // Different detected families get their own correct labels and
                // icon set immediately instead of inheriting HUD1's layout.
                profile.Preset = recommended;
                profile.Inherited = false;
            }
            _configuration.Controllers.Add(profile);
            _configuration.NextControllerOrder = profile.Order + 1;
            AppLog.Write("New controller profile: slot=" + slot + ", HUD" + profile.Order + ", layout=" + profile.Preset +
                ", model=" + profile.DetectedModel + ", inherited=" + profile.Inherited);
        }

        /// <summary>Fills in a newly reported hardware name without overriding a saved layout preference.</summary>
        private bool RefreshDetectedModels()
        {
            bool changed = false;
            for (int i = 0; i < _configuration.Controllers.Count; i++)
            {
                ControllerProfile profile = _configuration.Controllers[i];
                if (profile.Slot < 0 || profile.Slot >= _lastStates.Length || !_lastStates[profile.Slot].Connected) continue;
                string model = _reader.GetModelName(profile.Slot);
                if (string.IsNullOrEmpty(model) || string.Equals(profile.DetectedModel, model, StringComparison.Ordinal)) continue;
                profile.DetectedModel = model;
                changed = true;
                AppLog.Write("Detected controller model for HUD" + profile.Order + ": " + model);
            }
            return changed;
        }

        private void EnsureOwnAppearance(ControllerProfile profile)
        {
            if (profile == null || !profile.Inherited) return;
            ControllerProfile primary = _configuration.PrimaryProfile;
            if (primary != null) profile.CopyAppearanceFrom(primary);
            profile.Inherited = false;
        }

        private HudPosition PositionFor(ControllerProfile profile)
        {
            if (profile == null) return new HudPosition(1f, 1f);
            if (profile.HasPosition) return profile.Position;
            DisplayInfo primary = PrimaryDisplayInfo();
            if (primary == null) return new HudPosition(1f, 1f);
            OverlayForm overlay = _hotkeyForm != null ? _hotkeyForm : EnsureOverlay(profile, primary);
            ControllerProfile effective = EffectiveProfile(profile);
            HudPosition fallback = overlay.GetDefaultPosition(effective.Size, primary, Math.Max(0, profile.Order - 1));
            profile.Position = fallback;
            profile.HasPosition = true;
            return fallback;
        }

        private OverlayForm EnsureOverlay(ControllerProfile profile, DisplayInfo display)
        {
            string key = OverlayKey(profile.Slot, display.DeviceName);
            OverlayForm existing;
            if (_overlays.TryGetValue(key, out existing)) return existing;
            OverlayForm form = new OverlayForm();
            // Owned by the hidden message window so removing WS_EX_TOOLWINDOW
            // does not add the HUD to Alt+Tab or the taskbar.
            if (_hotkeyForm != null) form.Owner = _hotkeyForm;
            _overlays[key] = form;
            return form;
        }

        private void SyncAllOverlays()
        {
            HashSet<string> desired = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<ControllerProfile> profiles = new List<ControllerProfile>(_configuration.Controllers);
            for (int i = 0; i < profiles.Count; i++)
            {
                ControllerProfile profile = profiles[i];
                ControllerProfile effective = EffectiveProfile(profile);
                HudPosition position = PositionFor(profile);
                bool connected = _lastStates[profile.Slot].Connected;
                for (int d = 0; d < _displays.Length; d++)
                {
                    DisplayInfo display = _displays[d];
                    if (!profile.DisplayScreens.Contains(display.DeviceName)) continue;
                    string key = OverlayKey(profile.Slot, display.DeviceName);
                    desired.Add(key);
                    OverlayForm form = EnsureOverlay(profile, display);
                    form.SetCaptureTitle("PadHalo · HUD" + profile.Order + " · " + profile.DisplayName + " · " + display.Label);
                    form.SetDisplay(display);
                    form.SetAppearance(effective.EffectiveStyle, effective.EffectiveLayout, effective.Size,
                        effective.BaseColor, effective.PressedColor, effective.TriggerDisplay, effective.DpadShape);
                    form.SetOpacity(effective.Opacity);
                    form.SetPosition(position);
                    if (!_hidden && connected)
                    {
                        PadState shown = StateForDisplay(profile, _lastStates[profile.Slot]);
                        StickTrailFrame trail = _trails[profile.Slot].Capture(StickTrailClock.NowMs(),
                            effective.StickTrailDurationMs);
                        form.SetState(shown, trail);
                        if (!form.Visible) form.Show();
                    }
                    else if (form.Visible)
                    {
                        form.Hide();
                    }
                }
            }
            foreach (KeyValuePair<string, OverlayForm> pair in _overlays)
            {
                if (!desired.Contains(pair.Key) && pair.Value.Visible) pair.Value.Hide();
            }
        }

        private void SaveSettings()
        {
            Settings.Save(_configuration);
        }

        // ------------------------------------------------------------------
        // Per-frame polling, prompts and window placement
        // ------------------------------------------------------------------
        private void OnTick(object sender, EventArgs e)
        {
            if (_disposed || _exiting) return;
            if (++_ticksUntilDisplayCheck >= 45)
            {
                _ticksUntilDisplayCheck = 0;
                RefreshDisplays();
            }

            PadState[] current = _reader.ReadAll();
            PadState[] previous = _lastStates;
            bool membershipChanged = false;
            bool visibilityChanged = false;
            bool displayChanged = false;
            int changedSlotsMask = 0;
            for (int slot = 0; slot < current.Length; slot++)
            {
                bool wasConnected = _hasLastStates && previous[slot].Connected;
                bool nowConnected = current[slot].Connected;
                if (nowConnected && _configuration.FindController(slot) == null)
                {
                    if (_configuration.PrimaryProfile == null) BindPrimaryProfile(slot);
                    else AddExtraProfile(slot);
                    membershipChanged = true;
                    wasConnected = false;
                }
                if (wasConnected != nowConnected) visibilityChanged = true;
                if (nowConnected && (!_hasLastStates || wasConnected && !SameDisplayedState(previous[slot], current[slot])))
                {
                    displayChanged = true;
                    changedSlotsMask |= 1 << slot;
                }
            }
            _lastStates = current;
            _hasLastStates = true;
            if (RefreshDetectedModels())
            {
                SaveSettings();
                SyncSettings();
            }

            // Redraw only the HUDs whose input actually changed. While a stick
            // trail is alive, the 30 Hz trail sampler requests animation frames;
            // with no motion and no state change there is no drawing work here.
            bool syncAllPending = membershipChanged || visibilityChanged;
            if (!syncAllPending)
            {
                double nowMs = StickTrailClock.NowMs();
                for (int i = 0; i < _configuration.Controllers.Count; i++)
                {
                    ControllerProfile profile = _configuration.Controllers[i];
                    int slot = profile.Slot;
                    if (slot < 0 || slot >= current.Length) continue;
                    if (!current[slot].Connected)
                    {
                        _trails[slot].Clear();
                        continue;
                    }
                    ControllerProfile effective = EffectiveProfile(profile);
                    if (_hidden || profile.DisplayScreens.Count == 0 || effective == null)
                    {
                        _trails[slot].Clear();
                        continue;
                    }
                    bool stateChanged = (changedSlotsMask & (1 << slot)) != 0;
                    PadState shown = StateForDisplay(profile, current[slot]);
                    bool trailChanged = _trails[slot].Update(shown, nowMs, effective.StickTrailDurationMs);
                    if (!stateChanged && !trailChanged) continue;
                    StickTrailFrame frame = _trails[slot].Capture(nowMs, effective.StickTrailDurationMs);
                    string prefix = slot.ToString(CultureInfo.InvariantCulture) + "|";
                    foreach (KeyValuePair<string, OverlayForm> pair in _overlays)
                    {
                        if (!pair.Key.StartsWith(prefix, StringComparison.Ordinal) || !pair.Value.Visible) continue;
                        pair.Value.SetState(shown, frame);
                    }
                }
            }

            if (membershipChanged)
            {
                if (_selectedProfile == null) _selectedProfile = _configuration.PrimaryProfile;
                SaveSettings();
                AppLog.Write("Controller list changed. Connected=" + CountConnected(current) +
                    ", known=" + _configuration.Controllers.Count + ", selected=" +
                    (_selectedProfile != null ? _selectedProfile.DisplayName : "-"));
            }
            if (membershipChanged || visibilityChanged)
            {
                SyncAllOverlays();
                SyncSettings();
            }

            LayoutEditorForm editor = _layoutEditor;
            if (editor != null && !editor.IsDisposed && editor.Visible && (displayChanged || visibilityChanged))
            {
                editor.UpdateInput(_selectedProfile != null
                    ? StateForDisplay(_selectedProfile, current[_selectedProfile.Slot]) : new PadState());
            }

            SettingsForm settings = _settingsForm;
            if (settings != null && !settings.IsDisposed && settings.Visible)
            {
                settings.UpdateConnection(CountConnected(current));
                MaybeAskToAddControllers();
            }

            if (_configuration.Theme == UiThemeMode.System)
            {
                bool systemLight = UiTheme.IsLight;
                if (systemLight != _lastSystemLight)
                {
                    _lastSystemLight = systemLight;
                    ApplyThemeToWindows();
                }
            }

            bool appUiOpen = settings != null && !settings.IsDisposed && settings.Visible;
            if (editor != null && !editor.IsDisposed && editor.Visible) appUiOpen = true;
            if (appUiOpen)
            {
                _ticksUntilAnchorCheck = 45;
            }
            else if (++_ticksUntilAnchorCheck >= 45)
            {
                _ticksUntilAnchorCheck = 0;
                foreach (KeyValuePair<string, OverlayForm> pair in _overlays)
                {
                    if (pair.Value.Visible)
                    {
                        pair.Value.ReassertTopMost();
                        pair.Value.EnsureAnchored();
                    }
                }
            }
        }

        private static bool SameDisplayedState(PadState a, PadState b)
        {
            if (a.Connected != b.Connected) return false;
            if (!a.Connected) return true;
            return a.Buttons == b.Buttons &&
                   a.LeftTrigger == b.LeftTrigger &&
                   a.RightTrigger == b.RightTrigger &&
                   a.LeftX == b.LeftX &&
                   a.LeftY == b.LeftY &&
                   a.RightX == b.RightX &&
                   a.RightY == b.RightY;
        }

        /// <summary>Ask once per newly connected controller whether to add its HUD.</summary>
        private void MaybeAskToAddControllers()
        {
            if (_prompting || _hidden || _settingsForm == null || _settingsForm.IsDisposed || !_settingsForm.Visible) return;
            int connected = 0;
            int missingMask = 0;
            for (int i = 0; i < _configuration.Controllers.Count; i++)
            {
                ControllerProfile profile = _configuration.Controllers[i];
                if (!_lastStates[profile.Slot].Connected) continue;
                connected++;
                if (profile.DisplayScreens.Count == 0) missingMask |= 1 << profile.Slot;
            }
            if (connected < 2 || missingMask == 0) return;
            if ((missingMask & ~_answeredPromptMask) == 0) return;
            _prompting = true;
            try
            {
                DialogResult answer = MessageBox.Show(_settingsForm, Loc.F("controller.addPrompt", connected),
                    Loc.T("controller.addTitle"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer == DialogResult.Yes)
                {
                    int newlyAsked = missingMask & ~_answeredPromptMask;
                    DisplayInfo defaultScreen = ActiveDisplayInfo();
                    for (int i = 0; i < _configuration.Controllers.Count; i++)
                    {
                        ControllerProfile profile = _configuration.Controllers[i];
                        if (!_lastStates[profile.Slot].Connected) continue;
                        if ((newlyAsked & (1 << profile.Slot)) == 0) continue;
                        if (defaultScreen != null) profile.DisplayScreens.Add(defaultScreen.DeviceName);
                        profile.ShowHud = profile.DisplayScreens.Count > 0;
                    }
                    SaveSettings();
                    SyncAllOverlays();
                    SyncSettings();
                    AppLog.Write("User added displays for all connected controllers");
                }
                else
                {
                    AppLog.Write("User declined adding displays for newly connected controllers");
                }
                _answeredPromptMask |= missingMask;
            }
            finally
            {
                _prompting = false;
            }
        }

        private void RefreshDisplays()
        {
            DisplayInfo[] latest = DisplayCatalog.Capture();
            if (latest == null || latest.Length == 0 || DisplayCatalog.SameTopology(_displays, latest)) return;
            _displays = latest;
            DisplayInfo fallback = DisplayCatalog.PrimaryOrFirst(latest);
            if (fallback == null) return;
            if (DisplayCatalog.Find(latest, _configuration.ActiveScreen) == null)
            {
                _configuration.ActiveScreen = fallback.DeviceName;
            }
            SyncAllOverlays();
            SyncSettings();
            SaveSettings();
            AppLog.Write("Display layout changed: screens=" + latest.Length + ", primary=" + fallback.Label);
        }

        // ------------------------------------------------------------------
        // Settings signal / open window / handlers
        // ------------------------------------------------------------------
        private void SettingsSignalLoop()
        {
            while (!_disposed)
            {
                try
                {
                    if (!_openSettingsSignal.WaitOne(200)) continue;
                }
                catch (ObjectDisposedException) { return; }
                if (_disposed) return;
                try
                {
                    if (_hotkeyForm != null && _hotkeyForm.IsHandleCreated)
                    {
                        _hotkeyForm.BeginInvoke(new Action(OpenSettings));
                    }
                }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { }
            }
        }

        private void OpenSettings()
        {
            if (_disposed || _exiting) return;
            try
            {
                if (_settingsForm == null || _settingsForm.IsDisposed)
                {
                    _settingsForm = new SettingsForm();
                    _settingsForm.PositionRequested += OnSettingsPositionRequested;
                    _settingsForm.LayoutPresetRequested += OnSettingsLayoutPresetRequested;
                    _settingsForm.LayoutSizeRequested += OnSettingsLayoutSizeRequested;
                    _settingsForm.EditLayoutRequested += OnSettingsEditLayoutRequested;
                    _settingsForm.BaseColorRequested += OnSettingsBaseColorRequested;
                    _settingsForm.PressedColorRequested += OnSettingsPressedColorRequested;
                    _settingsForm.OpacityRequested += OnSettingsOpacityRequested;
                    _settingsForm.TrailDurationRequested += OnSettingsTrailDurationRequested;
                    _settingsForm.TriggerDisplayRequested += OnSettingsTriggerDisplayRequested;
                    _settingsForm.DpadShapeRequested += OnSettingsDpadShapeRequested;
                    _settingsForm.ThemeRequested += OnSettingsThemeRequested;
                    _settingsForm.ShortcutsEnabledRequested += OnSettingsShortcutsEnabledRequested;
                    _settingsForm.UpdateIntervalRequested += OnSettingsUpdateIntervalRequested;
                    _settingsForm.CheckUpdatesRequested += OnSettingsCheckUpdatesRequested;
                    _settingsForm.OpenGitHubRequested += OnSettingsOpenGitHub;
                    _settingsForm.OpenLicenseRequested += OnSettingsOpenLicense;
                    _settingsForm.OpenLogRequested += OnSettingsOpenLog;
                    _settingsForm.UninstallRequested += OnSettingsUninstallRequested;
                    _settingsForm.ShortcutsRequested += OnSettingsShortcutsRequested;
                    _settingsForm.LanguageRequested += OnSettingsLanguageRequested;
                    _settingsForm.ScreenToggleRequested += OnSettingsScreenToggleRequested;
                    _settingsForm.ControllerSelectedRequested += OnSettingsControllerSelected;
                    _settingsForm.ControllerRenameRequested += OnSettingsControllerRename;
                    _settingsForm.ControllerShowRequested += OnSettingsControllerShowRequested;
                    _settingsForm.CalibrateControllerRequested += OnSettingsCalibrateControllerRequested;
                    _settingsForm.ExitRequested += OnSettingsExitRequested;
                }
                _settingsForm.ShowMainPage();
                SyncSettings();
                if (!_settingsForm.Visible) _settingsForm.Show();
                if (_settingsForm.WindowState == FormWindowState.Minimized) _settingsForm.WindowState = FormWindowState.Normal;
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

        private void OnOpenSettingsClick(object sender, EventArgs e) { OpenSettings(); }

        private void OnSettingsPositionRequested(int slot, HudPosition position, bool committed)
        {
            ControllerProfile profile = _configuration.FindController(slot);
            if (profile == null) return;
            profile.Position = position;
            profile.HasPosition = true;
            string prefix = slot.ToString(CultureInfo.InvariantCulture) + "|";
            foreach (KeyValuePair<string, OverlayForm> pair in _overlays)
            {
                if (pair.Key.StartsWith(prefix, StringComparison.Ordinal)) pair.Value.SetPosition(position);
            }
            if (committed)
            {
                // Calibrate the settings square from the same normalised ratio
                // only after the pointer is released.
                SyncSettings();
                SaveSettings();
                AppLog.Write("Position changed for HUD" + profile.Order + " (" + profile.DisplayName + ") to " +
                    position.X.ToString("0.####", CultureInfo.InvariantCulture) + ", " +
                    position.Y.ToString("0.####", CultureInfo.InvariantCulture));
            }
        }

        private void OnSettingsLayoutPresetRequested(HudLayoutPreset preset)
        {
            ControllerProfile target = _selectedProfile;
            if (target == null) return;
            EnsureOwnAppearance(target);
            if (target.Preset == preset) return;
            target.Preset = preset;
            ApplySelected(true);
            AppLog.Write("HUD" + target.Order + " layout preset changed to " + preset);
        }

        private void OnSettingsLayoutSizeRequested(HudSize size, bool committed)
        {
            ControllerProfile target = _selectedProfile;
            if (target == null) return;
            if (!committed)
            {
                if (target.Size == size && !target.Inherited) return;
                EnsureOwnAppearance(target);
                if (target.Size == size) return;
                target.Size = size;
                UpdateLiveAppearance(target);
                return;
            }
            if (target.Inherited)
            {
                if (EffectiveProfile(target).Size == size) return;
                EnsureOwnAppearance(target);
            }
            if (target.Size != size)
            {
                target.Size = size;
                UpdateLiveAppearance(target);
            }
            SyncAllOverlays();
            SyncSettings();
            SaveSettings();
            AppLog.Write("HUD" + target.Order + " layout size changed to " + size);
        }

        private void OnSettingsBaseColorRequested(Color color)
        {
            ControllerProfile target = _selectedProfile;
            if (target == null) return;
            EnsureOwnAppearance(target);
            target.BaseColor = HudPalette.Opaque(color);
            ApplySelected(true);
            AppLog.Write("HUD" + target.Order + " color 1 changed to " + HudPalette.ToHex(target.BaseColor));
        }

        private void OnSettingsPressedColorRequested(Color color)
        {
            ControllerProfile target = _selectedProfile;
            if (target == null) return;
            EnsureOwnAppearance(target);
            target.PressedColor = HudPalette.Opaque(color);
            ApplySelected(true);
            AppLog.Write("HUD" + target.Order + " color 2 changed to " + HudPalette.ToHex(target.PressedColor));
        }

        private void OnSettingsOpacityRequested(int opacity, bool committed)
        {
            ControllerProfile target = _selectedProfile;
            if (target == null) return;
            opacity = Math.Max(10, Math.Min(100, opacity));
            if (!committed)
            {
                if (EffectiveProfile(target).Opacity == opacity && target.Inherited) return;
                EnsureOwnAppearance(target);
                if (target.Opacity == opacity) return;
                target.Opacity = opacity;
                UpdateLiveAppearance(target);
                return;
            }
            if (target.Inherited)
            {
                if (EffectiveProfile(target).Opacity == opacity) return;
                EnsureOwnAppearance(target);
            }
            if (target.Opacity != opacity)
            {
                target.Opacity = opacity;
                UpdateLiveAppearance(target);
            }
            SyncAllOverlays();
            SyncSettings();
            SaveSettings();
            AppLog.Write("HUD" + target.Order + " opacity changed to " + opacity + "%");
        }

        private void OnSettingsTrailDurationRequested(int durationMs, bool committed)
        {
            ControllerProfile target = _selectedProfile;
            if (target == null) return;
            durationMs = Math.Max(0, Math.Min(StickTrailHistory.MaxDurationMs,
                (durationMs / StickTrailHistory.StepMs) * StickTrailHistory.StepMs));
            if (!committed)
            {
                if (EffectiveProfile(target).StickTrailDurationMs == durationMs && target.Inherited) return;
                EnsureOwnAppearance(target);
                if (target.StickTrailDurationMs == durationMs) return;
                target.StickTrailDurationMs = durationMs;
                UpdateLiveAppearance(target);
                return;
            }
            if (target.Inherited)
            {
                if (EffectiveProfile(target).StickTrailDurationMs == durationMs) return;
                EnsureOwnAppearance(target);
            }
            if (target.StickTrailDurationMs != durationMs)
            {
                target.StickTrailDurationMs = durationMs;
                UpdateLiveAppearance(target);
            }
            SyncAllOverlays();
            SyncSettings();
            SaveSettings();
            AppLog.Write("HUD" + target.Order + " stick trail fade set to " + durationMs + " ms");
        }

        private void OnSettingsTriggerDisplayRequested(TriggerDisplayMode displayMode)
        {
            ControllerProfile target = _selectedProfile;
            if (target == null) return;
            if (target.Inherited && EffectiveProfile(target).TriggerDisplay == displayMode) return;
            EnsureOwnAppearance(target);
            if (target.TriggerDisplay == displayMode) return;
            target.TriggerDisplay = displayMode;
            ApplySelected(true);
            AppLog.Write("HUD" + target.Order + " trigger readout changed to " + displayMode);
        }

        private void OnSettingsDpadShapeRequested(DpadShape shape)
        {
            ControllerProfile target = _selectedProfile;
            if (target == null) return;
            if (target.Inherited && EffectiveProfile(target).DpadShape == shape) return;
            EnsureOwnAppearance(target);
            if (target.DpadShape == shape) return;
            target.DpadShape = shape;
            ApplySelected(true);
            AppLog.Write("HUD" + target.Order + " D-pad shape changed to " + shape);
        }

        private void OnSettingsThemeRequested(UiThemeMode mode)
        {
            if (_configuration.Theme == mode && UiTheme.Mode == mode) return;
            _configuration.Theme = mode;
            UiTheme.Mode = mode;
            _lastSystemLight = UiTheme.IsLight;
            ApplyThemeToWindows();
            SyncSettings();
            SaveSettings();
            AppLog.Write("Application theme changed to " + mode);
        }

        private void ApplyThemeToWindows()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.BackColor = UiTheme.BackColor;
                _settingsForm.Invalidate();
            }
            if (_layoutEditor != null && !_layoutEditor.IsDisposed)
            {
                _layoutEditor.BackColor = UiTheme.BackColor;
                _layoutEditor.Invalidate();
            }
        }

        private void OnSettingsOpenGitHub()
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "https://github.com/syeet5/PadHalo") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AppLog.Write("Could not open GitHub repository: " + ex.Message);
            }
        }

        private void OnSettingsOpenLicense()
        {
            try
            {
                using (LicenseForm form = new LicenseForm())
                {
                    form.ShowDialog(_settingsForm);
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("Could not open license notice: " + ex);
            }
        }

        private void OnSettingsOpenLog()
        {
            try
            {
                string logPath = AppPaths.LogFile;
                if (!File.Exists(logPath)) AppLog.Write("Log opened from settings");
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(logPath)
                    { UseShellExecute = true });
                }
                catch
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("notepad.exe",
                        "\"" + logPath + "\"") { UseShellExecute = true });
                }
                AppLog.Write("Log opened from settings");
            }
            catch (Exception ex)
            {
                AppLog.Write("Could not open log: " + ex.Message);
            }
        }

        private void OnSettingsUninstallRequested()
        {
            string exePath = Application.ExecutablePath;
            string installDir = Path.GetDirectoryName(exePath) ?? AppDomain.CurrentDomain.BaseDirectory;
            string uninstaller = null;
            try
            {
                string[] candidates = Directory.GetFiles(installDir, "unins*.exe");
                for (int i = 0; i < candidates.Length; i++)
                {
                    string name = Path.GetFileName(candidates[i]);
                    if (name.StartsWith("unins", StringComparison.OrdinalIgnoreCase) &&
                        !name.StartsWith("unins_", StringComparison.OrdinalIgnoreCase))
                    {
                        uninstaller = candidates[i];
                        if (name.Equals("unins000.exe", StringComparison.OrdinalIgnoreCase)) break;
                    }
                }
            }
            catch { }
            if (!string.IsNullOrEmpty(uninstaller))
            {
                if (MessageBox.Show(_settingsForm, Loc.T("uninstall.confirm"), Loc.T("uninstall.title"),
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                _deleteLocalDataOnExit = true;
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uninstaller)
                    {
                        UseShellExecute = true,
                        WorkingDirectory = installDir
                    });
                    AppLog.Write("Uninstaller started: " + uninstaller);
                    OnExit(this, EventArgs.Empty);
                }
                catch (Exception ex)
                {
                    _deleteLocalDataOnExit = false;
                    AppLog.Write("Could not start uninstaller: " + ex);
                    MessageBox.Show(_settingsForm, Loc.T("uninstall.missing") + "\n" + ex.Message,
                        Loc.T("uninstall.title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return;
            }

            if (MessageBox.Show(_settingsForm, Loc.T("uninstall.portable"), Loc.T("uninstall.title"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (!string.Equals(Path.GetFileName(exePath), "PadHalo.exe", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(_settingsForm, Loc.T("uninstall.missing"), Loc.T("uninstall.title"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            _deleteLocalDataOnExit = true;
            try
            {
                AppLog.Write("Portable uninstall requested; scheduling program file removal: " + exePath);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe",
                    "/c ping 127.0.0.1 -n 3 >nul & del /f /q \"" + exePath + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
                });
                OnExit(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                _deleteLocalDataOnExit = false;
                AppLog.Write("Could not schedule portable uninstall: " + ex);
                MessageBox.Show(_settingsForm, Loc.T("uninstall.missing") + "\n" + ex.Message,
                    Loc.T("uninstall.title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnSettingsLanguageRequested(AppLanguage language)
        {
            if (_configuration.Language == language && Loc.Current == language) return;
            _configuration.Language = language;
            Loc.Current = language;
            UpdateLocalizedChrome();
            if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.UpdateLanguage(language);
            if (_layoutEditor != null && !_layoutEditor.IsDisposed) _layoutEditor.RefreshLanguage();
            SyncAllOverlays();
            SaveSettings();
            AppLog.Write("Language changed to " + language);
        }

        private void UpdateLocalizedChrome()
        {
            _settingsItem.Text = Loc.T("tray.openSettings");
            _showItem.Text = Loc.T("tray.showHud");
            _exitItem.Text = Loc.T("action.exit");
            _tray.Text = Loc.T("tray.tooltip");
        }

        private void OnSettingsScreenToggleRequested(string deviceName)
        {
            ControllerProfile target = _selectedProfile;
            DisplayInfo display = DisplayCatalog.Find(_displays, deviceName);
            if (target == null || display == null) return;
            bool enabled = target.DisplayScreens.Contains(display.DeviceName);
            if (enabled) target.DisplayScreens.Remove(display.DeviceName);
            else target.DisplayScreens.Add(display.DeviceName);
            target.ShowHud = target.DisplayScreens.Count > 0;
            _answeredPromptMask |= 1 << target.Slot;
            SyncAllOverlays();
            SyncSettings();
            SaveSettings();
            AppLog.Write("HUD" + target.Order + " (" + target.DisplayName + ") " +
                (enabled ? "removed from " : "shown on ") + display.Label + " (" + display.DeviceName + ")");
        }

        private void OnSettingsControllerShowRequested(int slot, bool visible)
        {
            ControllerProfile target = _configuration.FindController(slot);
            if (target == null) return;
            if (visible)
            {
                if (target.DisplayScreens.Count == 0)
                {
                    DisplayInfo defaultScreen = ActiveDisplayInfo();
                    if (defaultScreen != null) target.DisplayScreens.Add(defaultScreen.DeviceName);
                }
            }
            else
            {
                target.DisplayScreens.Clear();
            }
            target.ShowHud = target.DisplayScreens.Count > 0;
            _answeredPromptMask |= 1 << target.Slot;
            SyncAllOverlays();
            SyncSettings();
            SaveSettings();
            AppLog.Write("HUD" + target.Order + " (" + target.DisplayName + ") controller switch=" +
                (target.ShowHud ? "on" : "off") + ", screens=" + target.DisplayScreens.Count);
        }

        /// <summary>
        /// Returns the state that one profile's HUD should draw. The raw XInput
        /// snapshot is copied inside Apply(), so other profiles and the game's
        /// own controller input are untouched.
        /// </summary>
        private static PadState StateForDisplay(ControllerProfile profile, PadState raw)
        {
            return profile != null && profile.Calibration != null ? profile.Calibration.Apply(raw) : raw;
        }

        private void OnSettingsCalibrateControllerRequested(int slot)
        {
            if (_disposed || _exiting) return;
            ControllerProfile profile = _configuration.FindController(slot);
            if (profile == null || _prompting) return;
            _selectedProfile = profile;
            try
            {
                PadCalibration proposed;
                using (CalibrationForm dialog = new CalibrationForm(slot, profile.DisplayName,
                           profile.EffectiveStyle, profile.Calibration,
                           delegate { return _lastStates[slot]; }))
                {
                    if (dialog.ShowDialog(_settingsForm) != DialogResult.OK || dialog.Calibration == null) return;
                    proposed = dialog.Calibration.Clone();
                }
                // Calibration belongs only to this physical slot's HUD profiles.
                profile.Calibration = proposed;
                _trails[slot].Clear();
                string prefix = slot.ToString(CultureInfo.InvariantCulture) + "|";
                foreach (KeyValuePair<string, OverlayForm> pair in _overlays)
                {
                    if (pair.Key.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        pair.Value.SetState(StateForDisplay(profile, _lastStates[slot]));
                    }
                }
                RefreshEditorModel();
                SaveSettings();
                SyncSettings();
                AppLog.Write("Calibration saved for HUD" + profile.Order + " (" + profile.DisplayName +
                    "): triggers=" + proposed.TriggersCalibrated + ", sticks=" + proposed.SticksCalibrated);
            }
            catch (Exception ex)
            {
                AppLog.Write("Calibration failed: " + ex);
                MessageBox.Show(_settingsForm, Loc.F("cal.error", ex.Message), Loc.T("cal.title"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnSettingsControllerSelected(int slot)
        {
            ControllerProfile profile = _configuration.FindController(slot);
            if (profile == null) return;
            _selectedProfile = profile;
            SyncSettings();
            RefreshEditorModel();
        }

        private void OnSettingsControllerRename(int slot, string name)
        {
            ControllerProfile profile = _configuration.FindController(slot);
            if (profile == null) return;
            string cleaned = (name ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (cleaned.Length > 32) cleaned = cleaned.Substring(0, 32).Trim();
            profile.CustomName = cleaned;
            SaveSettings();
            SyncAllOverlays();
            SyncSettings();
            AppLog.Write("Controller renamed: slot=" + slot + ", display=" + profile.DisplayName);
        }

        private void ApplySelected(bool save)
        {
            ControllerProfile target = _selectedProfile;
            if (target != null) RefreshEditorModel();
            // SyncAllOverlays applies every appearance/layout/opacity change
            // once. Calling UpdateLiveAppearance first only caused a duplicate
            // full HUD render immediately before this pass.
            SyncAllOverlays();
            SyncSettings();
            if (save) SaveSettings();
        }

        /// <summary>Redraws just this controller's real HUD(s), without rebuilding settings UI.</summary>
        private void UpdateLiveAppearance(ControllerProfile target)
        {
            if (target == null) return;
            string prefix = target.Slot.ToString(CultureInfo.InvariantCulture) + "|";
            foreach (KeyValuePair<string, OverlayForm> pair in _overlays)
            {
                if (pair.Key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    pair.Value.SetAppearance(target.EffectiveStyle, target.EffectiveLayout, target.Size,
                        target.BaseColor, target.PressedColor, target.TriggerDisplay, target.DpadShape);
                    pair.Value.SetOpacity(target.Opacity);
                }
            }
        }

        private void OnSettingsEditLayoutRequested() { OpenLayoutEditor(); }

        private void RefreshEditorModel()
        {
            LayoutEditorForm editor = _layoutEditor;
            ControllerProfile target = _selectedProfile;
            if (editor == null || editor.IsDisposed || target == null) return;
            ControllerProfile model = EffectiveProfile(target);
            editor.SetModel(model.Custom, model.CustomStyle, _configuration.SnapToGrid,
                target.Inherited ? new PadState() : StateForDisplay(target, _lastStates[target.Slot]),
                model.BaseColor, model.PressedColor, model.TriggerDisplay, model.DpadShape);
        }

        private void OpenLayoutEditor()
        {
            if (_disposed || _exiting) return;
            try
            {
                ControllerProfile target = _selectedProfile;
                if (target == null) return;
                ControllerProfile current = EffectiveProfile(target);
                if (current.Preset != HudLayoutPreset.Custom)
                {
                    EnsureOwnAppearance(target);
                    target.CustomStyle = current.EffectiveStyle;
                    target.Preset = HudLayoutPreset.Custom;
                    ApplySelected(true);
                    AppLog.Write("Editing custom layout for HUD" + target.Order + ", style " + target.CustomStyle);
                }
                if (_layoutEditor == null || _layoutEditor.IsDisposed)
                {
                    _layoutEditor = new LayoutEditorForm();
                    _layoutEditor.LayoutChanged += OnEditorLayoutChanged;
                    _layoutEditor.SnapToGridChanged += OnEditorSnapToGridChanged;
                    _layoutEditor.FormClosed += OnEditorClosed;
                }
                _layoutEditor.RefreshLanguage();
                RefreshEditorModel();
                if (!_layoutEditor.Visible) _layoutEditor.Show();
                if (_layoutEditor.WindowState == FormWindowState.Minimized) _layoutEditor.WindowState = FormWindowState.Normal;
                _layoutEditor.Activate();
                _layoutEditor.BringToFront();
            }
            catch (Exception ex)
            {
                AppLog.Write("Could not open layout editor: " + ex);
                MessageBox.Show(Loc.F("err.openEditor", ex.Message), "PadHalo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnEditorLayoutChanged(HudLayout layout, ControllerStyle style, bool committed)
        {
            ControllerProfile target = _selectedProfile;
            if (target == null) return;
            EnsureOwnAppearance(target);
            target.CustomStyle = style;
            target.Custom = layout.Clone();
            target.Preset = HudLayoutPreset.Custom;
            if (committed)
            {
                // One full sync is enough at the end of a drag gesture.
                SyncAllOverlays();
                SyncSettings();
                SaveSettings();
                AppLog.Write("Custom layout saved for HUD" + target.Order + ": visible=" + layout.VisibleCount + ", style=" + style);
                return;
            }
            // Live drag only redraws this HUD's visible screen copies. Other
            // controllers and the rest of the app are not rebuilt on every move.
            string prefix = target.Slot.ToString(CultureInfo.InvariantCulture) + "|";
            foreach (KeyValuePair<string, OverlayForm> pair in _overlays)
            {
                if (pair.Key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    pair.Value.SetAppearance(style, target.Custom, target.Size, target.BaseColor, target.PressedColor,
                        target.TriggerDisplay, target.DpadShape);
                }
            }
            SyncSettings();
        }

        private void OnEditorSnapToGridChanged(bool enabled)
        {
            _configuration.SnapToGrid = enabled;
            SaveSettings();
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

        private void OnSettingsExitRequested() { OnExit(this, EventArgs.Empty); }

        private void OnTrayClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) OpenSettings();
        }

        private void OnToggleVisibility(object sender, EventArgs e) { SetMasterVisible(_hidden); }

        private void OnGlobalHotkeyPressed(ShortcutAction action)
        {
            if (_disposed || _exiting) return;
            if (action == ShortcutAction.ToggleHud) SetMasterVisible(_hidden);
            else if (action == ShortcutAction.SizeUp) AdjustSelectedSize(1);
            else if (action == ShortcutAction.SizeDown) AdjustSelectedSize(-1);
            else if (action == ShortcutAction.OpacityUp) AdjustSelectedOpacity(5);
            else if (action == ShortcutAction.OpacityDown) AdjustSelectedOpacity(-5);
        }

        private ControllerProfile ShortcutTarget()
        {
            return _selectedProfile != null ? _selectedProfile : _configuration.PrimaryProfile;
        }

        private void AdjustSelectedSize(int delta)
        {
            ControllerProfile target = ShortcutTarget();
            if (target == null) return;
            HudSize[] steps = HudGeometry.SizeSteps;
            int index = Array.IndexOf(steps, EffectiveProfile(target).Size);
            if (index < 0) return;
            int next = Math.Max(0, Math.Min(steps.Length - 1, index + delta));
            if (next == index) return;
            EnsureOwnAppearance(target);
            target.Size = steps[next];
            UpdateLiveAppearance(target);
            RefreshEditorModel();
            SyncSettings();
            SaveSettings();
            AppLog.Write("Global hotkey adjusted HUD" + target.Order + " size to " + steps[next]);
        }

        private void AdjustSelectedOpacity(int delta)
        {
            ControllerProfile target = ShortcutTarget();
            if (target == null) return;
            int current = EffectiveProfile(target).Opacity;
            int next = Math.Max(10, Math.Min(100, current + delta));
            if (next == current) return;
            EnsureOwnAppearance(target);
            target.Opacity = next;
            UpdateLiveAppearance(target);
            RefreshEditorModel();
            SyncSettings();
            SaveSettings();
            AppLog.Write("Global hotkey adjusted HUD" + target.Order + " opacity to " + next + "%");
        }

        private void OnSettingsShortcutsRequested()
        {
            if (_disposed || _exiting) return;
            bool accepted = false;
            _hotkeys.Suspend();
            try
            {
                using (ShortcutEditorForm dialog = new ShortcutEditorForm(_configuration.Shortcuts))
                {
                    if (dialog.ShowDialog(_settingsForm) == DialogResult.OK)
                    {
                        _configuration.Shortcuts.CopyFrom(dialog.Shortcuts);
                        accepted = true;
                        SaveSettings();
                    }
                }
            }
            finally
            {
                bool[] registered = _hotkeys.Apply(_configuration.Shortcuts, _configuration.ShortcutsEnabled);
                if (accepted && _configuration.ShortcutsEnabled) ReportHotkeyRegistrationFailures(registered);
            }
        }

        private void ReportHotkeyRegistrationFailures(bool[] registered)
        {
            List<string> failures = new List<string>();
            for (int i = 0; i < ShortcutCatalog.Actions.Length; i++)
            {
                ShortcutAction action = ShortcutCatalog.Actions[i];
                bool failed = i >= registered.Length || !registered[i];
                if (failed && _configuration.Shortcuts.Get(action).IsSet)
                    failures.Add(Loc.T(ShortcutCatalog.TitleKey(action)));
            }
            if (failures.Count > 0)
            {
                string list = string.Join("\n· ", failures.ToArray());
                MessageBox.Show(_settingsForm, Loc.F("hotkey.unavailable", list),
                    Loc.T("hotkey.title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnSettingsShortcutsEnabledRequested(bool enabled)
        {
            if (_configuration.ShortcutsEnabled == enabled) return;
            _configuration.ShortcutsEnabled = enabled;
            bool[] registered = _hotkeys.Apply(_configuration.Shortcuts, enabled);
            SaveSettings();
            SyncSettings();
            AppLog.Write("Global shortcuts " + (enabled ? "enabled" : "disabled") + " by preference.");
            if (enabled) ReportHotkeyRegistrationFailures(registered);
        }

        private void OnSettingsUpdateIntervalRequested(UpdateCheckInterval interval)
        {
            if (_configuration.UpdateInterval == interval) return;
            _configuration.UpdateInterval = interval;
            _configuration.UpdateNotifiedVersion = string.Empty;
            SaveSettings();
            SyncSettings();
            AppLog.Write("Automatic update check interval changed to " + UpdatePolicy.ToStorage(interval));
            StartScheduledUpdateCheckIfDue();
        }

        private void OnSettingsCheckUpdatesRequested()
        {
            StartUpdateCheck(true);
        }

        private void StartScheduledUpdateCheckIfDue()
        {
            if (_disposed || _exiting || _updateChecking) return;
            if (!UpdatePolicy.IsDue(_configuration.UpdateInterval, _configuration.LastUpdateCheckUtc,
                    DateTime.UtcNow))
            {
                return;
            }
            StartUpdateCheck(false);
        }

        private void StartUpdateCheck(bool manual)
        {
            if (_disposed || _exiting || _updateChecking) return;
            _updateChecking = true;
            _updateFailure = UpdateCheckFailure.None;
            SyncSettings();
            AppLog.Write((manual ? "Manual" : "Automatic") + " update check started. current=" +
                UpdateChecker.CurrentVersionText + ", interval=" + UpdatePolicy.ToStorage(_configuration.UpdateInterval));
            Version currentVersion = UpdateChecker.CurrentAssemblyVersion;
            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateCheckResult result = UpdateChecker.CheckLatest(currentVersion);
                try
                {
                    OverlayForm owner = _hotkeyForm;
                    if (owner != null && owner.IsHandleCreated)
                    {
                        owner.BeginInvoke(new Action(delegate { ApplyUpdateCheckResult(result, manual); }));
                    }
                }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { }
            });
        }

        private void ApplyUpdateCheckResult(UpdateCheckResult result, bool manual)
        {
            if (_disposed || _exiting || result == null) return;
            _updateChecking = false;
            if (!result.Succeeded)
            {
                _updateFailure = result.Failure;
                SyncSettings();
                AppLog.Write("Update check failed (" + result.Failure + "): " + result.ErrorMessage);
                if (manual) ShowUpdateFailure(result);
                return;
            }

            _updateFailure = UpdateCheckFailure.None;
            _configuration.LastUpdateCheckUtc = DateTime.UtcNow;
            _configuration.LatestKnownUpdateVersion = result.LatestVersion;
            if (!result.UpdateAvailable) _configuration.UpdateNotifiedVersion = string.Empty;
            bool notify = result.UpdateAvailable &&
                          (manual || !string.Equals(_configuration.UpdateNotifiedVersion,
                              result.LatestVersion, StringComparison.OrdinalIgnoreCase));
            if (result.UpdateAvailable && notify) _configuration.UpdateNotifiedVersion = result.LatestVersion;
            SaveSettings();
            SyncSettings();
            AppLog.Write("Update check succeeded: current=" + UpdateChecker.CurrentVersionText +
                ", latest=" + result.LatestVersion + ", updateAvailable=" + result.UpdateAvailable);
            if (notify) ShowUpdateAvailable(result);
            else if (manual) ShowUpToDate(result);
        }

        private IWin32Window DialogOwner()
        {
            return _settingsForm != null && !_settingsForm.IsDisposed ? (IWin32Window)_settingsForm : null;
        }

        private void ShowUpdateAvailable(UpdateCheckResult result)
        {
            DialogResult answer = MessageBox.Show(DialogOwner(),
                Loc.F("update.availableMessage", result.LatestVersion, UpdateChecker.CurrentVersionText),
                Loc.T("update.availableTitle"), MessageBoxButtons.YesNo, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1);
            if (answer == DialogResult.Yes) OpenReleasePage(result.ReleaseUrl);
        }

        private void ShowUpToDate(UpdateCheckResult result)
        {
            MessageBox.Show(DialogOwner(), Loc.F("update.latestMessage", UpdateChecker.CurrentVersionText),
                Loc.T("update.latestTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ShowUpdateFailure(UpdateCheckResult result)
        {
            string message;
            if (result.Failure == UpdateCheckFailure.Http)
                message = Loc.F("update.failedHttp", result.HttpStatusCode);
            else if (result.Failure == UpdateCheckFailure.InvalidResponse)
                message = Loc.F("update.failedInvalid", result.ErrorMessage);
            else
                message = Loc.F("update.failedNetwork", result.ErrorMessage);
            MessageBox.Show(DialogOwner(), message, Loc.T("update.failedTitle"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void OpenReleasePage(string url)
        {
            if (!UpdateChecker.IsSafeReleaseUrl(url))
            {
                AppLog.Write("Refused to open an unexpected update URL: " + url);
                return;
            }
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url)
                { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AppLog.Write("Could not open the release page: " + ex.Message);
            }
        }

        /// <summary>Master visibility for the hotkey/tray menu; per-screen switches stay untouched.</summary>
        private void SetMasterVisible(bool visible)
        {
            if (_disposed || _exiting) return;
            if (visible == !_hidden)
            {
                SyncSettings();
                return;
            }
            _hidden = !visible;
            _showItem.Checked = !_hidden;
            SyncAllOverlays();
            AppLog.Write(_hidden ? "All HUDs hidden (master)" : "HUDs shown (master)");
        }

        private void SyncSettings()
        {
            SettingsForm settings = _settingsForm;
            if (settings == null || settings.IsDisposed) return;
            DisplayInfo active = ActiveDisplayInfo();
            int connected = CountConnected(_lastStates);
            settings.UpdateConnection(connected);

            List<ControllerViewState> views = new List<ControllerViewState>();
            List<HudMarkerState> markers = new List<HudMarkerState>();
            for (int i = 0; i < _configuration.Controllers.Count; i++)
            {
                ControllerProfile profile = _configuration.Controllers[i];
                bool isConnected = _lastStates[profile.Slot].Connected;
                ControllerViewState view = new ControllerViewState();
                view.Slot = profile.Slot;
                view.Order = profile.Order;
                view.CustomName = profile.CustomName;
                view.DetectedModel = profile.DetectedModel;
                view.Connected = isConnected;
                view.ShowHud = profile.DisplayScreens.Count > 0;
                view.EnabledScreens = new string[profile.DisplayScreens.Count];
                profile.DisplayScreens.CopyTo(view.EnabledScreens);
                views.Add(view);
                if (_hidden || !isConnected) continue;
                for (int d = 0; d < _displays.Length; d++)
                {
                    DisplayInfo display = _displays[d];
                    if (!profile.DisplayScreens.Contains(display.DeviceName)) continue;
                    HudMarkerState marker = new HudMarkerState();
                    marker.Slot = profile.Slot;
                    marker.Order = profile.Order;
                    marker.ScreenDeviceName = display.DeviceName;
                    marker.Position = PositionFor(profile);
                    marker.Size = EffectiveProfile(profile).Size;
                    marker.Label = _configuration.Controllers.Count > 1 ? "HUD" + profile.Order : "HUD";
                    markers.Add(marker);
                }
            }
            settings.UpdateControllers(views.ToArray(), _selectedProfile != null ? _selectedProfile.Slot : -1);
            settings.UpdateHudMarkers(markers.ToArray());
            settings.UpdateDisplays(_displays, _configuration.ActiveScreen);

            ControllerProfile target = _selectedProfile;
            ControllerProfile effective = EffectiveProfile(target);
            if (target != null && effective != null)
            {
                settings.UpdateState(target.DisplayScreens.Count > 0, PositionFor(target), connected > 0,
                    effective.Preset, effective.Size, effective.BaseColor, effective.PressedColor, effective.Opacity,
                    effective.TriggerDisplay, effective.DpadShape, effective.StickTrailDurationMs);
            }
            else
            {
                settings.UpdateState(false, new HudPosition(1f, 1f), false,
                    HudLayoutPreset.Xbox, HudSize.Medium, HudPalette.DefaultBaseColor,
                    HudPalette.DefaultPressedColor, 100, TriggerDisplayMode.Percent, DpadShape.Chevron,
                    StickTrailHistory.DefaultDurationMs);
            }
            settings.UpdatePreferences(_configuration.ShortcutsEnabled, _configuration.UpdateInterval,
                _updateChecking, _configuration.LastUpdateCheckUtc, _configuration.LatestKnownUpdateVersion,
                _updateFailure);
        }

        private void OnExit(object sender, EventArgs e)
        {
            if (_exiting || _disposed) return;
            _exiting = true;
            AppLog.Write("PadHalo exiting");
            _timer.Stop();
            _tray.Visible = false;
            if (_hotkeys != null) _hotkeys.Dispose();
            if (_layoutEditor != null && !_layoutEditor.IsDisposed) _layoutEditor.Close();
            if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.Close();
            foreach (KeyValuePair<string, OverlayForm> pair in _overlays)
            {
                if (!pair.Value.IsDisposed) pair.Value.Close();
            }
            if (_hotkeyForm != null && !_hotkeyForm.IsDisposed) _hotkeyForm.Close();
            bool deleteData = _deleteLocalDataOnExit;
            _deleteLocalDataOnExit = false;
            if (deleteData)
            {
                string error;
                if (!LocalDataCleanup.DeleteAll(out error) && !_disposed)
                {
                    MessageBox.Show(Loc.F("uninstall.deleteFailed", error), Loc.T("uninstall.title"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            ExitThread();
        }

        private static Icon LoadIcon()
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            using (Stream stream = assembly.GetManifestResourceStream("PadHalo.app.ico"))
            {
                if (stream != null) return new Icon(stream, SystemInformation.SmallIconSize);
            }
            return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true;
                if (_timer != null) { _timer.Stop(); _timer.Dispose(); }
                if (_hotkeys != null) _hotkeys.Dispose();
                if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
                if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.Dispose();
                if (_layoutEditor != null && !_layoutEditor.IsDisposed) _layoutEditor.Dispose();
                foreach (KeyValuePair<string, OverlayForm> pair in _overlays)
                {
                    if (!pair.Value.IsDisposed) pair.Value.Dispose();
                }
                if (_hotkeyForm != null && !_hotkeyForm.IsDisposed) _hotkeyForm.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
