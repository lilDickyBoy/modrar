using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using ModRar.Core;
using ModRar.UI;

namespace ModRar.Setup
{
    public static class SetupProgram
    {
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ModRar";

        public static string SelfPath => Assembly.GetExecutingAssembly().Location;

        public static string Version
        {
            get { var v = Assembly.GetExecutingAssembly().GetName().Version; return v.Major + "." + v.Minor + "." + v.Build; }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/ModRar-Setup;component/Themes/Styles.xaml") });
            Loc.Init("system");
            Theme.Apply("system");
            app.DispatcherUnhandledException += (s, e) =>
            {
                e.Handled = true;
                try { MessageDlg.Show(app.MainWindow, Loc.T("err.unexpected"), e.Exception.Message, MessageDlg.Kind.Error); } catch { }
            };

            bool uninstall = args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase) || a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase))
                             || Path.GetFileName(SelfPath).StartsWith("Uninstall", StringComparison.OrdinalIgnoreCase);
            if (uninstall)
            {
                int i = Array.FindIndex(args, a => a.Equals("--dir", StringComparison.OrdinalIgnoreCase));
                var dir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.GetDirectoryName(SelfPath);
                bool fromTemp = args.Any(a => a == "--from-temp");
                if (!fromTemp)
                {
                    // run from a temporary copy so the install folder (with this file in it) can be removed completely
                    try
                    {
                        var tmp = Path.Combine(Path.GetTempPath(), "ModRar-Uninstall-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe");
                        File.Copy(SelfPath, tmp, true);
                        Process.Start(new ProcessStartInfo(tmp, "--uninstall --from-temp --dir \"" + dir.TrimEnd('\\') + "\"") { UseShellExecute = false });
                        return 0;
                    }
                    catch { /* fall through: uninstall in place */ }
                }
                return app.Run(new UninstallWindow(dir, fromTemp));
            }
            return app.Run(new SetupWindow());
        }

        public static string InstalledDir()
        {
            try
            {
                using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = hklm.OpenSubKey(UninstallKey))
                    return k?.GetValue("InstallLocation") as string;
            }
            catch { return null; }
        }

        public static void KillModRar(string dir)
        {
            foreach (var p in Process.GetProcessesByName("ModRar"))
            {
                try
                {
                    var path = p.MainModule?.FileName ?? "";
                    if (dir == null || path.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(3000); }
                }
                catch { }
            }
        }

        public static bool ModRarRunning(string dir)
        {
            foreach (var p in Process.GetProcessesByName("ModRar"))
            {
                try { if ((p.MainModule?.FileName ?? "").StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return true; }
                catch { }
            }
            return false;
        }

        public static string StartMenuLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "ModRar.lnk");
        public static string DesktopLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "ModRar.lnk");
    }

    /// <summary>The installer: Welcome → Options → Installing → Done. Enter always goes forward.</summary>
    public sealed class SetupWindow : GlassWindow
    {
        readonly Grid _host = new Grid();
        readonly TextBox _dir = new TextBox();
        readonly CheckBox _desktop, _ctx, _assoc, _launch;
        readonly U.Bar _bar = new U.Bar(10);
        readonly TextBlock _file, _pct, _space;
        long _payloadSize;
        int _page;

        public SetupWindow()
        {
            Title = Loc.T("setup.title");
            Width = 660; Height = 520;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var existing = SetupProgram.InstalledDir();
            _dir.Text = !string.IsNullOrEmpty(existing) ? existing : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ModRar");
            _desktop = U.Check(Loc.T("setup.desktop"), false);
            _ctx = U.Check(Loc.T("setup.ctx"), true);
            _assoc = U.Check(Loc.T("setup.assoc"), true);
            _launch = U.Check(Loc.T("setup.launch"), true);
            _file = U.Txt(" ", 12.5, null, "B.Text2");
            _pct = U.Txt("0%", 13, FontWeights.SemiBold, "B.Text");
            _space = U.Txt("", 12.5, null, "B.Text3");
            try
            {
                using (var z = OpenPayload()) _payloadSize = z?.Entries.Sum(e => e.Length) ?? 0;
            }
            catch { }
            _dir.TextChanged += (s, e) => UpdateSpace();
            Body = _host;
            Show(0);
        }

        static ZipArchive OpenPayload()
        {
            var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip");
            return st == null ? null : new ZipArchive(st, ZipArchiveMode.Read);
        }

        void UpdateSpace()
        {
            try
            {
                var root = Path.GetPathRoot(_dir.Text);
                var free = new DriveInfo(root).AvailableFreeSpace;
                _space.Text = Loc.F("setup.space", Fmt.Size(_payloadSize), Fmt.Size(free));
            }
            catch { _space.Text = Loc.F("setup.space", Fmt.Size(_payloadSize), "–"); }
        }

        void Show(int page)
        {
            _page = page;
            _host.Children.Clear();
            FrameworkElement content;
            switch (page)
            {
                case 0: content = Welcome(); break;
                case 1: content = Options(); break;
                case 2: content = Installing(); break;
                default: content = Done(); break;
            }
            _host.Children.Add(content);
            U.Appear(content);
        }

        Grid Frame(UIElement main, params Button[] buttons)
        {
            var g = new Grid { Margin = new Thickness(32, 26, 32, 24) };
            g.RowDefinitions.Add(new RowDefinition());
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.Children.Add(main);
            if (buttons.Length > 0)
            {
                var b = U.Buttons(buttons);
                Grid.SetRow(b, 1);
                g.Children.Add(b);
            }
            return g;
        }

        Button Next(string text, Action a)
        {
            var b = U.Btn(text, a, true);
            b.IsDefault = true;   // Enter
            return b;
        }

        FrameworkElement Welcome()
        {
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var logo = U.Logo(120);
            s.Children.Add(logo);
            var t = U.Txt("ModRar", 34, FontWeights.Bold);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.Margin = new Thickness(0, 10, 0, 0);
            s.Children.Add(t);
            var v = U.Txt(Loc.F("setup.version", SetupProgram.Version), 13, null, "B.Text3");
            v.HorizontalAlignment = HorizontalAlignment.Center;
            s.Children.Add(v);
            var d = U.Txt(Loc.T("setup.welcome"), 14, null, "B.Text2", true);
            d.TextAlignment = TextAlignment.Center;
            d.HorizontalAlignment = HorizontalAlignment.Center;
            d.MaxWidth = 470;
            d.Margin = new Thickness(0, 16, 0, 0);
            s.Children.Add(d);
            return Frame(s, U.Btn(Loc.T("btn.cancel"), Close), Next(Loc.T("setup.next"), () => Show(1)));
        }

        FrameworkElement Options()
        {
            var s = new StackPanel();
            s.Children.Add(U.Txt(Loc.T("setup.where"), 20, FontWeights.Bold));
            var sub = U.Txt(Loc.T("setup.whereSub"), 13, null, "B.Text2", true);
            sub.Margin = new Thickness(0, 6, 0, 14);
            s.Children.Add(sub);
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(_dir);
            var browse = U.Btn(Loc.T("btn.browse"), () =>
            {
                var f = Native.PickFolder(this, Loc.T("setup.where"), Directory.Exists(_dir.Text) ? _dir.Text : Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
                if (f != null) _dir.Text = f.TrimEnd('\\').EndsWith("ModRar", StringComparison.OrdinalIgnoreCase) ? f : Path.Combine(f, "ModRar");
            }, false, "");
            browse.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(browse, 1);
            row.Children.Add(browse);
            s.Children.Add(row);
            _space.Margin = new Thickness(2, 8, 0, 0);
            if (_space.Parent is Panel old) old.Children.Remove(_space);
            s.Children.Add(_space);
            UpdateSpace();

            s.Children.Add(U.Section(Loc.T("setup.options")));
            foreach (var c in new[] { _ctx, _assoc, _desktop }) if (c.Parent is Panel p) p.Children.Remove(c);
            s.Children.Add(U.Card(U.Stack(_ctx, _assoc, _desktop), 14, 14));
            return Frame(s, U.Btn(Loc.T("setup.back"), () => Show(0)), Next(Loc.T("setup.install"), () => _ = Install()));
        }

        FrameworkElement Installing()
        {
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var logo = U.Logo(84);
            s.Children.Add(logo);
            var t = U.Txt(Loc.T("setup.installing"), 20, FontWeights.Bold);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.Margin = new Thickness(0, 14, 0, 18);
            s.Children.Add(t);
            if (_bar.Parent is Panel p1) p1.Children.Remove(_bar);
            s.Children.Add(_bar);
            var info = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            info.ColumnDefinitions.Add(new ColumnDefinition());
            info.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (_file.Parent is Panel p2) p2.Children.Remove(_file);
            if (_pct.Parent is Panel p3) p3.Children.Remove(_pct);
            info.Children.Add(_file);
            Grid.SetColumn(_pct, 1);
            info.Children.Add(_pct);
            s.Children.Add(info);
            return Frame(s);
        }

        FrameworkElement Done()
        {
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var ok = new Border { Width = 92, Height = 92, CornerRadius = new CornerRadius(46), HorizontalAlignment = HorizontalAlignment.Center, Child = U.Icon("", 42, "B.AccentText") };
            ok.SetResourceReference(Border.BackgroundProperty, "B.AccentGrad");
            ((TextBlock)ok.Child).Foreground = Brushes.White;
            s.Children.Add(ok);
            var t = U.Txt(Loc.T("setup.done"), 22, FontWeights.Bold);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.Margin = new Thickness(0, 18, 0, 0);
            s.Children.Add(t);
            var d = U.Txt(Native.IsWin11 && _ctx.IsChecked == true ? Loc.T("setup.doneSub11") : Loc.T("setup.doneSub"), 13.5, null, "B.Text2", true);
            d.TextAlignment = TextAlignment.Center;
            d.HorizontalAlignment = HorizontalAlignment.Center;
            d.MaxWidth = 470;
            d.Margin = new Thickness(0, 8, 0, 16);
            s.Children.Add(d);
            if (_launch.Parent is Panel p) p.Children.Remove(_launch);
            _launch.HorizontalAlignment = HorizontalAlignment.Center;
            s.Children.Add(_launch);
            return Frame(s, Next(Loc.T("setup.finish"), Finish));
        }

        async Task Install()
        {
            var dir = _dir.Text.Trim().TrimEnd('\\');
            if (dir.Length < 4 || !Path.IsPathRooted(dir) || dir.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                MessageDlg.Show(this, Loc.T("setup.badDir"), null, MessageDlg.Kind.Warning);
                return;
            }
            if (SetupProgram.ModRarRunning(dir))
            {
                var r = MessageDlg.Show(this, Loc.T("setup.running"), Loc.T("setup.runningSub"), MessageDlg.Kind.Question, new[] { Loc.T("btn.cancel"), Loc.T("setup.closeIt") });
                if (r != 1) return;
                SetupProgram.KillModRar(dir);
            }
            bool desktop = _desktop.IsChecked == true, ctx = _ctx.IsChecked == true, assoc = _assoc.IsChecked == true;
            Show(2);
            string error = null;
            await Task.Run(() =>
            {
                try { DoInstall(dir, desktop, ctx, assoc); }
                catch (Exception ex) { error = ex.Message; }
            });
            if (error != null)
            {
                MessageDlg.Show(this, Loc.T("setup.failed"), error, MessageDlg.Kind.Error);
                Show(1);
                return;
            }
            Show(3);
        }

        void Report(double f, string file)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _bar.Value = f;
                _pct.Text = (int)(f * 100) + "%";
                if (file != null) _file.Text = file;
            }));
        }

        void DoInstall(string dir, bool desktop, bool ctx, bool assoc)
        {
            Directory.CreateDirectory(dir);
            var installed = new List<string>();
            using (var z = OpenPayload())
            {
                if (z == null) throw new Exception(Loc.T("setup.noPayload"));
                long total = Math.Max(1, z.Entries.Sum(e => e.Length)), done = 0;
                foreach (var e in z.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue;
                    var target = Path.GetFullPath(Path.Combine(dir, e.FullName.Replace('/', '\\')));
                    if (!target.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase)) continue;   // never write outside
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    Report(done / (double)total * 0.85, e.FullName);
                    for (int attempt = 0; ; attempt++)
                    {
                        try { e.ExtractToFile(target, true); break; }
                        catch (IOException) when (attempt < 5) { System.Threading.Thread.Sleep(400); }
                    }
                    installed.Add(target.Substring(dir.Length + 1));
                    done += e.Length;
                }
            }
            Report(0.88, "Uninstall.exe");
            var uninst = Path.Combine(dir, "Uninstall.exe");
            File.Copy(SetupProgram.SelfPath, uninst, true);
            installed.Add("Uninstall.exe");
            installed.Add("install.log");
            File.WriteAllLines(Path.Combine(dir, "install.log"), installed);

            var exe = Path.Combine(dir, "ModRar.exe");
            Report(0.92, Loc.T("setup.stepShortcuts"));
            ShellLink.Create(SetupProgram.StartMenuLink, exe, Loc.T("app.desc"));
            if (desktop) ShellLink.Create(SetupProgram.DesktopLink, exe, Loc.T("app.desc"));
            else try { if (File.Exists(SetupProgram.DesktopLink)) File.Delete(SetupProgram.DesktopLink); } catch { }

            Report(0.95, Loc.T("setup.stepShell"));
            Shell.Unregister();   // clean slate when updating
            Shell.Register(exe, ctx, assoc);

            Report(0.98, Loc.T("setup.stepRegistry"));
            using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var k = hklm.CreateSubKey(SetupProgram.UninstallKey))
            {
                long kb = 0;
                foreach (var f in installed) try { kb += new FileInfo(Path.Combine(dir, f)).Length / 1024; } catch { }
                k.SetValue("DisplayName", "ModRar");
                k.SetValue("DisplayVersion", SetupProgram.Version);
                k.SetValue("Publisher", "ModRar");
                k.SetValue("DisplayIcon", "\"" + exe + "\",0");
                k.SetValue("InstallLocation", dir);
                k.SetValue("UninstallString", "\"" + uninst + "\"");
                k.SetValue("QuietUninstallString", "\"" + uninst + "\" --uninstall");
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                k.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, kb), RegistryValueKind.DWord);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("Comments", Loc.T("app.desc"));
            }
            Report(1, " ");
        }

        void Finish()
        {
            if (_launch.IsChecked == true)
            {
                // start it through Explorer = as the normal user, not as administrator (drag & drop from Explorer keeps working)
                var exe = Path.Combine(_dir.Text.Trim().TrimEnd('\\'), "ModRar.exe");
                try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + exe + "\"") { UseShellExecute = true }); } catch { }
            }
            Close();
        }
    }

    /// <summary>Removes every file, shortcut, menu and registry entry ModRar created, and the user settings.</summary>
    public sealed class UninstallWindow : GlassWindow
    {
        readonly string _dir;
        readonly bool _fromTemp;
        readonly U.Bar _bar = new U.Bar(10);

        public UninstallWindow(string dir, bool fromTemp)
        {
            _dir = dir.TrimEnd('\\');
            _fromTemp = fromTemp;
            Title = Loc.T("un.title");
            Width = 560; SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Body = Ask();
        }

        FrameworkElement Ask()
        {
            var s = new StackPanel { Margin = new Thickness(30, 26, 30, 24) };
            var head = U.HStack(U.Logo(64), U.Stack(U.Txt(Loc.T("un.q"), 20, FontWeights.Bold), U.Txt(Loc.T("un.sub"), 13, null, "B.Text2", true)));
            ((FrameworkElement)head.Children[1]).Margin = new Thickness(16, 0, 0, 0);
            ((FrameworkElement)head.Children[1]).MaxWidth = 380;
            ((FrameworkElement)head.Children[1]).VerticalAlignment = VerticalAlignment.Center;
            s.Children.Add(head);
            var go = U.Btn(Loc.T("un.go"), () => _ = Run(), true);
            go.IsDefault = true;
            s.Children.Add(U.Buttons(U.Btn(Loc.T("btn.cancel"), Close), go));
            U.Appear(s);
            return s;
        }

        async Task Run()
        {
            var s = new StackPanel { Margin = new Thickness(30, 30, 30, 30) };
            s.Children.Add(U.Txt(Loc.T("un.removing"), 18, FontWeights.SemiBold));
            _bar.Margin = new Thickness(0, 18, 0, 0);
            s.Children.Add(_bar);
            Body = s;
            _bar.Indeterminate(true);
            await Task.Run(() => Remove(_dir));
            _bar.Indeterminate(false);
            _bar.Value = 1;
            var d = new StackPanel { Margin = new Thickness(30, 26, 30, 24) };
            d.Children.Add(U.HStack(U.Icon("", 26, "B.Ok"), U.Txt("  " + Loc.T("un.done"), 18, FontWeights.SemiBold)));
            var ok = U.Btn(Loc.T("btn.close"), Close, true);
            ok.IsDefault = true;
            d.Children.Add(U.Buttons(ok));
            Body = d;
            U.Appear(d);
            if (_fromTemp) Native.DeleteAtReboot(SetupProgram.SelfPath);
        }

        static void Remove(string dir)
        {
            SetupProgram.KillModRar(dir);
            // a per-user Explorer tweak ModRar switched on is switched off again
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\ModRar"))
                    if (k?.GetValue("ClassicMenuByModRar") != null) Shell.ClassicMenu = false;
            }
            catch { }
            Shell.Unregister();
            try { File.Delete(SetupProgram.StartMenuLink); } catch { }
            try { File.Delete(SetupProgram.DesktopLink); } catch { }
            // the user's own desktop shortcut copy (if any) pointing to ModRar
            try { var own = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ModRar.lnk"); if (File.Exists(own)) File.Delete(own); } catch { }

            // files: only what was installed (safe even if the folder holds other things)
            var log = Path.Combine(dir, "install.log");
            var files = File.Exists(log) ? File.ReadAllLines(log).Where(l => l.Trim().Length > 0).ToList() : new List<string> { "ModRar.exe", "ModRar.exe.config", "Engine\\7z.exe", "Engine\\7z.dll", "Engine\\7z.sfx", "Engine\\License.txt", "Uninstall.exe", "install.log" };
            foreach (var f in files)
            {
                var p = Path.GetFullPath(Path.Combine(dir, f));
                if (!p.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                for (int i = 0; i < 4; i++)
                {
                    try { if (File.Exists(p)) File.Delete(p); break; }
                    catch { System.Threading.Thread.Sleep(300); }
                }
                if (File.Exists(p)) Native.DeleteAtReboot(p);
            }
            RemoveEmptyDirs(dir);

            using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            {
                try { hklm.DeleteSubKeyTree(SetupProgram.UninstallKey, false); } catch { }
                try { hklm.DeleteSubKeyTree(@"Software\ModRar", false); } catch { }
            }

            // settings + temp files of every user on this PC
            var targets = new List<string>
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ModRar"),
                Path.Combine(Path.GetTempPath(), "ModRar")
            };
            try
            {
                var users = Directory.GetParent(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))?.FullName;
                if (users != null)
                    foreach (var u in Directory.GetDirectories(users))
                    {
                        targets.Add(Path.Combine(u, @"AppData\Roaming\ModRar"));
                        targets.Add(Path.Combine(u, @"AppData\Local\Temp\ModRar"));
                    }
            }
            catch { }
            foreach (var t in targets.Distinct(StringComparer.OrdinalIgnoreCase))
                try { if (Directory.Exists(t)) Directory.Delete(t, true); } catch { }
            Native.NotifyAssocChanged();
        }

        static void RemoveEmptyDirs(string dir)
        {
            try
            {
                if (!Directory.Exists(dir)) return;
                foreach (var d in Directory.GetDirectories(dir)) RemoveEmptyDirs(d);
                if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
            }
            catch { }
        }
    }
}
