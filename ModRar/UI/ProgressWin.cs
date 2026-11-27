using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shell;
using System.Windows.Threading;
using ModRar.Core;

namespace ModRar.UI
{
    /// <summary>Live progress of one job: percent, file, speed, elapsed / remaining, pause, background, cancel.</summary>
    public sealed class ProgressWin : GlassWindow
    {
        public readonly Job Job = new Job();
        readonly TextBlock _pct, _file, _elapsed, _remain, _speed, _state;
        readonly U.Bar _bar = new U.Bar(10);
        readonly Button _pause;
        readonly DispatcherTimer _timer;
        readonly DateTime _start = DateTime.UtcNow;
        readonly long _total;
        TimeSpan _pausedFor = TimeSpan.Zero;
        DateTime? _pausedAt;
        double _percent;
        bool _done;

        public ProgressWin(string title, string subtitle, long totalBytes)
        {
            _total = totalBytes;
            Title = title + " – ModRar";
            Width = 500; SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.CanMinimize;
            TaskbarItemInfo = new TaskbarItemInfo { ProgressState = TaskbarItemProgressState.Normal };

            var s = new StackPanel { Margin = new Thickness(26, 22, 26, 22) };
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var logo = U.Logo(44);
            head.Children.Add(logo);
            var tt = U.Stack(U.Txt(title, 17, FontWeights.SemiBold), U.Txt(subtitle, 12.5, null, "B.Text2"));
            tt.Margin = new Thickness(14, 0, 10, 0);
            tt.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(tt, 1);
            head.Children.Add(tt);
            _pct = U.Txt("0%", 30, FontWeights.Bold);
            _pct.SetResourceReference(TextBlock.ForegroundProperty, "B.Text");
            Grid.SetColumn(_pct, 2);
            head.Children.Add(_pct);
            s.Children.Add(head);

            _bar.Margin = new Thickness(0, 18, 0, 10);
            s.Children.Add(_bar);
            _file = U.Txt(" ", 12.5, null, "B.Text2");
            s.Children.Add(_file);

            var stats = new Grid { Margin = new Thickness(0, 16, 0, 0) };
            for (int i = 0; i < 3; i++) stats.ColumnDefinitions.Add(new ColumnDefinition());
            UIElement Stat(string label, out TextBlock value, int col)
            {
                value = U.Txt("–", 15, FontWeights.SemiBold);
                var st = U.Stack(U.Txt(label, 11.5, null, "B.Text3"), value);
                Grid.SetColumn(st, col);
                return st;
            }
            stats.Children.Add(Stat(Loc.T("prog.elapsed"), out _elapsed, 0));
            stats.Children.Add(Stat(Loc.T("prog.remaining"), out _remain, 1));
            stats.Children.Add(Stat(Loc.T("prog.speed"), out _speed, 2));
            s.Children.Add(U.Card(stats, 14, 12));
            ((FrameworkElement)s.Children[s.Children.Count - 1]).Margin = new Thickness(0, 16, 0, 0);

            _state = U.Txt("", 12.5, null, "B.Accent");
            _state.Margin = new Thickness(0, 10, 0, 0);
            _state.Visibility = Visibility.Collapsed;
            s.Children.Add(_state);

            _pause = U.Btn(Loc.T("prog.pause"), TogglePause, false, "");
            var bg = U.Btn(Loc.T("prog.background"), () => WindowState = WindowState.Minimized, false, "");
            var cancel = U.Btn(Loc.T("btn.cancel"), AskCancel);
            s.Children.Add(U.Buttons(_pause, bg, cancel));
            Body = s;

            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _timer.Tick += (o, e) => Tick();
            _timer.Start();
            Loaded += (o, e) => U.Appear(s);
            Closing += OnClosing;
        }

        void OnClosing(object sender, CancelEventArgs e)
        {
            if (_done) return;
            e.Cancel = true;
            AskCancel();
        }

        void AskCancel()
        {
            if (_done) return;
            bool wasPaused = Job.Paused;
            Job.Pause();
            var r = MessageDlg.Show(this, Loc.T("prog.cancelQ"), Loc.T("prog.cancelSub"), MessageDlg.Kind.Question, new[] { Loc.T("btn.no"), Loc.T("btn.yes") }, 0);
            if (r == 1) { _state.Text = Loc.T("prog.cancelling"); _state.Visibility = Visibility.Visible; Job.Cancel(); }
            else if (!wasPaused) Job.Resume();
        }

