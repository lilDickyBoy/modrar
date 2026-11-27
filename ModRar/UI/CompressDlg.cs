using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ModRar.Core;

namespace ModRar.UI
{
    /// <summary>"Add to archive" – every option WinRAR's dialog has that the open formats support.</summary>
    public sealed class CompressDlg : GlassWindow
    {
        readonly TextBox _path = new TextBox();
        readonly PasswordBox _pw1 = new PasswordBox(), _pw2 = new PasswordBox();
        readonly CheckBox _encNames, _solid, _sfx, _delete;
        readonly ComboBox _method;
        readonly StackPanel _methodRow;
        readonly TextBlock _pwMismatch;
        readonly Grid _pwGrid;
        public SevenZip.CompressOptions Options = new SevenZip.CompressOptions();
        public string ArchivePath => _path.Text.Trim();

        CompressDlg(IList<string> items, long size)
        {
            IsDialog = true;
            Title = Loc.T("cmp.title") + " – ModRar";
            Width = 600; SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            var st = Settings.Current;
            Options.Format = st.Format; Options.Level = st.Level; Options.Solid = st.Solid; Options.DeleteAfter = st.DeleteAfterCompress;

            var s = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.Children.Add(U.Logo(46));
            var ht = U.Stack(U.Txt(Loc.T("cmp.title"), 18, FontWeights.SemiBold),
                             U.Txt(Loc.F("cmp.items", items.Count, Fmt.Size(size)), 12.5, null, "B.Text2"));
            ht.Margin = new Thickness(14, 0, 0, 0); ht.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(ht, 1);
            head.Children.Add(ht);
            s.Children.Add(head);

            // ---------------- archive name
            s.Children.Add(U.Section(Loc.T("cmp.archive")));
            var pathRow = new Grid();
            pathRow.ColumnDefinitions.Add(new ColumnDefinition());
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var parent = SevenZip.CommonParent(items);
            _path.Text = Fmt.Unique(Path.Combine(parent, DefaultName(items) + SevenZip.Extension(Options.Format)));
            pathRow.Children.Add(_path);
            var browse = U.Btn(Loc.T("btn.browse"), Browse, false, "");
            browse.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(browse, 1);
            pathRow.Children.Add(browse);
            s.Children.Add(pathRow);

            // ---------------- format & compression
            var card = new StackPanel();
            card.Children.Add(U.Row(Loc.T("cmp.format"), U.Combo(new[]
            {
                U.KV("7z", "7Z  ·  " + Loc.T("cmp.fmt7z")), U.KV("zip", "ZIP  ·  " + Loc.T("cmp.fmtZip")), U.KV("tar", "TAR"),
                U.KV("tgz", "TAR.GZ"), U.KV("txz", "TAR.XZ"), U.KV("tbz2", "TAR.BZ2")
            }, Options.Format, f => { Options.Format = f; FormatChanged(); })));
            card.Children.Add(U.Row(Loc.T("cmp.level"), U.Combo(new[]
            {
                U.KV(0, Loc.T("lvl.0")), U.KV(1, Loc.T("lvl.1")), U.KV(3, Loc.T("lvl.3")), U.KV(5, Loc.T("lvl.5")), U.KV(7, Loc.T("lvl.7")), U.KV(9, Loc.T("lvl.9"))
            }, Options.Level, l => Options.Level = l)));
            _method = new ComboBox();
            _method.SelectionChanged += (o, e) => { if (_method.SelectedItem is ComboBoxItem it) Options.Method = (string)it.Tag; };
            var mr = U.Row(Loc.T("cmp.method"), _method);
            _methodRow = new StackPanel();
            _methodRow.Children.Add(mr);
            card.Children.Add(_methodRow);
            var threads = new List<KeyValuePair<int, string>> { U.KV(0, Loc.T("cmp.threadsAuto")) };
            for (int i = 1; i <= Environment.ProcessorCount; i++) threads.Add(U.KV(i, i.ToString()));
            card.Children.Add(U.Row(Loc.T("cmp.threads"), U.Combo(threads, 0, t => Options.Threads = t)));
            card.Children.Add(U.Row(Loc.T("cmp.split"), U.Combo(new[]
            {
                U.KV("", Loc.T("cmp.noSplit")), U.KV("10m", "10 MB"), U.KV("100m", "100 MB"), U.KV("700m", "700 MB (CD)"),
                U.KV("1g", "1 GB"), U.KV("4092m", "4 GB (FAT32)"), U.KV("4480m", "4.7 GB (DVD)")
            }, "", v => { Options.Volume = v; UpdateSfx(); })));
            s.Children.Add(U.Section(Loc.T("cmp.compression")));
            s.Children.Add(U.Card(card, 14, 14));

            // ---------------- password
            s.Children.Add(U.Section(Loc.T("cmp.password")));
            _pwGrid = new Grid();
            _pwGrid.ColumnDefinitions.Add(new ColumnDefinition());
            _pwGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            _pwGrid.ColumnDefinitions.Add(new ColumnDefinition());
            _pwGrid.Children.Add(Labeled(Loc.T("cmp.pw"), _pw1));
            var c2 = Labeled(Loc.T("cmp.pw2"), _pw2);
            Grid.SetColumn(c2, 2);
            _pwGrid.Children.Add(c2);
            _pwMismatch = U.Txt(Loc.T("cmp.pwMismatch"), 12.5, null, "B.Danger");
            _pwMismatch.Visibility = Visibility.Collapsed;
            _encNames = U.Check(Loc.T("cmp.encNames"), true);
            var pwCard = U.Stack(_pwGrid, _pwMismatch, _encNames, U.Txt(Loc.T("cmp.pwHint"), 12, null, "B.Text3", true));
            s.Children.Add(U.Card(pwCard, 14, 14));
            _pw1.PasswordChanged += (o, e) => CheckPw();
            _pw2.PasswordChanged += (o, e) => CheckPw();

            // ---------------- options
            s.Children.Add(U.Section(Loc.T("cmp.options")));
            _solid = U.Check(Loc.T("cmp.solid"), Options.Solid, v => Options.Solid = v);
            _sfx = U.Check(Loc.T("cmp.sfx"), false, v => { Options.Sfx = v; FixExtension(); });
            _delete = U.Check(Loc.T("cmp.delete"), Options.DeleteAfter, v => Options.DeleteAfter = v);
            s.Children.Add(U.Card(U.Stack(_solid, _sfx, _delete), 14, 14));

            var ok = U.Btn(Loc.T("cmp.go"), Go, true, "");
            ok.IsDefault = true;
            s.Children.Add(U.Buttons(U.Btn(Loc.T("btn.cancel"), () => DialogResult = false), ok));

            Body = new ScrollViewer { Content = s, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = SystemParameters.WorkArea.Height - 80 };
            FormatChanged();
            Loaded += (o, e) => { _path.Focus(); _path.Select(_path.Text.Length - Path.GetFileName(_path.Text).Length, Path.GetFileNameWithoutExtension(_path.Text).Length); };
        }

