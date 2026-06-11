using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using WibSS.Services;
using SD = System.Drawing;
using SD2 = System.Drawing.Drawing2D;

namespace WibSS.UI
{
    public partial class CaptureOverlayWindow : Window
    {
        // ---------- Çizim modelleri ----------

        private enum Tool { None, Pencil, Rect, Ellipse, Arrow, Highlight, Text }

        /// <summary>Seçim alanının şekli (Seçim Şekilleri modu).</summary>
        private enum SelShape { Rect, Ellipse, Free }

        private abstract class DrawShape
        {
            public System.Windows.Media.Color Color;
            public double Thickness;
            public UIElement Visual = null!;
        }

        private sealed class PencilShape : DrawShape
        {
            public List<System.Windows.Point> Points = new();
        }

        private sealed class RectShape : DrawShape
        {
            public Rect Rect;
        }

        private sealed class EllipseShape : DrawShape
        {
            public Rect Rect;
        }

        private sealed class TextShape : DrawShape
        {
            public System.Windows.Point Pos;
            public string Text = "";
            public double FontSize = 18;
        }

        private sealed class ArrowShape : DrawShape
        {
            public System.Windows.Point From;
            public System.Windows.Point To;
        }

        private sealed class HighlightShape : DrawShape
        {
            public System.Windows.Point From;
            public System.Windows.Point To;
        }

        // ---------- Alanlar ----------

        private CaptureResult _cap = null!;
        private CaptureMode _initialMode;
        private bool _initialModeApplied;

        private bool _dragging;
        private System.Windows.Point _dragStart;
        private Rect _sel = Rect.Empty;
        private bool HasSelection => _sel.Width >= 2 && _sel.Height >= 2;

        private Tool _tool = Tool.None;
        private bool _drawing;
        private readonly RectangleGeometry _brightClip = new(new Rect(0, 0, 0, 0));
        private DateTime _lastDragVisual = DateTime.MinValue;

        // Seçim Şekilleri modu
        private SelShape _selShape = SelShape.Rect;
        private readonly List<System.Windows.Point> _freePts = new();
        private bool _freeDragging;

        // Metin aracı
        private TextBox? _activeTextBox;
        private System.Windows.Point _textPos;
        private PencilShape? _curPencil;
        private RectShape? _curRect;
        private EllipseShape? _curEllipse;
        private ArrowShape? _curArrow;
        private HighlightShape? _curHighlight;
        private const double HighlightThickness = 14.0; // fosforlu kalem genişliği
        private const byte HighlightAlpha = 0x55;       // yarı saydamlık
        private System.Windows.Point _shapeStart;
        private readonly List<DrawShape> _shapes = new();
        private System.Windows.Media.Color _drawColor = System.Windows.Media.Color.FromRgb(0xFF, 0x3B, 0x30);
        private const double DrawThickness = 3.0;

        private static readonly System.Windows.Media.Color[] Palette =
        {
            System.Windows.Media.Color.FromRgb(0xFF, 0x3B, 0x30), // kırmızı
            System.Windows.Media.Color.FromRgb(0xFF, 0xCC, 0x00), // sarı
            System.Windows.Media.Color.FromRgb(0x34, 0xC7, 0x59), // yeşil
            System.Windows.Media.Color.FromRgb(0x0A, 0x84, 0xFF), // mavi
            System.Windows.Media.Color.FromRgb(0xFF, 0xFF, 0xFF), // beyaz
        };

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
            int x, int y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private static readonly IntPtr HWND_TOPMOST = new(-1);
        private const uint SWP_SHOWWINDOW = 0x0040;

        /// <summary>
        /// Odağı zorla alır. Tam ekran oyun gibi odağı bırakmak istemeyen bir pencere
        /// ön plandayken klavye kısayollarının çalışabilmesi için gereklidir.
        /// </summary>
        private void ForceForeground()
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            IntPtr fg = GetForegroundWindow();
            uint thisThread = GetCurrentThreadId();
            uint fgThread = fg != IntPtr.Zero ? GetWindowThreadProcessId(fg, out _) : 0;

            if (fgThread != 0 && fgThread != thisThread)
            {
                AttachThreadInput(fgThread, thisThread, true);
                SetForegroundWindow(hwnd);
                AttachThreadInput(fgThread, thisThread, false);
            }
            else
            {
                SetForegroundWindow(hwnd);
            }
            Activate();
            Focus();
        }

        // ---------- Kurulum ----------

        public CaptureOverlayWindow(CaptureResult cap, CaptureMode mode)
        {
            InitializeComponent();
            _cap = cap;
            _initialMode = mode;

            BuildColorPalette();
            ModTools.Visibility = SettingsService.Current.ModPencilShape
                ? Visibility.Visible : Visibility.Collapsed;
            BtnShare.Visibility = SettingsService.Current.ModShareUpload
                ? Visibility.Visible : Visibility.Collapsed;
            BtnOcr.Visibility = SettingsService.Current.ModOcr
                ? Visibility.Visible : Visibility.Collapsed;
            ShapeBar.Visibility = SettingsService.Current.ModSelectShapes
                ? Visibility.Visible : Visibility.Collapsed;
            UpdateShapeBar();
            UpdateToolTips();

            BrightImage.Clip = _brightClip;
            ApplyCaptureSources();

            MouseLeftButtonDown += OnMouseDown;
            MouseMove += OnMouseMove;
            MouseLeftButtonUp += OnMouseUp;
            PreviewKeyDown += OnKeyDown;
            PreviewKeyUp += OnKeyUp;
            Loaded += (_, _) =>
            {
                ForceForeground();
                if (!_initialModeApplied && _initialMode != CaptureMode.Region)
                {
                    _initialModeApplied = true;
                    var mode = _initialMode;
                    Dispatcher.BeginInvoke(() => ApplyInitialSelection(mode),
                        System.Windows.Threading.DispatcherPriority.Loaded);
                }
                else
                {
                    UpdateSelectionVisuals(); // tüm ekranı karart
                }
            };
            Closed += (_, _) => _cap.Dispose();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var vb = _cap.VirtualBounds;
            var hwnd = new WindowInteropHelper(this).Handle;
            SetWindowPos(hwnd, HWND_TOPMOST, vb.Left, vb.Top, vb.Width, vb.Height, SWP_SHOWWINDOW);
        }

