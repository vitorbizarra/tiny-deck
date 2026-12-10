using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using TinyDeck.Native;
using TinyDeck.Views;
using static TinyDeck.Native.Win32;

namespace TinyDeck.Taskbar;

/// <summary>
/// Coloca o widget dentro da barra de tarefas e o mantém lá.
///
/// Modo "child" (padrão): a janela WPF vira filha de Shell_TrayWnd via SetParent,
/// então se move, some em tela cheia e se esconde junto com a barra.
/// Modo "overlay" (--overlay, ou se o SetParent falhar): janela de nível superior
/// cujo "dono" é a barra, então fica sempre por cima dela.
///
/// Windows 10: encolhe a lista de apps (MSTaskSwWClass) para abrir espaço.
/// Windows 11: a barra é XAML e não dá para empurrar os ícones; o widget fica
/// no espaço livre ao lado da bandeja do sistema.
///
/// Nada disso é API oficial: um timer reaplica o layout porque o Explorer
/// recalcula a barra quando janelas abrem/fecham, e o widget é recriado se o
/// Explorer reiniciar.
/// </summary>
internal sealed class TaskbarHost : IDisposable
{
    readonly Func<TaskbarWidgetWindow> _createWidget;
    readonly bool _forceOverlay;
    readonly DispatcherTimer _timer;

    TaskbarWidgetWindow? _widget;
    IntPtr _widgetHwnd;
    IntPtr _tray;
    bool _overlay;
    RECT _lastPlacement;
    IntPtr _shrunkRebar, _shrunkTasks;
    int _tick;
    bool? _lightTheme;

    public static bool IsWindows11 => Environment.OSVersion.Version.Build >= 22000;

    public TaskbarHost(Func<TaskbarWidgetWindow> createWidget, bool forceOverlay)
    {
        _createWidget = createWidget;
        _forceOverlay = forceOverlay;
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += (_, _) => Update();
    }

    public RECT WidgetScreenRect => GetWindowRect(_widgetHwnd, out var r) ? r : default;
    public RECT TaskbarScreenRect => GetWindowRect(_tray, out var r) ? r : default;

    public void Start()
    {
        Log.Info($"Iniciando. Windows build {Environment.OSVersion.Version.Build}, modo {(_forceOverlay ? "overlay" : "child")}.");
        Update();
        _timer.Start();
    }

