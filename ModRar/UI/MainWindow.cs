using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using ModRar.Core;

namespace ModRar.UI
{
    /// <summary>The archive browser.</summary>
    public sealed class MainWindow : GlassWindow
    {
        ArchiveInfo _info;
        string _archive, _password, _folder = "";
        string _sortKey = "name";
        bool _sortDesc;
        bool _busy, _dragOut;
        Point _dragStart;

        readonly ListView _list = new ListView { SelectionMode = SelectionMode.Extended, AllowDrop = false };
        readonly GridView _grid = new GridView();
        readonly Grid _home = new Grid();
        readonly Border _listCard;
        readonly TextBlock _crumb, _status, _badges, _dropText, _searchHint;
        readonly TextBox _search = new TextBox();
        readonly Border _drop;
        readonly Button _bAdd, _bExtract, _bHere, _bTest, _bDelete, _bInfo, _bUp;
        readonly Dictionary<GridViewColumn, string> _colKeys = new Dictionary<GridViewColumn, string>();

        public MainWindow(string open = null)
        {
            Title = "ModRar";
            Width = Settings.Current.WinW; Height = Settings.Current.WinH;
            MinWidth = 760; MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            AllowDrop = true;

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // ------------------------------------------------ toolbar
            var tools = new DockPanel { LastChildFill = false, Margin = new Thickness(10, 8, 10, 4) };
            void L(UIElement e) { DockPanel.SetDock(e, Dock.Left); tools.Children.Add(e); }
            void R(UIElement e) { DockPanel.SetDock(e, Dock.Right); tools.Children.Add(e); }
            L(U.Tool("", Loc.T("tb.open"), OpenDialog, Loc.T("tb.openTip") + "  (Ctrl+O)"));
            var compress = U.Tool("", Loc.T("tb.compress"), null, Loc.T("tb.compressTip") + "  (Ctrl+N)");
            compress.Click += (s, e) => CompressMenu(compress);
            L(compress);
            L(Sep());
            L(_bAdd = U.Tool("", Loc.T("tb.add"), AddDialog, Loc.T("tb.addTip")));
            L(_bExtract = U.Tool("", Loc.T("tb.extract"), () => _ = ExtractTo(false), Loc.T("tb.extractTip") + "  (Ctrl+E)", "B.Accent"));
            L(_bHere = U.Tool("", Loc.T("tb.here"), () => _ = ExtractHere(), Loc.T("tb.hereTip")));
            L(_bTest = U.Tool("", Loc.T("tb.test"), () => _ = TestArchive(), Loc.T("tb.testTip")));
            L(_bDelete = U.Tool("", Loc.T("tb.delete"), () => _ = DeleteSelected(), Loc.T("tb.deleteTip") + "  (Del)"));
            L(_bInfo = U.Tool("", Loc.T("tb.info"), ShowInfo, Loc.T("tb.infoTip")));
            R(U.Tool("", Loc.T("tb.settings"), () => SettingsWin.ShowFor(this)));
            R(U.Tool("", Loc.T("tb.bench"), () => BenchWin.ShowFor(this), Loc.T("tb.benchTip")));
            root.Children.Add(tools);

            // ------------------------------------------------ path bar
            var bar = new Grid { Margin = new Thickness(14, 4, 14, 8) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
            _bUp = U.Btn("", GoUp, false, "", Loc.T("tb.up") + "  (Backspace)");
            _bUp.Padding = new Thickness(11, 7, 11, 7);
            bar.Children.Add(_bUp);
            _crumb = U.Txt("", 13.5, FontWeights.SemiBold);
            var crumbBox = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(8, 0, 8, 0), BorderThickness = new Thickness(1), Child = U.HStack(U.Icon("", 14, "B.Accent"), _crumb) };
            crumbBox.SetResourceReference(Border.BackgroundProperty, "B.Control");
            crumbBox.SetResourceReference(Border.BorderBrushProperty, "B.ControlBorder");
            _crumb.Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn(crumbBox, 1);
            bar.Children.Add(crumbBox);
            var searchGrid = new Grid();
            _search.Padding = new Thickness(32, 7, 10, 7);
            searchGrid.Children.Add(_search);
            var si = U.Icon("", 13, "B.Text3");
            si.HorizontalAlignment = HorizontalAlignment.Left; si.Margin = new Thickness(11, 0, 0, 0); si.IsHitTestVisible = false;
            searchGrid.Children.Add(si);
            _searchHint = U.Txt(Loc.T("tb.search") + "  (Ctrl+F)", 13, null, "B.Text3");
            _searchHint.Margin = new Thickness(33, 0, 0, 0); _searchHint.IsHitTestVisible = false;
            searchGrid.Children.Add(_searchHint);
            _search.TextChanged += (s, e) => { _searchHint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Refill(); };
            Grid.SetColumn(searchGrid, 2);
            bar.Children.Add(searchGrid);
            Grid.SetRow(bar, 1);
            root.Children.Add(bar);

            // ------------------------------------------------ content
            var content = new Grid { Margin = new Thickness(14, 0, 14, 0) };
            BuildHome();
            content.Children.Add(_home);
            BuildList();
            _listCard = U.Card(_list, 6, 14);
            _listCard.Visibility = Visibility.Collapsed;
            content.Children.Add(_listCard);

            _dropText = U.Txt("", 17, FontWeights.SemiBold, "B.Text", true);
            _dropText.HorizontalAlignment = HorizontalAlignment.Center;
            _dropText.TextAlignment = TextAlignment.Center;
            var dropInner = U.Stack(U.Icon("", 40, "B.Accent"), _dropText);
            ((FrameworkElement)dropInner.Children[1]).Margin = new Thickness(0, 14, 0, 0);
            dropInner.VerticalAlignment = VerticalAlignment.Center;
            _drop = new Border { CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2), Child = dropInner, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            _drop.SetResourceReference(Border.BorderBrushProperty, "B.Accent");
            _drop.SetResourceReference(Border.BackgroundProperty, "B.Selected");
            content.Children.Add(_drop);
            Grid.SetRow(content, 2);
            root.Children.Add(content);

            // ------------------------------------------------ status bar
            var status = new Grid { Margin = new Thickness(18, 8, 18, 10) };
            status.ColumnDefinitions.Add(new ColumnDefinition());
            status.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _status = U.Txt(Loc.T("st.ready"), 12.5, null, "B.Text2");
            status.Children.Add(_status);
            _badges = U.Txt("", 12.5, FontWeights.SemiBold, "B.Accent");
            Grid.SetColumn(_badges, 1);
            status.Children.Add(_badges);
            Grid.SetRow(status, 3);
            root.Children.Add(status);

            Body = root;
            UpdateButtons();

            // ------------------------------------------------ events
            PreviewKeyDown += OnKey;
            DragEnter += OnDragOver;
            DragOver += OnDragOver;
            DragLeave += (s, e) => _drop.Visibility = Visibility.Collapsed;
            Drop += OnDrop;
            SizeChanged += (s, e) =>
            {
                if (WindowState == WindowState.Normal) { Settings.Current.WinW = ActualWidth; Settings.Current.WinH = ActualHeight; }
            };
            Closed += (s, e) => Settings.Current.Save();
            Loaded += (s, e) =>
            {
                U.Appear((FrameworkElement)_home.Children[0]);
                if (!SevenZip.Available) MessageDlg.Show(this, Loc.T("err.engine"), Loc.T("err.engineSub"), MessageDlg.Kind.Error);
                else if (!string.IsNullOrEmpty(open)) _ = Load(open);
            };
        }

