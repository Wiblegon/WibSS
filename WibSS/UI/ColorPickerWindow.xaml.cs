using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static WibSS.Services.LangService;

namespace WibSS.UI
{
    /// <summary>
    /// Modern renk seçici: doygunluk/parlaklık alanı + renk tonu çubuğu + hex girişi.
    /// </summary>
    public partial class ColorPickerWindow : Window
    {
        private double _h;      // 0-360
        private double _s = 1;  // 0-1
        private double _v = 1;  // 0-1
        private bool _dragSv, _dragHue, _updatingHex;

        public Color SelectedColor { get; private set; }

        public ColorPickerWindow(Color initial, string title)
        {
            InitializeComponent();
            TbTitle.Text = title;
            BtnOk.Content = L("dlg_ok");
            BtnCancel.Content = L("dlg_cancel");

            OldSwatch.Background = new SolidColorBrush(initial);
            (_h, _s, _v) = RgbToHsv(initial);
            Loaded += (_, _) => UpdateUi();
        }

        /// <summary>Seçiciyi açar; iptal edilirse null döner.</summary>
        public static Color? Pick(Window owner, Color initial, string title)
        {
            var w = new ColorPickerWindow(initial, title) { Owner = owner };
            return w.ShowDialog() == true ? w.SelectedColor : null;
        }

        // ---------- Doygunluk / parlaklık ----------

        private void Sv_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _dragSv = true;
            SvArea.CaptureMouse();
            SvUpdate(e.GetPosition(SvArea));
        }

        private void Sv_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (_dragSv) SvUpdate(e.GetPosition(SvArea));
        }

        private void Sv_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _dragSv = false;
            SvArea.ReleaseMouseCapture();
        }

        private void SvUpdate(Point p)
        {
            double w = Math.Max(1, SvArea.ActualWidth);
            double h = Math.Max(1, SvArea.ActualHeight);
            _s = Math.Clamp(p.X / w, 0, 1);
            _v = 1 - Math.Clamp(p.Y / h, 0, 1);
            UpdateUi();
        }

        // ---------- Renk tonu ----------

        private void Hue_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _dragHue = true;
            HueArea.CaptureMouse();
            HueUpdate(e.GetPosition(HueArea));
        }

        private void Hue_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (_dragHue) HueUpdate(e.GetPosition(HueArea));
        }

        private void Hue_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _dragHue = false;
            HueArea.ReleaseMouseCapture();
        }

        private void HueUpdate(Point p)
        {
            double w = Math.Max(1, HueArea.ActualWidth);
            _h = Math.Clamp(p.X / w, 0, 1) * 360.0;
            UpdateUi();
        }

        // ---------- Görünüm güncelleme ----------

        private void UpdateUi()
        {
            var color = HsvToRgb(_h, _s, _v);

            HueLayer.Fill = new SolidColorBrush(HsvToRgb(_h, 1, 1));
            NewSwatch.Background = new SolidColorBrush(color);

            double w = Math.Max(1, SvArea.ActualWidth);
            double h = Math.Max(1, SvArea.ActualHeight);
            Canvas.SetLeft(SvThumb, _s * w - SvThumb.Width / 2);
            Canvas.SetTop(SvThumb, (1 - _v) * h - SvThumb.Height / 2);

            double hw = Math.Max(1, HueArea.ActualWidth);
            Canvas.SetLeft(HueThumb, Math.Clamp(_h / 360.0 * hw - HueThumb.Width / 2,
                0, hw - HueThumb.Width));

            _updatingHex = true;
            HexBox.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
            _updatingHex = false;
        }

        // ---------- Hex girişi ----------

        private void HexBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Enter) CommitHex();
        }

        private void HexBox_LostFocus(object sender, RoutedEventArgs e) => CommitHex();

        private void CommitHex()
        {
            if (_updatingHex) return;
            var t = HexBox.Text.Trim();
            if (!t.StartsWith("#")) t = "#" + t;
            try
            {
                var c = (Color)ColorConverter.ConvertFromString(t);
                (_h, _s, _v) = RgbToHsv(Color.FromRgb(c.R, c.G, c.B));
                UpdateUi();
            }
            catch
            {
                UpdateUi(); // geçersiz girişte mevcut rengi geri yaz
            }
        }

        // ---------- Sonuç ----------

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            SelectedColor = HsvToRgb(_h, _s, _v);
            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

        // ---------- HSV dönüşümleri ----------

        private static (double H, double S, double V) RgbToHsv(Color c)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double d = max - min;

            double h = 0;
            if (d > 0)
            {
                if (max == r) h = 60 * (((g - b) / d) % 6);
                else if (max == g) h = 60 * ((b - r) / d + 2);
                else h = 60 * ((r - g) / d + 4);
            }
            if (h < 0) h += 360;

            double s = max <= 0 ? 0 : d / max;
            return (h, s, max);
        }

        private static Color HsvToRgb(double h, double s, double v)
        {
            double c = v * s;
            double x = c * (1 - Math.Abs(h / 60.0 % 2 - 1));
            double m = v - c;

            (double r, double g, double b) = h switch
            {
                < 60 => (c, x, 0.0),
                < 120 => (x, c, 0.0),
                < 180 => (0.0, c, x),
                < 240 => (0.0, x, c),
                < 300 => (x, 0.0, c),
                _ => (c, 0.0, x)
            };

            return Color.FromRgb(
                (byte)Math.Round((r + m) * 255),
                (byte)Math.Round((g + m) * 255),
                (byte)Math.Round((b + m) * 255));
        }
    }
}
