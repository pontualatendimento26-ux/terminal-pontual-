using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Pontual.Terminal.Shell;

/// <summary>
/// Janelas de arquivos (02/12/2026). Na conta bloqueada, a pasta de arquivos (botão Arquivos da barra, que abre o
/// Explorador) e a janela de escolher arquivo (anexar num site, abrir no Excel) abriam maximizadas, cobrindo a tela,
/// e a atendente não conseguia mudar o tamanho: até o "restaurar" voltava ao tamanho da tela inteira, que o Windows
/// guardou. Aqui o Windows avisa quando uma delas aparece; se veio cobrindo a tela, ela ganha um tamanho normal (cerca de
/// 70% da tela, no meio), com borda para arrastar, e esse passa a ser o tamanho do "restaurar".
/// Só logo ao abrir: se a atendente maximizar depois, fica como ela quis.
/// </summary>
public partial class MainWindow
{
    private IntPtr _dialogHook;
    private NativeMethods.WinEventProc? _dialogProc;
    private readonly HashSet<IntPtr> _dialogsSeen = new();

    private void WatchFileDialogs()
    {
        if (_dialogHook != IntPtr.Zero)
        {
            return;
        }

        _dialogProc = (_, _, handle, idObject, idChild, _, _) =>
        {
            if (idObject != 0 || idChild != 0 || handle == IntPtr.Zero)
            {
                return;
            }

            // #32770: janelas de diálogo (a de escolher arquivo é uma delas); CabinetWClass: a pasta do Explorador.
            // Avisos pequenos também são #32770, mas nunca cobrem a tela e por isso não são tocados.
            var name = ClassName(handle);
            if (name is not ("#32770" or "CabinetWClass") || !_dialogsSeen.Add(handle))
            {
                return;
            }

            if (_dialogsSeen.Count > 500)
            {
                _dialogsSeen.RemoveWhere(h => !NativeMethods.IsWindow(h));
            }

            // A janela pode maximizar (ou o Explorador aplicar o tamanho guardado) logo depois de aparecer.
            var checks = 0;
            var timer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher) { Interval = TimeSpan.FromMilliseconds(200) };
            timer.Tick += (_, _) =>
            {
                checks++;
                timer.Interval = TimeSpan.FromMilliseconds(600);
                if (FitFileWindow(handle, name) || checks >= 2)
                {
                    timer.Stop();
                }
            };
            timer.Start();
        };
        _dialogHook = NativeMethods.SetWinEventHook(NativeMethods.EventObjectShow, NativeMethods.EventObjectShow, IntPtr.Zero, _dialogProc,
            0, 0, NativeMethods.WinEventOutOfContext);
        if (_dialogHook == IntPtr.Zero)
        {
            Log.Info("Não deu para receber o aviso das janelas de arquivos.");
        }
    }

    /// <summary>Devolve true quando ajustou a janela.</summary>
    private static bool FitFileWindow(IntPtr handle, string name)
    {
        if (!NativeMethods.IsWindow(handle) || !NativeMethods.IsWindowVisible(handle))
        {
            return false;
        }

        var monitor = NativeMethods.MonitorFromWindow(handle, NativeMethods.MonitorDefaultToNearest);
        var info = new NativeMethods.MonitorInfo { Size = Marshal.SizeOf<NativeMethods.MonitorInfo>() };
        if (monitor == IntPtr.Zero || !NativeMethods.GetMonitorInfo(monitor, ref info) || !NativeMethods.GetWindowRect(handle, out var rect))
        {
            return false;
        }

        var work = info.Work;
        var workWidth = work.Right - work.Left;
        var workHeight = work.Bottom - work.Top;
        var zoomed = NativeMethods.IsZoomed(handle);
        var covers = rect.Right - rect.Left >= workWidth - 16 && rect.Bottom - rect.Top >= workHeight - 16;
        if (!zoomed && !covers)
        {
            return false;
        }

        var width = Math.Min(workWidth, Math.Max(800, workWidth * 7 / 10));
        var height = Math.Min(workHeight, Math.Max(520, workHeight * 3 / 4));
        var left = work.Left + (workWidth - width) / 2;
        var top = work.Top + (workHeight - height) / 2;

        // Borda de arrastar e botões de maximizar/restaurar, caso tenham sumido.
        var style = NativeMethods.GetWindowLong(handle, NativeMethods.GwlStyle);
        NativeMethods.SetWindowLong(handle, NativeMethods.GwlStyle, style | NativeMethods.WsThickFrame | NativeMethods.WsMaximizeBox | NativeMethods.WsMinimizeBox);

        // O tamanho "normal" guardado na janela vira o novo: o restaurar não volta mais à tela inteira.
        var placement = new NativeMethods.WindowPlacement { Length = Marshal.SizeOf<NativeMethods.WindowPlacement>() };
        if (NativeMethods.GetWindowPlacement(handle, ref placement))
        {
            // Coordenadas da área de trabalho do monitor principal, como o Windows usa aqui.
            var primary = PrimaryWorkOrigin();
            placement.ShowCmd = NativeMethods.SwShowNormal;
            placement.Flags = 0;
            placement.NormalPosition = new NativeMethods.Rect
            {
                Left = left - primary.X,
                Top = top - primary.Y,
                Right = left - primary.X + width,
                Bottom = top - primary.Y + height,
            };
            NativeMethods.SetWindowPlacement(handle, ref placement);
        }
        else if (zoomed)
        {
            NativeMethods.ShowWindow(handle, NativeMethods.SwRestore);
        }

        NativeMethods.SetWindowPos(handle, IntPtr.Zero, left, top, width, height, NativeMethods.SwpNoZOrder | NativeMethods.SwpFrameChanged);
        Log.Info($"Janela de arquivos ({name}) veio cobrindo a tela; ficou com {width}x{height}.");
        return true;
    }

    private static NativeMethods.Point PrimaryWorkOrigin()
    {
        var monitor = NativeMethods.MonitorFromPoint(new NativeMethods.Point { X = 0, Y = 0 }, NativeMethods.MonitorDefaultToPrimary);
        var info = new NativeMethods.MonitorInfo { Size = Marshal.SizeOf<NativeMethods.MonitorInfo>() };
        return monitor != IntPtr.Zero && NativeMethods.GetMonitorInfo(monitor, ref info)
            ? new NativeMethods.Point { X = info.Work.Left, Y = info.Work.Top }
            : new NativeMethods.Point();
    }

    private void StopFileDialogWatch()
    {
        if (_dialogHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_dialogHook);
            _dialogHook = IntPtr.Zero;
        }
    }
}

internal static partial class NativeMethods
{
    public const int GwlStyle = -16;
    public const int WsThickFrame = 0x00040000;
    public const int WsMaximizeBox = 0x00010000;
    public const int WsMinimizeBox = 0x00020000;
    public const uint SwpFrameChanged = 0x0020;
    public const int SwShowNormal = 1;
    public const uint MonitorDefaultToPrimary = 1;

    [StructLayout(LayoutKind.Sequential)]
    public struct WindowPlacement
    {
        public int Length;
        public int Flags;
        public int ShowCmd;
        public Point MinPosition;
        public Point MaxPosition;
        public Rect NormalPosition;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsZoomed(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll", EntryPoint = "GetWindowRect")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowPlacement(IntPtr hWnd, ref WindowPlacement placement);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetWindowPlacement(IntPtr hWnd, ref WindowPlacement placement);

    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromPoint(Point point, uint flags);
}
