using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ModRar.Core;

namespace ModRar.UI
{
    public sealed class SettingsWin : GlassWindow
    {
        static SettingsWin _open;

        public static void ShowFor(Window owner)
        {
            if (_open != null) { _open.Activate(); return; }
            _open = new SettingsWin();
            MessageDlg.Place(_open, owner);
            _open.Topmost = false;
            _open.Closed += (s, e) => _open = null;
            _open.Show();
        }

        SettingsWin()
        {
            Title = Loc.T("set.title") + " – ModRar";
            Width = 620; Height = 720;
            MinWidth = 520; MinHeight = 420;
            var st = Settings.Current;
            var s = new StackPanel { Margin = new Thickness(24, 18, 24, 24) };
            s.Children.Add(U.Txt(Loc.T("set.title"), 22, FontWeights.Bold));

            // ---------------- appearance
            s.Children.Add(U.Section(Loc.T("set.appearance")));
            var ap = new StackPanel();
            ap.Children.Add(U.Row(Loc.T("set.theme"), U.Combo(new[] { U.KV("system", Loc.T("set.system")), U.KV("dark", Loc.T("set.dark")), U.KV("light", Loc.T("set.light")) },
                st.Theme, v => { st.Theme = v; st.Save(); Theme.Apply(v); }), 170));
            ap.Children.Add(U.Row(Loc.T("set.language"), U.Combo(new[] { U.KV("system", Loc.T("set.langSystem")), U.KV("en", "English"), U.KV("tr", "Türkçe") },
                st.Language, v => { st.Language = v; st.Save(); MessageDlg.Show(this, Loc.T("set.restart"), null, MessageDlg.Kind.Info); }), 170));
            s.Children.Add(U.Card(ap, 14, 14));

            // ---------------- defaults
            s.Children.Add(U.Section(Loc.T("set.defaults")));
            var df = new StackPanel();
            df.Children.Add(U.Row(Loc.T("cmp.format"), U.Combo(new[] { U.KV("7z", "7Z"), U.KV("zip", "ZIP"), U.KV("tar", "TAR"), U.KV("tgz", "TAR.GZ"), U.KV("txz", "TAR.XZ"), U.KV("tbz2", "TAR.BZ2") },
                st.Format, v => { st.Format = v; st.Save(); }), 170));
            df.Children.Add(U.Row(Loc.T("cmp.level"), U.Combo(new[] { U.KV(0, Loc.T("lvl.0")), U.KV(1, Loc.T("lvl.1")), U.KV(3, Loc.T("lvl.3")), U.KV(5, Loc.T("lvl.5")), U.KV(7, Loc.T("lvl.7")), U.KV(9, Loc.T("lvl.9")) },
                st.Level, v => { st.Level = v; st.Save(); }), 170));
            df.Children.Add(U.Check(Loc.T("cmp.solid"), st.Solid, v => { st.Solid = v; st.Save(); }));
            df.Children.Add(U.Check(Loc.T("set.openAfter"), st.OpenFolderAfter, v => { st.OpenFolderAfter = v; st.Save(); }));
            s.Children.Add(U.Card(df, 14, 14));

            // ---------------- Windows integration
            s.Children.Add(U.Section(Loc.T("set.integration")));
            var ig = new StackPanel();
            var ctx = U.Check(Loc.T("set.ctx"), Shell.IsRegistered);
            var assoc = U.Check(Loc.T("set.assoc"), Shell.IsAssociated);
            ig.Children.Add(ctx);
            ig.Children.Add(assoc);
            var apply = U.Btn(Loc.T("set.apply"), () => _ = ApplyIntegration(ctx.IsChecked == true, assoc.IsChecked == true), false, "");
            apply.HorizontalAlignment = HorizontalAlignment.Left;
            apply.Margin = new Thickness(0, 6, 0, 4);
            ig.Children.Add(apply);
            var note = U.Txt(Loc.T("set.adminNote"), 12, null, "B.Text3", true);
            ig.Children.Add(note);
            var defApps = U.Btn(Loc.T("set.defaultApps"), () => { try { Process.Start(new ProcessStartInfo("ms-settings:defaultapps") { UseShellExecute = true }); } catch { } }, false, "");
            defApps.HorizontalAlignment = HorizontalAlignment.Left;
            defApps.Margin = new Thickness(0, 12, 0, 0);
            ig.Children.Add(defApps);
            if (Native.IsWin11)
            {
                var sep = new Border { Height = 1, Margin = new Thickness(0, 14, 0, 8) };
                sep.SetResourceReference(Border.BackgroundProperty, "B.Sep");
                ig.Children.Add(sep);
                var classic = U.Check(Loc.T("set.classic"), Shell.ClassicMenu, v =>
                {
                    Shell.ClassicMenu = v;
                    var r = MessageDlg.Show(this, Loc.T("set.explorerQ"), Loc.T("set.explorerSub"), MessageDlg.Kind.Question, new[] { Loc.T("set.later"), Loc.T("set.restartExplorer") });
                    if (r == 1) RestartExplorer();
                });
                ig.Children.Add(classic);
                ig.Children.Add(U.Txt(Loc.T("set.classicSub"), 12, null, "B.Text3", true));
            }
            s.Children.Add(U.Card(ig, 14, 14));

            // ---------------- about
            s.Children.Add(U.Section(Loc.T("set.about")));
            var ab = new Grid();
            ab.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ab.ColumnDefinitions.Add(new ColumnDefinition());
            ab.Children.Add(U.Logo(56));
            string engine = "–";
            try { if (SevenZip.Available) engine = FileVersionInfo.GetVersionInfo(SevenZip.Exe).ProductVersion; } catch { }
            var at = U.Stack(U.Txt("ModRar " + AppInfo.Version, 16, FontWeights.SemiBold),
                             U.Txt(Loc.F("set.engine", engine), 12.5, null, "B.Text2", true),
                             U.Txt(Loc.T("set.license"), 12, null, "B.Text3", true));
            at.Margin = new Thickness(14, 0, 0, 0);
            Grid.SetColumn(at, 1);
            ab.Children.Add(at);
            s.Children.Add(U.Card(ab, 14, 14));

            Body = new ScrollViewer { Content = s, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Loaded += (o, e) => U.Appear(s);
        }

        async Task ApplyIntegration(bool ctx, bool assoc)
        {
            // machine-wide keys → run ModRar once with administrator rights
            try
            {
                var p = Process.Start(new ProcessStartInfo(AppInfo.Exe, "--register " + (ctx ? "1" : "0") + " " + (assoc ? "1" : "0")) { UseShellExecute = true, Verb = "runas" });
                if (p != null) await Task.Run(() => p.WaitForExit(20000));
                MessageDlg.Show(this, Loc.T("set.applied"), null, MessageDlg.Kind.Ok);
            }
            catch { MessageDlg.Show(this, Loc.T("set.notApplied"), Loc.T("set.adminNote"), MessageDlg.Kind.Warning); }
        }

        static void RestartExplorer()
        {
            try
            {
                foreach (var p in Process.GetProcessesByName("explorer")) { try { p.Kill(); } catch { } }
                Task.Delay(800).ContinueWith(_ => { try { Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true }); } catch { } });
            }
            catch { }
        }
    }

    public sealed class BenchWin : GlassWindow
    {
        static BenchWin _open;
        public static void ShowFor(Window owner)
        {
            if (_open != null) { _open.Activate(); return; }
            _open = new BenchWin();
            MessageDlg.Place(_open, owner);
            _open.Topmost = false;
            _open.Closed += (s, e) => { _open?._job.Cancel(); _open = null; };
            _open.Show();
        }

        readonly Job _job = new Job();
        readonly TextBlock _c, _d, _t, _state;
        readonly U.Bar _bar = new U.Bar(6);
        readonly Button _go;

        BenchWin()
        {
            Title = Loc.T("bench.title") + " – ModRar";
            Width = 560; SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.CanMinimize;
            var s = new StackPanel { Margin = new Thickness(24, 20, 24, 22) };
            s.Children.Add(U.HStack(U.Icon("", 26, "B.Accent"), U.Txt("  " + Loc.T("bench.title"), 20, FontWeights.Bold)));
            var sub = U.Txt(Loc.F("bench.sub", Environment.ProcessorCount), 13, null, "B.Text2", true);
            sub.Margin = new Thickness(0, 6, 0, 16);
            s.Children.Add(sub);
            var cards = new Grid();
            for (int i = 0; i < 3; i++) cards.ColumnDefinitions.Add(new ColumnDefinition());
            UIElement Card(string label, out TextBlock value, int col)
            {
                value = U.Txt("–", 24, FontWeights.Bold);
                var c = U.Card(U.Stack(U.Txt(label, 12, null, "B.Text2"), value), 14, 14);
                c.Margin = new Thickness(col == 0 ? 0 : 5, 0, col == 2 ? 0 : 5, 0);
                Grid.SetColumn(c, col);
                return c;
            }
            cards.Children.Add(Card(Loc.T("bench.compress"), out _c, 0));
            cards.Children.Add(Card(Loc.T("bench.decompress"), out _d, 1));
            cards.Children.Add(Card(Loc.T("bench.rating"), out _t, 2));
            s.Children.Add(cards);
            _bar.Margin = new Thickness(0, 18, 0, 6);
            _bar.Visibility = Visibility.Hidden;
            s.Children.Add(_bar);
            _state = U.Txt(Loc.T("bench.hint"), 12.5, null, "B.Text3", true);
            s.Children.Add(_state);
            _go = U.Btn(Loc.T("bench.start"), () => _ = Run(), true, "");
            _go.IsDefault = true;
            s.Children.Add(U.Buttons(U.Btn(Loc.T("btn.close"), Close), _go));
            Body = s;
        }

        async Task Run()
        {
            _go.IsEnabled = false;
            _bar.Visibility = Visibility.Visible;
            _bar.Indeterminate(true);
            _state.Text = Loc.T("bench.running");
            var r = await SevenZip.Benchmark(_job, null);
            _bar.Indeterminate(false);
            _bar.Visibility = Visibility.Hidden;
            _go.IsEnabled = true;
            if (_job.Cancelled) return;
            _c.Text = r.CompressKBs > 0 ? Fmt.Size(r.CompressKBs * 1024) + "/s" : "–";
            _d.Text = r.DecompressKBs > 0 ? Fmt.Size(r.DecompressKBs * 1024) + "/s" : "–";
            _t.Text = r.TotalMips > 0 ? (r.TotalMips / 1000.0).ToString("0.0") + " GIPS" : "–";
            _state.Text = Loc.T("bench.done");
        }
    }
}
