using System;
using System.Windows;
using System.Windows.Threading;

namespace WibSS.UI
{
    /// <summary>
    /// Sağ alt köşede beliren, odak çalmayan küçük bildirim penceresi.
    /// Windows'un balon bildirimleri (özellikle oyun/odaklanma modunda) sık sık
    /// gizlendiği için güvenilir geri bildirim buradan verilir.
    /// </summary>
    public partial class ToastWindow : Window
    {
        private static ToastWindow? _current;
        private readonly DispatcherTimer _timer;

        private ToastWindow(string title, string message, double seconds)
        {
            InitializeComponent();
            TbTitle.Text = title;
            TbMsg.Text = message;
            TbMsg.Visibility = string.IsNullOrWhiteSpace(message)
                ? Visibility.Collapsed : Visibility.Visible;

            Loaded += (_, _) => Position();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            _timer.Tick += (_, _) => Close();
            _timer.Start();
            Closed += (_, _) =>
            {
                _timer.Stop();
                if (_current == this) _current = null;
            };
        }

        private void Position()
        {
            // Ana monitörün çalışma alanının (görev çubuğu hariç) sağ alt köşesi
            var wa = SystemParameters.WorkArea;
            Left = wa.Right - ActualWidth - 8;
            Top = wa.Bottom - ActualHeight - 8;
        }

        public static void ShowToast(string title, string message, double seconds = 4.5)
        {
            _current?.Close();
            _current = new ToastWindow(title, message, seconds);
            _current.Show();
        }

        private void Toast_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
            => Close();
    }
}
