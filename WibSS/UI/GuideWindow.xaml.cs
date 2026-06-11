using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WibSS.Services;
using static WibSS.Services.LangService;

namespace WibSS.UI
{
    public partial class GuideWindow : Window
    {
        public GuideWindow()
        {
            InitializeComponent();
            ApplyTexts();
        }

        public void ApplyTexts()
        {
            var s = SettingsService.Current;
            Title = "Wib'SS";
            TbTitle.Text = L("gd_title");
            TbIntro.Text = L("gd_intro");
            BtnOk.Content = L("gd_ok");

            Steps.Children.Clear();
            AddStep("", L("gd_s1_t"), LF("gd_s1_d",   // kamera
                s.CaptureRegionHotkey.Display(),
                s.CapturePrimaryHotkey.Display(),
                s.CaptureAllHotkey.Display()));
            AddStep("", L("gd_s2_t"), LF("gd_s2_d",   // kalem
                s.EditorCopyHotkey.Display(),
                s.EditorSaveHotkey.Display(),
                s.EditorShareHotkey.Display(),
                s.EditorRetakeHotkey.Display()));
            AddStep("", L("gd_s3_t"), L("gd_s3_d"));  // ayarlar
            AddStep("", L("gd_s4_t"), L("gd_s4_d"));  // özelleştirme
        }

        private void AddStep(string glyph, string title, string desc)
        {
            var grid = new Grid { Margin = new Thickness(0, 7, 0, 7) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());

            var iconBorder = new Border
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(10),
                VerticalAlignment = VerticalAlignment.Top,
                Background = (Brush)FindResource("Brush.Card"),
                BorderBrush = (Brush)FindResource("Brush.Border"),
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = glyph,
                    FontFamily = new FontFamily("Segoe MDL2 Assets"),
                    FontSize = 16,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (Brush)FindResource("Brush.Accent")
                }
            };
            Grid.SetColumn(iconBorder, 0);
            grid.Children.Add(iconBorder);

            var texts = new StackPanel();
            texts.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("Brush.Text")
            });
            texts.Children.Add(new TextBlock
            {
                Text = desc,
                FontSize = 12.5,
                Margin = new Thickness(0, 3, 0, 0),
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)FindResource("Brush.TextDim")
            });
            Grid.SetColumn(texts, 1);
            grid.Children.Add(texts);

            Steps.Children.Add(grid);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
    }
}
