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
                        else if (string.Equals(key, "snapgrid", StringComparison.OrdinalIgnoreCase))
                        {
                            config.SnapToGrid = value == "1" ||
                                string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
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
                            UiLanguage parsedLanguage;
                            if (Loc.TryParse(value, out parsedLanguage))
                            {
                                config.Language = parsedLanguage;
                            }
                        }
                        else if (string.Equals(key, "screen", StringComparison.OrdinalIgnoreCase))
                        {
                            config.ActiveScreen = value;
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
        }

        public static void Save(HudPosition position, HudConfiguration config)
        {
            try
            {
                if (!string.IsNullOrEmpty(config.ActiveScreen))
                {
                    config.ScreenPositions[config.ActiveScreen] = position;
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
                text.AppendLine("language=" + config.Language);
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
                File.WriteAllText(AppPaths.SettingsFile, text.ToString());
            }
            catch (Exception ex)
            {
                AppLog.Write("Could not save settings: " + ex.Message);
            }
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
