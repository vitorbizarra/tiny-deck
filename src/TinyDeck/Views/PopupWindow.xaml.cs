using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using TinyDeck.Native;
using TinyDeck.ViewModels;
using static TinyDeck.Native.Win32;

namespace TinyDeck.Views;

/// <summary>Painel de detalhes que abre logo acima (ou abaixo) da barra de tarefas.</summary>
public partial class PopupWindow : Window
{
    readonly AppState _state;
    DateTime _lastHiddenUtc;
    bool _seeking;

    RECT _anchor, _taskbar;

    public PopupWindow(AppState state)
    {
        InitializeComponent();
        _state = state;
        DataContext = state;
        ApplyTheme();
        Deactivated += (_, _) => HidePopup();
        // Trocar de tela muda a altura: mantém o popup encostado na barra.
        SizeChanged += (_, _) =>
        {
            if (IsVisible) PositionNear(new WindowInteropHelper(this).Handle, _anchor, _taskbar);
        };
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            SetStyle(hwnd, GWL_EXSTYLE, GetStyle(hwnd, GWL_EXSTYLE) | WS_EX_TOOLWINDOW);
        };
        state.Media.PropertyChanged += OnMediaChanged;
        state.Settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SettingsVm.Theme) or nameof(SettingsVm.Accent)) ApplyTheme();
        };
        SeekBar.ValueChanged += (_, _) =>
        {
            // Enquanto arrasta, o tempo mostra para onde a música vai.
            if (_seeking)
                PositionLabel.SetCurrentValue(TextBlock.TextProperty, Format(_state.Media.Duration * SeekBar.Value));
        };
    }

    void ApplyTheme() => Theme.Apply(this, Theme.IsLight(_state.Settings.Theme), _state.Settings.Accent);

    void OnMediaChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MediaVm.Progress) && !_seeking)
            SeekBar.SetCurrentValue(System.Windows.Controls.Primitives.RangeBase.ValueProperty, _state.Media.Progress);
    }

    void SeekBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (SeekBar.IsEnabled) _seeking = true;
    }

    async void SeekBar_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_seeking) return;
        _seeking = false;
        if (_state.Media.SeekTo is { } seek) await seek(SeekBar.Value);
    }

    void SeekBar_LostMouseCapture(object sender, MouseEventArgs e)
    {
        // Arraste cancelado (ex.: o popup perdeu o foco): volta a seguir a música.
        if (_seeking && Mouse.LeftButton != MouseButtonState.Pressed) _seeking = false;
    }

    static string Format(TimeSpan t) =>
        t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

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

        Open(anchor, taskbar);
    }

    /// <summary>Abre (ou mantém aberto) o popup já na tela de configurações.</summary>
    public void ShowSettings(RECT anchor, RECT taskbar)
    {
        ShowView(settings: true);
        if (IsVisible) Activate();
        else Open(anchor, taskbar);
    }

    void Open(RECT anchor, RECT taskbar)
    {
        _anchor = anchor;
        _taskbar = taskbar;
        ApplyTheme(); // o tema do Windows pode ter mudado desde a última vez
        SeekBar.SetCurrentValue(System.Windows.Controls.Primitives.RangeBase.ValueProperty, _state.Media.Progress);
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
        _seeking = false;
        Hide();
        ShowView(settings: false); // na próxima abertura, volta para a tela principal
        _lastHiddenUtc = DateTime.UtcNow;
    }

    void ShowView(bool settings)
    {
        SettingsView.Visibility = settings ? Visibility.Visible : Visibility.Collapsed;
        MainView.Visibility = settings ? Visibility.Collapsed : Visibility.Visible;
    }

    void Settings_Click(object sender, RoutedEventArgs e) => ShowView(settings: true);

    void Back_Click(object sender, RoutedEventArgs e) => ShowView(settings: false);

    void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        if (SettingsView.IsVisible) ShowView(settings: false);
        else HidePopup();
    }
}
