using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Pontual.Terminal.Shell;

/// <summary>
/// Recorte da tela igual ao Win+Shift+S do Windows (02/12/2026, caso Sarah: o Lightshot só pegava uma parte da tela).
/// A tela congela e escurece em todos os monitores; a atendente arrasta o mouse para escolher a área, inclusive atravessando
/// de um monitor para o outro, e o recorte vai para a área de transferência. Esc ou o botão direito cancelam.
/// Tudo em pixels reais: monitores com escala diferente (100% e 125%) não deixam pedaço de fora.
/// Nada é gravado no disco.
/// </summary>
internal sealed class ScreenSnip
{
    private const int MinSize = 4;

    private static ScreenSnip? _current;

    private readonly BitmapSource _desktop;
    private readonly NativeMethods.Rect _bounds;
    private readonly Action<BitmapSource> _done;
    private readonly List<SnipWindow> _windows = [];
    private NativeMethods.CursorPoint? _start;
    private NativeMethods.Rect _selection;
    private bool _closed;

    private ScreenSnip(BitmapSource desktop, NativeMethods.Rect bounds, Action<BitmapSource> done)
    {
        _desktop = desktop;
        _bounds = bounds;
        _done = done;
    }

    public static bool IsOpen => _current is not null;

    /// <summary>Congela a tela e abre o recorte; <paramref name="done"/> recebe a área escolhida (não é chamado se cancelar).</summary>
    public static void Start(Action<BitmapSource> done)
    {
        if (_current is not null)
        {
            return;
        }

        var (image, bounds) = ScreenCapture.Desktop();
        _current = new ScreenSnip(image, bounds, done);
        _current.Show();
    }

    public static void Cancel() => _current?.Close();

