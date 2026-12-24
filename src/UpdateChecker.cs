using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

namespace PadHalo
{
    internal enum UpdateCheckInterval
    {
        Never = 0,
        EveryLaunch = 1,
        Weekly = 2,
        Monthly = 3
    }

    internal enum UpdateCheckFailure
    {
        None = 0,
        Network = 1,
        Http = 2,
        InvalidResponse = 3
    }

    internal sealed class UpdateCheckResult
    {
        public bool Succeeded;
        public bool UpdateAvailable;
        public string LatestVersion = string.Empty;
        public string ReleaseUrl = string.Empty;
        public string ReleaseName = string.Empty;
        public UpdateCheckFailure Failure = UpdateCheckFailure.None;
        public int HttpStatusCode;
        public string ErrorMessage = string.Empty;
    }

    /// <summary>
    /// Pure scheduling, storage and installer-hand-off rules for update checks.
    /// Network access lives in UpdateChecker so these rules can be tested with
    /// no socket, UI or real user settings involved.
    /// </summary>
    internal static class UpdatePolicy
    {
        public const string InstallerPreferenceFileName = "installer-preferences.ini";

        public static string ToStorage(UpdateCheckInterval interval)
        {
            switch (interval)
            {
                case UpdateCheckInterval.Never: return "never";
                case UpdateCheckInterval.Weekly: return "weekly";
                case UpdateCheckInterval.Monthly: return "monthly";
                default: return "everylaunch";
            }
        }