        static FrameworkElement Labeled(string label, Control c)
        {
            var t = U.Txt(label, 12, null, "B.Text2");
            t.Margin = new Thickness(2, 0, 0, 6);
            return U.Stack(t, c);
        }

        public static string DefaultName(IList<string> items)
        {
            if (items.Count == 1)
            {
                var p = items[0].TrimEnd('\\');
                return Directory.Exists(p) ? Path.GetFileName(p) : Path.GetFileNameWithoutExtension(p);
            }
            var parent = SevenZip.CommonParent(items);
            var n = Path.GetFileName(parent.TrimEnd('\\'));
            return string.IsNullOrEmpty(n) ? "Archive" : n;
        }

        void FormatChanged()
        {
            var f = Options.Format;
            bool is7z = f == "7z", isZip = f == "zip", isTar = f == "tar";
            _method.Items.Clear();
            var methods = is7z ? new[] { "LZMA2", "LZMA", "PPMd", "BZip2" } : isZip ? new[] { "Deflate", "Deflate64", "BZip2", "LZMA", "PPMd" } : new string[0];
            foreach (var m in methods) _method.Items.Add(new ComboBoxItem { Content = m, Tag = m == methods[0] ? "" : m });
            if (methods.Length > 0) _method.SelectedIndex = 0;
            _methodRow.Visibility = methods.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            Options.Method = "";

            bool canPw = !isTar && f != "tgz" && f != "txz" && f != "tbz2";
            _pwGrid.IsEnabled = canPw;
            _encNames.Visibility = is7z ? Visibility.Visible : Visibility.Collapsed;
            _solid.Visibility = is7z ? Visibility.Visible : Visibility.Collapsed;
            UpdateSfx();
        }