        private void UpdateToolTips()
        {
            var s = SettingsService.Current;
            HintText.Text = LangService.L("hint_select");
            BtnCopy.ToolTip = LangService.LF("tt_copy", s.EditorCopyHotkey.Display());
            BtnSave.ToolTip = LangService.LF("tt_save", s.EditorSaveHotkey.Display());
            BtnShare.ToolTip = LangService.LF("tt_share", s.EditorShareHotkey.Display());
            BtnOcr.ToolTip = LangService.LF("tt_ocr", s.EditorOcrHotkey.Display());
            BtnRetake.ToolTip = LangService.LF("tt_retake", s.EditorRetakeHotkey.Display());
            BtnPencil.ToolTip = $"{LangService.L("tt_pencil")} ({s.ToolPencilKey.Display()})";
            BtnRect.ToolTip = $"{LangService.L("tt_rect")} ({s.ToolShapeKey.Display()})";
            BtnEllipse.ToolTip = $"{LangService.L("tt_ellipse")} ({s.ToolShapeKey.Display()}+{s.ToolShapeKey.Display()})";
            BtnArrow.ToolTip = $"{LangService.L("tt_arrow")} ({s.ToolArrowKey.Display()})";
            BtnHighlight.ToolTip = LangService.L("tt_highlight");
            BtnText.ToolTip = $"{LangService.L("tt_text")} ({s.ToolTextKey.Display()})";
            BtnSelRect.ToolTip = $"{LangService.L("tt_rect")} ({s.SelRectKey.Display()})";
            BtnSelEllipse.ToolTip = $"{LangService.L("tt_ellipse")} ({s.SelEllipseKey.Display()})";
            BtnSelFree.ToolTip = $"{LangService.L("tt_free")} ({s.SelFreeKey.Display()})";
            BtnUndoStroke.ToolTip = LangService.L("tt_undo");
            BtnClose.ToolTip = LangService.L("tt_close");
        }

        /// <summary>Ana ekran veya tüm ekranlar modunda başlangıç seçimini uygular.</summary>
        private void ApplyInitialSelection(CaptureMode mode)
        {
            if (mode == CaptureMode.AllMonitors)
            {
                SelectAll();
                return;
            }

            // Ana monitörün piksel sınırlarını pencere koordinatlarına çevir
            var pb = System.Windows.Forms.Screen.PrimaryScreen?.Bounds
                     ?? new System.Drawing.Rectangle(0, 0, _cap.Bitmap.Width, _cap.Bitmap.Height);
            var vb = _cap.VirtualBounds;
            _sel = new Rect(
                (pb.X - vb.X) / ScaleX,
                (pb.Y - vb.Y) / ScaleY,
                pb.Width / ScaleX,
                pb.Height / ScaleY);
            UpdateSelectionVisuals();
            ShowToolbar();
            HintPill.Visibility = Visibility.Collapsed;
        }

        private void BuildColorPalette()
        {
            foreach (var c in Palette)
            {
                var btn = new Button
                {
                    Style = (Style)FindResource("ODot"),
                    Background = new SolidColorBrush(c),
                    Tag = c == _drawColor ? "on" : null
                };
                btn.Click += (_, _) =>
                {
                    _drawColor = c;
                    foreach (Button b in ColorPanel.Children)
                        b.Tag = null;
                    btn.Tag = "on";
                };
                ColorPanel.Children.Add(btn);
            }
        }

        // ---------- Görüntü yardımcıları ----------

        /// <summary>
        /// Tek görüntü kaynağı iki katmanda kullanılır: altta görüntü + statik karartma,
        /// üstte aynı görüntü seçime kırpılı. İkinci bir bitmap üretilmediği için
        /// düzenleyici anında açılır ve bellek yarıya iner.
        /// </summary>
        private void ApplyCaptureSources()
        {
            var src = ToBitmapSource(_cap.Bitmap);
            ScreenImage.Source = src;
            BrightImage.Source = src;
        }

