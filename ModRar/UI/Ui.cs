using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ModRar.Core;

namespace ModRar.UI
{
    /// <summary>
    /// Base for every ModRar window: the normal Windows title bar and caption buttons (dark or light),
    /// acrylic glass behind the window on Windows 11, a soft "liquid" colour glow, theme switching.
    /// </summary>
    public class GlassWindow : Window
    {
        readonly Grid _root = new Grid();
        readonly ContentControl _body = new ContentControl { Focusable = false };

        public GlassWindow()
        {
            SetResourceReference(BackgroundProperty, "B.Window");
            SetResourceReference(ForegroundProperty, "B.Text");
            FontFamily = (FontFamily)Application.Current.Resources["UiFont"];
            FontSize = 13.5;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            try { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/" + U.AssemblyName + ";component/Assets/ModRar.png")); } catch { }

            // liquid glow: two big soft colour blobs behind everything (cheap gradients, no blur effects)
            _root.Children.Add(Blob(Color.FromRgb(0xA2, 0x4B, 0xFF), HorizontalAlignment.Left, VerticalAlignment.Top, -220, -260));
            _root.Children.Add(Blob(Color.FromRgb(0x1F, 0x8C, 0xFF), HorizontalAlignment.Right, VerticalAlignment.Bottom, -260, -240));
            _root.Children.Add(_body);
            Content = _root;

            SourceInitialized += (s, e) => Native.StyleWindow(this, Theme.IsDark);
            Action restyle = () => Dispatcher.BeginInvoke(new Action(() => Native.StyleWindow(this, Theme.IsDark)));
            Theme.Changed += restyle;
            Closed += (s, e) => Theme.Changed -= restyle;
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape && IsDialog) { DialogResult = false; } };
        }

        protected bool IsDialog { get; set; }

        public UIElement Body { get => (UIElement)_body.Content; set => _body.Content = value; }

