using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Pontual.Terminal.Shell;

/// <summary>
/// Caneta no print (02/12/2026, pedido do dono: "circular no print tipo com caneta"). Abre logo depois do recorte
/// (<see cref="ScreenSnip"/>) com a caneta vermelha pronta: a atendente circula ou risca o que quiser e, a cada traço,
/// o print com o desenho volta para a área de transferência (<see cref="Changed"/>). Não precisa clicar em copiar:
/// é só clicar fora e colar com Ctrl+V. Ctrl+Z desfaz; Esc fecha. Nada é gravado no disco.
/// </summary>
internal sealed class SnipEditor : Window
{
    private static readonly (string Name, Color Color)[] Pens =
    [
        ("Vermelho", Color.FromRgb(0xE5, 0x1C, 0x23)),
        ("Amarelo", Color.FromRgb(0xFF, 0xC4, 0x00)),
        ("Azul", Color.FromRgb(0x1E, 0x6F, 0xE8)),
        ("Verde", Color.FromRgb(0x1D, 0xA1, 0x4B)),
        ("Preto", Color.FromRgb(0x11, 0x11, 0x11)),
    ];

    private static SnipEditor? _current;

    private readonly BitmapSource _image;
    private readonly InkCanvas _ink;
    private readonly List<Border> _swatches = [];
    private readonly DateTime _openedAt = DateTime.UtcNow;
    private bool _closing;

    private SnipEditor(BitmapSource image, double dpiScale)
    {
        _image = image;
        Title = "Marcar o print";
        WindowStyle = WindowStyle.ToolWindow;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(0xF3, 0xF6, 0xFA));

        // Tamanho real do print, reduzido só se não couber em 80% da tela.
        var area = SystemParameters.WorkArea;
        var naturalWidth = image.PixelWidth / dpiScale;
        var naturalHeight = image.PixelHeight / dpiScale;
        var fit = Math.Min(1.0, Math.Min(area.Width * 0.8 / naturalWidth, (area.Height * 0.8 - 90) / naturalHeight));
        fit = Math.Max(0.05, fit);

        // O desenho fica em pixels do print: a cópia sai no tamanho original, com o traço do mesmo jeito que se vê na tela.
        _ink = new InkCanvas
        {
            Width = image.PixelWidth,
            Height = image.PixelHeight,
            Background = Brushes.Transparent,
            EditingMode = InkCanvasEditingMode.Ink,
            Cursor = Cursors.Pen,
            UseCustomCursor = true,
        };
        var penWidth = 3.5 * dpiScale / fit;
        _ink.DefaultDrawingAttributes = new DrawingAttributes
        {
            Color = Pens[0].Color,
            Width = penWidth,
            Height = penWidth,
            FitToCurve = true,
            StylusTip = StylusTip.Ellipse,
        };
        _ink.StrokeCollected += (_, _) => Publish();

        var picture = new Grid { Width = image.PixelWidth, Height = image.PixelHeight };
        picture.Children.Add(new Image { Source = image, Stretch = Stretch.Fill });
        picture.Children.Add(_ink);
        var view = new Viewbox
        {
            Width = naturalWidth * fit,
            Height = naturalHeight * fit,
            Stretch = Stretch.Fill,
            Child = picture,
        };

        var tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 8, 10, 8) };
        tools.Children.Add(new TextBlock { Text = "Caneta:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), FontSize = 13 });
        foreach (var (name, color) in Pens)
        {
            var swatch = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Background = new SolidColorBrush(color),
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(2),
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand,
                ToolTip = name,
            };
            swatch.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                Pick(swatch, color);
            };
            _swatches.Add(swatch);
            tools.Children.Add(swatch);
        }

        tools.Children.Add(Tool("Desfazer", "Ctrl+Z", Undo));
        tools.Children.Add(Tool("Apagar tudo", "Tira todos os desenhos", Clear));
        tools.Children.Add(Tool("Pronto", "O print com o desenho já está copiado: cole com Ctrl+V", SafeClose));
        Pick(_swatches[0], Pens[0].Color);

        var hint = new TextBlock
        {
            Text = "Desenhe com o mouse para circular ou marcar. O print já vai copiado com o desenho: é só colar com Ctrl+V.",
            Foreground = new SolidColorBrush(Color.FromRgb(0x4B, 0x55, 0x63)),
            FontSize = 12,
            Margin = new Thickness(10, 0, 10, 8),
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = Math.Max(420, naturalWidth * fit),
        };

        var root = new StackPanel();
        root.Children.Add(tools);
        root.Children.Add(hint);
        root.Children.Add(new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xB0, 0xBC, 0xCC)),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(10, 0, 10, 10),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = view,
        });
        Content = root;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                SafeClose();
            }
            else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control)
            {
                e.Handled = true;
                Undo();
            }
        };
        Deactivated += (_, _) =>
        {
            // Clicou em outro programa (para colar): fecha. Logo ao abrir, a troca de janelas do recorte ainda pode tirar o foco.
            if ((DateTime.UtcNow - _openedAt).TotalMilliseconds < 800)
            {
                Dispatcher.BeginInvoke(() =>
                {
                    if (!_closing)
                    {
                        Activate();
                    }
                });
                return;
            }

            SafeClose();
        };
        Closed += (_, _) =>
        {
            if (_current == this)
            {
                _current = null;
            }
        };
    }

    /// <summary>A cada mudança no desenho: o print com o desenho, para voltar à área de transferência.</summary>
    public event Action<BitmapSource>? Changed;

    /// <summary>Abre a caneta sobre o print (fecha a anterior, se houver).</summary>
    public static SnipEditor Open(BitmapSource image, double dpiScale)
    {
        _current?.SafeClose();
        var editor = new SnipEditor(image, dpiScale);
        _current = editor;
        return editor;
    }

    public static void CloseCurrent() => _current?.SafeClose();

    public void ShowFront()
    {
        Show();
        Activate();
        NativeMethods.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle);
    }

    private Button Tool(string text, string tip, Action action)
    {
        var button = new Button
        {
            Content = text,
            ToolTip = tip,
            Padding = new Thickness(10, 3, 10, 3),
            Margin = new Thickness(8, 0, 0, 0),
            Cursor = Cursors.Hand,
            Focusable = false,
        };
        button.Click += (_, _) => action();
        return button;
    }

    private void Pick(Border swatch, Color color)
    {
        _ink.DefaultDrawingAttributes.Color = color;
        foreach (var s in _swatches)
        {
            s.BorderBrush = s == swatch ? Brushes.Black : Brushes.White;
        }
    }

    private void Undo()
    {
        if (_ink.Strokes.Count > 0)
        {
            _ink.Strokes.RemoveAt(_ink.Strokes.Count - 1);
            Publish();
        }
    }

    private void Clear()
    {
        if (_ink.Strokes.Count > 0)
        {
            _ink.Strokes.Clear();
            Publish();
        }
    }

    /// <summary>O print com os traços, no tamanho original.</summary>
    private void Publish()
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(_image, new Rect(0, 0, _image.PixelWidth, _image.PixelHeight));
            _ink.Strokes.Draw(dc);
        }

        var result = new RenderTargetBitmap(_image.PixelWidth, _image.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        Changed?.Invoke(result);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Pelo X também: perder o foco enquanto fecha não pode pedir outro fechamento.
        _closing = true;
        base.OnClosing(e);
    }

    private void SafeClose()
    {
        if (!_closing)
        {
            _closing = true;
            Close();
        }
    }
}
