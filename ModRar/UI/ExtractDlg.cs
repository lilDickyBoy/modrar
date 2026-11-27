using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using ModRar.Core;

namespace ModRar.UI
{
    /// <summary>"Extract files…": where to, what to do with existing files, password.</summary>
    public sealed class ExtractDlg : GlassWindow
    {
        readonly TextBox _dest = new TextBox();
        readonly CheckBox _sub, _open;
        readonly PasswordBox _pw = new PasswordBox();
        readonly string _base;
        public string Overwrite = "ask";      // ask | a | s | u
        public string Destination { get; private set; }
        public string Password => _pw.Password;
        public bool OpenFolder => _open.IsChecked == true;

        ExtractDlg(string archive, ArchiveInfo info, bool needPassword, int selectedCount)
        {
            IsDialog = true;
            Title = Loc.T("ext.title") + " – ModRar";
            Width = 580; SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            _base = Fmt.BaseName(archive);

            var s = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.Children.Add(U.Logo(46));
            var what = selectedCount > 0 ? Loc.F("ext.selected", selectedCount) : Loc.F("ext.all", info?.FileCount ?? 0, Fmt.Size(info?.TotalSize ?? 0));
            var ht = U.Stack(U.Txt(Loc.T("ext.title"), 18, FontWeights.SemiBold), U.Txt(Path.GetFileName(archive) + "  ·  " + what, 12.5, null, "B.Text2"));
            ht.Margin = new Thickness(14, 0, 0, 0); ht.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(ht, 1);
            head.Children.Add(ht);
            s.Children.Add(head);

            s.Children.Add(U.Section(Loc.T("ext.dest")));
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _dest.Text = Path.GetDirectoryName(Path.GetFullPath(archive));
            row.Children.Add(_dest);
            var browse = U.Btn(Loc.T("btn.browse"), () =>
            {
                var f = Native.PickFolder(this, Loc.T("ext.dest"), _dest.Text);
                if (f != null) _dest.Text = f;
            }, false, "");
            browse.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(browse, 1);
            row.Children.Add(browse);
            s.Children.Add(row);

            // quick places
            var places = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            void Place(string label, string path)
            {
                if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;
                var b = U.Btn(label, () => _dest.Text = path);
                b.Padding = new Thickness(12, 5, 12, 5);
                b.FontSize = 12.5;
                b.Margin = new Thickness(0, 0, 6, 6);
                places.Children.Add(b);
            }
            Place(Loc.T("ext.here"), Path.GetDirectoryName(Path.GetFullPath(archive)));
            Place(Loc.T("ext.desktop"), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            Place(Loc.T("ext.downloads"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
            Place(Loc.T("ext.documents"), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            s.Children.Add(places);

            var opts = new StackPanel();
            _sub = U.Check(Loc.F("ext.sub", _base), Settings.Current.ExtractToSubfolder);
            opts.Children.Add(_sub);
            opts.Children.Add(U.Row(Loc.T("ext.overwrite"), U.Combo(new[]
            {
                U.KV("ask", Loc.T("ow.ask")), U.KV("a", Loc.T("ow.all")), U.KV("s", Loc.T("ow.skip")), U.KV("u", Loc.T("ow.rename"))
            }, "ask", v => Overwrite = v), 190));
            _open = U.Check(Loc.T("ext.open"), Settings.Current.OpenFolderAfter);
            opts.Children.Add(_open);
            s.Children.Add(U.Section(Loc.T("cmp.options")));
            s.Children.Add(U.Card(opts, 14, 14));

            if (needPassword)
            {
                s.Children.Add(U.Section(Loc.T("cmp.password")));
                s.Children.Add(_pw);
            }

            var ok = U.Btn(Loc.T("ext.go"), Go, true, "");
            ok.IsDefault = true;
            s.Children.Add(U.Buttons(U.Btn(Loc.T("btn.cancel"), () => DialogResult = false), ok));
            Body = s;
            Loaded += (o, e) => { if (needPassword) _pw.Focus(); else _dest.Focus(); };
        }

        void Go()
        {
            var d = _dest.Text.Trim();
            if (d.Length == 0 || !Path.IsPathRooted(d) || d.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                MessageDlg.Show(this, Loc.T("ext.badPath"), null, MessageDlg.Kind.Warning);
                return;
            }
            if (_sub.IsChecked == true) d = Path.Combine(d, _base);
            Destination = d;
            Settings.Current.ExtractToSubfolder = _sub.IsChecked == true;
            Settings.Current.OpenFolderAfter = _open.IsChecked == true;
            Settings.Current.Save();
            DialogResult = true;
        }

        public static ExtractDlg Ask(Window owner, string archive, ArchiveInfo info, bool needPassword, int selectedCount = 0)
        {
            var d = new ExtractDlg(archive, info, needPassword, selectedCount);
            MessageDlg.Place(d, owner);
            return d.ShowDialog() == true ? d : null;
        }
    }
}