        public static bool TryParseInterval(string text, out UpdateCheckInterval interval)
        {
            interval = UpdateCheckInterval.EveryLaunch;
            if (string.IsNullOrEmpty(text)) return false;
            switch (text.Trim().ToLowerInvariant())
            {
                case "never":
                case "off":
                    interval = UpdateCheckInterval.Never;
                    return true;
                case "everylaunch":
                case "every-launch":
                case "every launch":
                case "launch":
                case "on":
                case "1":
                    interval = UpdateCheckInterval.EveryLaunch;
                    return true;
                case "weekly":
                case "week":
                    interval = UpdateCheckInterval.Weekly;
                    return true;
                case "monthly":
                case "month":
                    interval = UpdateCheckInterval.Monthly;
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsDue(UpdateCheckInterval interval, DateTime? lastCheckedUtc, DateTime nowUtc)
        {
            if (interval == UpdateCheckInterval.Never) return false;
            if (interval == UpdateCheckInterval.EveryLaunch) return true;
            if (!lastCheckedUtc.HasValue) return true;
            DateTime last = lastCheckedUtc.Value.Kind == DateTimeKind.Utc
                ? lastCheckedUtc.Value
                : lastCheckedUtc.Value.ToUniversalTime();
            DateTime now = nowUtc.Kind == DateTimeKind.Utc ? nowUtc : nowUtc.ToUniversalTime();
            if (interval == UpdateCheckInterval.Weekly) return now >= last.AddDays(7);
            if (interval == UpdateCheckInterval.Monthly) return now >= last.AddMonths(1);
            return false;
        }

        /// <summary>
        /// Consumes the preference written by the installer. The marker is
        /// deliberately separate from settings.ini: an install or upgrade must
        /// not corrupt the existing, flat-format settings file, and an existing
        /// installation must keep all of its controller data.
        /// </summary>
        public static bool ApplyInstallerPreference(HudConfiguration configuration)
        {
            if (configuration == null) return false;
            string path = Path.Combine(AppPaths.DataDirectory, InstallerPreferenceFileName);
            return ApplyInstallerPreference(configuration, path);
        }

        internal static bool ApplyInstallerPreference(HudConfiguration configuration, string path)
        {
            if (configuration == null || string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
            try
            {
                bool? autoCheck = null;
                bool inUpdatesSection = false;
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith(";", StringComparison.Ordinal) ||
                        line.StartsWith("#", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
                    {
                        inUpdatesSection = string.Equals(line.Substring(1, line.Length - 2).Trim(),
                            "Updates", StringComparison.OrdinalIgnoreCase);
                        continue;
                    }
                    if (!inUpdatesSection) continue;
                    int separator = line.IndexOf('=');
                    if (separator <= 0) continue;
                    string key = line.Substring(0, separator).Trim();
                    if (!string.Equals(key, "AutoCheck", StringComparison.OrdinalIgnoreCase)) continue;
                    string value = line.Substring(separator + 1).Trim().Trim('"');
                    if (string.Equals(value, "1", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(value, "everylaunch", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(value, "on", StringComparison.OrdinalIgnoreCase))
                    {
                        autoCheck = true;
                    }
                    else if (string.Equals(value, "0", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(value, "no", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(value, "false", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(value, "never", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(value, "off", StringComparison.OrdinalIgnoreCase))
                    {
                        autoCheck = false;
                    }
                    break;
                }
                if (!autoCheck.HasValue) return false;
                configuration.UpdateInterval = autoCheck.Value
                    ? UpdateCheckInterval.EveryLaunch
                    : UpdateCheckInterval.Never;
                configuration.UpdateNotifiedVersion = string.Empty;
                try { File.Delete(path); }
                catch (Exception ex) { AppLog.Write("Could not remove installer preference marker: " + ex.Message); }
                AppLog.Write("Installer update preference applied: " + ToStorage(configuration.UpdateInterval));
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Write("Could not read installer update preference: " + ex.Message);
                return false;
            }
        }
    }

    internal static class UpdateChecker
    {
        public const string Repository = "syeet5/PadHalo";
        public const string RepositoryUrl = "https://github.com/syeet5/PadHalo";
        public const string ReleasesUrl = "https://github.com/syeet5/PadHalo/releases";
        private const string LatestReleaseApi = "https://api.github.com/repos/syeet5/PadHalo/releases/latest";
        private const int DefaultTimeoutMs = 15000;
        private const int MaximumJsonCharacters = 2 * 1024 * 1024;

        public static Version CurrentAssemblyVersion
        {
            get
            {
                Version version = Assembly.GetExecutingAssembly().GetName().Version;
                return version ?? new Version(0, 0, 0, 0);
            }
        }

        public static string CurrentVersionText
        {
            get { return FormatVersion(CurrentAssemblyVersion); }
        }

        public static bool IsNewerThanCurrent(string versionText)
        {
            Version candidate;
            return TryParseReleaseVersion(versionText, out candidate) &&
                   candidate.CompareTo(Normalize(CurrentAssemblyVersion)) > 0;
        }

        public static UpdateCheckResult CheckLatest(Version currentVersion)
        {
            return CheckLatest(currentVersion, new Uri(LatestReleaseApi), DefaultTimeoutMs);
        }

        internal static UpdateCheckResult CheckLatest(Version currentVersion, Uri endpoint, int timeoutMs)
        {
            UpdateCheckResult result = new UpdateCheckResult();
            string json;
            try
            {
                // GitHub requires TLS 1.2 or newer. Older .NET Framework builds
                // still default to an older protocol, so enable TLS 1.2 in
                // addition to whatever the system already negotiates.
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                }
                catch
                {
                }
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(endpoint);
                request.Method = "GET";
                request.UserAgent = "PadHalo/" + CurrentVersionText + " (+" + RepositoryUrl + ")";
                request.Accept = "application/vnd.github+json";
                request.Headers["X-GitHub-Api-Version"] = "2022-11-28";
                request.Timeout = Math.Max(1000, timeoutMs);
                request.ReadWriteTimeout = Math.Max(1000, timeoutMs);
                request.AllowAutoRedirect = true;
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    json = reader.ReadToEnd();
                }
            }
            catch (WebException ex)
            {
                HttpWebResponse response = ex.Response as HttpWebResponse;
                if (response != null)
                {
                    int statusCode = (int)response.StatusCode;
                    response.Close();
                    result.Failure = UpdateCheckFailure.Http;
                    result.HttpStatusCode = statusCode;
                    result.ErrorMessage = "GitHub returned HTTP " + statusCode.ToString(CultureInfo.InvariantCulture) + ".";
                }
                else
                {
                    result.Failure = UpdateCheckFailure.Network;
                    result.ErrorMessage = ex.Message;
                }
                return result;
            }
            catch (Exception ex)
            {
                result.Failure = UpdateCheckFailure.Network;
                result.ErrorMessage = ex.Message;
                return result;
            }

            if (json == null || json.Length > MaximumJsonCharacters)
            {
                result.Failure = UpdateCheckFailure.InvalidResponse;
                result.ErrorMessage = "The GitHub response was empty or too large.";
                return result;
            }
            try
            {
                Dictionary<string, object> root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                if (root == null)
                {
                    result.Failure = UpdateCheckFailure.InvalidResponse;
                    result.ErrorMessage = "The GitHub response was not a JSON object.";
                    return result;
                }
                object draftValue;
                if (root.TryGetValue("draft", out draftValue) && draftValue is bool && (bool)draftValue)
                {
                    result.Failure = UpdateCheckFailure.InvalidResponse;
                    result.ErrorMessage = "GitHub returned a draft release.";
                    return result;
                }
                object prereleaseValue;
                if (root.TryGetValue("prerelease", out prereleaseValue) && prereleaseValue is bool && (bool)prereleaseValue)
                {
                    result.Failure = UpdateCheckFailure.InvalidResponse;
                    result.ErrorMessage = "GitHub returned a prerelease.";
                    return result;
                }
                string tag = ReadString(root, "tag_name");
                Version latest;
                if (!TryParseReleaseVersion(tag, out latest))
                {
                    result.Failure = UpdateCheckFailure.InvalidResponse;
                    result.ErrorMessage = "GitHub returned an unsupported release tag: " + (tag ?? "(missing)");
                    return result;
                }
                Version current = Normalize(currentVersion ?? CurrentAssemblyVersion);
                result.Succeeded = true;
                result.LatestVersion = FormatVersion(latest);
                result.UpdateAvailable = latest.CompareTo(current) > 0;
                result.ReleaseName = ReadString(root, "name") ?? string.Empty;
                string releaseUrl = ReadString(root, "html_url");
                result.ReleaseUrl = IsSafeReleaseUrl(releaseUrl)
                    ? releaseUrl
                    : ReleasesUrl + "/tag/" + Uri.EscapeDataString((tag ?? string.Empty).Trim());
                return result;
            }
            catch (Exception ex)
            {
                result.Failure = UpdateCheckFailure.InvalidResponse;
                result.ErrorMessage = ex.Message;
                return result;
            }
        }

        private static string ReadString(Dictionary<string, object> root, string key)
        {
            object value;
            if (root == null || !root.TryGetValue(key, out value)) return null;
            return value as string;
        }

        internal static bool IsSafeReleaseUrl(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            Uri uri;
            if (!Uri.TryCreate(value, UriKind.Absolute, out uri)) return false;
            return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase) &&
                   uri.Port == 443 && string.IsNullOrEmpty(uri.UserInfo) &&
                   uri.AbsolutePath.StartsWith("/syeet5/PadHalo/releases/", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool TryParseReleaseVersion(string tag, out Version version)
        {
            version = null;
            if (string.IsNullOrEmpty(tag)) return false;
            string text = tag.Trim();
            if (text.Length > 0 && (text[0] == 'v' || text[0] == 'V')) text = text.Substring(1);
            int suffix = text.IndexOfAny(new[] { '-', '+', ' ' });
            if (suffix >= 0) text = text.Substring(0, suffix);
            string[] parts = text.Split('.');
            if (parts.Length < 2 || parts.Length > 4) return false;
            int[] numbers = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length == 0 ||
                    !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
                {
                    return false;
                }
            }
            version = Normalize(new Version(numbers[0], numbers[1],
                parts.Length > 2 ? numbers[2] : 0, parts.Length > 3 ? numbers[3] : 0));
            return true;
        }

        private static Version Normalize(Version value)
        {
            if (value == null) return new Version(0, 0, 0, 0);
            return new Version(Math.Max(0, value.Major), Math.Max(0, value.Minor),
                Math.Max(0, value.Build), Math.Max(0, value.Revision));
        }

        public static string FormatVersion(Version value)
        {
            if (value == null) return string.Empty;
            if (value.Revision > 0) return value.ToString(4);
            if (value.Build >= 0) return value.ToString(3);
            if (value.Minor >= 0) return value.ToString(2);
            return value.ToString();
        }
    }
}