    void Update()
    {
        try
        {
            var tray = FindWindow("Shell_TrayWnd", null);
            if (tray == IntPtr.Zero) return; // Explorer fora do ar: tenta de novo no próximo tick.

            if (_widget is null || !IsWindow(_widgetHwnd)) CreateWidget();
            if (tray != _tray) Attach(tray);

            UpdateTheme();
            Layout();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "taskbar");
        }
    }

    void CreateWidget()
    {
        var w = _createWidget();
        w.Closed += (_, _) =>
        {
            // Fechado por fora (ex.: Explorer reiniciou e destruiu a janela pai).
            if (!ReferenceEquals(w, _widget)) return;
            _widget = null;
            _widgetHwnd = IntPtr.Zero;
            _tray = IntPtr.Zero;
        };
        w.Show();
        _widget = w;
        _widgetHwnd = new WindowInteropHelper(w).Handle;
        _tray = IntPtr.Zero;
        _lightTheme = null;
    }

    void Attach(IntPtr tray)
    {
        _tray = tray;
        _lastPlacement = default;
        _shrunkRebar = _shrunkTasks = IntPtr.Zero;
        _overlay = _forceOverlay;

        if (!_overlay)
        {
            uint style = GetStyle(_widgetHwnd, GWL_STYLE);
            SetStyle(_widgetHwnd, GWL_STYLE, (style & ~WS_POPUP) | WS_CHILD);
            Marshal.SetLastPInvokeError(0);
            if (SetParent(_widgetHwnd, tray) == IntPtr.Zero && Marshal.GetLastPInvokeError() != 0)
            {
                Log.Info($"SetParent falhou (erro {Marshal.GetLastPInvokeError()}); usando modo overlay.");
                SetStyle(_widgetHwnd, GWL_STYLE, style);
                _overlay = true;
            }
        }

        if (_overlay)
            SetWindowLongPtr(_widgetHwnd, GWLP_HWNDPARENT, tray);

        Log.Info($"Widget anexado à barra ({(_overlay ? "overlay" : "child")}).");
    }

    void Layout()
    {
        if (_widget is null || !GetWindowRect(_tray, out var bar)) return;

        if (bar.Width <= bar.Height)
        {
            // Barra vertical (só possível no Win10): ainda não suportado.
            ShowWindow(_widgetHwnd, SW_HIDE);
            _lastPlacement = default;
            return;
        }

        double scale = ScaleFor(_tray);
        int width = (int)Math.Ceiling(_widget.PreferredWidthDip * scale);

        RECT target;
        if (IsWindows11 || !TryPlaceWindows10(width, out target))
            target = PlaceNextToTray(bar, width, scale);

        if (!_overlay) MapWindowPoints(IntPtr.Zero, _tray, ref target, 2);

        if (target == _lastPlacement && IsWindowVisible(_widgetHwnd))
        {
            if (_overlay) SetWindowPos(_widgetHwnd, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            return;
        }

        SetWindowPos(_widgetHwnd, HWND_TOP, target.Left, target.Top, target.Width, target.Height,
            SWP_NOACTIVATE | SWP_SHOWWINDOW);
        _lastPlacement = target;
    }

    /// <summary>Win10: encolhe a lista de apps e ocupa o espaço liberado à direita dela.</summary>
    bool TryPlaceWindows10(int width, out RECT target)
    {
        target = default;
        var rebar = FindWindowEx(_tray, IntPtr.Zero, "ReBarWindow32", null);
        var tasks = rebar == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(rebar, IntPtr.Zero, "MSTaskSwWClass", null);
        if (tasks == IntPtr.Zero || !GetWindowRect(rebar, out var rb) || !GetWindowRect(tasks, out var ts))
            return false;

        int desired = rb.Right - ts.Left - width;
        if (desired < 100) return false;

        if (ts.Width != desired)
        {
            var rel = ts;
            MapWindowPoints(IntPtr.Zero, rebar, ref rel, 2);
            MoveWindow(tasks, rel.Left, rel.Top, desired, rel.Height, true);
            _shrunkRebar = rebar;
            _shrunkTasks = tasks;
        }

        target = new RECT(rb.Right - width, rb.Top, rb.Right, rb.Bottom);
        return true;
    }

    /// <summary>Win11 (ou fallback): logo à esquerda da bandeja do sistema.</summary>
    RECT PlaceNextToTray(RECT bar, int width, double scale)
    {
        var notify = FindWindowEx(_tray, IntPtr.Zero, "TrayNotifyWnd", null);
        int right = notify != IntPtr.Zero && GetWindowRect(notify, out var n) && n.Width > 0
            ? n.Left
            : bar.Right - (int)(240 * scale);
        right -= (int)(4 * scale);
        return new RECT(right - width, bar.Top, right, bar.Bottom);
    }

    void UpdateTheme()
    {
        if (_tick++ % 10 != 0 && _lightTheme is not null) return;
        bool light = Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "SystemUsesLightTheme", 0) is int v && v == 1;
        if (light == _lightTheme) return;
        _lightTheme = light;
        _widget?.ApplyTheme(light);
    }

    void RestoreTaskList()
    {
        if (_shrunkTasks == IntPtr.Zero || !IsWindow(_shrunkTasks)) return;
        if (!GetWindowRect(_shrunkRebar, out var rb) || !GetWindowRect(_shrunkTasks, out var ts)) return;
        var rel = ts;
        MapWindowPoints(IntPtr.Zero, _shrunkRebar, ref rel, 2);
        MoveWindow(_shrunkTasks, rel.Left, rel.Top, rb.Right - ts.Left, rel.Height, true);
        _shrunkTasks = IntPtr.Zero;
    }

    public void Dispose()
    {
        _timer.Stop();
        try { RestoreTaskList(); } catch (Exception ex) { Log.Error(ex, "restaurar barra"); }

        var w = _widget;
        _widget = null;
        try { w?.Close(); } catch { /* encerrando */ }
    }
}
