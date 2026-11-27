using System;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace ModRar.Core
{
    /// <summary>Dark / light palettes taken from the logo (black glass, purple → blue).</summary>
    public static class Theme
    {
        public static bool IsDark { get; private set; } = true;
        public static event Action Changed;

        /// <summary>"system" | "dark" | "light"</summary>
        public static bool ResolveDark(string mode)
        {
            if (mode == "dark") return true;
            if (mode == "light") return false;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var v = k?.GetValue("AppsUseLightTheme");
                    if (v is int i) return i == 0;
                }
            }
            catch { }
            return true;
        }

        static SolidColorBrush S(uint argb)
        {
            var b = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
            b.Freeze();
            return b;
        }

        public static void Apply(string mode)
        {
            IsDark = ResolveDark(mode);
            var r = Application.Current.Resources;
            bool glass = Native.HasBackdrop;
            if (IsDark)
            {
                r["B.Window"] = S(glass ? 0xC0050409u : 0xFF07060Cu);
                r["B.Panel"] = S(0x12FFFFFF);
                r["B.PanelBorder"] = S(0x22FFFFFF);
                r["B.Control"] = S(0x10FFFFFF);
                r["B.ControlHover"] = S(0x1CFFFFFF);
                r["B.ControlBorder"] = S(0x24FFFFFF);
                r["B.Text"] = S(0xFFF4F2FA);
                r["B.Text2"] = S(0xFFA9A4BC);
                r["B.Text3"] = S(0xFF6E6982);
                r["B.Accent"] = S(0xFF8B5CFF);
                r["B.Hover"] = S(0x12FFFFFF);
                r["B.Selected"] = S(0x408B5CFF);
                r["B.SelectedBorder"] = S(0x808B5CFF);
                r["B.Sep"] = S(0x18FFFFFF);
                r["B.Popup"] = S(0xFA14121C);
                r["B.Danger"] = S(0xFFFF5A6E);
                r["B.Ok"] = S(0xFF3DDC97);
            }
            else
            {
                r["B.Window"] = S(glass ? 0xB8F6F4FB : 0xFFF4F2F9);
                r["B.Panel"] = S(0x9AFFFFFF);
                r["B.PanelBorder"] = S(0x26281A55);
                r["B.Control"] = S(0xB0FFFFFF);
                r["B.ControlHover"] = S(0xF0FFFFFF);
                r["B.ControlBorder"] = S(0x2A281A55);
                r["B.Text"] = S(0xFF15121F);
                r["B.Text2"] = S(0xFF5D5872);
                r["B.Text3"] = S(0xFF908AA5);
                r["B.Accent"] = S(0xFF6C3DF4);
                r["B.Hover"] = S(0x0F281A55);
                r["B.Selected"] = S(0x2E6C3DF4);
                r["B.SelectedBorder"] = S(0x806C3DF4);
                r["B.Sep"] = S(0x1A281A55);
                r["B.Popup"] = S(0xFCFCFBFF);
                r["B.Danger"] = S(0xFFE0344B);
                r["B.Ok"] = S(0xFF15A86B);
            }
            var hl = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            if (IsDark)
            {
                hl.GradientStops.Add(new GradientStop(Color.FromArgb(0x30, 255, 255, 255), 0));
                hl.GradientStops.Add(new GradientStop(Color.FromArgb(0x08, 255, 255, 255), 0.45));
                hl.GradientStops.Add(new GradientStop(Color.FromArgb(0x03, 255, 255, 255), 1));
            }
            else
            {
                hl.GradientStops.Add(new GradientStop(Color.FromArgb(0xC0, 255, 255, 255), 0));
                hl.GradientStops.Add(new GradientStop(Color.FromArgb(0x30, 255, 255, 255), 0.5));
                hl.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 255, 255, 255), 1));
            }
            hl.Freeze();
            r["B.GlassHighlight"] = hl;
            try { Changed?.Invoke(); } catch { }
        }

        public static Brush Get(string key) => (Brush)Application.Current.Resources[key];
    }
}
