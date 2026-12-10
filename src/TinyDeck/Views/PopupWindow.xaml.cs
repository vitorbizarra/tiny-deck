using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using TinyDeck.Native;
using TinyDeck.ViewModels;
using static TinyDeck.Native.Win32;

namespace TinyDeck.Views;

/// <summary>Painel de detalhes que abre logo acima (ou abaixo) da barra de tarefas.</summary>
public partial class PopupWindow : Window
{
    DateTime _lastHiddenUtc;

    public PopupWindow(AppState state)
    {
        InitializeComponent();
        DataContext = state;
        Deactivated += (_, _) => HidePopup();
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            SetStyle(hwnd, GWL_EXSTYLE, GetStyle(hwnd, GWL_EXSTYLE) | WS_EX_TOOLWINDOW);
        };
    }

    public void Toggle(RECT anchor, RECT taskbar)
    {
        if (IsVisible)
        {
            HidePopup();
            return;
        }

        // Clicar no widget com o popup aberto tira o foco do popup (que se esconde)
        // antes do clique chegar aqui; sem isto ele reabriria na mesma hora.
        if ((DateTime.UtcNow - _lastHiddenUtc).TotalMilliseconds < 300) return;

        Opacity = 0;
        Show();
        UpdateLayout();

        var hwnd = new WindowInteropHelper(this).Handle;
        // Duas passadas: se o popup mudar de monitor (DPI diferente), o tamanho muda.
        for (int pass = 0; pass < 2; pass++)
        {
            PositionNear(hwnd, anchor, taskbar);
            UpdateLayout();
        }

        Opacity = 1;
        Activate();
    }

    void PositionNear(IntPtr hwnd, RECT anchor, RECT taskbar)
    {
        double scale = ScaleFor(hwnd);
        int w = (int)Math.Round(ActualWidth * scale);
        int h = (int)Math.Round(ActualHeight * scale);

        var monitor = MonitorFromRect(ref anchor, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(monitor, ref info);
        var work = info.rcWork;
        var screen = info.rcMonitor;

        int x = (anchor.Left + anchor.Right) / 2 - w / 2;
        x = Math.Clamp(x, work.Left, Math.Max(work.Left, work.Right - w));

        bool taskbarAtBottom = taskbar.Top >= (screen.Top + screen.Bottom) / 2;
        int y = taskbarAtBottom
            ? Math.Min(work.Bottom, taskbar.Top) - h
            : Math.Max(work.Top, taskbar.Bottom);

        SetWindowPos(hwnd, HWND_TOPMOST, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
    }

    void HidePopup()
    {
        if (!IsVisible) return;
        Hide();
        _lastHiddenUtc = DateTime.UtcNow;
    }

    void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) HidePopup();
    }
}