        static Ellipse Blob(Color c, HorizontalAlignment h, VerticalAlignment v, double mx, double my)
        {
            var b = new RadialGradientBrush();
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0x55, c.R, c.G, c.B), 0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, c.R, c.G, c.B), 1));
            b.Freeze();
            return new Ellipse
            {
                Width = 620, Height = 620, Fill = b, IsHitTestVisible = false, HorizontalAlignment = h, VerticalAlignment = v,
                Margin = new Thickness(h == HorizontalAlignment.Left ? mx : 0, v == VerticalAlignment.Top ? my : 0, h == HorizontalAlignment.Right ? mx : 0, v == VerticalAlignment.Bottom ? my : 0),
                Opacity = 0.55
            };
        }
    }

    /// <summary>Small factory helpers so windows can be built in a few lines.</summary>
    public static class U
    {
        public static string AssemblyName => typeof(U).Assembly.GetName().Name;
        public static FontFamily IconFont => (FontFamily)Application.Current.Resources["IconFont"];

        public static TextBlock Txt(string text, double size = 13.5, FontWeight? weight = null, string brush = "B.Text", bool wrap = false)
        {
            var t = new TextBlock { Text = text, FontSize = size, FontWeight = weight ?? FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            if (wrap) t.TextWrapping = TextWrapping.Wrap;
            else t.TextTrimming = TextTrimming.CharacterEllipsis;
            return t;
        }

        public static TextBlock Icon(string glyph, double size = 16, string brush = "B.Text")
        {
            var t = new TextBlock { Text = glyph, FontFamily = IconFont, FontSize = size, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return t;
        }

        public static Button Btn(string text, Action click, bool accent = false, string glyph = null, string tip = null)
        {
            var b = new Button { Style = (Style)Application.Current.Resources[accent ? "Btn.Accent" : "Btn.Glass"] };
            if (glyph == null) b.Content = text;
            else
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                var ic = new TextBlock { Text = glyph, FontFamily = IconFont, FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, text.Length > 0 ? 8 : 0, 0) };
                ic.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = b });
                sp.Children.Add(ic);
                if (text.Length > 0) sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
                b.Content = sp;
            }
            if (tip != null) b.ToolTip = tip;
            b.Click += (s, e) => click?.Invoke();
            return b;
        }

        /// <summary>Toolbar button: icon over a small label.</summary>
        public static Button Tool(string glyph, string text, Action click, string tip = null, string color = "B.Text")
        {
            var sp = new StackPanel { MinWidth = 58 };
            sp.Children.Add(Icon(glyph, 19, color));
            var t = Txt(text, 11.5, null, "B.Text2");
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(t);
            var b = new Button { Style = (Style)Application.Current.Resources["Btn.Tool"], Content = sp, ToolTip = tip ?? text };
            b.Click += (s, e) => click?.Invoke();
            return b;
        }

        /// <summary>Frosted glass card with a light top edge.</summary>
        public static Border Card(UIElement child, double padding = 18, double radius = 16)
        {
            var inner = new Border { CornerRadius = new CornerRadius(radius), Padding = new Thickness(padding), Child = child };
            inner.SetResourceReference(Border.BackgroundProperty, "B.Panel");
            var g = new Grid();
            g.Children.Add(inner);
            var hl = new Border { CornerRadius = new CornerRadius(radius), BorderThickness = new Thickness(1), IsHitTestVisible = false };
            hl.SetResourceReference(Border.BorderBrushProperty, "B.PanelBorder");
            g.Children.Add(hl);
            var shine = new Border { CornerRadius = new CornerRadius(radius), IsHitTestVisible = false, Opacity = 0.45 };
            shine.SetResourceReference(Border.BackgroundProperty, "B.GlassHighlight");
            g.Children.Insert(1, shine);
            return new Border { Child = g };
        }

        public static ComboBox Combo<T>(IList<KeyValuePair<T, string>> items, T selected, Action<T> changed, double width = double.NaN)
        {
            var c = new ComboBox { Width = width };
            int sel = 0;
            for (int i = 0; i < items.Count; i++)
            {
                c.Items.Add(new ComboBoxItem { Content = items[i].Value, Tag = items[i].Key });
                if (EqualityComparer<T>.Default.Equals(items[i].Key, selected)) sel = i;
            }
            c.SelectedIndex = items.Count > 0 ? sel : -1;
            c.SelectionChanged += (s, e) =>
            {
                if (c.SelectedItem is ComboBoxItem it && it.Tag is T v) changed?.Invoke(v);
            };
            return c;
        }

        public static KeyValuePair<T, string> KV<T>(T k, string v) => new KeyValuePair<T, string>(k, v);

        public static CheckBox Check(string text, bool value, Action<bool> changed = null)
        {
            var c = new CheckBox { Content = text, IsChecked = value, Margin = new Thickness(0, 6, 0, 6) };
            c.Checked += (s, e) => changed?.Invoke(true);
            c.Unchecked += (s, e) => changed?.Invoke(false);
            return c;
        }

        /// <summary>Label on the left, control on the right.</summary>
        public static Grid Row(string label, UIElement control, double labelWidth = 150)
        {
            var g = new Grid { Margin = new Thickness(0, 6, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelWidth) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var t = Txt(label, 13.5, null, "B.Text2");
            g.Children.Add(t);
            Grid.SetColumn(control, 1);
            g.Children.Add(control);
            return g;
        }

        public static StackPanel Stack(params UIElement[] items)
        {
            var s = new StackPanel();
            foreach (var i in items) if (i != null) s.Children.Add(i);
            return s;
        }

        public static StackPanel HStack(params UIElement[] items)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var i in items) if (i != null) s.Children.Add(i);
            return s;
        }

        public static TextBlock Section(string text)
        {
            var t = Txt(text.ToUpper(), 11.5, FontWeights.SemiBold, "B.Text3");
            t.Margin = new Thickness(2, 14, 0, 8);
            return t;
        }

        public static Image Logo(double size)
        {
            var img = new Image { Width = size, Height = size };
            try { img.Source = new BitmapImage(new Uri("pack://application:,,,/" + AssemblyName + ";component/Assets/ModRar.png")); } catch { }
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            return img;
        }

        /// <summary>Button row aligned right, accent (default) button last.</summary>
        public static StackPanel Buttons(params Button[] buttons)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            for (int i = 0; i < buttons.Length; i++)
            {
                if (i > 0) buttons[i].Margin = new Thickness(10, 0, 0, 0);
                buttons[i].MinWidth = 104;
                s.Children.Add(buttons[i]);
            }
            return s;
        }

        /// <summary>Gentle fade + rise when a page appears.</summary>
        public static void Appear(FrameworkElement el, int delayMs = 0)
        {
            var tt = new TranslateTransform(0, 10);
            el.RenderTransform = tt;
            el.Opacity = 0;
            var d = TimeSpan.FromMilliseconds(delayMs);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { BeginTime = d, EasingFunction = ease });
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(320)) { BeginTime = d, EasingFunction = ease });
        }

        /// <summary>Progress bar: rounded track with the logo gradient.</summary>
        public sealed class Bar : Grid
        {
            readonly Border _fill;
            readonly ScaleTransform _scale = new ScaleTransform(0, 1);
            double _value;

            public Bar(double height = 8)
            {
                Height = height;
                var track = new Border { CornerRadius = new CornerRadius(height / 2) };
                track.SetResourceReference(Border.BackgroundProperty, "B.Control");
                Children.Add(track);
                _fill = new Border { CornerRadius = new CornerRadius(height / 2), RenderTransform = _scale, RenderTransformOrigin = new Point(0, 0.5) };
                _fill.SetResourceReference(Border.BackgroundProperty, "B.AccentGrad");
                Children.Add(_fill);
            }

            /// <summary>0..1</summary>
            public double Value
            {
                get => _value;
                set
                {
                    var v = Math.Max(0, Math.Min(1, value));
                    _scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(v, TimeSpan.FromMilliseconds(180)) { EasingFunction = new QuadraticEase() });
                    _value = v;
                }
            }

            /// <summary>Endless shimmer while the length of a job is unknown.</summary>
            public void Indeterminate(bool on)
            {
                if (on)
                {
                    _scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.15, 1, TimeSpan.FromMilliseconds(900)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() });
                }
                else _scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            }
        }
    }
}
