using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BIMRadar.Warnings.Rwis.Pure
{
    /// <summary>
    /// The report folder of each model (T9). Remembered in %AppData%\BIMRadar\Warnings\report_folders.txt, one "key TAB folder" line per model
    /// (key = the document title). A missing or corrupt file is treated as "nothing remembered"; no exception leaves this class. No Revit types.
    /// </summary>
    internal static class RwisReportFolders
    {
        public const string FileName = "report_folders.txt";

        /// <summary>Desktop\RWIS Reports (the default report folder).</summary>
        public static string DefaultFolder()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "RWIS Reports");
        }

        /// <summary>The folder to use: the given one, or the default when it is null / blank.</summary>
        public static string Resolve(string folder)
        {
            string f = (folder ?? "").Trim();
            return f.Length > 0 ? f : DefaultFolder();
        }

        /// <summary>%AppData%\BIMRadar\Warnings\report_folders.txt</summary>
        public static string SettingsFile()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BIMRadar", "Warnings", FileName);
        }

        /// <summary>Lines "key TAB folder"; lines without a tab or with an empty key / folder are skipped. The last line of a key wins.</summary>
        public static Dictionary<string, string> Parse(string text)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(text)) return d;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                int t = line.IndexOf('\t');
                if (t <= 0) continue;
                string key = line.Substring(0, t).Trim();
                string folder = line.Substring(t + 1).Trim();
                if (key.Length == 0 || folder.Length == 0) continue;
                d[key] = folder;
            }
            return d;
        }

        public static string Serialize(Dictionary<string, string> map)
        {
            var sb = new StringBuilder();
            if (map != null)
                foreach (KeyValuePair<string, string> kv in map)
                    sb.Append(Clean(kv.Key)).Append('\t').Append(Clean(kv.Value)).Append('\n');
            return sb.ToString();
        }

        private static string Clean(string s)
        {
            return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        /// <summary>The remembered folder of a model, or null when none (or the file is missing / unreadable).</summary>
        public static string Get(string key)
        {
            return Get(SettingsFile(), key);
        }

        public static string Get(string file, string key)
        {
            try
            {
                string k = Clean(key);
                if (k.Length == 0 || !File.Exists(file)) return null;
                string v;
                return Parse(File.ReadAllText(file, Encoding.UTF8)).TryGetValue(k, out v) ? v : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The remembered folder of the model, else the default folder.</summary>
        public static string ForModel(string key)
        {
            return Resolve(Get(key));
        }

        /// <summary>Remembers the folder of a model. Returns false when it could not be saved (the run still uses the folder).</summary>
        public static bool Set(string key, string folder)
        {
            return Set(SettingsFile(), key, folder);
        }

        public static bool Set(string file, string key, string folder)
        {
            try
            {
                string k = Clean(key), f = Clean(folder);
                if (k.Length == 0 || f.Length == 0) return false;
                Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    if (File.Exists(file)) map = Parse(File.ReadAllText(file, Encoding.UTF8));
                }
                catch (Exception)
                {
                    // corrupt / locked: start again
                }
                map[k] = f;
                string dir = Path.GetDirectoryName(file);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(file, Serialize(map), new UTF8Encoding(false));
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
