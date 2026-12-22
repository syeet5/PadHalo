using System;
using System.Collections.Generic;
using System.IO;

namespace PadHalo
{
    /// <summary>
    /// Removes every location where PadHalo may have stored local state. This
    /// is called only after an explicit uninstall confirmation; it does not
    /// touch the program's installation directory or any unrelated user data.
    /// </summary>
    internal static class LocalDataCleanup
    {
        public static bool DeleteAll(out string error)
        {
            List<string> roots = new List<string>();
            AddRoot(roots, AppPaths.DataDirectory);
            AddRoot(roots, AppPaths.LegacyDataDirectory);
            AddRoot(roots, Path.Combine(Path.GetTempPath(), "PadHalo"));
            return DeleteAll(roots.ToArray(), out error);
        }

        internal static bool DeleteAll(string[] paths, out string error)
        {
            error = null;
            List<string> roots = new List<string>();
            if (paths != null)
            {
                for (int i = 0; i < paths.Length; i++) AddRoot(roots, paths[i]);
            }
            for (int i = 0; i < roots.Count; i++)
            {
                string root = roots[i];
                try
                {
                    if (Directory.Exists(root)) Directory.Delete(root, true);
                }
                catch (Exception ex)
                {
                    if (error == null) error = root + "\n" + ex.Message;
                }
            }
            return error == null;
        }

        private static void AddRoot(List<string> roots, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            string full;
            try { full = Path.GetFullPath(path); }
            catch { return; }
            for (int i = 0; i < roots.Count; i++)
            {
                if (string.Equals(roots[i], full, StringComparison.OrdinalIgnoreCase)) return;
            }
            roots.Add(full);
        }
    }
}