        static Border Sep()
        {
            var b = new Border { Width = 1, Margin = new Thickness(8, 10, 8, 10) };
            b.SetResourceReference(Border.BackgroundProperty, "B.Sep");
            return b;
        }

        // ================================================================== home page
        void BuildHome()
        {
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 560 };
            var logo = U.Logo(112);
            s.Children.Add(logo);
            var t = U.Txt("ModRar", 30, FontWeights.Bold);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.Margin = new Thickness(0, 12, 0, 0);
            s.Children.Add(t);
            var sub = U.Txt(Loc.T("home.sub"), 14, null, "B.Text2", true);
            sub.TextAlignment = TextAlignment.Center;
            sub.HorizontalAlignment = HorizontalAlignment.Center;
            sub.Margin = new Thickness(0, 6, 0, 22);
            s.Children.Add(sub);
            var b1 = U.Btn(Loc.T("home.open"), OpenDialog, true, "");
            var b2 = U.Btn(Loc.T("home.compress"), null, false, "");
            b2.Click += (o, e) => CompressMenu(b2);
            b2.Margin = new Thickness(10, 0, 0, 0);
            var btns = U.HStack(b1, b2);
            btns.HorizontalAlignment = HorizontalAlignment.Center;
            s.Children.Add(btns);

            var recent = Settings.Current.Recent.Where(File.Exists).Take(6).ToList();
            if (recent.Count > 0)
            {
                s.Children.Add(U.Section(Loc.T("home.recent")));
                var list = new StackPanel();
                foreach (var r in recent)
                {
                    var path = r;
                    var row = new Grid();
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition());
                    row.Children.Add(U.Icon("", 18, "B.Accent"));
                    var names = U.Stack(U.Txt(Path.GetFileName(path), 13.5, FontWeights.SemiBold), U.Txt(Path.GetDirectoryName(path), 11.5, null, "B.Text3"));
                    names.Margin = new Thickness(12, 0, 0, 0);
                    Grid.SetColumn(names, 1);
                    row.Children.Add(names);
                    var b = new Button { Style = (Style)Application.Current.Resources["Btn.Tool"], Content = row, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(10, 6, 10, 6) };
                    b.Click += (o, e) => _ = Load(path);
                    list.Children.Add(b);
                }
                s.Children.Add(U.Card(list, 6, 14));
            }
            _home.Children.Clear();
            _home.Children.Add(s);
        }

        // ================================================================== list
        void BuildList()
        {
            Col(Loc.T("col.name"), "name", 330, NameCell());
            Col(Loc.T("col.size"), "size", 95, TextCell("SizeText", true));
            Col(Loc.T("col.packed"), "packed", 95, TextCell("PackedText", true));
            Col(Loc.T("col.ratio"), "ratio", 65, TextCell("RatioText", true));
            Col(Loc.T("col.type"), "type", 80, TextCell("TypeText", false));
            Col(Loc.T("col.modified"), "modified", 150, TextCell("ModifiedText", false));
            Col("CRC", "crc", 90, TextCell("CrcText", false));
            _list.View = _grid;
            _list.AddHandler(GridViewColumnHeader.ClickEvent, new RoutedEventHandler((s, e) =>
            {
                if (e.OriginalSource is GridViewColumnHeader h && h.Column != null && _colKeys.TryGetValue(h.Column, out var key))
                {
                    if (_sortKey == key) _sortDesc = !_sortDesc; else { _sortKey = key; _sortDesc = false; }
                    Refill();
                }
            }));
            _list.MouseDoubleClick += (s, e) =>
            {
                if (e.OriginalSource is DependencyObject d && FindParent<ListViewItem>(d) != null) _ = OpenSelected();
            };
            _list.SelectionChanged += (s, e) => { UpdateStatus(); UpdateButtons(); };
            _list.PreviewMouseLeftButtonDown += (s, e) => _dragStart = e.GetPosition(null);
            _list.PreviewMouseMove += OnListMouseMove;

            var cm = new ContextMenu();
            cm.Items.Add(Mi(Loc.T("cm.open"), "", () => _ = OpenSelected(), "Enter"));
            cm.Items.Add(Mi(Loc.T("cm.extractTo"), "", () => _ = ExtractTo(true), "Ctrl+E"));
            cm.Items.Add(Mi(Loc.T("cm.extractHere"), "", () => _ = ExtractSelectedNextToArchive()));
            cm.Items.Add(new Separator());
            cm.Items.Add(Mi(Loc.T("cm.rename"), "", () => _ = RenameSelected(), "F2"));
            cm.Items.Add(Mi(Loc.T("cm.delete"), "", () => _ = DeleteSelected(), "Del"));
            cm.Items.Add(new Separator());
            cm.Items.Add(Mi(Loc.T("cm.copyName"), "", () => { var e = Selected().FirstOrDefault(); if (e != null) try { Clipboard.SetText(e.Path); } catch { } }));
            cm.Opened += (s, e) =>
            {
                bool any = Selected().Any();
                foreach (var it in cm.Items.OfType<MenuItem>()) it.IsEnabled = any;
                ((MenuItem)cm.Items[4]).IsEnabled = any && _info != null && _info.CanModify && Selected().Count() == 1;
                ((MenuItem)cm.Items[5]).IsEnabled = any && _info != null && _info.CanModify;
            };
            _list.ContextMenu = cm;
        }

        static MenuItem Mi(string text, string glyph, Action a, string gesture = null)
        {
            var m = new MenuItem { Header = text, Icon = U.Icon(glyph, 14), InputGestureText = gesture ?? "" };
            m.Click += (s, e) => a();
            return m;
        }

        void Col(string header, string key, double width, DataTemplate cell)
        {
            var c = new GridViewColumn { Header = header, Width = width, CellTemplate = cell };
            _colKeys[c] = key;
            _grid.Columns.Add(c);
        }

        static DataTemplate NameCell()
        {
            var sp = new FrameworkElementFactory(typeof(StackPanel));
            sp.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            sp.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 0, 0, 0));
            var ic = new FrameworkElementFactory(typeof(TextBlock));
            ic.SetBinding(TextBlock.TextProperty, new Binding("Glyph"));
            ic.SetValue(TextBlock.FontFamilyProperty, U.IconFont);
            ic.SetValue(TextBlock.FontSizeProperty, 16.0);
            ic.SetValue(FrameworkElement.WidthProperty, 22.0);
            ic.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            ic.SetResourceReference(TextBlock.ForegroundProperty, "B.Accent");
            sp.AppendChild(ic);
            var tx = new FrameworkElementFactory(typeof(TextBlock));
            tx.SetBinding(TextBlock.TextProperty, new Binding("DisplayName"));
            tx.SetBinding(FrameworkElement.ToolTipProperty, new Binding("FullPath"));
            tx.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 0, 0, 0));
            tx.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            tx.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            sp.AppendChild(tx);
            var lk = new FrameworkElementFactory(typeof(TextBlock));
            lk.SetBinding(TextBlock.TextProperty, new Binding("Lock"));
            lk.SetValue(TextBlock.FontFamilyProperty, U.IconFont);
            lk.SetValue(TextBlock.FontSizeProperty, 11.0);
            lk.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 1, 0, 0));
            lk.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            lk.SetResourceReference(TextBlock.ForegroundProperty, "B.Text3");
            sp.AppendChild(lk);
            return new DataTemplate { VisualTree = sp };
        }

        static DataTemplate TextCell(string prop, bool right)
        {
            var tx = new FrameworkElementFactory(typeof(TextBlock));
            tx.SetBinding(TextBlock.TextProperty, new Binding(prop));
            tx.SetValue(TextBlock.TextAlignmentProperty, right ? TextAlignment.Right : TextAlignment.Left);
            tx.SetValue(FrameworkElement.HorizontalAlignmentProperty, right ? HorizontalAlignment.Right : HorizontalAlignment.Left);
            tx.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 0, 4, 0));
            tx.SetResourceReference(TextBlock.ForegroundProperty, "B.Text2");
            return new DataTemplate { VisualTree = tx };
        }

        static T FindParent<T>(DependencyObject d) where T : DependencyObject
        {
            while (d != null && !(d is T)) d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            return d as T;
        }

        IEnumerable<Entry> Selected() => _list.SelectedItems.Cast<Entry>();

        // ================================================================== load / navigate
        async Task Load(string path, bool keepFolder = false)
        {
            if (_busy) return;
            _busy = true;
            Cursor = Cursors.Wait;
            try
            {
                path = Path.GetFullPath(path);
                _status.Text = Loc.T("st.opening");
                var pw = string.Equals(path, _archive, StringComparison.OrdinalIgnoreCase) ? _password : null;
                var opened = await Flows.Open(this, path, pw);
                if (opened == null) { if (_info == null) ShowHome(); else UpdateStatus(); return; }
                _info = opened.Item1;
                _password = opened.Item2;
                _archive = path;
                Settings.Current.AddRecent(path);
                if (!keepFolder || !_info.Entries.Any(e => e.IsFolder && string.Equals(e.Path, _folder, StringComparison.OrdinalIgnoreCase))) _folder = "";
                Title = Path.GetFileName(path) + " – ModRar";
                _home.Visibility = Visibility.Collapsed;
                if (_listCard.Visibility != Visibility.Visible) { _listCard.Visibility = Visibility.Visible; U.Appear(_listCard); }
                _search.Text = "";
                Refill();
                _badges.Text = Badges();
            }
            finally
            {
                _busy = false;
                Cursor = null;
                UpdateButtons();
            }
        }

        void ShowHome()
        {
            _info = null; _archive = null; _password = null; _folder = "";
            Title = "ModRar";
            _listCard.Visibility = Visibility.Collapsed;
            BuildHome();
            _home.Visibility = Visibility.Visible;
            U.Appear((FrameworkElement)_home.Children[0]);
            _badges.Text = "";
            _status.Text = Loc.T("st.ready");
            _crumb.Text = "";
            UpdateButtons();
        }

        string Badges()
        {
            if (_info == null) return "";
            var b = new List<string> { _info.Type.ToUpperInvariant() };
            if (_info.Solid) b.Add(Loc.T("badge.solid"));
            if (_info.AnyEncrypted) b.Add("\U0001F512 " + Loc.T("badge.encrypted"));
            if (_info.Multivolume) b.Add(Loc.T("badge.volumes"));
            if (!_info.CanModify) b.Add(Loc.T("badge.readonly"));
            return string.Join("   ·   ", b);
        }

        void Refill()
        {
            if (_info == null) return;
            var q = _search.Text.Trim();
            IEnumerable<Entry> items = q.Length > 0
                ? _info.Entries.Where(e => e.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                : _info.Children(_folder);
            Func<Entry, object> key;
            switch (_sortKey)
            {
                case "size": key = e => e.Size; break;
                case "packed": key = e => e.Packed; break;
                case "ratio": key = e => e.Size > 0 ? (double)e.Packed / e.Size : 0.0; break;
                case "type": key = e => e.TypeText; break;
                case "modified": key = e => e.Modified ?? DateTime.MinValue; break;
                case "crc": key = e => e.Crc; break;
                default: key = e => e.Name; break;
            }
            var folders = items.Where(e => e.IsFolder);
            var files = items.Where(e => !e.IsFolder);
            var cmp = Comparer<object>.Create((a, b) =>
            {
                if (a is string sa && b is string sb) return string.Compare(sa, sb, StringComparison.CurrentCultureIgnoreCase);
                return Comparer<object>.Default.Compare(a, b);
            });
            var sorted = (_sortDesc ? folders.OrderByDescending(key, cmp) : folders.OrderBy(key, cmp))
                .Concat(_sortDesc ? files.OrderByDescending(key, cmp) : files.OrderBy(key, cmp)).ToList();
            _list.ItemsSource = sorted;
            _crumb.Text = Path.GetFileName(_archive) + (q.Length > 0 ? "   ›   " + Loc.F("st.search", q) : _folder.Length > 0 ? "   ›   " + _folder.Replace("\\", "   ›   ") : "");
            UpdateStatus();
            UpdateButtons();
        }

        void Navigate(string folder)
        {
            _folder = folder;
            _search.Text = "";
            Refill();
            if (_list.Items.Count > 0) { _list.SelectedIndex = 0; _list.ScrollIntoView(_list.Items[0]); }
        }

        void GoUp()
        {
            if (_info == null) return;
            if (_search.Text.Length > 0) { _search.Text = ""; return; }
            if (_folder.Length == 0) return;
            var i = _folder.LastIndexOf('\\');
            var from = _folder;
            Navigate(i < 0 ? "" : _folder.Substring(0, i));
            var back = _list.Items.Cast<Entry>().FirstOrDefault(e => e.Path == from);
            if (back != null) { _list.SelectedItem = back; _list.ScrollIntoView(back); }
        }

        void UpdateStatus()
        {
            if (_info == null) return;
            var sel = Selected().ToList();
            if (sel.Count > 0)
            {
                var all = _info.Expand(sel).Where(e => !e.IsFolder).ToList();
                _status.Text = Loc.F("st.selected", sel.Count, Fmt.Size(all.Sum(e => e.Size)));
            }
            else
            {
                long size = _info.TotalSize, packed = _info.TotalPacked > 0 ? _info.TotalPacked : _info.PhysicalSize;
                var ratio = size > 0 && packed > 0 ? "  ·  " + Loc.F("st.ratio", Math.Round(packed * 100.0 / size)) : "";
                _status.Text = Loc.F("st.summary", _info.FileCount, Fmt.Size(size), Fmt.Size(_info.PhysicalSize > 0 ? _info.PhysicalSize : packed)) + ratio;
            }
        }

        void UpdateButtons()
        {
            bool open = _info != null && !_busy;
            bool mod = open && _info.CanModify;
            _bAdd.IsEnabled = mod;
            _bExtract.IsEnabled = open;
            _bHere.IsEnabled = open;
            _bTest.IsEnabled = open;
            _bInfo.IsEnabled = open;
            _bDelete.IsEnabled = mod && _list.SelectedItems.Count > 0;
            _bUp.IsEnabled = open && (_folder.Length > 0 || _search.Text.Length > 0);
            var ro = open && !mod ? Loc.T("tb.readonly") : null;
            _bAdd.ToolTip = ro ?? Loc.T("tb.addTip");
        }

        // ================================================================== actions
        void OpenDialog()
        {
            var d = new Microsoft.Win32.OpenFileDialog
            {
                Filter = Loc.T("dlg.archives") + "|*.rar;*.zip;*.7z;*.tar;*.gz;*.tgz;*.xz;*.txz;*.bz2;*.tbz2;*.zst;*.lz;*.lzma;*.cab;*.iso;*.wim;*.arj;*.z;*.lzh;*.cpio;*.001;*.zipx;*.jar;*.apk;*.msi|" + Loc.T("dlg.all") + "|*.*"
            };
            if (d.ShowDialog(this) == true) _ = Load(d.FileName);
        }

        void CompressMenu(FrameworkElement anchor)
        {
            var m = new ContextMenu { PlacementTarget = anchor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            m.Items.Add(Mi(Loc.T("cmp.files"), "", () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = Loc.T("dlg.all") + "|*.*", Title = Loc.T("cmp.files") };
                if (d.ShowDialog(this) == true) _ = CompressItems(d.FileNames.ToList());
            }));
            m.Items.Add(Mi(Loc.T("cmp.folder"), "", () =>
            {
                var f = Native.PickFolder(this, Loc.T("cmp.folder"), null);
                if (f != null) _ = CompressItems(new List<string> { f });
            }));
            m.IsOpen = true;
        }

        async Task CompressItems(List<string> items)
        {
            var archive = await Flows.Compress(this, items);
            if (archive != null && File.Exists(archive)) await Load(archive);
            else if (archive != null && File.Exists(archive + ".001")) Native.ShowInExplorer(archive + ".001");
        }

        void AddDialog()
        {
            if (_info == null || !_info.CanModify) return;
            var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = Loc.T("dlg.all") + "|*.*", Title = Loc.T("tb.addTip") };
            if (d.ShowDialog(this) == true) _ = AddItems(d.FileNames.ToList());
        }

        async Task AddItems(List<string> items)
        {
            if (_info == null || !_info.CanModify || items.Count == 0) return;
            var size = await Flows.SizeOf(items);
            var r = await Ops.WithProgress(this, Loc.T("op.adding"), Path.GetFileName(_archive), size,
                (job, prog) => SevenZip.Add(_archive, items, _folder, _password, _info.HeadersEncrypted, prog, job));
            if (!r.Ok && !r.Cancelled) Ops.ShowError(this, Loc.T("op.addFailed"), r);
            await Load(_archive, true);
        }

        async Task ExtractTo(bool selectionOnly)
        {
            if (_info == null) return;
            var sel = Selected().ToList();
            if (await Flows.Extract(this, _archive, "to", _info, _password, selectionOnly || sel.Count > 0 && sel.Count < _list.Items.Count ? sel : null))
                _status.Text = Loc.T("st.extracted");
        }

        async Task ExtractHere()
        {
            if (_info == null) return;
            if (await Flows.Extract(this, _archive, "here", _info, _password)) _status.Text = Loc.T("st.extracted");
        }

        async Task ExtractSelectedNextToArchive()
        {
            var sel = Selected().ToList();
            if (_info == null || sel.Count == 0) return;
            if (await Flows.Extract(this, _archive, "here", _info, _password, sel)) _status.Text = Loc.T("st.extracted");
        }

        Task TestArchive() => _info == null ? Task.CompletedTask : Flows.Test(this, _archive, _password);

        async Task DeleteSelected()
        {
            if (_info == null || !_info.CanModify) return;
            var sel = Selected().ToList();
            if (sel.Count == 0) return;
            var r = MessageDlg.Show(this, Loc.F("del.title", sel.Count), Loc.T("del.sub"), MessageDlg.Kind.Warning, new[] { Loc.T("btn.cancel"), Loc.T("tb.delete") }, 0);
            if (r != 1) return;
            var paths = _info.Expand(sel).Where(e => !e.Implicit).Select(e => e.Path).ToList();
            var res = await Ops.WithProgress(this, Loc.T("op.deleting"), Path.GetFileName(_archive), 0,
                (job, prog) => SevenZip.Delete(_archive, paths, _password, prog, job));
            if (!res.Ok && !res.Cancelled) Ops.ShowError(this, Loc.T("op.deleteFailed"), res);
            await Load(_archive, true);
        }

        async Task RenameSelected()
        {
            if (_info == null || !_info.CanModify) return;
            var e = Selected().FirstOrDefault();
            if (e == null || e.Implicit) return;
            var name = InputDlg.Ask(this, Loc.T("ren.title"), Loc.T("ren.sub"), e.Name);
            if (string.IsNullOrWhiteSpace(name) || name == e.Name || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return;
            var i = e.Path.LastIndexOf('\\');
            var to = (i < 0 ? "" : e.Path.Substring(0, i + 1)) + name.Trim();
            var r = await SevenZip.Rename(_archive, e.Path, to, _password);
            if (!r.Ok) Ops.ShowError(this, Loc.T("ren.failed"), r);
            await Load(_archive, true);
        }

        async Task OpenSelected()
        {
            var e = Selected().FirstOrDefault();
            if (e == null) return;
            if (e.IsFolder) { Navigate(e.Path); return; }
            // extract that one file to a temp folder and open it with its program
            var dir = Path.Combine(AppInfo.TempDir, "open-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);
            var pw = _password;
            if (e.Encrypted && string.IsNullOrEmpty(pw)) { pw = PasswordDlg.Ask(this, _archive); if (pw == null) return; _password = pw; }
            var r = await Ops.WithProgress(this, Loc.T("op.opening"), e.Name, e.Size,
                (job, prog) => SevenZip.Extract(_archive, dir, pw, "a", new[] { e.Path }, prog, job, flat: true));
            if (r.WrongPassword) { _password = null; MessageDlg.Show(this, Loc.T("pw.wrong"), null, MessageDlg.Kind.Error); return; }
            if (!r.Ok) { if (!r.Cancelled) Ops.ShowError(this, Loc.T("op.extractFailed"), r); return; }
            var file = Path.Combine(dir, e.Name);
            if (!File.Exists(file)) return;
            if (Fmt.IsArchive(file)) { new MainWindow(file).Show(); return; }
            Native.OpenFile(file);
        }

        void ShowInfo()
        {
            if (_info == null) return;
            var w = new GlassWindow { Title = Loc.T("info.title") + " – ModRar", Width = 460, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
            var s = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
            var head = U.HStack(U.Logo(40), U.Stack(U.Txt(Path.GetFileName(_archive), 16, FontWeights.SemiBold), U.Txt(Path.GetDirectoryName(_archive), 12, null, "B.Text3")));
            ((FrameworkElement)head.Children[1]).Margin = new Thickness(12, 0, 0, 0);
            s.Children.Add(head);
            var g = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            void Kv(string k, string v) { if (!string.IsNullOrEmpty(v)) g.Children.Add(U.Row(k, U.Txt(v, 13.5, FontWeights.SemiBold, "B.Text", true), 160)); }
            Kv(Loc.T("info.type"), _info.Type);
            Kv(Loc.T("info.archiveSize"), Fmt.Size(_info.PhysicalSize > 0 ? _info.PhysicalSize : new FileInfo(_archive).Length));
            Kv(Loc.T("info.files"), _info.FileCount.ToString("N0"));
            Kv(Loc.T("info.folders"), _info.Entries.Count(e => e.IsFolder).ToString("N0"));
            Kv(Loc.T("info.unpacked"), Fmt.Size(_info.TotalSize));
            if (_info.TotalSize > 0) Kv(Loc.T("info.ratio"), Math.Round((_info.PhysicalSize > 0 ? _info.PhysicalSize : _info.TotalPacked) * 100.0 / _info.TotalSize) + "%");
            Kv(Loc.T("info.solid"), _info.Solid ? Loc.T("btn.yes") : Loc.T("btn.no"));
            Kv(Loc.T("info.encrypted"), _info.HeadersEncrypted ? Loc.T("info.encNames") : _info.AnyEncrypted ? Loc.T("info.encFiles") : Loc.T("btn.no"));
            Kv(Loc.T("info.volumes"), _info.Multivolume ? Loc.T("btn.yes") : Loc.T("btn.no"));
            var methods = string.Join(", ", _info.Entries.Select(e => e.Method).Where(m => m.Length > 0).Distinct().Take(4));
            Kv(Loc.T("info.method"), methods);
            Kv(Loc.T("info.comment"), _info.Comment);
            s.Children.Add(U.Card(g, 14, 14));
            var ok = U.Btn(Loc.T("btn.ok"), () => w.Close(), true);
            ok.IsDefault = true; ok.IsCancel = true;
            s.Children.Add(U.Buttons(ok));
            w.Body = s;
            w.ShowDialog();
        }

        // ================================================================== keyboard
        void OnKey(object sender, KeyEventArgs e)
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (_search.IsKeyboardFocused && e.Key != Key.Escape && e.Key != Key.Enter && !(ctrl && e.Key == Key.F)) return;
            switch (e.Key)
            {
                case Key.O when ctrl: OpenDialog(); break;
                case Key.N when ctrl: CompressMenu(_bAdd); break;
                case Key.E when ctrl: _ = ExtractTo(false); break;
                case Key.F when ctrl: _search.Focus(); _search.SelectAll(); break;
                case Key.F5: if (_archive != null) _ = Load(_archive, true); break;
                case Key.F2: _ = RenameSelected(); break;
                case Key.Delete: _ = DeleteSelected(); break;
                case Key.Back: GoUp(); break;
                case Key.Enter:
                    if (_search.IsKeyboardFocused) { _list.Focus(); if (_list.Items.Count > 0) _list.SelectedIndex = 0; }
                    else _ = OpenSelected();
                    break;
                case Key.Escape:
                    if (_search.Text.Length > 0) _search.Text = "";
                    else return;
                    break;
                default: return;
            }
            e.Handled = true;
        }

        // ================================================================== drag & drop
        static List<string> DroppedFiles(DragEventArgs e)
            => e.Data.GetDataPresent(DataFormats.FileDrop) ? ((string[])e.Data.GetData(DataFormats.FileDrop)).ToList() : null;

        void OnDragOver(object sender, DragEventArgs e)
        {
            var files = DroppedFiles(e);
            if (files == null || _dragOut || _busy) { e.Effects = DragDropEffects.None; e.Handled = true; return; }
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
            if (_info != null && _info.CanModify) _dropText.Text = Loc.F("drop.add", Path.GetFileName(_archive));
            else if (files.Count == 1 && Fmt.IsArchive(files[0]) && File.Exists(files[0])) _dropText.Text = Loc.T("drop.open");
            else _dropText.Text = Loc.T("drop.compress");
            _drop.Visibility = Visibility.Visible;
        }

        void OnDrop(object sender, DragEventArgs e)
        {
            _drop.Visibility = Visibility.Collapsed;
            var files = DroppedFiles(e);
            if (files == null || _dragOut || _busy) return;
            if (_info != null && _info.CanModify) _ = AddItems(files);
            else if (files.Count == 1 && Fmt.IsArchive(files[0]) && File.Exists(files[0])) _ = Load(files[0]);
            else _ = CompressItems(files);
        }

        async void OnListMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragOut || _busy || _info == null) return;
            var p = e.GetPosition(null);
            if (Math.Abs(p.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance * 2 && Math.Abs(p.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance * 2) return;
            if (!(e.OriginalSource is DependencyObject d) || FindParent<ListViewItem>(d) == null) return;
            var sel = Selected().ToList();
            if (sel.Count == 0) return;
            _dragOut = true;
            try
            {
                // drag files out to Explorer: extract the selection to a temp folder first
                var dir = Path.Combine(AppInfo.TempDir, "drag-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                Directory.CreateDirectory(dir);
                var exp = _info.Expand(sel).ToList();
                var paths = exp.Where(x => !x.Implicit).Select(x => x.Path).ToList();
                var total = exp.Where(x => !x.IsFolder).Sum(x => x.Size);
                OpResult r;
                if (total > 32L * 1024 * 1024)
                    r = await Ops.WithProgress(this, Loc.T("op.preparing"), Path.GetFileName(_archive), total, (job, prog) => SevenZip.Extract(_archive, dir, _password, "a", paths, prog, job));
                else
                {
                    Cursor = Cursors.Wait;
                    r = await SevenZip.Extract(_archive, dir, _password, "a", paths, null, null);
                    Cursor = null;
                }
                if (!r.Ok) { if (r.WrongPassword) MessageDlg.Show(this, Loc.T("pw.wrong"), null, MessageDlg.Kind.Error); return; }
                var src = _folder.Length > 0 && _search.Text.Length == 0 ? Path.Combine(dir, _folder) : dir;
                var drops = sel.Select(x => _search.Text.Length > 0 ? Path.Combine(dir, x.Path) : Path.Combine(src, x.Name)).Where(x => File.Exists(x) || Directory.Exists(x)).ToArray();
                if (drops.Length == 0 || Mouse.LeftButton != MouseButtonState.Pressed) return;
                DragDrop.DoDragDrop(_list, new DataObject(DataFormats.FileDrop, drops), DragDropEffects.Copy | DragDropEffects.Move);
            }
            catch { }
            finally { _dragOut = false; Cursor = null; }
        }
    }
}
