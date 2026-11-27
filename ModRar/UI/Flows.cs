using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using ModRar.Core;

namespace ModRar.UI
{
    /// <summary>Compress / extract / test flows used by both the main window and Explorer's right-click menu.</summary>
    public static class Flows
    {
        public static Task<long> SizeOf(IEnumerable<string> items)
        {
            var list = items.ToList();
            return Task.Run(() =>
            {
                long total = 0;
                foreach (var it in list)
                {
                    try
                    {
                        if (File.Exists(it)) total += new FileInfo(it).Length;
                        else if (Directory.Exists(it))
                            foreach (var f in new DirectoryInfo(it).EnumerateFiles("*", SearchOption.AllDirectories))
                                try { total += f.Length; } catch { }
                    }
                    catch { }
                }
                return total;
            });
        }

        // ================================================================== compress
        /// <param name="quick">null = show the dialog; "7z" / "zip" = straight to that format with the saved settings.</param>
        public static async Task<string> Compress(Window owner, List<string> items, string quick = null)
        {
            items = items.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
            if (items.Count == 0) return null;
            var size = await SizeOf(items);
            string archive;
            SevenZip.CompressOptions o;
            if (quick == null)
            {
                var d = CompressDlg.Ask(owner, items, size);
                if (d == null) return null;
                archive = d.ArchivePath;
                o = d.Options;
            }
            else
            {
                var st = Settings.Current;
                o = new SevenZip.CompressOptions { Format = quick, Level = st.Level, Solid = st.Solid };
                archive = Fmt.Unique(Path.Combine(SevenZip.CommonParent(items), CompressDlg.DefaultName(items) + SevenZip.Extension(quick)));
            }

            var r = await Ops.WithProgress(owner, Loc.T("op.compressing"), Path.GetFileName(archive), size,
                (job, prog) => SevenZip.Compress(items, archive, o, prog, job));
            if (r.Cancelled) { RemovePartial(archive); return null; }
            if (!r.Ok)
            {
                RemovePartial(archive);
                Ops.ShowError(owner, Loc.T("op.compressFailed"), r);
                return null;
            }
            if (r.Warning) MessageDlg.Show(owner, Loc.T("op.warnings"), Loc.T("op.warningsSub"), MessageDlg.Kind.Warning);
            return archive;
        }

        static void RemovePartial(string archive)
        {
            try
            {
                if (File.Exists(archive)) File.Delete(archive);
                var dir = Path.GetDirectoryName(archive);
                var name = Path.GetFileName(archive);
                foreach (var f in Directory.GetFiles(dir, name + ".*"))
                    if (System.Text.RegularExpressions.Regex.IsMatch(f, @"\.\d{3}$")) File.Delete(f);
            }
            catch { }
        }

        // ================================================================== open (list + password)
        /// <summary>Lists an archive, asking for the password when the file names are encrypted. null = cancelled / failed (already reported).</summary>
        public static async Task<Tuple<ArchiveInfo, string>> Open(Window owner, string archive, string password = null)
        {
            bool wrong = false;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                var t = await SevenZip.List(archive, password);
                var res = t.Item2;
                if (res.Ok) return Tuple.Create(t.Item1, password);
                if (res.WrongPassword)
                {
                    password = PasswordDlg.Ask(owner, archive, wrong);
                    if (password == null) return null;
                    wrong = true;
                    continue;
                }
                var msg = res.Error.IndexOf("Can not open the file as archive", StringComparison.OrdinalIgnoreCase) >= 0 || res.Error.IndexOf("Cannot open the file as archive", StringComparison.OrdinalIgnoreCase) >= 0
                    ? Loc.T("err.notArchive") : null;
                if (msg != null) MessageDlg.Show(owner, Loc.T("err.open"), Path.GetFileName(archive) + "\n" + msg, MessageDlg.Kind.Error);
                else Ops.ShowError(owner, Loc.T("err.open"), res);
                return null;
            }
            return null;
        }