        private static BitmapSource ToBitmapSource(SD.Bitmap bmp)
        {
            IntPtr hbmp = bmp.GetHbitmap();
            try
            {
                var bs = Imaging.CreateBitmapSourceFromHBitmap(
                    hbmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                bs.Freeze();
                return bs;
            }
            finally
            {
                DeleteObject(hbmp);
            }
        }

        /// <summary>Pencere DIP koordinatından bitmap piksel ölçeği.</summary>
        private double ScaleX => _cap.Bitmap.Width / Math.Max(1.0, Root.ActualWidth);
        private double ScaleY => _cap.Bitmap.Height / Math.Max(1.0, Root.ActualHeight);

        // ---------- Seçim ----------

        private void SelectAll()
        {
            _sel = new Rect(0, 0, Root.ActualWidth, Root.ActualHeight);
            UpdateSelectionVisuals();
            ShowToolbar();
            HintPill.Visibility = Visibility.Collapsed;
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if ((Toolbar.IsVisible && Toolbar.IsMouseOver) ||
                (ShapeBar.IsVisible && ShapeBar.IsMouseOver))
                return; // araç çubuklarına tıklama seçimi bozmasın

            if (_activeTextBox != null)
            {
                if (_activeTextBox.IsMouseOver) return; // kutu içinde yazmaya devam
                CommitText();
                return; // bu tıklama yalnızca metni onaylar
            }

            var pos = e.GetPosition(Root);
            HintPill.Visibility = Visibility.Collapsed;

            if (_tool == Tool.Text && HasSelection)
            {
                StartTextEdit(pos);
                return;
            }

            if (_tool != Tool.None && HasSelection)
            {
                StartDrawing(pos);
                CaptureMouse();
                return;
            }

            // Serbest çizim seçimi (Seçim Şekilleri modu, tuş 3)
            if (_selShape == SelShape.Free)
            {
                _freeDragging = true;
                _freePts.Clear();
                _freePts.Add(pos);
                Toolbar.Visibility = Visibility.Collapsed;
                CaptureMouse();
                return;
            }

            _dragging = true;
            _dragStart = pos;
            _sel = new Rect(pos, pos);
            Toolbar.Visibility = Visibility.Collapsed;
            UpdateSelectionVisuals();
            CaptureMouse();
        }

        private void OnMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            var pos = e.GetPosition(Root);

            if (_drawing)
            {
                ContinueDrawing(pos);
                return;
            }

            if (_freeDragging)
            {
                if (_freePts.Count == 0 || (pos - _freePts[^1]).Length > 2)
                    _freePts.Add(pos);
                _sel = FreeBounds();

                var nowF = DateTime.UtcNow;
                if ((nowF - _lastDragVisual).TotalMilliseconds < 33) return;
                _lastDragVisual = nowF;
                UpdateSelectionVisuals();
                return;
            }

            if (_dragging)
            {
                _sel = new Rect(_dragStart, pos);

                // GPU dostu: görsel güncellemeyi ~30fps ile sınırla
                var now = DateTime.UtcNow;
                if ((now - _lastDragVisual).TotalMilliseconds < 33) return;
                _lastDragVisual = now;
                UpdateSelectionVisuals();
            }
        }

        private Rect FreeBounds()
        {
            if (_freePts.Count == 0) return Rect.Empty;
            double minX = double.MaxValue, minY = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue;
            foreach (var p in _freePts)
            {
                if (p.X < minX) minX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.X > maxX) maxX = p.X;
                if (p.Y > maxY) maxY = p.Y;
            }
            return new Rect(minX, minY, maxX - minX, maxY - minY);
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            ReleaseMouseCapture();

            if (_drawing)
            {
                FinishDrawing();
                return;
            }

            if (_freeDragging)
            {
                _freeDragging = false;
                _sel = FreeBounds();
                if (_freePts.Count < 3 || _sel.Width < 4 || _sel.Height < 4)
                {
                    _freePts.Clear();
                    _sel = Rect.Empty;
                    UpdateSelectionVisuals();
                    HintPill.Visibility = Visibility.Visible;
                    return;
                }
                UpdateSelectionVisuals();
                ShowToolbar();
                return;
            }

            if (!_dragging) return;
            _dragging = false;