    private void Show()
    {
        var monitors = new List<NativeMethods.Rect>();
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr _, IntPtr _, ref NativeMethods.Rect r, IntPtr _) =>
        {
            monitors.Add(r);
            return true;
        }, IntPtr.Zero);

        foreach (var m in monitors)
        {
            var window = new SnipWindow(this, m);
            _windows.Add(window);
            window.Show();
        }

        if (_windows.Count == 0)
        {
            Close();
            return;
        }

        _windows[0].Activate();
        NativeMethods.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(_windows[0]).Handle);
    }

    private void Close()
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        _current = null;
        foreach (var window in _windows)
        {
            window.Close();
        }

        _windows.Clear();
    }

    private static NativeMethods.CursorPoint Cursor() =>
        ScreenCapture.Physical(() =>
        {
            NativeMethods.GetCursorPos(out var p);
            return p;
        });

    private void Begin(SnipWindow window)
    {
        _start = Cursor();
        window.CaptureMouse();
        Move();
    }

    private void Move()
    {
        if (_start is not { } s)
        {
            return;
        }

        var p = Cursor();
        _selection = new NativeMethods.Rect
        {
            Left = Math.Max(_bounds.Left, Math.Min(s.X, p.X)),
            Top = Math.Max(_bounds.Top, Math.Min(s.Y, p.Y)),
            Right = Math.Min(_bounds.Right, Math.Max(s.X, p.X) + 1),
            Bottom = Math.Min(_bounds.Bottom, Math.Max(s.Y, p.Y) + 1),
        };
        foreach (var window in _windows)
        {
            window.Draw(_selection);
        }
    }

    private void End(SnipWindow window)
    {
        if (_start is null)
        {
            return;
        }

        Move();
        window.ReleaseMouseCapture();
        _start = null;
        var width = _selection.Right - _selection.Left;
        var height = _selection.Bottom - _selection.Top;
        if (width < MinSize || height < MinSize)
        {
            // Só um clique: continua esperando a área, como o Windows.
            foreach (var w in _windows)
            {
                w.Draw(null);
            }

            return;
        }

        var cut = new CroppedBitmap(_desktop, new Int32Rect(_selection.Left - _bounds.Left, _selection.Top - _bounds.Top, width, height));
        cut.Freeze();
        Close();
        _done(cut);
    }

    /// <summary>A cobertura de um monitor: a foto congelada, a sombra e o retângulo escolhido.</summary>
    private sealed class SnipWindow : Window
    {
        private static readonly Brush Shade = Frozen(new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)));

        private readonly ScreenSnip _owner;
        private readonly Image _image = new() { Stretch = Stretch.Fill };
        private readonly Path _shade = new() { Fill = Shade, IsHitTestVisible = false };
        private readonly Rectangle _border = new() { Stroke = Brushes.White, StrokeThickness = 1, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        private readonly Border _hint;
        private readonly NativeMethods.Rect _monitor;
        private NativeMethods.Rect _physical;

        /// <param name="monitor">As medidas do monitor como o Windows as dá ao Terminal (as mesmas que o SetWindowPos usa).</param>
        public SnipWindow(ScreenSnip owner, NativeMethods.Rect monitor)
        {
            _monitor = monitor;
            _owner = owner;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = true;
            Topmost = true;
            Background = Brushes.Black;
            Cursor = Cursors.Cross;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Width = 200;
            Height = 200;
            RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);

            _hint = new Border
            {
                Background = Frozen(new SolidColorBrush(Color.FromArgb(0xE6, 0x1F, 0x29, 0x37))),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16, 9, 16, 9),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 24, 0, 0),
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = "Arraste o mouse para escolher a área do print (pode passar de um monitor para o outro). Esc cancela.",
                    Foreground = Brushes.White,
                    FontSize = 14,
                },
            };

            var canvas = new Canvas { IsHitTestVisible = false };
            canvas.Children.Add(_border);
            var root = new Grid();
            root.Children.Add(_image);
            root.Children.Add(_shade);
            root.Children.Add(canvas);
            root.Children.Add(_hint);
            Content = root;

            // Encaixa no monitor pelas medidas do próprio Windows: Left/Top do WPF erram de monitor quando as escalas são diferentes.
            SourceInitialized += (_, _) => Cover();
            Loaded += (_, _) =>
            {
                Cover();
                Place();
            };
            SizeChanged += (_, _) => Place();
            MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                _owner.Begin(this);
            };
            MouseMove += (_, _) => _owner.Move();
            MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                _owner.End(this);
            };
            MouseRightButtonDown += (_, e) =>
            {
                e.Handled = true;
                _owner.Close();
            };
            PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    _owner.Close();
                }
            };
        }

        private void Cover()
        {
            var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero)
            {
                NativeMethods.SetWindowPos(handle, new IntPtr(-1) /* sempre por cima */, _monitor.Left, _monitor.Top,
                    _monitor.Right - _monitor.Left, _monitor.Bottom - _monitor.Top, 0);
            }
        }

        /// <summary>Onde a janela ficou de fato, em pixels reais, e o pedaço da foto que cabe nela.</summary>
        private void Place()
        {
            var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero || ActualWidth <= 0 || ActualHeight <= 0)
            {
                return;
            }

            _physical = ScreenCapture.Physical(() =>
            {
                NativeMethods.GetWindowRect(handle, out var r);
                return r;
            });
            var b = _owner._bounds;
            var left = Math.Max(_physical.Left, b.Left);
            var top = Math.Max(_physical.Top, b.Top);
            var right = Math.Min(_physical.Right, b.Right);
            var bottom = Math.Min(_physical.Bottom, b.Bottom);
            if (right > left && bottom > top)
            {
                var piece = new CroppedBitmap(_owner._desktop, new Int32Rect(left - b.Left, top - b.Top, right - left, bottom - top));
                piece.Freeze();
                _image.Source = piece;
            }

            Draw(_owner._start is null ? null : _owner._selection);
        }

        /// <summary>Escurece tudo menos o retângulo escolhido (pixels reais da tela inteira).</summary>
        public void Draw(NativeMethods.Rect? selection)
        {
            var full = new Rect(0, 0, ActualWidth, ActualHeight);
            var pw = _physical.Right - _physical.Left;
            var ph = _physical.Bottom - _physical.Top;
            Rect? local = null;
            if (selection is { } s && pw > 0 && ph > 0)
            {
                var sx = ActualWidth / pw;
                var sy = ActualHeight / ph;
                var r = new Rect((s.Left - _physical.Left) * sx, (s.Top - _physical.Top) * sy, (s.Right - s.Left) * sx, (s.Bottom - s.Top) * sy);
                r.Intersect(full);
                local = r.IsEmpty ? null : r;
            }

            _hint.Visibility = selection is null ? Visibility.Visible : Visibility.Collapsed;
            if (local is { } l)
            {
                _shade.Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(full), new RectangleGeometry(l));
                Canvas.SetLeft(_border, l.Left);
                Canvas.SetTop(_border, l.Top);
                _border.Width = l.Width;
                _border.Height = l.Height;
                _border.Visibility = Visibility.Visible;
            }
            else
            {
                _shade.Data = new RectangleGeometry(full);
                _border.Visibility = Visibility.Collapsed;
            }
        }

        private static Brush Frozen(Brush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
