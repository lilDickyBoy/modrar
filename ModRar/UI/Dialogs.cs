using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ModRar.Core;

namespace ModRar.UI
{
    /// <summary>Themed replacement for MessageBox. Returns the index of the clicked button (-1 = closed).</summary>
    public sealed class MessageDlg : GlassWindow
    {
        int _result = -1;

        public enum Kind { Info, Ok, Warning, Error, Question }

        MessageDlg(string title, string text, Kind kind, string[] buttons, int accent)
        {
            IsDialog = true;
            Title = "ModRar";
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            MinWidth = 380; MaxWidth = 560;

            string glyph = kind == Kind.Ok ? "" : kind == Kind.Warning ? "" : kind == Kind.Error ? "" : kind == Kind.Question ? "" : "";
            string color = kind == Kind.Ok ? "B.Ok" : kind == Kind.Error ? "B.Danger" : kind == Kind.Warning ? "B.Danger" : "B.Accent";

            var g = new Grid { Margin = new Thickness(24, 22, 24, 20) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var ic = U.Icon(glyph, 30, color);
            ic.VerticalAlignment = VerticalAlignment.Top;
            ic.Margin = new Thickness(0, 2, 18, 0);
            g.Children.Add(ic);
            var s = new StackPanel();
            s.Children.Add(U.Txt(title, 16.5, FontWeights.SemiBold, "B.Text", true));
            if (!string.IsNullOrEmpty(text))
            {
                var tb = U.Txt(text, 13.5, null, "B.Text2", true);
                tb.Margin = new Thickness(0, 8, 0, 0);
                tb.MaxWidth = 440;
                s.Children.Add(tb);
            }
            var btns = buttons.Select((b, i) =>
            {
                int idx = i;
                var bt = U.Btn(b, () => { _result = idx; DialogResult = true; }, i == accent);
                if (i == accent) bt.IsDefault = true;
                return bt;
            }).ToArray();
            s.Children.Add(U.Buttons(btns));
            Grid.SetColumn(s, 1);
            g.Children.Add(s);
            Body = g;
        }

        public static int Show(Window owner, string title, string text, Kind kind = Kind.Info, string[] buttons = null, int accent = -1)
        {
            buttons = buttons ?? new[] { Loc.T("btn.ok") };
            if (accent < 0) accent = buttons.Length - 1;
            var d = new MessageDlg(title, text, kind, buttons, accent);
            Place(d, owner);
            d.ShowDialog();
            return d._result;
        }

        public static void Place(Window d, Window owner)
        {
            if (owner != null && owner.IsVisible) { d.Owner = owner; d.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            else { d.WindowStartupLocation = WindowStartupLocation.CenterScreen; d.Topmost = true; }
        }
    }

    /// <summary>Asks for an archive password.</summary>
    public sealed class PasswordDlg : GlassWindow
    {
        readonly PasswordBox _pw = new PasswordBox();
        readonly TextBox _plain = new TextBox { Visibility = Visibility.Collapsed };

        PasswordDlg(string archiveName, bool wrong)
        {
            IsDialog = true;
            Title = "ModRar";
            Width = 440; SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;

            var s = new StackPanel { Margin = new Thickness(24, 22, 24, 20) };
            var head = U.HStack(U.Icon("", 24, "B.Accent"), U.Txt(Loc.T("pw.title"), 16.5, FontWeights.SemiBold));
            ((FrameworkElement)head.Children[1]).Margin = new Thickness(12, 0, 0, 0);
            s.Children.Add(head);
            var sub = U.Txt(wrong ? Loc.T("pw.wrong") : Loc.F("pw.sub", archiveName), 13.5, null, wrong ? "B.Danger" : "B.Text2", true);
            sub.Margin = new Thickness(0, 10, 0, 14);
            s.Children.Add(sub);

            var field = new Grid();
            field.Children.Add(_pw);
            field.Children.Add(_plain);
            var eye = new Button { Style = (Style)Application.Current.Resources["Btn.Tool"], Content = U.Icon("", 14, "B.Text2"), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 3, 0), Padding = new Thickness(8, 4, 8, 4), ToolTip = Loc.T("pw.show") };
            eye.Click += (o, e) =>
            {
                if (_plain.Visibility == Visibility.Collapsed) { _plain.Text = _pw.Password; _plain.Visibility = Visibility.Visible; _pw.Visibility = Visibility.Collapsed; _plain.Focus(); _plain.CaretIndex = _plain.Text.Length; }
                else { _pw.Password = _plain.Text; _pw.Visibility = Visibility.Visible; _plain.Visibility = Visibility.Collapsed; _pw.Focus(); }
            };
            field.Children.Add(eye);
            _pw.Padding = new Thickness(10, 7, 40, 7);
            _plain.Padding = new Thickness(10, 7, 40, 7);
            s.Children.Add(field);

            var ok = U.Btn(Loc.T("btn.ok"), () => DialogResult = true, true);
            ok.IsDefault = true;
            s.Children.Add(U.Buttons(U.Btn(Loc.T("btn.cancel"), () => DialogResult = false), ok));
            Body = s;
            Loaded += (o, e) => _pw.Focus();
        }

        string Value => _plain.Visibility == Visibility.Visible ? _plain.Text : _pw.Password;

        /// <summary>null = cancelled.</summary>
        public static string Ask(Window owner, string archive, bool wrong = false)
        {
            var d = new PasswordDlg(System.IO.Path.GetFileName(archive), wrong);
            MessageDlg.Place(d, owner);
            return d.ShowDialog() == true ? d.Value : null;
        }
    }

    /// <summary>One line of text (rename).</summary>
    public sealed class InputDlg : GlassWindow
    {
        readonly TextBox _box = new TextBox();

        InputDlg(string title, string label, string value)
        {
            IsDialog = true;
            Title = "ModRar";
            Width = 460; SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            var s = new StackPanel { Margin = new Thickness(24, 22, 24, 20) };
            s.Children.Add(U.Txt(title, 16.5, FontWeights.SemiBold));
            var l = U.Txt(label, 13.5, null, "B.Text2", true);
            l.Margin = new Thickness(0, 8, 0, 12);
            s.Children.Add(l);
            _box.Text = value;
            s.Children.Add(_box);
            var ok = U.Btn(Loc.T("btn.ok"), () => DialogResult = true, true);
            ok.IsDefault = true;
            s.Children.Add(U.Buttons(U.Btn(Loc.T("btn.cancel"), () => DialogResult = false), ok));
            Body = s;
            Loaded += (o, e) =>
            {
                _box.Focus();
                var dot = value.LastIndexOf('.');
                _box.Select(0, dot > 0 ? dot : value.Length);
            };
        }

        public static string Ask(Window owner, string title, string label, string value)
        {
            var d = new InputDlg(title, label, value);
            MessageDlg.Place(d, owner);
            return d.ShowDialog() == true ? d._box.Text : null;
        }
    }
}