            if (_sel.Width < 4 || _sel.Height < 4)
            {
                // Tıklama sayılır: seçimi iptal et
                _sel = Rect.Empty;
                UpdateSelectionVisuals();
                HintPill.Visibility = Visibility.Visible;
                return;
            }
            UpdateSelectionVisuals(); // son kare atlanmış olabilir (30fps sınırı)
            ShowToolbar();
        }

        private void UpdateSelectionVisuals()
        {
            bool hasSel = !_sel.IsEmpty && _sel.Width > 0 && _sel.Height > 0;

            // Parlak katmanın kırpmasını seçim şekline eşitle
            Geometry clipGeo;
            if (!hasSel)
            {
                _brightClip.Rect = new Rect(0, 0, 0, 0);
                clipGeo = _brightClip;
            }
            else
            {
                switch (_selShape)
                {
                    case SelShape.Ellipse:
                        clipGeo = new EllipseGeometry(
                            new System.Windows.Point(_sel.X + _sel.Width / 2, _sel.Y + _sel.Height / 2),
                            _sel.Width / 2, _sel.Height / 2);
                        break;
                    case SelShape.Free when _freePts.Count >= 3:
                        clipGeo = BuildFreeGeometry();
                        break;
                    default:
                        _brightClip.Rect = _sel;
                        clipGeo = _brightClip;
                        break;
                }
            }
            BrightImage.Clip = clipGeo;

            // Şekil çerçevesi: dikdörtgende ince Rectangle, diğerlerinde Path
            bool rectShape = _selShape == SelShape.Rect || !hasSel;
            SelOutline.Visibility = !rectShape && hasSel ? Visibility.Visible : Visibility.Collapsed;
            if (!rectShape && hasSel)
                SelOutline.Data = clipGeo;

            if (hasSel)
            {
                SelBorder.Visibility = rectShape ? Visibility.Visible : Visibility.Collapsed;
                Canvas.SetLeft(SelBorder, _sel.X);
                Canvas.SetTop(SelBorder, _sel.Y);
                SelBorder.Width = _sel.Width;
                SelBorder.Height = _sel.Height;

                int pw = (int)Math.Round(_sel.Width * ScaleX);
                int ph = (int)Math.Round(_sel.Height * ScaleY);
                SizeText.Text = $"{pw} × {ph}";
                SizeLabel.Visibility = Visibility.Visible;
                double lx = _sel.X;
                double ly = _sel.Y - 30;
                if (ly < 4) ly = _sel.Y + 6;
                Canvas.SetLeft(SizeLabel, Math.Max(4, lx));
                Canvas.SetTop(SizeLabel, ly);
            }
            else
            {
                SelBorder.Visibility = Visibility.Collapsed;
                SelOutline.Visibility = Visibility.Collapsed;
                SizeLabel.Visibility = Visibility.Collapsed;
            }
        }

        private Geometry BuildFreeGeometry()
        {
            var fig = new PathFigure { StartPoint = _freePts[0], IsClosed = true, IsFilled = true };
            for (int i = 1; i < _freePts.Count; i++)
                fig.Segments.Add(new LineSegment(_freePts[i], isStroked: true));
            var geo = new PathGeometry();
            geo.Figures.Add(fig);
            return geo;
        }


        private void ShowToolbar()
        {
            Toolbar.Visibility = Visibility.Visible;
            Toolbar.UpdateLayout();
            double tw = Toolbar.ActualWidth;
            double th = Toolbar.ActualHeight;
            double W = Root.ActualWidth;
            double H = Root.ActualHeight;

            double x = _sel.Right - tw;
            if (x < 8) x = 8;
            if (x + tw > W - 8) x = W - 8 - tw;

            double y = _sel.Bottom + 10;
            if (y + th > H - 8)
            {
                y = _sel.Top - th - 10;
                if (y < 8) y = _sel.Bottom - th - 8;
            }

            Canvas.SetLeft(Toolbar, x);
            Canvas.SetTop(Toolbar, y);
        }

        // ---------- Çizim ----------

        private void SetTool(Tool t)
        {
            if (_activeTextBox != null) CommitText();
            _tool = _tool == t ? Tool.None : t;

            var accent = (System.Windows.Media.Brush)FindResource("Brush.Accent");
            var accentText = (System.Windows.Media.Brush)FindResource("Brush.AccentText");
            var text = (System.Windows.Media.Brush)FindResource("Brush.Text");

            void Mark(Button b, Tool tool)
            {
                b.Background = _tool == tool ? accent : System.Windows.Media.Brushes.Transparent;
                b.Foreground = _tool == tool ? accentText : text;
            }
            Mark(BtnPencil, Tool.Pencil);
            Mark(BtnRect, Tool.Rect);
            Mark(BtnEllipse, Tool.Ellipse);
            Mark(BtnArrow, Tool.Arrow);
            Mark(BtnHighlight, Tool.Highlight);
            Mark(BtnText, Tool.Text);

            Cursor = _tool switch
            {
                Tool.Pencil => Cursors.Pen,
                Tool.Text => Cursors.IBeam,
                _ => Cursors.Cross
            };
        }

        /// <summary>Seçim şekli çubuğundaki aktif düğmeyi vurgular.</summary>
        private void UpdateShapeBar()
        {
            var accent = (System.Windows.Media.Brush)FindResource("Brush.Accent");
            var accentText = (System.Windows.Media.Brush)FindResource("Brush.AccentText");
            var text = (System.Windows.Media.Brush)FindResource("Brush.Text");

            void Mark(Button b, SelShape sh)
            {
                b.Background = _selShape == sh ? accent : System.Windows.Media.Brushes.Transparent;
                b.Foreground = _selShape == sh ? accentText : text;
            }
            Mark(BtnSelRect, SelShape.Rect);
            Mark(BtnSelEllipse, SelShape.Ellipse);
            Mark(BtnSelFree, SelShape.Free);
        }

        // ---------- Metin aracı ----------

        private void StartTextEdit(System.Windows.Point pos)
        {
            _textPos = pos;
            var box = new TextBox
            {
                MinWidth = 40,
                FontSize = 18,
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(_drawColor),
                CaretBrush = new SolidColorBrush(_drawColor),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x30, 0x00, 0x00, 0x00)),
                BorderBrush = new SolidColorBrush(_drawColor),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(2)
            };
            Canvas.SetLeft(box, pos.X);
            Canvas.SetTop(box, pos.Y);
            ChromeCanvas.Children.Add(box);
            _activeTextBox = box;
            box.Loaded += (_, _) => box.Focus();
        }

        private void CommitText()
        {
            if (_activeTextBox == null) return;
            var box = _activeTextBox;
            _activeTextBox = null;
            var content = box.Text;
            ChromeCanvas.Children.Remove(box);
            Focus();

            if (string.IsNullOrWhiteSpace(content)) return;

            var tb = new TextBlock
            {
                Text = content,
                FontSize = 18,
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(_drawColor)
            };
            Canvas.SetLeft(tb, _textPos.X + 3);
            Canvas.SetTop(tb, _textPos.Y + 3);
            DrawCanvas.Children.Add(tb);

            _shapes.Add(new TextShape
            {
                Color = _drawColor,
                Thickness = 0,
                Visual = tb,
                Pos = new System.Windows.Point(_textPos.X + 3, _textPos.Y + 3),
                Text = content,
                FontSize = 18
            });
            BtnUndoStroke.IsEnabled = true;
        }

        private void CancelText()
        {
            if (_activeTextBox == null) return;
            ChromeCanvas.Children.Remove(_activeTextBox);
            _activeTextBox = null;
            Focus();
        }

        private void StartDrawing(System.Windows.Point pos)
        {
            _drawing = true;
            var brush = new SolidColorBrush(_drawColor);

            if (_tool == Tool.Pencil)
            {
                var pl = new Polyline
                {
                    Stroke = brush,
                    StrokeThickness = DrawThickness,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                };
                pl.Points.Add(pos);
                DrawCanvas.Children.Add(pl);
                _curPencil = new PencilShape
                {
                    Color = _drawColor,
                    Thickness = DrawThickness,
                    Visual = pl,
                    Points = { pos }
                };
            }
            else if (_tool == Tool.Rect)
            {
                var rect = new Rectangle
                {
                    Stroke = brush,
                    StrokeThickness = DrawThickness,
                    RadiusX = 2,
                    RadiusY = 2
                };
                Canvas.SetLeft(rect, pos.X);
                Canvas.SetTop(rect, pos.Y);
                DrawCanvas.Children.Add(rect);
                _shapeStart = pos;
                _curRect = new RectShape
                {
                    Color = _drawColor,
                    Thickness = DrawThickness,
                    Visual = rect,
                    Rect = new Rect(pos, pos)
                };
            }
            else if (_tool == Tool.Ellipse)
            {
                var el = new Ellipse
                {
                    Stroke = brush,
                    StrokeThickness = DrawThickness
                };
                Canvas.SetLeft(el, pos.X);
                Canvas.SetTop(el, pos.Y);
                DrawCanvas.Children.Add(el);
                _shapeStart = pos;
                _curEllipse = new EllipseShape
                {
                    Color = _drawColor,
                    Thickness = DrawThickness,
                    Visual = el,
                    Rect = new Rect(pos, pos)
                };
            }
            else if (_tool == Tool.Arrow)
            {
                var path = new System.Windows.Shapes.Path
                {
                    Stroke = brush,
                    StrokeThickness = DrawThickness,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                };
                DrawCanvas.Children.Add(path);
                _shapeStart = pos;
                _curArrow = new ArrowShape
                {
                    Color = _drawColor,
                    Thickness = DrawThickness,
                    Visual = path,
                    From = pos,
                    To = pos
                };
            }
            else if (_tool == Tool.Highlight)
            {
                // Fosforlu kalem: kalın, yarı saydam, DÜZ çizgi (elle değil cetvelle gibi)
                var hlColor = System.Windows.Media.Color.FromArgb(
                    HighlightAlpha, _drawColor.R, _drawColor.G, _drawColor.B);
                var line = new Line
                {
                    Stroke = new SolidColorBrush(hlColor),
                    StrokeThickness = HighlightThickness,
                    StrokeStartLineCap = PenLineCap.Flat,
                    StrokeEndLineCap = PenLineCap.Flat,
                    X1 = pos.X, Y1 = pos.Y, X2 = pos.X, Y2 = pos.Y
                };
                DrawCanvas.Children.Add(line);
                _curHighlight = new HighlightShape
                {
                    Color = _drawColor,
                    Thickness = HighlightThickness,
                    Visual = line,
                    From = pos,
                    To = pos
                };
            }
        }

        private static Geometry ArrowGeometry(System.Windows.Point a, System.Windows.Point b)
        {
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(a, false, false);
                ctx.LineTo(b, true, true);

                var dir = b - a;
                if (dir.Length > 1)
                {
                    dir.Normalize();
                    var perp = new Vector(-dir.Y, dir.X);
                    double headLen = 14, headWidth = 7;
                    var p1 = b - dir * headLen + perp * headWidth;
                    var p2 = b - dir * headLen - perp * headWidth;
                    ctx.BeginFigure(p1, false, false);
                    ctx.LineTo(b, true, true);
                    ctx.LineTo(p2, true, true);
                }
            }
            geo.Freeze();
            return geo;
        }

        private void ContinueDrawing(System.Windows.Point pos)
        {
            if (_curPencil != null)
            {
                var pts = _curPencil.Points;
                if (pts.Count == 0 || (pos - pts[^1]).Length > 1.5)
                {
                    pts.Add(pos);
                    ((Polyline)_curPencil.Visual).Points.Add(pos);
                }
            }
            else if (_curRect != null)
            {
                var r = new Rect(_shapeStart, pos);
                _curRect.Rect = r;
                var rect = (Rectangle)_curRect.Visual;
                Canvas.SetLeft(rect, r.X);
                Canvas.SetTop(rect, r.Y);
                rect.Width = r.Width;
                rect.Height = r.Height;
            }
            else if (_curEllipse != null)
            {
                var r = new Rect(_shapeStart, pos);
                _curEllipse.Rect = r;
                var el = (Ellipse)_curEllipse.Visual;
                Canvas.SetLeft(el, r.X);
                Canvas.SetTop(el, r.Y);
                el.Width = r.Width;
                el.Height = r.Height;
            }
            else if (_curArrow != null)
            {
                _curArrow.To = pos;
                ((System.Windows.Shapes.Path)_curArrow.Visual).Data =
                    ArrowGeometry(_curArrow.From, pos);
            }
            else if (_curHighlight != null)
            {
                _curHighlight.To = pos;
                var line = (Line)_curHighlight.Visual;
                line.X2 = pos.X;
                line.Y2 = pos.Y;
            }
        }

        private void FinishDrawing()
        {
            _drawing = false;
            if (_curPencil != null && _curPencil.Points.Count > 1)
                _shapes.Add(_curPencil);
            else if (_curPencil != null)
                DrawCanvas.Children.Remove(_curPencil.Visual);

            if (_curRect != null && _curRect.Rect.Width > 2 && _curRect.Rect.Height > 2)
                _shapes.Add(_curRect);
            else if (_curRect != null)
                DrawCanvas.Children.Remove(_curRect.Visual);

            if (_curEllipse != null && _curEllipse.Rect.Width > 2 && _curEllipse.Rect.Height > 2)
                _shapes.Add(_curEllipse);
            else if (_curEllipse != null)
                DrawCanvas.Children.Remove(_curEllipse.Visual);

            if (_curArrow != null && (_curArrow.To - _curArrow.From).Length > 4)
                _shapes.Add(_curArrow);
            else if (_curArrow != null)
                DrawCanvas.Children.Remove(_curArrow.Visual);

            if (_curHighlight != null && (_curHighlight.To - _curHighlight.From).Length > 4)
                _shapes.Add(_curHighlight);
            else if (_curHighlight != null)
                DrawCanvas.Children.Remove(_curHighlight.Visual);

            _curPencil = null;
            _curRect = null;
            _curEllipse = null;
            _curArrow = null;
            _curHighlight = null;
            BtnUndoStroke.IsEnabled = _shapes.Count > 0;
        }

        private void UndoStroke()
        {
            if (_shapes.Count == 0) return;
            var last = _shapes[^1];
            _shapes.RemoveAt(_shapes.Count - 1);
            DrawCanvas.Children.Remove(last.Visual);
            BtnUndoStroke.IsEnabled = _shapes.Count > 0;
        }

        // ---------- Sonuç üretimi ----------

        private SD.Rectangle SelectionInPixels()
        {
            double sx = ScaleX, sy = ScaleY;
            int x = (int)Math.Round(_sel.X * sx);
            int y = (int)Math.Round(_sel.Y * sy);
            int w = (int)Math.Round(_sel.Width * sx);
            int h = (int)Math.Round(_sel.Height * sy);

            x = Math.Clamp(x, 0, _cap.Bitmap.Width - 1);
            y = Math.Clamp(y, 0, _cap.Bitmap.Height - 1);
            w = Math.Clamp(w, 1, _cap.Bitmap.Width - x);
            h = Math.Clamp(h, 1, _cap.Bitmap.Height - y);
            return new SD.Rectangle(x, y, w, h);
        }

        private SD.Bitmap RenderFinal()
        {
            var selPx = SelectionInPixels();
            double sx = ScaleX, sy = ScaleY;

            var outBmp = new SD.Bitmap(selPx.Width, selPx.Height,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using var g = SD.Graphics.FromImage(outBmp);
            g.DrawImage(_cap.Bitmap,
                new SD.Rectangle(0, 0, selPx.Width, selPx.Height),
                selPx, SD.GraphicsUnit.Pixel);

            g.SmoothingMode = SD2.SmoothingMode.AntiAlias;
            foreach (var shape in _shapes)
            {
                var color = SD.Color.FromArgb(shape.Color.A, shape.Color.R, shape.Color.G, shape.Color.B);
                using var pen = new SD.Pen(color, (float)(shape.Thickness * sx))
                {
                    LineJoin = SD2.LineJoin.Round,
                    StartCap = SD2.LineCap.Round,
                    EndCap = SD2.LineCap.Round
                };

                if (shape is PencilShape p && p.Points.Count > 1)
                {
                    var pts = new SD.PointF[p.Points.Count];
                    for (int i = 0; i < pts.Length; i++)
                    {
                        pts[i] = new SD.PointF(
                            (float)(p.Points[i].X * sx - selPx.X),
                            (float)(p.Points[i].Y * sy - selPx.Y));
                    }
                    g.DrawLines(pen, pts);
                }
                else if (shape is RectShape r)
                {
                    g.DrawRectangle(pen,
                        (float)(r.Rect.X * sx - selPx.X),
                        (float)(r.Rect.Y * sy - selPx.Y),
                        (float)(r.Rect.Width * sx),
                        (float)(r.Rect.Height * sy));
                }
                else if (shape is EllipseShape el)
                {
                    g.DrawEllipse(pen,
                        (float)(el.Rect.X * sx - selPx.X),
                        (float)(el.Rect.Y * sy - selPx.Y),
                        (float)(el.Rect.Width * sx),
                        (float)(el.Rect.Height * sy));
                }
                else if (shape is ArrowShape ar)
                {
                    using var head = new SD2.AdjustableArrowCap(3.5f, 5f, isFilled: true);
                    pen.CustomEndCap = head;
                    g.DrawLine(pen,
                        (float)(ar.From.X * sx - selPx.X),
                        (float)(ar.From.Y * sy - selPx.Y),
                        (float)(ar.To.X * sx - selPx.X),
                        (float)(ar.To.Y * sy - selPx.Y));
                }
                else if (shape is HighlightShape hl)
                {
                    var hlColor = SD.Color.FromArgb(HighlightAlpha,
                        shape.Color.R, shape.Color.G, shape.Color.B);
                    using var hlPen = new SD.Pen(hlColor, (float)(HighlightThickness * sx))
                    {
                        StartCap = SD2.LineCap.Flat,
                        EndCap = SD2.LineCap.Flat
                    };
                    g.DrawLine(hlPen,
                        (float)(hl.From.X * sx - selPx.X),
                        (float)(hl.From.Y * sy - selPx.Y),
                        (float)(hl.To.X * sx - selPx.X),
                        (float)(hl.To.Y * sy - selPx.Y));
                }
                else if (shape is TextShape tx)
                {
                    using var font = new SD.Font("Segoe UI",
                        (float)(tx.FontSize * sx), SD.FontStyle.Bold, SD.GraphicsUnit.Pixel);
                    using var brush = new SD.SolidBrush(color);
                    g.DrawString(tx.Text, font, brush,
                        (float)(tx.Pos.X * sx - selPx.X),
                        (float)(tx.Pos.Y * sy - selPx.Y));
                }
            }

            return ApplySelectionMask(outBmp, selPx, sx, sy);
        }

        /// <summary>Elips/serbest seçimde, şekil dışını saydam yapar.</summary>
        private SD.Bitmap ApplySelectionMask(SD.Bitmap src, SD.Rectangle selPx, double sx, double sy)
        {
            if (!SettingsService.Current.ModSelectShapes || _selShape == SelShape.Rect)
                return src;
            if (_selShape == SelShape.Free && _freePts.Count < 3)
                return src;

            var masked = new SD.Bitmap(src.Width, src.Height,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = SD.Graphics.FromImage(masked))
            using (var gp = new SD2.GraphicsPath())
            {
                g.SmoothingMode = SD2.SmoothingMode.AntiAlias;
                if (_selShape == SelShape.Ellipse)
                {
                    gp.AddEllipse(0, 0, src.Width, src.Height);
                }
                else
                {
                    var pts = new SD.PointF[_freePts.Count];
                    for (int i = 0; i < pts.Length; i++)
                    {
                        pts[i] = new SD.PointF(
                            (float)(_freePts[i].X * sx - selPx.X),
                            (float)(_freePts[i].Y * sy - selPx.Y));
                    }
                    gp.AddPolygon(pts);
                }
                g.SetClip(gp);
                g.DrawImageUnscaled(src, 0, 0);
            }
            src.Dispose();
            return masked;
        }

        /// <summary>Saydamlığı beyaz zemine düzleştirir (JPG, pano ve OCR için).</summary>
        private static SD.Bitmap FlattenWhite(SD.Bitmap src)
        {
            var flat = new SD.Bitmap(src.Width, src.Height,
                System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            using (var g = SD.Graphics.FromImage(flat))
            {
                g.Clear(SD.Color.White);
                g.DrawImageUnscaled(src, 0, 0);
            }
            src.Dispose();
            return flat;
        }

        // ---------- Eylemler ----------

        private void DoCopy()
        {
            if (!HasSelection) return;
            if (_activeTextBox != null) CommitText();
            using var bmp = FlattenWhite(RenderFinal());
            var source = ToBitmapSource(bmp);

            // Pano bazen kilitli olabilir, birkaç kez dene
            for (int i = 0; i < 3; i++)
            {
                try
                {
                    System.Windows.Clipboard.SetImage(source);
                    break;
                }
                catch when (i < 2)
                {
                    System.Threading.Thread.Sleep(80);
                }
                catch { break; }
            }

            App.Current.Notify(LangService.L("notif_copied_title"), LangService.L("notif_copied_msg"));
            Close();
        }

        private void DoShare()
        {
            if (!HasSelection) return;
            if (_activeTextBox != null) CommitText();
            App.Current.ShareScreenshot(RenderFinalPng(flatten: false)); // PNG saydamlığı korur
            Close();
        }

        private void DoOcr()
        {
            if (!HasSelection) return;
            if (_activeTextBox != null) CommitText();
            App.Current.OcrScreenshot(RenderFinalPng(flatten: true)); // OCR beyaz zeminde daha iyi
            Close();
        }

        private byte[] RenderFinalPng(bool flatten)
        {
            var bmp = RenderFinal();
            if (flatten) bmp = FlattenWhite(bmp);
            using (bmp)
            {
                using var ms = new MemoryStream();
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                return ms.ToArray();
            }
        }

        private void DoSave()
        {
            if (!HasSelection) return;
            try
            {
                var dir = SettingsService.Current.SavePath;
                Directory.CreateDirectory(dir);

                string fmt = (SettingsService.Current.SaveFormat ?? "jpg").ToLowerInvariant();
                string ext = fmt switch
                {
                    "jpeg" => ".jpeg",
                    "png" => ".png",
                    "bmp" => ".bmp",
                    "tiff" => ".tif",
                    _ => ".jpg"
                };

                // Biçim: "Gün.Ay.Yıl - Saat.Dakika", aynı dakikada ikinci dosya: " (2)"
                string baseName = DateTime.Now.ToString("dd.MM.yyyy - HH.mm");
                var file = System.IO.Path.Combine(dir, baseName + ext);
                for (int n = 2; File.Exists(file); n++)
                    file = System.IO.Path.Combine(dir, $"{baseName} ({n}){ext}");

                if (_activeTextBox != null) CommitText();
                var bmp = RenderFinal();
                if (fmt is "jpg" or "jpeg" or "bmp")
                    bmp = FlattenWhite(bmp); // bu biçimler saydamlık desteklemez
                using (bmp)
                    SaveWithFormat(bmp, file, fmt);

                App.Current.Notify(LangService.L("notif_saved_title"), file);
                Close();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    LangService.L("err_save") + ex.Message, "Wib'SS",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static void SaveWithFormat(SD.Bitmap bmp, string file, string fmt)
        {
            if (fmt is "jpeg" or "jpg")
            {
                // JPEG: yüksek kalite (95)
                System.Drawing.Imaging.ImageCodecInfo? codec = null;
                foreach (var c in System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders())
                    if (c.FormatID == System.Drawing.Imaging.ImageFormat.Jpeg.Guid)
                        codec = c;

                if (codec != null)
                {
                    using var ep = new System.Drawing.Imaging.EncoderParameters(1);
                    ep.Param[0] = new System.Drawing.Imaging.EncoderParameter(
                        System.Drawing.Imaging.Encoder.Quality, 95L);
                    bmp.Save(file, codec, ep);
                    return;
                }
            }

            var format = fmt switch
            {
                "png" => System.Drawing.Imaging.ImageFormat.Png,
                "bmp" => System.Drawing.Imaging.ImageFormat.Bmp,
                "tiff" => System.Drawing.Imaging.ImageFormat.Tiff,
                _ => System.Drawing.Imaging.ImageFormat.Jpeg
            };
            bmp.Save(file, format);
        }

        private async void DoRetake()
        {
            Hide();
            await Task.Delay(250); // pencerenin ekrandan tamamen silinmesini bekle

            CaptureResult newCap;
            try
            {
                newCap = CaptureService.Capture();
            }
            catch (Exception ex)
            {
                App.Current.Notify(LangService.L("notif_capture_fail"), ex.Message);
                Close();
                return;
            }

            var old = _cap;
            _cap = newCap;
            old.Dispose();

            // Durumu sıfırla
            CancelText();
            _sel = Rect.Empty;
            _dragging = false;
            _drawing = false;
            _freeDragging = false;
            _freePts.Clear();
            _selShape = SelShape.Rect; // varsayılan her zaman dikdörtgen
            _shapes.Clear();
            DrawCanvas.Children.Clear();
            _curPencil = null;
            _curRect = null;
            _curEllipse = null;
            _curArrow = null;
            BtnUndoStroke.IsEnabled = false;
            Toolbar.Visibility = Visibility.Collapsed;
            SetTool(Tool.None);
            UpdateShapeBar();

            ApplyCaptureSources();
            UpdateSelectionVisuals();
            HintPill.Visibility = Visibility.Visible;

            Show();
            ForceForeground();
        }

        // ---------- Klavye ----------

        private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            // Metin yazılırken: Enter onaylar, Esc iptal eder, diğer tuşlar kutuya gider
            if (_activeTextBox != null)
            {
                if (e.Key == Key.Escape) { CancelText(); e.Handled = true; }
                else if (e.Key == Key.Enter) { CommitText(); e.Handled = true; }
                return;
            }

            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
                return;
            }

            // Mod kısayolları: seçim şekilleri (1/2/3) ve çizim araçları (A/S/D/W)
            var keyNow = e.Key == Key.System ? e.SystemKey : e.Key;
            if (keyNow is not (Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
                or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin))
            {
                int vk = KeyInterop.VirtualKeyFromKey(keyNow);
                int mods = CurrentMods();
                var s = SettingsService.Current;

                if (s.ModSelectShapes)
                {
                    if (s.SelRectKey.Matches(vk, mods)) { SetSelShape(SelShape.Rect); e.Handled = true; return; }
                    if (s.SelEllipseKey.Matches(vk, mods)) { SetSelShape(SelShape.Ellipse); e.Handled = true; return; }
                    if (s.SelFreeKey.Matches(vk, mods)) { SetSelShape(SelShape.Free); e.Handled = true; return; }
                }

                if (s.ModPencilShape)
                {
                    if (s.ToolShapeKey.Matches(vk, mods))
                    {
                        // A: dikdörtgen, tekrar A: elips (döngü)
                        SetToolDirect(_tool == Tool.Rect ? Tool.Ellipse : Tool.Rect);
                        e.Handled = true; return;
                    }
                    if (s.ToolArrowKey.Matches(vk, mods)) { SetTool(Tool.Arrow); e.Handled = true; return; }
                    if (s.ToolTextKey.Matches(vk, mods)) { SetTool(Tool.Text); e.Handled = true; return; }
                    if (s.ToolPencilKey.Matches(vk, mods)) { SetTool(Tool.Pencil); e.Handled = true; return; }
                }
            }

            HandleCombo(e, isKeyUp: false);
        }

        private static int CurrentMods()
        {
            int mods = 0;
            var m = Keyboard.Modifiers;
            if ((m & ModifierKeys.Alt) != 0) mods |= 1;
            if ((m & ModifierKeys.Control) != 0) mods |= 2;
            if ((m & ModifierKeys.Shift) != 0) mods |= 4;
            if ((m & ModifierKeys.Windows) != 0) mods |= 8;
            return mods;
        }

        /// <summary>Aracı toggle olmadan doğrudan seçer (A tuşunun dikdörtgen↔elips geçişi için).</summary>
        private void SetToolDirect(Tool t)
        {
            _tool = Tool.None; // SetTool aynı araca basınca kapatır; önce sıfırla
            SetTool(t);
        }

        private void SetSelShape(SelShape shape)
        {
            if (shape == _selShape) { UpdateShapeBar(); return; }

            bool hadFree = _selShape == SelShape.Free;
            _selShape = shape;

            if (shape == SelShape.Free || hadFree)
            {
                // Serbest çizime geçişte (veya ondan çıkışta) mevcut seçim anlamını
                // yitirir: temiz başla
                _freePts.Clear();
                _sel = Rect.Empty;
                Toolbar.Visibility = Visibility.Collapsed;
                HintPill.Visibility = Visibility.Visible;
            }
            UpdateSelectionVisuals();
            UpdateShapeBar();
            if (HasSelection) ShowToolbar();
        }

        private void OnKeyUp(object sender, System.Windows.Input.KeyEventArgs e)
        {
            // PrtSc tuşu WPF'te yalnızca KeyUp üretir
            if (e.Key == Key.Snapshot)
                HandleCombo(e, isKeyUp: true);
        }

        private void HandleCombo(System.Windows.Input.KeyEventArgs e, bool isKeyUp)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
                or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
                return;

            int vk = KeyInterop.VirtualKeyFromKey(key);
            int mods = 0;
            var m = Keyboard.Modifiers;
            if ((m & ModifierKeys.Alt) != 0) mods |= 1;
            if ((m & ModifierKeys.Control) != 0) mods |= 2;
            if ((m & ModifierKeys.Shift) != 0) mods |= 4;
            if ((m & ModifierKeys.Windows) != 0) mods |= 8;

            var s = SettingsService.Current;
            if (s.EditorCopyHotkey.Matches(vk, mods)) { DoCopy(); e.Handled = true; }
            else if (s.EditorSaveHotkey.Matches(vk, mods)) { DoSave(); e.Handled = true; }
            else if (s.ModShareUpload && s.EditorShareHotkey.Matches(vk, mods)) { DoShare(); e.Handled = true; }
            else if (s.ModOcr && s.EditorOcrHotkey.Matches(vk, mods)) { DoOcr(); e.Handled = true; }
            else if (s.EditorRetakeHotkey.Matches(vk, mods)) { DoRetake(); e.Handled = true; }
        }

        // ---------- Düğmeler ----------

        private void BtnCopy_Click(object sender, RoutedEventArgs e) => DoCopy();
        private void BtnSave_Click(object sender, RoutedEventArgs e) => DoSave();
        private void BtnShare_Click(object sender, RoutedEventArgs e) => DoShare();
        private void BtnOcr_Click(object sender, RoutedEventArgs e) => DoOcr();
        private void BtnRetake_Click(object sender, RoutedEventArgs e) => DoRetake();
        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
        private void BtnPencil_Click(object sender, RoutedEventArgs e) => SetTool(Tool.Pencil);
        private void BtnRect_Click(object sender, RoutedEventArgs e) => SetTool(Tool.Rect);
        private void BtnEllipse_Click(object sender, RoutedEventArgs e) => SetTool(Tool.Ellipse);
        private void BtnArrow_Click(object sender, RoutedEventArgs e) => SetTool(Tool.Arrow);
        private void BtnHighlight_Click(object sender, RoutedEventArgs e) => SetTool(Tool.Highlight);
        private void BtnText_Click(object sender, RoutedEventArgs e) => SetTool(Tool.Text);
        private void BtnSelRect_Click(object sender, RoutedEventArgs e) => SetSelShape(SelShape.Rect);
        private void BtnSelEllipse_Click(object sender, RoutedEventArgs e) => SetSelShape(SelShape.Ellipse);
        private void BtnSelFree_Click(object sender, RoutedEventArgs e) => SetSelShape(SelShape.Free);
        private void BtnUndoStroke_Click(object sender, RoutedEventArgs e) => UndoStroke();
    }
}