        void TogglePause()
        {
            if (Job.Paused)
            {
                Job.Resume();
                if (_pausedAt.HasValue) _pausedFor += DateTime.UtcNow - _pausedAt.Value;
                _pausedAt = null;
                _pause.Content = U.HStack(U.Icon("", 14), U.Txt("  " + Loc.T("prog.pause")));
                _state.Visibility = Visibility.Collapsed;
                TaskbarItemInfo.ProgressState = TaskbarItemProgressState.Normal;
            }
            else
            {
                Job.Pause();
                _pausedAt = DateTime.UtcNow;
                _pause.Content = U.HStack(U.Icon("", 14), U.Txt("  " + Loc.T("prog.resume")));
                _state.Text = Loc.T("prog.paused");
                _state.Visibility = Visibility.Visible;
                TaskbarItemInfo.ProgressState = TaskbarItemProgressState.Paused;
            }
        }

        /// <summary>Thread-safe progress update from the engine.</summary>
        public void Report(OpProgress p)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _percent = p.Percent;
                _pct.Text = ((int)p.Percent) + "%";
                _bar.Value = p.Percent / 100.0;
                if (!string.IsNullOrEmpty(p.File)) _file.Text = p.File;
                TaskbarItemInfo.ProgressValue = p.Percent / 100.0;
            }));
        }

        void Tick()
        {
            var active = DateTime.UtcNow - _start - _pausedFor - (_pausedAt.HasValue ? DateTime.UtcNow - _pausedAt.Value : TimeSpan.Zero);
            _elapsed.Text = Fmt.Time(active);
            if (_percent > 0.5 && active.TotalSeconds > 1)
            {
                var left = TimeSpan.FromSeconds(active.TotalSeconds * (100 - _percent) / _percent);
                _remain.Text = Fmt.Time(left);
                if (_total > 0)
                {
                    var bytes = _total * _percent / 100.0;
                    _speed.Text = Fmt.Size((long)(bytes / active.TotalSeconds)) + "/s";
                }
            }
        }

        public void Finish()
        {
            _done = true;
            _timer.Stop();
        }
    }

    /// <summary>The user-facing operations, shared by the main window and the right-click menu.</summary>
    public static class Ops
    {
        public static async System.Threading.Tasks.Task<OpResult> WithProgress(Window owner, string title, string subtitle, long total,
            Func<Job, Action<OpProgress>, System.Threading.Tasks.Task<OpResult>> work)
        {
            var w = new ProgressWin(title, subtitle, total);
            if (owner != null && owner.IsVisible) { w.Owner = owner; w.WindowStartupLocation = WindowStartupLocation.CenterOwner; owner.IsEnabled = false; }
            else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            w.Show();
            w.Activate();
            OpResult r;
            try { r = await work(w.Job, w.Report); }
            catch (Exception ex) { r = new OpResult { Error = ex.Message }; }
            finally
            {
                w.Finish();
                if (owner != null) owner.IsEnabled = true;
                w.Close();
                owner?.Activate();
            }
            return r;
        }

        public static void ShowError(Window owner, string title, OpResult r)
        {
            if (r.Cancelled) return;
            var detail = FirstLines(r.Error.Length > 0 ? r.Error : r.Output, 8);
            MessageDlg.Show(owner, title, detail.Length > 0 ? detail : Loc.T("err.unknown"), MessageDlg.Kind.Error);
        }

        static string FirstLines(string s, int n)
        {
            var lines = s.Replace("\r", "").Split('\n');
            var keep = new System.Collections.Generic.List<string>();
            foreach (var l in lines)
            {
                var t = l.Trim();
                if (t.Length == 0 || t.StartsWith("7-Zip") || t.StartsWith("Scanning") || t.StartsWith("Open archive") || t.StartsWith("--")) continue;
                keep.Add(t);
                if (keep.Count >= n) break;
            }
            return string.Join("\n", keep);
        }
    }
}
