using System.Windows;
using TinyDeck.Localization;
using TinyDeck.Services;
using TinyDeck.Taskbar;
using TinyDeck.ViewModels;
using TinyDeck.Views;

namespace TinyDeck;

public partial class App : Application
{
    Mutex? _singleInstance;
    bool _ownsMutex;
    TaskbarHost? _host;
    MediaService? _media;
    BluetoothService? _bluetooth;
    UpdateService? _updates;
    PopupWindow? _popup;
    EventWaitHandle? _exitSignal;
    RegisteredWaitHandle? _exitWait;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, a) => { Log.Error(a.Exception, "UI"); a.Handled = true; };
        TaskScheduler.UnobservedTaskException += (_, a) => { Log.Error(a.Exception, "task"); a.SetObserved(); };

        _singleInstance = new Mutex(true, @"Local\TinyDeck.SingleInstance", out _ownsMutex);
        if (!_ownsMutex)
        {
            Shutdown();
            return;
        }

        // O instalador sinaliza este evento para pedir que o app saia antes de atualizar/desinstalar.
        _exitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, AppLifetime.ExitEventName);
        _exitWait = ThreadPool.RegisterWaitForSingleObject(_exitSignal,
            (_, _) => Dispatcher.InvokeAsync(Shutdown), null, Timeout.Infinite, executeOnlyOnce: true);

        var state = new AppState(SettingsVm.Load());
        _state = state;
        Loc.Instance.Apply(state.Settings.Language);
        state.Settings.PropertyChanged += (_, a) =>
        {
            if (a.PropertyName == nameof(SettingsVm.Language)) Loc.Instance.Apply(state.Settings.Language);
        };
        _popup = new PopupWindow(state);

        // --overlay vale só para esta execução; a configuração "por cima da barra" é permanente.
        bool overlay = e.Args.Contains("--overlay", StringComparer.OrdinalIgnoreCase);
        _host = new TaskbarHost(() =>
        {
            var w = new TaskbarWidgetWindow(state);
            w.Clicked += (_, _) => _popup.Toggle(_host!.WidgetScreenRect, _host.TaskbarScreenRect);
            w.ExitRequested += (_, _) => Shutdown();
            w.SettingsRequested += (_, check) => OpenSettings(check);
            w.ContentChanged += (_, _) => _host?.RequestLayout();
            return w;
        }, state.Settings, overlay);
        _host.Start();

        _media = new MediaService(state, Dispatcher);
        _bluetooth = new BluetoothService(state, Dispatcher);
        _updates = new UpdateService(state.AppInfo, state.Settings, Dispatcher, beforeRestart: () => _host?.Dispose());
        await StartSafely("mídia", _media.StartAsync);
        await StartSafely("bluetooth", _bluetooth.StartAsync);
        await StartSafely("atualizações", _updates.StartAsync);
    }

    AppState? _state;

    /// <summary>Configurações ficam dentro do popup, acima do widget.</summary>
    void OpenSettings(bool checkUpdates)
    {
        if (_state is null || _popup is null || _host is null) return;
        _popup.ShowSettings(_host.WidgetScreenRect, _host.TaskbarScreenRect);

        if (checkUpdates && _state.AppInfo.CheckUpdatesCommand is { } check && check.CanExecute(null))
            check.Execute(null);
    }

    static async Task StartSafely(string name, Func<Task> start)
    {
        try { await start(); }
        catch (Exception ex) { Log.Error(ex, $"iniciar {name}"); }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Devolve o espaço da lista de apps antes de sair.
        _host?.Dispose();
        _media?.Dispose();
        _bluetooth?.Dispose();
        _updates?.Dispose();
        _exitWait?.Unregister(null);
        _exitSignal?.Dispose();
        if (_ownsMutex) _singleInstance?.ReleaseMutex();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
