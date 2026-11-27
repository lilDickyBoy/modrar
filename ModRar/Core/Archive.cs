using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ModRar.Core
{
    /// <summary>One file or folder inside an archive.</summary>
    public sealed class Entry
    {
        public string Path = "";          // full path inside the archive, '\' separated
        public string Name = "";
        public bool IsFolder;
        public long Size;
        public long Packed;
        public DateTime? Modified;
        public bool Encrypted;
        public string Crc = "";
        public string Method = "";
        public bool Implicit;             // a folder only implied by the paths of its files

        // shown in the list (bindings need properties)
        public string DisplayName => Name;
        public string FullPath => Path;
        public string CrcText => Crc;
        public string MethodText => Method;
        public string SizeText => IsFolder ? (Size > 0 ? Fmt.Size(Size) : "") : Fmt.Size(Size);
        public string PackedText => Packed > 0 ? Fmt.Size(Packed) : "";
        public string RatioText => !IsFolder && Size > 0 && Packed > 0 ? Math.Round(Packed * 100.0 / Size) + "%" : "";
        public string ModifiedText => Modified.HasValue ? Modified.Value.ToString("g") : "";
        public string Glyph => IsFolder ? "" : Fmt.GlyphFor(Name);
        public string Lock => Encrypted ? "" : "";
        public string TypeText => IsFolder ? Loc.T("type.folder") : Fmt.TypeOf(Name);
    }

    public sealed class ArchiveInfo
    {
        public string FilePath = "";
        public string Type = "";
        public long PhysicalSize;
        public bool Solid;
        public bool Multivolume;
        public bool HeadersEncrypted;
        public string Comment = "";
        public readonly List<Entry> Entries = new List<Entry>();

        public bool AnyEncrypted => HeadersEncrypted || Entries.Any(e => e.Encrypted);
        public long TotalSize => Entries.Where(e => !e.IsFolder).Sum(e => e.Size);
        public long TotalPacked => Entries.Where(e => !e.IsFolder).Sum(e => e.Packed);
        public int FileCount => Entries.Count(e => !e.IsFolder);

        /// <summary>Formats 7-Zip can write to, so files can be added, deleted and renamed.</summary>
        public bool CanModify
        {
            get
            {
                var t = Type.ToLowerInvariant();
                return !Multivolume && (t == "7z" || t == "zip" || t == "tar" || t == "wim");
            }
        }

        /// <summary>Fills in folders that only exist implicitly (many zips/rars don't list them).</summary>
        public void Normalize()
        {
            var have = new HashSet<string>(Entries.Where(e => e.IsFolder).Select(e => e.Path), StringComparer.OrdinalIgnoreCase);
            var add = new List<Entry>();
            foreach (var e in Entries)
            {
                var p = e.Path;
                int i;
                while ((i = p.LastIndexOf('\\')) > 0)
                {
                    p = p.Substring(0, i);
                    if (have.Add(p)) add.Add(new Entry { Path = p, Name = System.IO.Path.GetFileName(p), IsFolder = true, Implicit = true });
                }
            }
            Entries.AddRange(add);
            // folder sizes = sum of their files
            var sums = new Dictionary<string, long[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Entries.Where(x => !x.IsFolder))
            {
                var p = e.Path;
                int i;
                while ((i = p.LastIndexOf('\\')) > 0)
                {
                    p = p.Substring(0, i);
                    if (!sums.TryGetValue(p, out var s)) sums[p] = s = new long[2];
                    s[0] += e.Size; s[1] += e.Packed;
                }
            }
            foreach (var f in Entries.Where(x => x.IsFolder))
                if (sums.TryGetValue(f.Path, out var s)) { f.Size = s[0]; f.Packed = s[1]; }
        }

        /// <summary>Direct children of a folder ("" = root).</summary>
        public IEnumerable<Entry> Children(string folder)
        {
            foreach (var e in Entries)
            {
                int i = e.Path.LastIndexOf('\\');
                var parent = i < 0 ? "" : e.Path.Substring(0, i);
                if (string.Equals(parent, folder, StringComparison.OrdinalIgnoreCase)) yield return e;
            }
        }

        /// <summary>All entries under the given ones (for extracting / deleting folders).</summary>
        public IEnumerable<Entry> Expand(IEnumerable<Entry> items)
        {
            var set = new HashSet<Entry>();
            foreach (var it in items)
            {
                set.Add(it);
                if (it.IsFolder)
                {
                    var prefix = it.Path + "\\";
                    foreach (var e in Entries) if (e.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) set.Add(e);
                }
            }
            return set;
        }

        /// <summary>The single top-level item when the archive has exactly one (used by "Extract here").</summary>
        public string SingleRoot()
        {
            var roots = Entries.Select(e => { int i = e.Path.IndexOf('\\'); return i < 0 ? e.Path : e.Path.Substring(0, i); })
                               .Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToList();
            return roots.Count == 1 ? roots[0] : null;
        }
    }

    public static class Fmt
    {
        public static string Size(long b)
        {
            if (b < 1024) return b + " B";
            string[] u = { "KB", "MB", "GB", "TB" };
            double v = b;
            int i = -1;
            do { v /= 1024; i++; } while (v >= 1024 && i < u.Length - 1);
            return (v >= 100 ? v.ToString("0") : v >= 10 ? v.ToString("0.#") : v.ToString("0.##")) + " " + u[i];
        }

        public static string Time(TimeSpan t)
        {
            if (t.TotalSeconds < 1) return "0:00";
            if (t.TotalHours >= 1) return ((int)t.TotalHours) + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00");
            return t.Minutes + ":" + t.Seconds.ToString("00");
        }

        static readonly string[] ArchiveExt = { ".rar", ".zip", ".7z", ".tar", ".gz", ".tgz", ".xz", ".txz", ".bz2", ".tbz2", ".tbz", ".zst", ".tzst", ".lz", ".lzma", ".cab", ".iso", ".wim", ".arj", ".z", ".lzh", ".lha", ".cpio", ".rpm", ".deb", ".dmg", ".vhd", ".vhdx", ".001", ".jar", ".apk", ".xpi", ".msi", ".chm", ".udf", ".squashfs", ".zipx", ".r00" };
        public static readonly string[] Associate = { ".rar", ".zip", ".7z", ".tar", ".gz", ".tgz", ".xz", ".txz", ".bz2", ".tbz2", ".zst", ".lz", ".lzma", ".cab", ".arj", ".z", ".lzh", ".cpio", ".001", ".zipx", ".wim" };

        public static bool IsArchive(string path)
        {
            var ext = System.IO.Path.GetExtension(path ?? "").ToLowerInvariant();
            if (ArchiveExt.Contains(ext)) return true;
            // split volumes: .part1.rar / .r01 / .002
            return System.Text.RegularExpressions.Regex.IsMatch(ext, @"^\.(r\d\d|\d\d\d)$");
        }

        public static string GlyphFor(string name)
        {
            var e = System.IO.Path.GetExtension(name).ToLowerInvariant();
            switch (e)
            {
                case ".jpg": case ".jpeg": case ".png": case ".gif": case ".bmp": case ".webp": case ".ico": case ".heic": case ".svg": return "";
                case ".mp3": case ".wav": case ".flac": case ".ogg": case ".m4a": case ".aac": case ".wma": return "";
                case ".mp4": case ".mkv": case ".avi": case ".mov": case ".webm": case ".wmv": return "";
                case ".exe": case ".msi": case ".bat": case ".cmd": case ".dll": return "";
                case ".txt": case ".md": case ".log": case ".ini": case ".cfg": case ".json": case ".xml": case ".csv": return "";
                case ".pdf": case ".doc": case ".docx": case ".xls": case ".xlsx": case ".ppt": case ".pptx": return "";
                case ".cs": case ".js": case ".ts": case ".py": case ".lua": case ".cpp": case ".h": case ".java": case ".kt": case ".html": case ".css": return "";
                default: return IsArchive(name) ? "" : "";
            }
        }

        public static string TypeOf(string name)
        {
            var e = System.IO.Path.GetExtension(name);
            return string.IsNullOrEmpty(e) ? Loc.T("type.file") : e.TrimStart('.').ToUpperInvariant();
        }

        /// <summary>"name" without archive extensions, e.g. "photos.tar.gz" → "photos", "game.part1.rar" → "game".</summary>
        public static string BaseName(string archive)
        {
            var n = System.IO.Path.GetFileName(archive);
            n = System.Text.RegularExpressions.Regex.Replace(n, @"(\.part\d+)?\.(rar|zip|7z|tar|gz|tgz|xz|txz|bz2|tbz2|tbz|zst|tzst|lz|lzma|cab|iso|wim|arj|z|lzh|lha|cpio|zipx|exe|\d{3}|r\d\d)$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            n = System.Text.RegularExpressions.Regex.Replace(n, @"\.tar$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return string.IsNullOrWhiteSpace(n) ? "archive" : n;
        }

        /// <summary>A file name that doesn't exist yet: "name (2).ext".</summary>
        public static string Unique(string path)
        {
            if (!File.Exists(path) && !Directory.Exists(path)) return path;
            var dir = System.IO.Path.GetDirectoryName(path);
            var name = System.IO.Path.GetFileName(path);
            // keep double extensions together (.tar.gz)
            string ext = "";
            foreach (var de in new[] { ".tar.gz", ".tar.xz", ".tar.bz2" })
                if (name.EndsWith(de, StringComparison.OrdinalIgnoreCase)) { ext = name.Substring(name.Length - de.Length); break; }
            if (ext == "") ext = System.IO.Path.GetExtension(name);
            var stem = name.Substring(0, name.Length - ext.Length);
            for (int i = 2; i < 10000; i++)
            {
                var p = System.IO.Path.Combine(dir, stem + " (" + i + ")" + ext);
                if (!File.Exists(p) && !Directory.Exists(p)) return p;
            }
            return path;
        }
    }
}
