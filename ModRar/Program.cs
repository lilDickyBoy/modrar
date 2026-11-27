using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using ModRar.Core;
using ModRar.UI;

namespace ModRar
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            // admin helper calls from Settings: no window at all
            if (args.Length >= 1 && args[0] == "--register")
            {
                Settings.Load();
                Loc.Init(Settings.Current.Language);
                bool ctx = args.Length < 2 || args[1] == "1", assoc = args.Length < 3 || args[2] == "1";
                try { Shell.Register(AppInfo.Exe, ctx, assoc); if (!assoc) UnassociateOnly(); } catch { return 1; }
                return 0;
            }

            var app = new App();
            app.Startup += async (s, e) => await Router.Start(args);
            return app.Run();
        }

        static void UnassociateOnly()
        {
            // keep the menus but drop the ProgID + defaults (Register(…, assoc:false) leaves them otherwise)
            bool ctx = Shell.IsRegistered;
            Shell.Unregister();
            if (ctx) Shell.Register(AppInfo.Exe, true, false);
        }
    }

    public sealed class App : Application
    {
        public App()
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/ModRar;component/Themes/Styles.xaml") });
            Settings.Load();
            Loc.Init(Settings.Current.Language);
            DispatcherUnhandledException += (s, e) =>
            {
                Log(e.Exception);
                e.Handled = true;
                try { MessageDlg.Show(Current?.MainWindow, Loc.T("err.unexpected"), e.Exception.Message, MessageDlg.Kind.Error); } catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log(e.ExceptionObject as Exception);
            TaskScheduler.UnobservedTaskException += (s, e) => e.SetObserved();
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            Theme.Apply(Settings.Current.Theme);
            base.OnStartup(e);
        }

        public static void Log(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(AppInfo.DataDir);
                File.AppendAllText(Path.Combine(AppInfo.DataDir, "error.log"), DateTime.Now.ToString("s") + "  " + ex + Environment.NewLine);
            }
            catch { }
        }
    }

    /// <summary>What to do for the command line (Explorer menu verbs, double-clicked archives, or nothing).</summary>
    public static class Router
    {
        public static async Task Start(string[] args)
        {
            CleanTemp();
            var app = Application.Current;
            try
            {
                if (args.Length == 0)
                {
                    ShowMain(null);
                    return;
                }
                var verb = args[0];
                var rest = args.Skip(1).Where(a => a.Length > 0).ToList();
                if (!verb.StartsWith("--")) { verb = "--open"; rest = args.ToList(); }

                switch (verb)
                {
                    case "--open":
                        ShowMain(rest.FirstOrDefault());
                        return;
                    case "--compress":
                    case "--add7z":
                    case "--addzip":
                    {
                        var all = SingleInstance.Collect(verb.TrimStart('-'), rest);
                        if (all == null) break;   // another ModRar instance took our files
                        var quick = verb == "--add7z" ? "7z" : verb == "--addzip" ? "zip" : null;
                        var archive = await Flows.Compress(null, all, quick);
                        if (archive != null && quick == null) Native.ShowInExplorer(File.Exists(archive) ? archive : archive + ".001");
                        break;
                    }
                    case "--extract-here":
                    case "--extract-folder":
                    case "--extract-to":
                    case "--test":
                    {
                        var all = SingleInstance.Collect(verb.TrimStart('-'), rest);
                        if (all == null) break;
                        foreach (var a in all.Where(File.Exists))
                        {
                            if (verb == "--test") await Flows.Test(null, a);
                            else await Flows.Extract(null, a, verb == "--extract-here" ? "here" : verb == "--extract-folder" ? "folder" : "to");
                        }
                        break;
                    }
                    default:
                        ShowMain(null);
                        return;
                }
            }
            catch (Exception ex)
            {
                App.Log(ex);
                MessageDlg.Show(null, Loc.T("err.unexpected"), ex.Message, MessageDlg.Kind.Error);
            }
            // a menu command finished: quit
            if (app.Windows.Count == 0) app.Shutdown();
            else app.ShutdownMode = ShutdownMode.OnLastWindowClose;
        }

        static void ShowMain(string open)
        {
            var app = Application.Current;
            var w = new MainWindow(open);
            app.MainWindow = w;
            app.ShutdownMode = ShutdownMode.OnLastWindowClose;
            w.Show();
        }

        /// <summary>Removes files opened from archives in earlier sessions (older than a day).</summary>
        static void CleanTemp()
        {
            Task.Run(() =>
            {
                try
                {
                    var d = new DirectoryInfo(AppInfo.TempDir);
                    if (!d.Exists) return;
                    foreach (var sub in d.GetDirectories())
                        if (sub.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1)) try { sub.Delete(true); } catch { }
                    foreach (var f in d.GetFiles())
                        if (f.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1)) try { f.Delete(); } catch { }
                }
                catch { }
            });
        }
    }
}
