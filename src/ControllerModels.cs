using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;

namespace PadHalo
{
    /// <summary>One controller record reported by Windows PnP (XInput class).</summary>
    internal sealed class PnpControllerRecord
    {
        public string Name = string.Empty;
        public ushort VendorId;
        public ushort ProductId;
        public string DeviceId = string.Empty;
    }

    /// <summary>
    /// Best-effort model recognition for controllers whose driver exposes a
    /// product name. XInput itself only numbers slots 0-3, so names are assigned
    /// to connected slots in Windows enumeration order; users can always
    /// override the layout manually.
    /// </summary>
    internal static class ControllerModels
    {
        private static bool ContainsAny(string text, params string[] words)
        {
            for (int i = 0; i < words.Length; i++)
            {
                if (text.IndexOf(words[i], StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        public static HudLayoutPreset Recommend(string model, ushort vendorId, ushort productId, bool legacy)
        {
            string name = (model ?? string.Empty).ToLowerInvariant();
            if (vendorId == 0x054C || ContainsAny(name, "dualsense", "dualshock", "playstation",
                    "wireless controller", "ps5 ", "ps4 ", "ps3 "))
            {
                return HudLayoutPreset.PlayStation;
            }
            if (vendorId == 0x057E || ContainsAny(name, "nintendo", "switch pro", "switch controller",
                    "joy-con", "joycon"))
            {
                return HudLayoutPreset.Switch;
            }
            // XInput defines Xbox names regardless of the plastic shell. Unknown
            // DirectInput gamepads are also overwhelmingly Xbox-shaped.
            return HudLayoutPreset.Xbox;
        }

        public static string FriendlyName(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            string cleaned = name.Replace("\r", " ").Replace("\n", " ").Replace("\0", string.Empty).Trim();
            if (cleaned.Length > 96) cleaned = cleaned.Substring(0, 96).Trim();
            return cleaned;
        }

        public static string GenericName()
        {
            return Loc.T("controller.genericName");
        }

        public static PnpControllerRecord[] QueryXInputControllers()
        {
            List<PnpControllerRecord> result = new List<PnpControllerRecord>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                           "SELECT Name, PNPDeviceID FROM Win32_PnPEntity WHERE PNPClass = 'XnaComposite'"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementObject row in rows)
                    {
                        try
                        {
                            string name = Convert.ToString(row["Name"], CultureInfo.InvariantCulture);
                            string id = Convert.ToString(row["PNPDeviceID"], CultureInfo.InvariantCulture);
                            if (string.IsNullOrEmpty(name)) continue;
                            PnpControllerRecord record = new PnpControllerRecord();
                            record.Name = FriendlyName(name);
                            record.DeviceId = id ?? string.Empty;
                            record.VendorId = ReadId(record.DeviceId, "VID_");
                            record.ProductId = ReadId(record.DeviceId, "PID_");
                            result.Add(record);
                        }
                        catch
                        {
                        }
                        finally
                        {
                            if (row != null) row.Dispose();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("Controller model probe failed: " + ex.Message);
            }
            result.Sort(delegate(PnpControllerRecord a, PnpControllerRecord b)
            {
                return string.Compare(a.DeviceId, b.DeviceId, StringComparison.OrdinalIgnoreCase);
            });
            return result.ToArray();
        }

        private static ushort ReadId(string text, string marker)
        {
            int start = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (start < 0) return 0;
            start += marker.Length;
            if (start + 4 > text.Length) return 0;
            ushort value;
            return ushort.TryParse(text.Substring(start, 4), NumberStyles.HexNumber,
                CultureInfo.InvariantCulture, out value) ? value : (ushort)0;
        }
    }
}