        void UpdateSfx()
        {
            _sfx.IsEnabled = Options.Format == "7z" && SevenZip.CanSfx && Options.Volume.Length == 0;
            if (!_sfx.IsEnabled && _sfx.IsChecked == true) { _sfx.IsChecked = false; Options.Sfx = false; }
            FixExtension();
        }

        void FixExtension()
        {
            var p = _path.Text.Trim();
            if (p.Length == 0) return;
            var dir = Path.GetDirectoryName(p) ?? "";
            var name = Path.GetFileName(p);
            foreach (var e in new[] { ".tar.gz", ".tar.xz", ".tar.bz2", ".7z", ".zip", ".tar", ".exe" })
                if (name.EndsWith(e, StringComparison.OrdinalIgnoreCase)) { name = name.Substring(0, name.Length - e.Length); break; }
            var ext = Options.Sfx ? ".exe" : SevenZip.Extension(Options.Format);
            _path.Text = Path.Combine(dir, name + ext);
        }

        void CheckPw()
        {
            _pwMismatch.Visibility = _pw2.Password.Length > 0 && _pw1.Password != _pw2.Password ? Visibility.Visible : Visibility.Collapsed;
        }

        void Browse()
        {
            var d = new Microsoft.Win32.SaveFileDialog
            {
                FileName = Path.GetFileName(_path.Text),
                InitialDirectory = Path.GetDirectoryName(_path.Text),
                Filter = Loc.T("cmp.filter") + "|*" + (Options.Sfx ? ".exe" : SevenZip.Extension(Options.Format)),
                OverwritePrompt = false
            };
            if (d.ShowDialog(this) == true) { _path.Text = d.FileName; FixExtension(); }
        }

        void Go()
        {
            var p = ArchivePath;
            if (p.Length == 0 || p.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Path.IsPathRooted(p))
            {
                MessageDlg.Show(this, Loc.T("cmp.badPath"), null, MessageDlg.Kind.Warning);
                return;
            }
            if (_pwGrid.IsEnabled && _pw1.Password != _pw2.Password)
            {
                MessageDlg.Show(this, Loc.T("cmp.pwMismatch"), null, MessageDlg.Kind.Warning);
                return;
            }
            Options.Password = _pwGrid.IsEnabled ? _pw1.Password : "";
            Options.EncryptNames = _encNames.IsChecked == true;
            if (File.Exists(p))
            {
                bool canUpdate = Options.Format == "7z" || Options.Format == "zip" || Options.Format == "tar";
                var btns = canUpdate ? new[] { Loc.T("btn.cancel"), Loc.T("cmp.exUpdate"), Loc.T("cmp.exReplace") } : new[] { Loc.T("btn.cancel"), Loc.T("cmp.exReplace") };
                var r = MessageDlg.Show(this, Loc.T("cmp.exists"), Path.GetFileName(p), MessageDlg.Kind.Question, btns);
                if (r <= 0) return;
                if (btns[r] == Loc.T("cmp.exReplace")) { try { File.Delete(p); } catch (Exception ex) { MessageDlg.Show(this, ex.Message, null, MessageDlg.Kind.Error); return; } }
            }
            try { Directory.CreateDirectory(Path.GetDirectoryName(p)); } catch { }
            var st = Settings.Current;
            st.Format = Options.Format; st.Level = Options.Level; st.Solid = Options.Solid; st.DeleteAfterCompress = Options.DeleteAfter;
            st.Save();
            DialogResult = true;
        }

        /// <summary>Shows the dialog; null when cancelled.</summary>
        public static CompressDlg Ask(Window owner, IList<string> items, long size)
        {
            var d = new CompressDlg(items, size);
            MessageDlg.Place(d, owner);
            return d.ShowDialog() == true ? d : null;
        }
    }
}