        // ================================================================== extract
        /// <param name="mode">"here" (smart), "folder", "to" (dialog)</param>
        public static async Task<bool> Extract(Window owner, string archive, string mode, ArchiveInfo info = null, string password = null, List<Entry> only = null)
        {
            if (info == null)
            {
                var opened = await Open(owner, archive, password);
                if (opened == null) return false;
                info = opened.Item1; password = opened.Item2;
            }
            bool needPw = info.AnyEncrypted && string.IsNullOrEmpty(password);
            var parent = Path.GetDirectoryName(Path.GetFullPath(archive));
            string dest, overwrite = "ask";
            bool openAfter = false;

            if (mode == "to")
            {
                var d = ExtractDlg.Ask(owner, archive, info, needPw, only?.Count ?? 0);
                if (d == null) return false;
                dest = d.Destination;
                overwrite = d.Overwrite;
                openAfter = d.OpenFolder;
                if (needPw && d.Password.Length > 0) { password = d.Password; needPw = false; }
            }
            else if (mode == "folder")
            {
                dest = Path.Combine(parent, Fmt.BaseName(archive));
                openAfter = Settings.Current.OpenFolderAfter;
            }
            else
            {
                // "Extract here", but never spill many loose files: those go into a folder named after the archive
                dest = info.SingleRoot() != null ? parent : Path.Combine(parent, Fmt.BaseName(archive));
            }

            if (needPw)
            {
                password = PasswordDlg.Ask(owner, archive);
                if (password == null) return false;
            }

            // paths inside the archive to extract (null = everything)
            List<string> paths = null;
            long total = info.TotalSize;
            if (only != null && only.Count > 0)
            {
                var exp = info.Expand(only).ToList();
                paths = exp.Where(e => !e.Implicit).Select(e => e.Path).ToList();
                // implicit folders aren't real entries – extract their files instead
                total = exp.Where(e => !e.IsFolder).Sum(e => e.Size);
            }

            // existing files?
            if (overwrite == "ask")
            {
                var tops = (only != null && only.Count > 0 ? only.Select(e => e.Name) : info.Entries.Select(e => { int i = e.Path.IndexOf('\\'); return i < 0 ? e.Path : e.Path.Substring(0, i); }))
                           .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                bool clash = Directory.Exists(dest) && tops.Any(t => File.Exists(Path.Combine(dest, t)) || Directory.Exists(Path.Combine(dest, t)));
                if (clash)
                {
                    var r = MessageDlg.Show(owner, Loc.T("ow.title"), Loc.F("ow.sub", dest), MessageDlg.Kind.Question,
                        new[] { Loc.T("btn.cancel"), Loc.T("ow.skip"), Loc.T("ow.rename"), Loc.T("ow.all") });
                    if (r <= 0) return false;
                    overwrite = r == 1 ? "s" : r == 2 ? "u" : "a";
                }
                else overwrite = "a";
            }

            // extracting a sub-folder keeps its path inside the archive; strip the parents for selections
            string strip = null;
            if (only != null && only.Count > 0)
            {
                var first = only[0].Path;
                int i = first.LastIndexOf('\\');
                if (i > 0 && only.All(e => e.Path.StartsWith(first.Substring(0, i + 1), StringComparison.OrdinalIgnoreCase))) strip = first.Substring(0, i);
            }

            for (int attempt = 0; attempt < 5; attempt++)
            {
                var target = strip == null ? dest : Path.Combine(AppInfo.TempDir, "x-" + Guid.NewGuid().ToString("N"));
                try { Directory.CreateDirectory(target); } catch { }
                var pw = password;
                var r = await Ops.WithProgress(owner, Loc.T("op.extracting"), Path.GetFileName(archive), total,
                    (job, prog) => SevenZip.Extract(archive, target, pw, overwrite, paths, prog, job));
                if (r.Ok && strip != null)
                {
                    // move the selected items up to the real destination
                    try { MoveUp(Path.Combine(target, strip), dest, overwrite); }
                    finally { try { Directory.Delete(target, true); } catch { } }
                }
                else if (strip != null) { try { Directory.Delete(target, true); } catch { } }

                if (r.Cancelled) return false;
                if (r.WrongPassword)
                {
                    password = PasswordDlg.Ask(owner, archive, true);
                    if (password == null) return false;
                    continue;
                }
                if (!r.Ok) { Ops.ShowError(owner, Loc.T("op.extractFailed"), r); return false; }
                if (r.Warning) MessageDlg.Show(owner, Loc.T("op.warnings"), Loc.T("op.warningsSub"), MessageDlg.Kind.Warning);
                if (openAfter) Native.ShowInExplorer(dest);
                return true;
            }
            return false;
        }

        static void MoveUp(string from, string to, string overwrite)
        {
            if (!Directory.Exists(from)) return;
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from))
            {
                var t = Path.Combine(to, Path.GetFileName(f));
                if (File.Exists(t))
                {
                    if (overwrite == "s") continue;
                    if (overwrite == "u") t = Fmt.Unique(t); else File.Delete(t);
                }
                File.Move(f, t);
            }
            foreach (var d in Directory.GetDirectories(from))
            {
                var t = Path.Combine(to, Path.GetFileName(d));
                if (!Directory.Exists(t)) Directory.Move(d, t);
                else MoveUp(d, t, overwrite);
            }
        }

        // ================================================================== test
        public static async Task Test(Window owner, string archive, string password = null)
        {
            var opened = await Open(owner, archive, password);
            if (opened == null) return;
            var info = opened.Item1; password = opened.Item2;
            if (info.AnyEncrypted && string.IsNullOrEmpty(password))
            {
                password = PasswordDlg.Ask(owner, archive);
                if (password == null) return;
            }
            for (int attempt = 0; attempt < 5; attempt++)
            {
                var pw = password;
                var r = await Ops.WithProgress(owner, Loc.T("op.testing"), Path.GetFileName(archive), info.TotalSize,
                    (job, prog) => SevenZip.Test(archive, pw, prog, job));
                if (r.Cancelled) return;
                if (r.WrongPassword)
                {
                    password = PasswordDlg.Ask(owner, archive, true);
                    if (password == null) return;
                    continue;
                }
                if (r.Ok) MessageDlg.Show(owner, Loc.T("test.ok"), Loc.F("test.okSub", info.FileCount, Path.GetFileName(archive)), MessageDlg.Kind.Ok);
                else Ops.ShowError(owner, Loc.T("test.bad"), r);
                return;
            }
        }
    }
}
