using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;

namespace PadHalo
{
    /// <summary>
    /// Position of the overlay's top-left corner, normalised to the room it can
    /// travel inside the primary work area. (0, 0) is top-left, (1, 1) is
    /// bottom-right, and values in between are free pixel-accurate placements.
    /// </summary>
    internal struct HudPosition
    {
        public float X;
        public float Y;

        public HudPosition(float x, float y)
        {
            X = Clamp(x);
            Y = Clamp(y);
        }

        private static float Clamp(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return 0f;
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }

    internal static class AppPaths
    {
        private static string _dataDirectory;

        public static string DataDirectory
        {
            get
            {
                if (_dataDirectory != null)
                {
                    return _dataDirectory;
                }

                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrEmpty(local))
                {
                    local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
                }
                System.Collections.Generic.List<string> candidates =
                    new System.Collections.Generic.List<string>();
                if (!string.IsNullOrEmpty(local))
                {
                    candidates.Add(Path.Combine(local, "PadHalo"));
                }
                // Portable fallback: also works when the host process cannot write AppData.
                candidates.Add(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PadHaloData"));
                candidates.Add(Path.Combine(Path.GetTempPath(), "PadHalo"));

                foreach (string candidate in candidates)
                {
                    try
                    {
                        Directory.CreateDirectory(candidate);
                        string probe = Path.Combine(candidate, ".write-probe-" +
                            System.Diagnostics.Process.GetCurrentProcess().Id);
                        File.WriteAllText(probe, "ok");
                        File.Delete(probe);
                        _dataDirectory = candidate;
                        return _dataDirectory;
                    }
                    catch
                    {
                    }
                }
                _dataDirectory = candidates[0];
                return _dataDirectory;
            }
        }

        public static string SettingsFile
        {
            get { return Path.Combine(DataDirectory, "settings.ini"); }
        }

        public static string LegacyDataDirectory
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PadHaloData"); }
        }

        public static string LogFile
        {
            get { return Path.Combine(DataDirectory, "padhalo.log"); }
        }
    }

