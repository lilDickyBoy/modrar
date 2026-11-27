using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ModRar.Core
{
    public sealed class OpProgress
    {
        public double Percent;     // 0..100
        public string File = "";
    }

    public sealed class OpResult
    {
        public int Exit = -1;
        public bool Cancelled;
        public bool WrongPassword;
        public string Error = "";
        public string Output = "";
        public bool Ok => !Cancelled && (Exit == 0 || Exit == 1);
        public bool Warning => Exit == 1;
    }

    /// <summary>A running 7-Zip process that can be paused, resumed and cancelled.</summary>
    public sealed class Job
    {
        Process _p;
        public bool Paused { get; private set; }
        public bool Cancelled { get; private set; }

        internal void Attach(Process p)
        {
            _p = p;
            if (Cancelled) Kill();
        }

        public void Pause() { if (_p != null && !Paused) { Native.Suspend(_p); Paused = true; } }
        public void Resume() { if (_p != null && Paused) { Native.Resume(_p); Paused = false; } }

        public void Cancel()
        {
            Cancelled = true;
            if (Paused) Resume();
            Kill();
        }

        void Kill()
        {
            try { if (_p != null && !_p.HasExited) _p.Kill(); } catch { }
        }
    }

    /// <summary>
    /// Talks to the bundled 7-Zip engine (Engine\7z.exe, 7z.dll – free, open source, very fast native code).
    /// Every call runs hidden (no console window), reads progress live and supports pause/cancel.
    /// </summary>
    public static class SevenZip
    {
        public static string EngineDir => Path.Combine(AppInfo.Dir, "Engine");
        public static string Exe => Path.Combine(EngineDir, "7z.exe");
        public static string SfxModule => Path.Combine(EngineDir, "7z.sfx");
        public static bool Available => File.Exists(Exe);
        public static bool CanSfx => File.Exists(SfxModule);

        public static string Quote(string a)
        {
            if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return a;
            // Windows argument rules: backslashes before a quote are doubled
            var sb = new StringBuilder("\"");
            int bs = 0;
            foreach (var c in a)
            {
                if (c == '\\') { bs++; continue; }
                if (c == '"') { sb.Append('\\', bs * 2 + 1); sb.Append('"'); bs = 0; continue; }
                sb.Append('\\', bs); bs = 0;
                sb.Append(c);
            }
            sb.Append('\\', bs * 2);
            sb.Append('"');
            return sb.ToString();
        }

        /// <summary>A list file for many paths (avoids the command-line length limit). Deleted by the caller.</summary>
        public static string ListFile(IEnumerable<string> lines)
        {
            Directory.CreateDirectory(AppInfo.TempDir);
            var f = Path.Combine(AppInfo.TempDir, "list-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllLines(f, lines, new UTF8Encoding(false));
            return f;
        }

        static readonly Regex ProgressRx = new Regex(@"^\s*(\d{1,3})%(?:\s+\d+)?(?:\s+[+\-=TURDA.]?\s*(.*))?$", RegexOptions.Compiled);

        /// <summary>Runs 7z.exe with <paramref name="args"/> (already quoted where needed).</summary>
        public static Task<OpResult> Run(string args, Action<OpProgress> progress = null, Job job = null, string workDir = null)
        {
            return Task.Run(() =>
            {
                var res = new OpResult();
                if (!Available) { res.Error = Loc.T("err.engine"); return res; }
                var psi = new ProcessStartInfo(Exe, args + " -sccUTF-8 -bso1 -bse2 -bsp1")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    RedirectStandardInput = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    WorkingDirectory = workDir ?? EngineDir
                };
                Process p;
                try { p = Process.Start(psi); }
                catch (Exception ex) { res.Error = ex.Message; return res; }
                using (p)
                {
                    try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }   // the PC stays responsive
                    job?.Attach(p);
                    // never wait for a password prompt: no input = "wrong password" error instead of a hang
                    try { p.StandardInput.Close(); } catch { }

                    var err = new StringBuilder();
                    var errThread = new Thread(() =>
                    {
                        try { string l; while ((l = p.StandardError.ReadLine()) != null) lock (err) err.AppendLine(l); } catch { }
                    }) { IsBackground = true };
                    errThread.Start();

                    var output = new StringBuilder();
                    var buf = new char[4096];
                    var seg = new StringBuilder();
                    double lastPct = -1; string lastFile = null;
                    var lastReport = DateTime.MinValue;
                    int n;
                    try
                    {
                        while ((n = p.StandardOutput.Read(buf, 0, buf.Length)) > 0)
                        {
                            for (int i = 0; i < n; i++)
                            {
                                char c = buf[i];
                                if (c == '\b' || c == '\r' || c == '\n')
                                {
                                    if (seg.Length > 0)
                                    {
                                        var s = seg.ToString();
                                        seg.Clear();
                                        var m = ProgressRx.Match(s);
                                        if (m.Success)
                                        {
                                            lastPct = Math.Min(100, int.Parse(m.Groups[1].Value));
                                            var f = m.Groups[2].Value.Trim();
                                            if (f.Length > 0) lastFile = f;
                                        }
                                        else if (c == '\n' || c == '\r')
                                        {
                                            if (output.Length < 200000) output.AppendLine(s.TrimEnd());
                                        }
                                    }
                                    else if (c == '\n' && output.Length < 200000) output.AppendLine();
                                }
                                else seg.Append(c);
                            }
                            if (progress != null && lastPct >= 0 && (DateTime.UtcNow - lastReport).TotalMilliseconds > 80)
                            {
                                lastReport = DateTime.UtcNow;
                                progress(new OpProgress { Percent = lastPct, File = lastFile ?? "" });
                            }
                        }
                        if (seg.Length > 0) output.AppendLine(seg.ToString());
                    }
                    catch { }
                    try { p.WaitForExit(); } catch { }
                    errThread.Join(2000);
                    res.Exit = p.HasExited ? p.ExitCode : -1;
                    res.Output = output.ToString();
                    lock (err) res.Error = err.ToString().Trim();
                    res.Cancelled = job != null && job.Cancelled;
                    var all = res.Output + "\n" + res.Error;
                    res.WrongPassword = all.IndexOf("Wrong password", StringComparison.OrdinalIgnoreCase) >= 0
                                     || all.IndexOf("encrypted archive", StringComparison.OrdinalIgnoreCase) >= 0
                                     || all.IndexOf("Enter password", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (progress != null && res.Ok) progress(new OpProgress { Percent = 100, File = lastFile ?? "" });
                }
                return res;
            });
        }

        static string Pw(string password) => string.IsNullOrEmpty(password) ? "" : " -p" + Quote(password);

        // ================================================================== listing
        public static async Task<Tuple<ArchiveInfo, OpResult>> List(string archive, string password)
        {
            var res = await Run("l -slt" + Pw(password) + " -- " + Quote(archive));
            var info = new ArchiveInfo { FilePath = archive };
            if (res.Ok) Parse(res.Output, info);
            return Tuple.Create(info, res);
        }

        static void Parse(string text, ArchiveInfo info)
        {
            var lines = text.Replace("\r", "").Split('\n');
            int i = 0;
            // archive properties: after the "--" line, until "----------"
            while (i < lines.Length && lines[i].Trim() != "--") i++;
            i++;
            string lastKey = null;
            for (; i < lines.Length; i++)
            {
                var l = lines[i];
                if (l.StartsWith("----------")) { i++; break; }
                int eq = l.IndexOf(" = ", StringComparison.Ordinal);
                if (eq > 0)
                {
                    var k = l.Substring(0, eq); var v = l.Substring(eq + 3);
                    lastKey = k;
                    switch (k)
                    {
                        case "Type": if (info.Type == "") info.Type = v; break;
                        case "Physical Size": long.TryParse(v, out info.PhysicalSize); break;
                        case "Solid": info.Solid = v == "+"; break;
                        case "Multivolume": info.Multivolume = v == "+"; break;
                        case "Volumes": if (int.TryParse(v, out var vol) && vol > 1) info.Multivolume = true; break;
                        case "Comment": info.Comment = v; break;
                        case "Encrypted": if (v == "+") info.HeadersEncrypted = true; break;
                    }
                }
                else if (lastKey == "Comment" && l.Length > 0) info.Comment += "\n" + l;
            }
            // entries
            Entry e = null;
            string attrs = "";
            for (; i < lines.Length; i++)
            {
                var l = lines[i];
                if (l.Length == 0)
                {
                    if (e != null) Finish(e, attrs, info);
                    e = null; attrs = "";
                    continue;
                }
                int eq = l.IndexOf(" = ", StringComparison.Ordinal);
                if (eq < 0) { if (l.EndsWith(" =")) eq = l.Length - 2; else continue; }
                var k = l.Substring(0, eq);
                var v = eq + 3 <= l.Length ? l.Substring(eq + 3) : "";
                if (k == "Path") { if (e != null) Finish(e, attrs, info); e = new Entry { Path = v.Replace('/', '\\').TrimEnd('\\') }; attrs = ""; continue; }
                if (e == null) continue;
                switch (k)
                {
                    case "Folder": e.IsFolder = v == "+"; break;
                    case "Size": long.TryParse(v, out e.Size); break;
                    case "Packed Size": long.TryParse(v, out e.Packed); break;
                    case "Modified":
                        if (v.Length >= 19 && DateTime.TryParseExact(v.Substring(0, 19), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dt)) e.Modified = dt;
                        break;
                    case "Encrypted": e.Encrypted = v == "+"; break;
                    case "CRC": e.Crc = v; break;
                    case "Method": e.Method = v; break;
                    case "Attributes": attrs = v; break;
                }
            }
            if (e != null) Finish(e, attrs, info);
            info.Normalize();
        }

        static void Finish(Entry e, string attrs, ArchiveInfo info)
        {
            if (string.IsNullOrEmpty(e.Path)) return;
            if (!e.IsFolder && attrs.Length > 0 && attrs.StartsWith("D")) e.IsFolder = true;
            e.Name = Path.GetFileName(e.Path);
            if (e.Name.Length == 0) e.Name = e.Path;
            info.Entries.Add(e);
        }

        // ================================================================== operations
        public sealed class CompressOptions
        {
            public string Format = "7z";       // 7z | zip | tar | tgz | txz | tbz2
            public int Level = 5;
            public string Method = "";         // "" = default for the format
            public int Threads = 0;            // 0 = all
            public bool Solid = true;
            public string Volume = "";         // "" or e.g. "100m"
            public string Password = "";
            public bool EncryptNames = true;
            public bool DeleteAfter;
            public bool Sfx;
        }

        public static string FormatSwitch(string f)
        {
            switch (f) { case "zip": return "zip"; case "tar": return "tar"; default: return "7z"; }
        }

        public static string Extension(string f)
        {
            switch (f)
            {
                case "zip": return ".zip";
                case "tar": return ".tar";
                case "tgz": return ".tar.gz";
                case "txz": return ".tar.xz";
                case "tbz2": return ".tar.bz2";
                default: return ".7z";
            }
        }

        /// <summary>Creates (or updates) an archive. <paramref name="items"/> are full paths.</summary>
        public static async Task<OpResult> Compress(IList<string> items, string archive, CompressOptions o, Action<OpProgress> progress, Job job)
        {
            var baseDir = CommonParent(items);
            var list = ListFile(items.Select(x => RelativeTo(baseDir, x)));
            try
            {
                bool twoStep = o.Format == "tgz" || o.Format == "txz" || o.Format == "tbz2";
                if (twoStep)
                {
                    // tar first (half the progress bar), then gzip / xz / bzip2 it
                    var tar = Path.Combine(AppInfo.TempDir, Guid.NewGuid().ToString("N") + ".tar");
                    try
                    {
                        var r1 = await Run("a -ttar -scsUTF-8 -y -- " + Quote(tar) + " @" + Quote(list), p => progress?.Invoke(new OpProgress { Percent = p.Percent * 0.5, File = p.File }), job, baseDir);
                        if (!r1.Ok) return r1;
                        var t = o.Format == "tgz" ? "gzip" : o.Format == "txz" ? "xz" : "bzip2";
                        if (File.Exists(archive)) File.Delete(archive);
                        var a2 = "a -t" + t + " -mx" + o.Level + Threads(o) + (o.Volume.Length > 0 ? " -v" + o.Volume : "") + " -y -- " + Quote(archive) + " " + Quote(tar);
                        var r2 = await Run(a2, p => progress?.Invoke(new OpProgress { Percent = 50 + p.Percent * 0.5, File = Path.GetFileName(archive) }), job);
                        if (r2.Ok && o.DeleteAfter) DeleteSources(items);
                        return r2;
                    }
                    finally { try { File.Delete(tar); } catch { } }
                }

                var sb = new StringBuilder("a -t" + FormatSwitch(o.Format));
                sb.Append(" -mx" + o.Level);
                if (o.Format == "7z")
                {
                    if (o.Method.Length > 0) sb.Append(" -m0=" + o.Method);
                    sb.Append(o.Solid ? " -ms=on" : " -ms=off");
                    if (o.Password.Length > 0 && o.EncryptNames) sb.Append(" -mhe=on");
                    if (o.Sfx && CanSfx) sb.Append(" -sfx" + Quote(SfxModule));
                }
                else if (o.Format == "zip")
                {
                    if (o.Method.Length > 0) sb.Append(" -mm=" + o.Method);
                    if (o.Password.Length > 0) sb.Append(" -mem=AES256");
                    sb.Append(" -mcu=on");   // UTF-8 file names (Turkish characters stay correct)
                }
                sb.Append(Threads(o));
                if (o.Volume.Length > 0) sb.Append(" -v" + o.Volume);
                if (o.Password.Length > 0 && o.Format != "tar") sb.Append(Pw(o.Password));
                if (o.DeleteAfter) sb.Append(" -sdel");
                sb.Append(" -scsUTF-8 -y -- " + Quote(archive) + " @" + Quote(list));
                return await Run(sb.ToString(), progress, job, baseDir);
            }
            finally { try { File.Delete(list); } catch { } }
        }

        static string Threads(CompressOptions o) => o.Threads > 0 ? " -mmt" + o.Threads : " -mmt=on";

        static void DeleteSources(IEnumerable<string> items)
        {
            foreach (var it in items)
            {
                try
                {
                    if (Directory.Exists(it)) Directory.Delete(it, true);
                    else if (File.Exists(it)) File.Delete(it);
                }
                catch { }
            }
        }

        /// <summary>overwrite: "a" overwrite all, "s" skip existing, "u" rename new ones.</summary>
        public static async Task<OpResult> Extract(string archive, string dest, string password, string overwrite, IEnumerable<string> only, Action<OpProgress> progress, Job job, bool flat = false)
        {
            string list = null;
            try
            {
                var sb = new StringBuilder(flat ? "e" : "x");
                sb.Append(" -o" + Quote(dest.TrimEnd('\\') + "\\"));
                sb.Append(" -ao" + (overwrite == "s" || overwrite == "u" ? overwrite : "a"));
                sb.Append(Pw(password));
                sb.Append(" -y");
                var items = only?.ToList();
                if (items != null && items.Count > 0)
                {
                    list = ListFile(items);
                    sb.Append(" -scsUTF-8 -- " + Quote(archive) + " @" + Quote(list));
                }
                else sb.Append(" -- " + Quote(archive));
                return await Run(sb.ToString(), progress, job);
            }
            finally { if (list != null) try { File.Delete(list); } catch { } }
        }

        public static Task<OpResult> Test(string archive, string password, Action<OpProgress> progress, Job job)
            => Run("t" + Pw(password) + " -y -- " + Quote(archive), progress, job);

        public static async Task<OpResult> Delete(string archive, IEnumerable<string> paths, string password, Action<OpProgress> progress, Job job)
        {
            var list = ListFile(paths);
            try { return await Run("d" + Pw(password) + " -scsUTF-8 -y -- " + Quote(archive) + " @" + Quote(list), progress, job); }
            finally { try { File.Delete(list); } catch { } }
        }

        public static Task<OpResult> Rename(string archive, string from, string to, string password)
            => Run("rn" + Pw(password) + " -y -- " + Quote(archive) + " " + Quote(from) + " " + Quote(to));

        /// <summary>Adds files into a folder of an existing archive.</summary>
        public static async Task<OpResult> Add(string archive, IList<string> items, string intoFolder, string password, bool encryptNames, Action<OpProgress> progress, Job job)
        {
            var baseDir = CommonParent(items);
            string stage = null;
            try
            {
                var srcDir = baseDir;
                var names = items.Select(x => RelativeTo(baseDir, x)).ToList();
                if (!string.IsNullOrEmpty(intoFolder))
                {
                    // 7-Zip stores paths relative to the working folder, so mirror the target folder with links/copies
                    stage = Path.Combine(AppInfo.TempDir, "add-" + Guid.NewGuid().ToString("N"));
                    var target = Path.Combine(stage, intoFolder);
                    Directory.CreateDirectory(target);
                    foreach (var it in items) CopyAny(it, Path.Combine(target, Path.GetFileName(it)));
                    srcDir = stage;
                    names = new List<string> { intoFolder.Split('\\')[0] };
                }
                var list = ListFile(names);
                try
                {
                    var ext = Path.GetExtension(archive).ToLowerInvariant();
                    var extra = ext == ".zip" ? " -mcu=on" + (string.IsNullOrEmpty(password) ? "" : " -mem=AES256")
                              : ext == ".7z" && !string.IsNullOrEmpty(password) && encryptNames ? " -mhe=on" : "";
                    return await Run("a" + extra + Pw(password) + " -mmt=on -scsUTF-8 -y -- " + Quote(archive) + " @" + Quote(list), progress, job, srcDir);
                }
                finally { try { File.Delete(list); } catch { } }
            }
            finally { if (stage != null) try { Directory.Delete(stage, true); } catch { } }
        }

        static void CopyAny(string src, string dst)
        {
            if (Directory.Exists(src))
            {
                Directory.CreateDirectory(dst);
                foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
                foreach (var d in Directory.GetDirectories(src)) CopyAny(d, Path.Combine(dst, Path.GetFileName(d)));
            }
            else File.Copy(src, dst, true);
        }

        // ================================================================== benchmark
        public sealed class BenchResult
        {
            public long CompressKBs, DecompressKBs;
            public long CompressMips, DecompressMips, TotalMips;
            public string Raw = "";
        }

        public static async Task<BenchResult> Benchmark(Job job, Action<OpProgress> progress)
        {
            var r = await Run("b -mmt=on", progress, job);
            var b = new BenchResult { Raw = r.Output };
            foreach (var raw in r.Output.Replace("\r", "").Split('\n'))
            {
                var l = raw.Trim();
                if (l.StartsWith("Avr:"))
                {
                    var parts = l.Substring(4).Split('|');
                    if (parts.Length == 2)
                    {
                        b.CompressMips = LastNumber(parts[0]);
                        b.DecompressMips = LastNumber(parts[1]);
                    }
                }
                else if (l.StartsWith("Tot:")) b.TotalMips = LastNumber(l.Substring(4));
                else if (Regex.IsMatch(l, @"^\d+:"))
                {
                    // per dictionary lines: "22:  45000  ... |  60000 ..." – first number of each half = speed KiB/s
                    var parts = l.Substring(l.IndexOf(':') + 1).Split('|');
                    if (parts.Length == 2)
                    {
                        var c = FirstNumber(parts[0]); var d = FirstNumber(parts[1]);
                        if (c > b.CompressKBs) b.CompressKBs = c;
                        if (d > b.DecompressKBs) b.DecompressKBs = d;
                    }
                }
            }
            return b;
        }

        static long LastNumber(string s)
        {
            var m = Regex.Matches(s, @"\d+");
            return m.Count > 0 ? long.Parse(m[m.Count - 1].Value) : 0;
        }

        static long FirstNumber(string s)
        {
            var m = Regex.Match(s, @"\d+");
            return m.Success ? long.Parse(m.Value) : 0;
        }

        // ================================================================== paths
        public static string CommonParent(IList<string> items)
        {
            if (items.Count == 0) return Environment.CurrentDirectory;
            var parents = items.Select(x => Path.GetDirectoryName(x.TrimEnd('\\')) ?? x).ToList();
            var common = parents[0];
            foreach (var p in parents.Skip(1))
            {
                while (!string.IsNullOrEmpty(common) && !(p + "\\").StartsWith(common.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                    common = Path.GetDirectoryName(common);
            }
            return string.IsNullOrEmpty(common) ? Path.GetPathRoot(items[0]) : common;
        }

        public static string RelativeTo(string baseDir, string path)
        {
            var b = baseDir.TrimEnd('\\') + "\\";
            var p = path.TrimEnd('\\');
            return p.StartsWith(b, StringComparison.OrdinalIgnoreCase) ? p.Substring(b.Length) : p;
        }
    }
}
