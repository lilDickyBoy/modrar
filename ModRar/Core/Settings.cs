using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace ModRar.Core
{
    public static class AppInfo
    {
        public const string Name = "ModRar";
        public static string Version
        {
            get
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version;
                return v.Major + "." + v.Minor + "." + v.Build;
            }
        }
        public static string Dir => AppDomain.CurrentDomain.BaseDirectory;
        public static string Exe => Assembly.GetExecutingAssembly().Location;
        public static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name);
        /// <summary>Files opened from inside an archive are extracted here (cleaned on start).</summary>
        public static string TempDir => Path.Combine(Path.GetTempPath(), "ModRar");
    }

    /// <summary>Simple key=value settings in %AppData%\ModRar\settings.ini (removed on uninstall).</summary>
    public sealed class Settings
    {
        public static Settings Current { get; private set; } = new Settings();

        public string Theme = "system";          // system | dark | light
        public string Language = "system";       // system | en | tr
        public string Format = "7z";             // 7z | zip | tar | tgz | txz | tbz2
        public int Level = 5;                    // 0 1 3 5 7 9
        public bool ExtractToSubfolder = true;   // "Extract files" dialog default
        public bool OpenFolderAfter = true;
        public bool DeleteAfterCompress = false;
        public bool Solid = true;
        public double WinW = 1060, WinH = 680;
        public List<string> Recent = new List<string>();

        static string FilePath => Path.Combine(AppInfo.DataDir, "settings.ini");

        public static void Load()
        {
            var s = new Settings();
            try
            {
                if (File.Exists(FilePath))
                {
                    foreach (var raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                    {
                        int eq = raw.IndexOf('=');
                        if (eq <= 0) continue;
                        var k = raw.Substring(0, eq).Trim();
                        var v = raw.Substring(eq + 1).Trim();
                        switch (k)
                        {
                            case "theme": s.Theme = v == "dark" || v == "light" ? v : "system"; break;
                            case "language": s.Language = v == "en" || v == "tr" ? v : "system"; break;
                            case "format": s.Format = v; break;
                            case "level": int.TryParse(v, out s.Level); break;
                            case "extractSubfolder": s.ExtractToSubfolder = v == "1"; break;
                            case "openFolder": s.OpenFolderAfter = v == "1"; break;
                            case "deleteAfter": s.DeleteAfterCompress = v == "1"; break;
                            case "solid": s.Solid = v == "1"; break;
                            case "winW": double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out s.WinW); break;
                            case "winH": double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out s.WinH); break;
                            case "recent": if (v.Length > 0 && s.Recent.Count < 12) s.Recent.Add(v); break;
                        }
                    }
                }
            }
            catch { }
            if (!new[] { "7z", "zip", "tar", "tgz", "txz", "tbz2" }.Contains(s.Format)) s.Format = "7z";
            if (!new[] { 0, 1, 3, 5, 7, 9 }.Contains(s.Level)) s.Level = 5;
            if (s.WinW < 640 || s.WinW > 6000) s.WinW = 1060;
            if (s.WinH < 420 || s.WinH > 4000) s.WinH = 680;
            Current = s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(AppInfo.DataDir);
                var sb = new StringBuilder();
                sb.AppendLine("theme=" + Theme);
                sb.AppendLine("language=" + Language);
                sb.AppendLine("format=" + Format);
                sb.AppendLine("level=" + Level);
                sb.AppendLine("extractSubfolder=" + (ExtractToSubfolder ? "1" : "0"));
                sb.AppendLine("openFolder=" + (OpenFolderAfter ? "1" : "0"));
                sb.AppendLine("deleteAfter=" + (DeleteAfterCompress ? "1" : "0"));
                sb.AppendLine("solid=" + (Solid ? "1" : "0"));
                sb.AppendLine("winW=" + WinW.ToString(System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("winH=" + WinH.ToString(System.Globalization.CultureInfo.InvariantCulture));
                foreach (var r in Recent.Take(12)) sb.AppendLine("recent=" + r);
                File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        public void AddRecent(string path)
        {
            Recent.RemoveAll(r => string.Equals(r, path, StringComparison.OrdinalIgnoreCase));
            Recent.Insert(0, path);
            if (Recent.Count > 12) Recent.RemoveRange(12, Recent.Count - 12);
            Save();
        }
    }
}
