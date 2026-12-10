using System.Windows;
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
    PopupWindow? _popup;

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

        var state = new AppState();
        _popup = new PopupWindow(state);

        bool overlay = e.Args.Contains("--overlay", StringComparer.OrdinalIgnoreCase);
        _host = new TaskbarHost(() =>
        {
            var w = new TaskbarWidgetWindow(state);
            w.Clicked += (_, _) => _popup.Toggle(_host!.WidgetScreenRect, _host.TaskbarScreenRect);
            w.ExitRequested += (_, _) => Shutdown();
            return w;
        }, overlay);
        _host.Start();

        _media = new MediaService(state.Media, Dispatcher);
        _bluetooth = new BluetoothService(state, Dispatcher);
        await StartSafely("mídia", _media.StartAsync);
        await StartSafely("bluetooth", _bluetooth.StartAsync);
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
        if (_ownsMutex) _singleInstance?.ReleaseMutex();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