    internal static class Settings
    {
        public static void Load(out HudPosition position, out bool hasPosition, out HudConfiguration config)
        {
            position = new HudPosition(1f, 1f);
            hasPosition = false;
            config = new HudConfiguration();
            float x = 1f;
            float y = 1f;
            bool foundX = false;
            bool foundY = false;
            try
            {
                string settingsPath = AppPaths.SettingsFile;
                if (!File.Exists(settingsPath))
                {
                    // Older/restricted launches may have used the portable
                    // fallback before AppData became writable. Pick that file up
                    // once so custom layouts are not lost after an upgrade.
                    string legacy = Path.Combine(AppPaths.LegacyDataDirectory, "settings.ini");
                    if (File.Exists(legacy))
                    {
                        settingsPath = legacy;
                    }
                }
                if (File.Exists(settingsPath))
                {
                    string[] lines = File.ReadAllLines(settingsPath);
                    foreach (string raw in lines)
                    {
                        string line = raw.Trim();
                        int separator = line.IndexOf('=');
                        if (separator <= 0)
                        {
                            continue;
                        }
                        string key = line.Substring(0, separator).Trim();
                        string value = line.Substring(separator + 1).Trim();
                        if (string.Equals(key, "positionx", StringComparison.OrdinalIgnoreCase) &&
                            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out x))
                        {
                            foundX = true;
                        }
                        else if (string.Equals(key, "positiony", StringComparison.OrdinalIgnoreCase) &&
                                 float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out y))
                        {
                            foundY = true;
                        }
                        else if (string.Equals(key, "layout", StringComparison.OrdinalIgnoreCase))
                        {
                            HudLayoutPreset parsed;
                            if (Enum.TryParse<HudLayoutPreset>(value, true, out parsed) &&
                                HudGeometry.IsValidPreset(parsed))
                            {
                                config.Preset = parsed;
                            }
                        }
                        else if (string.Equals(key, "layoutsize", StringComparison.OrdinalIgnoreCase))
                        {
                            HudSize parsed;
                            if (Enum.TryParse<HudSize>(value, true, out parsed) &&
                                Enum.IsDefined(typeof(HudSize), parsed))
                            {
                                config.Size = parsed;
                            }
                        }
                        else if (string.Equals(key, "customstyle", StringComparison.OrdinalIgnoreCase))
                        {
                            ControllerStyle parsed;
                            if (Enum.TryParse<ControllerStyle>(value, true, out parsed) &&
                                Enum.IsDefined(typeof(ControllerStyle), parsed))
                            {
                                config.CustomStyle = parsed;
                            }
                        }
                        else if (string.Equals(key, "dpreshape", StringComparison.OrdinalIgnoreCase))
                        {
                            DpadShape parsedShape;
                            if (Enum.TryParse<DpadShape>(value, true, out parsedShape) &&
                                Enum.IsDefined(typeof(DpadShape), parsedShape))
                            {
                                config.DpadShape = parsedShape;
                            }
                        }
                        else if (string.Equals(key, "trailms", StringComparison.OrdinalIgnoreCase))
                        {
                            int trailMs;
                            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out trailMs))
                            {
                                config.StickTrailDurationMs = Math.Max(0, Math.Min(StickTrailHistory.MaxDurationMs, trailMs));
                            }
                        }
                        else if (key.StartsWith("hotkey.", StringComparison.OrdinalIgnoreCase))
                        {
                            ShortcutAction action;
                            if (Enum.TryParse<ShortcutAction>(key.Substring(7), true, out action) &&
                                Enum.IsDefined(typeof(ShortcutAction), action))
                            {
                                config.Shortcuts.Set(action, ShortcutCatalog.FromStorage(value));
                            }
                        }
                        else if (string.Equals(key, "shortcutsenabled", StringComparison.OrdinalIgnoreCase))
                        {
                            if (value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(value, "on", StringComparison.OrdinalIgnoreCase))
                            {
                                config.ShortcutsEnabled = true;
                            }
                            else if (value == "0" || string.Equals(value, "false", StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(value, "no", StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(value, "off", StringComparison.OrdinalIgnoreCase))
                            {
                                config.ShortcutsEnabled = false;
                            }
                        }
                        else if (string.Equals(key, "update.interval", StringComparison.OrdinalIgnoreCase))
                        {
                            UpdateCheckInterval interval;
                            if (UpdatePolicy.TryParseInterval(value, out interval))
                            {
                                config.UpdateInterval = interval;
                            }
                        }
                        else if (string.Equals(key, "update.lastcheck", StringComparison.OrdinalIgnoreCase))
                        {
                            DateTime lastCheck;
                            if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out lastCheck))
                            {
                                config.LastUpdateCheckUtc = lastCheck.ToUniversalTime();
                            }
                        }
                        else if (string.Equals(key, "update.latestversion", StringComparison.OrdinalIgnoreCase))
                        {
                            Version latestVersion;
                            if (UpdateChecker.TryParseReleaseVersion(value, out latestVersion))
                            {
                                config.LatestKnownUpdateVersion = UpdateChecker.FormatVersion(latestVersion);
                            }
                        }
                        else if (string.Equals(key, "update.notifiedversion", StringComparison.OrdinalIgnoreCase))
                        {
                            Version notifiedVersion;
                            if (UpdateChecker.TryParseReleaseVersion(value, out notifiedVersion))
                            {
                                config.UpdateNotifiedVersion = UpdateChecker.FormatVersion(notifiedVersion);
                            }
                        }
                        else if (string.Equals(key, "snapgrid", StringComparison.OrdinalIgnoreCase))
                        {
                            config.SnapToGrid = value == "1" ||
                                string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
                        }
                        else if (string.Equals(key, "theme", StringComparison.OrdinalIgnoreCase))
                        {
                            UiThemeMode parsedTheme;
                            if (Enum.TryParse<UiThemeMode>(value, true, out parsedTheme) &&
                                Enum.IsDefined(typeof(UiThemeMode), parsedTheme))
                            {
                                config.Theme = parsedTheme;
                            }
                        }
                        else if (string.Equals(key, "color1", StringComparison.OrdinalIgnoreCase))
                        {
                            Color parsedColor;
                            if (HudPalette.TryParseHex(value, out parsedColor))
                            {
                                config.BaseColor = parsedColor;
                            }
                        }
                        else if (string.Equals(key, "color2", StringComparison.OrdinalIgnoreCase))
                        {
                            Color parsedColor;
                            if (HudPalette.TryParseHex(value, out parsedColor))
                            {
                                config.PressedColor = parsedColor;
                            }
                        }
                        else if (string.Equals(key, "language", StringComparison.OrdinalIgnoreCase))
                        {
                            AppLanguage parsedLanguage;
                            if (Loc.TryParse(value, out parsedLanguage))
                            {
                                config.Language = parsedLanguage;
                            }
                        }
                        else if (string.Equals(key, "screen", StringComparison.OrdinalIgnoreCase))
                        {
                            config.ActiveScreen = value;
                        }
                        else if (string.Equals(key, "nextcontrollerorder", StringComparison.OrdinalIgnoreCase))
                        {
                            int nextOrder;
                            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out nextOrder) &&
                                nextOrder > 0)
                            {
                                config.NextControllerOrder = nextOrder;
                            }
                        }
                        else if (key.StartsWith("controller.", StringComparison.OrdinalIgnoreCase))
                        {
                            LoadControllerValue(config, key, value);
                        }
                        else if (key.StartsWith("screenposition.", StringComparison.OrdinalIgnoreCase))
                        {
                            string deviceName = key.Substring("screenposition.".Length);
                            string[] parts = value.Split(',');
                            float px;
                            float py;
                            if (!string.IsNullOrEmpty(deviceName) && parts.Length == 2 &&
                                float.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out px) &&
                                float.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out py))
                            {
                                config.ScreenPositions[deviceName] = new HudPosition(px, py);
                            }
                        }
                        else if (key.StartsWith("custom.", StringComparison.OrdinalIgnoreCase))
                        {
                            HudElement element;
                            if (!Enum.TryParse<HudElement>(key.Substring(7), true, out element))
                            {
                                continue;
                            }
                            string[] parts = value.Split(',');
                            float ex;
                            float ey;
                            if (parts.Length == 3 &&
                                float.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out ex) &&
                                float.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out ey))
                            {
                                string visibleText = parts[0].Trim();
                                bool visible = visibleText == "1" ||
                                    string.Equals(visibleText, "true", StringComparison.OrdinalIgnoreCase);
                                config.Custom.Set(element, new ElementLayout(visible, ex, ey));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("Could not read settings: " + ex.Message);
            }
            if (foundX && foundY)
            {
                position = new HudPosition(x, y);
                hasPosition = true;
            }
            NormalizeControllerProfiles(config);
        }

        private static void LoadControllerValue(HudConfiguration config, string key, string value)
        {
            string payload = key.Substring("controller.".Length);
            int separator = payload.IndexOf('.');
            if (separator <= 0) return;
            int slot;
            if (!int.TryParse(payload.Substring(0, separator), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out slot) || slot < 0 || slot >= InputReader.Capacity)
            {
                return;
            }
            string property = payload.Substring(separator + 1);
            ControllerProfile profile = config.FindController(slot);
            if (profile == null)
            {
                profile = new ControllerProfile();
                profile.Slot = slot;
                profile.Order = 0;
                profile.Inherited = true;
                profile.ShowHud = false;
                config.Controllers.Add(profile);
            }

            if (string.Equals(property, "order", StringComparison.OrdinalIgnoreCase))
            {
                int order;
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out order) && order > 0)
                {
                    profile.Order = order;
                }
            }
            else if (string.Equals(property, "name", StringComparison.OrdinalIgnoreCase))
            {
                profile.CustomName = (value ?? string.Empty).Trim();
            }
            else if (string.Equals(property, "model", StringComparison.OrdinalIgnoreCase))
            {
                profile.DetectedModel = ControllerModels.FriendlyName(value);
            }
            else if (string.Equals(property, "showhud", StringComparison.OrdinalIgnoreCase))
            {
                profile.ShowHud = value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
            }
            else if (string.Equals(property, "inherited", StringComparison.OrdinalIgnoreCase))
            {
                profile.Inherited = value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
            }
            else if (string.Equals(property, "preset", StringComparison.OrdinalIgnoreCase))
            {
                HudLayoutPreset preset;
                if (Enum.TryParse<HudLayoutPreset>(value, true, out preset) && HudGeometry.IsValidPreset(preset))
                {
                    profile.Preset = preset;
                }
            }
            else if (string.Equals(property, "size", StringComparison.OrdinalIgnoreCase))
            {
                HudSize size;
                if (Enum.TryParse<HudSize>(value, true, out size) && Enum.IsDefined(typeof(HudSize), size))
                {
                    profile.Size = size;
                }
            }
            else if (string.Equals(property, "customstyle", StringComparison.OrdinalIgnoreCase))
            {
                ControllerStyle style;
                if (Enum.TryParse<ControllerStyle>(value, true, out style) &&
                    Enum.IsDefined(typeof(ControllerStyle), style))
                {
                    profile.CustomStyle = style;
                }
            }
            else if (string.Equals(property, "color1", StringComparison.OrdinalIgnoreCase))
            {
                Color color;
                if (HudPalette.TryParseHex(value, out color)) profile.BaseColor = color;
            }
            else if (string.Equals(property, "color2", StringComparison.OrdinalIgnoreCase))
            {
                Color color;
                if (HudPalette.TryParseHex(value, out color)) profile.PressedColor = color;
            }
            else if (string.Equals(property, "dpreshape", StringComparison.OrdinalIgnoreCase))
            {
                DpadShape shape;
                if (Enum.TryParse<DpadShape>(value, true, out shape) &&
                    Enum.IsDefined(typeof(DpadShape), shape))
                {
                    profile.DpadShape = shape;
                }
            }
            else if (string.Equals(property, "trailms", StringComparison.OrdinalIgnoreCase))
            {
                int trailMs;
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out trailMs))
                {
                    profile.StickTrailDurationMs = Math.Max(0, Math.Min(StickTrailHistory.MaxDurationMs, trailMs));
                }
            }
            else if (string.Equals(property, "opacity", StringComparison.OrdinalIgnoreCase))
            {
                int opacity;
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out opacity))
                {
                    profile.Opacity = Math.Max(10, Math.Min(100, opacity));
                }
            }
            else if (string.Equals(property, "triggerdisplay", StringComparison.OrdinalIgnoreCase))
            {
                TriggerDisplayMode displayMode;
                if (Enum.TryParse<TriggerDisplayMode>(value, true, out displayMode) &&
                    Enum.IsDefined(typeof(TriggerDisplayMode), displayMode))
                {
                    profile.TriggerDisplay = displayMode;
                }
            }
            else if (property.StartsWith("cal.", StringComparison.OrdinalIgnoreCase))
            {
                LoadCalibrationValue(profile.Calibration, property.Substring(4), value);
            }
            else if (property.StartsWith("custom.", StringComparison.OrdinalIgnoreCase))
            {
                HudElement element;
                if (!Enum.TryParse<HudElement>(property.Substring(7), true, out element)) return;
                string[] parts = value.Split(',');
                float ex;
                float ey;
                if (parts.Length == 3 &&
                    float.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out ex) &&
                    float.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out ey))
                {
                    string visibleText = parts[0].Trim();
                    bool visible = visibleText == "1" ||
                        string.Equals(visibleText, "true", StringComparison.OrdinalIgnoreCase);
                    profile.Custom.Set(element, new ElementLayout(visible, ex, ey));
                }
            }
            else if (string.Equals(property, "position", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = value.Split(',');
                float px;
                float py;
                if (parts.Length == 2 &&
                    float.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out px) &&
                    float.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out py))
                {
                    profile.Position = new HudPosition(px, py);
                    profile.HasPosition = true;
                }
            }
            else if (property.StartsWith("displayscreen.", StringComparison.OrdinalIgnoreCase))
            {
                string deviceName = property.Substring("displayscreen.".Length);
                bool shown = value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
                if (!string.IsNullOrEmpty(deviceName))
                {
                    if (shown) profile.DisplayScreens.Add(deviceName);
                    else profile.DisplayScreens.Remove(deviceName);
                }
            }
            else if (property.StartsWith("position.", StringComparison.OrdinalIgnoreCase))
            {
                string deviceName = property.Substring("position.".Length);
                string[] parts = value.Split(',');
                float px;
                float py;
                if (!string.IsNullOrEmpty(deviceName) && parts.Length == 2 &&
                    float.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out px) &&
                    float.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out py))
                {
                    profile.ScreenPositions[deviceName] = new HudPosition(px, py);
                }
            }
        }

        private static void LoadCalibrationValue(PadCalibration calibration, string property, string value)
        {
            string[] parts = (value ?? string.Empty).Split(',');
            int a, b, c, d;
            if (string.Equals(property, "triggers", StringComparison.OrdinalIgnoreCase))
            {
                calibration.TriggersCalibrated = value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
            }
            else if (string.Equals(property, "sticks", StringComparison.OrdinalIgnoreCase))
            {
                calibration.SticksCalibrated = value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
            }
            else if ((string.Equals(property, "lt", StringComparison.OrdinalIgnoreCase) ||
                      string.Equals(property, "rt", StringComparison.OrdinalIgnoreCase)) && parts.Length == 2 &&
                     int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out a) &&
                     int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out b) &&
                     a >= 0 && b <= 255 && b > a)
            {
                if (property[0] == 'l' || property[0] == 'L')
                {
                    calibration.LeftTriggerMin = a; calibration.LeftTriggerMax = b;
                }
                else
                {
                    calibration.RightTriggerMin = a; calibration.RightTriggerMax = b;
                }
            }
            else if ((string.Equals(property, "leftcenter", StringComparison.OrdinalIgnoreCase) ||
                      string.Equals(property, "rightcenter", StringComparison.OrdinalIgnoreCase)) && parts.Length == 2 &&
                     int.TryParse(parts[0].Trim(), out a) && int.TryParse(parts[1].Trim(), out b) &&
                     a >= -32768 && a <= 32767 && b >= -32768 && b <= 32767)
            {
                if (property[0] == 'l' || property[0] == 'L') { calibration.LeftCenterX = a; calibration.LeftCenterY = b; }
                else { calibration.RightCenterX = a; calibration.RightCenterY = b; }
            }
            else if ((string.Equals(property, "leftrange", StringComparison.OrdinalIgnoreCase) ||
                      string.Equals(property, "rightrange", StringComparison.OrdinalIgnoreCase)) && parts.Length == 4 &&
                     int.TryParse(parts[0].Trim(), out a) && int.TryParse(parts[1].Trim(), out b) &&
                     int.TryParse(parts[2].Trim(), out c) && int.TryParse(parts[3].Trim(), out d) &&
                     a >= 512 && b >= 512 && c >= 512 && d >= 512 && a <= 65535 && b <= 65535 && c <= 65535 && d <= 65535)
            {
                if (property[0] == 'l' || property[0] == 'L')
                {
                    calibration.LeftNegX = a; calibration.LeftPosX = b;
                    calibration.LeftNegY = c; calibration.LeftPosY = d;
                }
                else
                {
                    calibration.RightNegX = a; calibration.RightPosX = b;
                    calibration.RightNegY = c; calibration.RightPosY = d;
                }
            }
            else if (string.Equals(property, "buttons", StringComparison.OrdinalIgnoreCase))
            {
                calibration.ButtonMap = PadCalibration.ParseButtonMap(value);
            }
        }

        private static void NormalizeControllerProfiles(HudConfiguration config)
        {
            // Orders are stable, unique and start at 1. Older/hand-edited files
            // may omit them, so mint deterministic values for any gaps.
            int maxOrder = 0;
            for (int i = 0; i < config.Controllers.Count; i++)
            {
                ControllerProfile p = config.Controllers[i];
                if (p.Order > maxOrder) maxOrder = p.Order;
                if (p.Order < 1)
                {
                    p.Order = ++maxOrder;
                }
            }
            config.Controllers.Sort(delegate(ControllerProfile a, ControllerProfile b)
            {
                int byOrder = a.Order.CompareTo(b.Order);
                return byOrder != 0 ? byOrder : a.Slot.CompareTo(b.Slot);
            });
            int unique = 0;
            for (int i = 0; i < config.Controllers.Count; i++)
            {
                ControllerProfile p = config.Controllers[i];
                if (p.Order <= unique) p.Order = ++maxOrder;
                unique = p.Order;
                // v1.5 stored a global show flag and per-screen positions. Migrate
                // it to per-screen switches plus one canonical ratio (screen 1).
                if (p.DisplayScreens.Count == 0 && p.ShowHud && !string.IsNullOrEmpty(config.ActiveScreen))
                {
                    p.DisplayScreens.Add(config.ActiveScreen);
                }
                if (!p.HasPosition)
                {
                    HudPosition legacy;
                    if (!string.IsNullOrEmpty(config.ActiveScreen) &&
                        p.ScreenPositions.TryGetValue(config.ActiveScreen, out legacy))
                    {
                        p.Position = legacy;
                        p.HasPosition = true;
                    }
                    else if (p.ScreenPositions.Count > 0)
                    {
                        foreach (KeyValuePair<string, HudPosition> pair in p.ScreenPositions)
                        {
                            p.Position = pair.Value;
                            p.HasPosition = true;
                            break;
                        }
                    }
                }
                p.ShowHud = p.DisplayScreens.Count > 0;
            }
            config.NextControllerOrder = Math.Max(config.NextControllerOrder, maxOrder + 1);
        }

        public static void Save(HudPosition position, HudConfiguration config)
        {
            try
            {
                ControllerProfile primary = config.PrimaryProfile;
                if (primary != null)
                {
                    // Keep the v1.4 keys meaningful for the first controller so
                    // older builds can still read a migrated configuration.
                    config.Preset = primary.Preset;
                    config.Size = primary.Size;
                    config.CustomStyle = primary.CustomStyle;
                    config.Custom = primary.Custom;
                    config.BaseColor = primary.BaseColor;
                    config.PressedColor = primary.PressedColor;
                    config.DpadShape = primary.DpadShape;
                    config.StickTrailDurationMs = primary.StickTrailDurationMs;
                    config.ScreenPositions.Clear();
                    if (!string.IsNullOrEmpty(config.ActiveScreen))
                    {
                        config.ScreenPositions[config.ActiveScreen] = primary.HasPosition ? primary.Position : position;
                    }
                }
                Directory.CreateDirectory(AppPaths.DataDirectory);
                System.Text.StringBuilder text = new System.Text.StringBuilder();
                text.AppendLine("positionx=" + position.X.ToString("R", CultureInfo.InvariantCulture));
                text.AppendLine("positiony=" + position.Y.ToString("R", CultureInfo.InvariantCulture));
                text.AppendLine("layout=" + config.Preset);
                text.AppendLine("layoutsize=" + config.Size);
                text.AppendLine("customstyle=" + config.CustomStyle);
                text.AppendLine("snapgrid=" + (config.SnapToGrid ? "1" : "0"));
                text.AppendLine("color1=" + HudPalette.ToHex(config.BaseColor));
                text.AppendLine("color2=" + HudPalette.ToHex(config.PressedColor));
                text.AppendLine("dpreshape=" + config.DpadShape);
                text.AppendLine("trailms=" + config.StickTrailDurationMs.ToString(CultureInfo.InvariantCulture));
                for (int i = 0; i < ShortcutCatalog.Actions.Length; i++)
                {
                    ShortcutAction action = ShortcutCatalog.Actions[i];
                    text.AppendLine("hotkey." + action + "=" + ShortcutCatalog.ToStorage(config.Shortcuts.Get(action)));
                }
                text.AppendLine("shortcutsenabled=" + (config.ShortcutsEnabled ? "1" : "0"));
                text.AppendLine("update.interval=" + UpdatePolicy.ToStorage(config.UpdateInterval));
                if (config.LastUpdateCheckUtc.HasValue)
                {
                    text.AppendLine("update.lastcheck=" + config.LastUpdateCheckUtc.Value.ToUniversalTime()
                        .ToString("o", CultureInfo.InvariantCulture));
                }
                if (!string.IsNullOrEmpty(config.LatestKnownUpdateVersion))
                {
                    text.AppendLine("update.latestversion=" +
                        config.LatestKnownUpdateVersion.Replace("\r", string.Empty).Replace("\n", string.Empty));
                }
                if (!string.IsNullOrEmpty(config.UpdateNotifiedVersion))
                {
                    text.AppendLine("update.notifiedversion=" +
                        config.UpdateNotifiedVersion.Replace("\r", string.Empty).Replace("\n", string.Empty));
                }
                text.AppendLine("language=" + config.Language);
                text.AppendLine("theme=" + config.Theme);
                if (!string.IsNullOrEmpty(config.ActiveScreen))
                {
                    text.AppendLine("screen=" + config.ActiveScreen);
                }
                List<string> screenNames = new List<string>(config.ScreenPositions.Keys);
                screenNames.Sort(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < screenNames.Count; i++)
                {
                    string screenName = screenNames[i];
                    if (string.IsNullOrEmpty(screenName) ||
                        screenName.IndexOfAny(new[] { '\r', '\n', '=' }) >= 0)
                    {
                        continue;
                    }
                    HudPosition screenPosition = config.ScreenPositions[screenName];
                    text.Append("screenposition.").Append(screenName).Append('=')
                        .Append(screenPosition.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                        .AppendLine(screenPosition.Y.ToString("R", CultureInfo.InvariantCulture));
                }
                for (int i = 0; i < HudLayout.Count; i++)
                {
                    HudElement element = (HudElement)i;
                    ElementLayout item = config.Custom.Get(element);
                    text.Append("custom.").Append(element).Append('=')
                        .Append(item.Visible ? '1' : '0').Append(',')
                        .Append(item.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                        .AppendLine(item.Y.ToString("R", CultureInfo.InvariantCulture));
                }
                int maxOrder = 0;
                for (int i = 0; i < config.Controllers.Count; i++)
                {
                    if (config.Controllers[i].Order > maxOrder) maxOrder = config.Controllers[i].Order;
                }
                int nextOrder = Math.Max(config.NextControllerOrder, maxOrder + 1);
                text.AppendLine("nextcontrollerorder=" + nextOrder);
                for (int i = 0; i < config.Controllers.Count; i++)
                {
                    ControllerProfile profile = config.Controllers[i];
                    string prefix = "controller." + profile.Slot.ToString(CultureInfo.InvariantCulture) + ".";
                    text.AppendLine(prefix + "order=" + profile.Order.ToString(CultureInfo.InvariantCulture));
                    string safeName = (profile.CustomName ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
                    text.AppendLine(prefix + "name=" + safeName);
                    string safeModel = ControllerModels.FriendlyName(profile.DetectedModel);
                    text.AppendLine(prefix + "model=" + safeModel);
                    text.AppendLine(prefix + "showhud=" + (profile.DisplayScreens.Count > 0 ? "1" : "0"));
                    text.AppendLine(prefix + "inherited=" + (profile.Inherited ? "1" : "0"));
                    text.AppendLine(prefix + "preset=" + profile.Preset);
                    text.AppendLine(prefix + "size=" + profile.Size);
                    text.AppendLine(prefix + "customstyle=" + profile.CustomStyle);
                    text.AppendLine(prefix + "color1=" + HudPalette.ToHex(profile.BaseColor));
                    text.AppendLine(prefix + "color2=" + HudPalette.ToHex(profile.PressedColor));
                    text.AppendLine(prefix + "dpreshape=" + profile.DpadShape);
                    text.AppendLine(prefix + "trailms=" + profile.StickTrailDurationMs.ToString(CultureInfo.InvariantCulture));
                    text.AppendLine(prefix + "opacity=" + profile.Opacity.ToString(CultureInfo.InvariantCulture));
                    text.AppendLine(prefix + "triggerdisplay=" + profile.TriggerDisplay);
                    PadCalibration calibration = profile.Calibration ?? new PadCalibration();
                    text.AppendLine(prefix + "cal.triggers=" + (calibration.TriggersCalibrated ? "1" : "0"));
                    text.AppendLine(prefix + "cal.lt=" + calibration.LeftTriggerMin.ToString(CultureInfo.InvariantCulture) + "," +
                        calibration.LeftTriggerMax.ToString(CultureInfo.InvariantCulture));
                    text.AppendLine(prefix + "cal.rt=" + calibration.RightTriggerMin.ToString(CultureInfo.InvariantCulture) + "," +
                        calibration.RightTriggerMax.ToString(CultureInfo.InvariantCulture));
                    text.AppendLine(prefix + "cal.sticks=" + (calibration.SticksCalibrated ? "1" : "0"));
                    text.AppendLine(prefix + "cal.leftcenter=" + calibration.LeftCenterX.ToString(CultureInfo.InvariantCulture) + "," +
                        calibration.LeftCenterY.ToString(CultureInfo.InvariantCulture));
                    text.AppendLine(prefix + "cal.leftrange=" + calibration.LeftNegX.ToString(CultureInfo.InvariantCulture) + "," +
                        calibration.LeftPosX.ToString(CultureInfo.InvariantCulture) + "," +
                        calibration.LeftNegY.ToString(CultureInfo.InvariantCulture) + "," +
                        calibration.LeftPosY.ToString(CultureInfo.InvariantCulture));
                    text.AppendLine(prefix + "cal.rightcenter=" + calibration.RightCenterX.ToString(CultureInfo.InvariantCulture) + "," +
                        calibration.RightCenterY.ToString(CultureInfo.InvariantCulture));
                    text.AppendLine(prefix + "cal.rightrange=" + calibration.RightNegX.ToString(CultureInfo.InvariantCulture) + "," +
                        calibration.RightPosX.ToString(CultureInfo.InvariantCulture) + "," +
                        calibration.RightNegY.ToString(CultureInfo.InvariantCulture) + "," +
                        calibration.RightPosY.ToString(CultureInfo.InvariantCulture));
                    text.AppendLine(prefix + "cal.buttons=" + PadCalibration.ButtonMapText(calibration.ButtonMap));
                    for (int elementIndex = 0; elementIndex < HudLayout.Count; elementIndex++)
                    {
                        HudElement element = (HudElement)elementIndex;
                        ElementLayout item = profile.Custom.Get(element);
                        text.Append(prefix).Append("custom.").Append(element).Append('=')
                            .Append(item.Visible ? '1' : '0').Append(',')
                            .Append(item.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                            .AppendLine(item.Y.ToString("R", CultureInfo.InvariantCulture));
                    }
                    if (profile.HasPosition)
                    {
                        text.Append(prefix).Append("position=")
                            .Append(profile.Position.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                            .AppendLine(profile.Position.Y.ToString("R", CultureInfo.InvariantCulture));
                    }
                    List<string> enabledScreens = new List<string>(profile.DisplayScreens);
                    enabledScreens.Sort(StringComparer.OrdinalIgnoreCase);
                    for (int screenIndex = 0; screenIndex < enabledScreens.Count; screenIndex++)
                    {
                        string deviceName = enabledScreens[screenIndex];
                        if (string.IsNullOrEmpty(deviceName) ||
                            deviceName.IndexOfAny(new[] { '\r', '\n', '=' }) >= 0)
                        {
                            continue;
                        }
                        text.Append(prefix).Append("displayscreen.").Append(deviceName).AppendLine("=1");
                    }
                }
                File.WriteAllText(AppPaths.SettingsFile, text.ToString());
            }
            catch (Exception ex)
            {
                AppLog.Write("Could not save settings: " + ex.Message);
            }
        }

        public static void Save(HudConfiguration config)
        {
            ControllerProfile primary = config.PrimaryProfile;
            HudPosition position = new HudPosition(1f, 1f);
            if (primary != null && !string.IsNullOrEmpty(config.ActiveScreen))
            {
                if (primary.HasPosition)
                {
                    position = primary.Position;
                }
                else
                {
                HudPosition stored;
                if (primary.ScreenPositions.TryGetValue(config.ActiveScreen, out stored)) position = stored;
                }
            }
            Save(position, config);
        }
    }

    internal static class AppLog
    {
        private static readonly object Gate = new object();

        public static void Write(string message)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(AppPaths.DataDirectory);
                    File.AppendAllText(AppPaths.LogFile,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine);
                }
            }
            catch
            {
                // Diagnostics must never take the overlay down.
            }
        }
    }
}
