using System.Windows.Threading;
using TinyDeck.ViewModels;
using Velopack;
using Velopack.Sources;

namespace TinyDeck.Services;

/// <summary>
/// Procura versões novas nas releases do GitHub e baixa em segundo plano.
/// A atualização baixada é instalada quando o usuário pede (menu do widget)
/// ou, se ele não pedir, na próxima vez que o app abrir.
/// Só funciona no app instalado: rodando do Visual Studio / bin\, não faz nada.
/// </summary>
public sealed class UpdateService : IDisposable
{
    const string RepoUrl = "https://github.com/vitorbizarra/tiny-deck";

    readonly UpdateManager _manager = new(new GithubSource(RepoUrl, null, false));
    readonly AppInfoVm _vm;
    readonly Action _beforeRestart;
    readonly DispatcherTimer _timer;
    UpdateInfo? _ready;

    public UpdateService(AppInfoVm vm, Dispatcher ui, Action beforeRestart)
    {
        _vm = vm;
        _beforeRestart = beforeRestart;
        _timer = new DispatcherTimer(DispatcherPriority.Background, ui) { Interval = TimeSpan.FromHours(6) };
        _timer.Tick += async (_, _) => await CheckAsync();
        vm.ApplyUpdateCommand = new AsyncCommand(() => { ApplyAndRestart(); return Task.CompletedTask; });
    }

    public async Task StartAsync()
    {
        if (!_manager.IsInstalled)
        {
            Log.Info("Não instalado pelo Velopack: atualizações desativadas.");
            return;
        }
        await CheckAsync();
        _timer.Start();
    }

    async Task CheckAsync()
    {
        if (_ready is not null) return;
        try
        {
            var info = await _manager.CheckForUpdatesAsync();
            if (info is null) return;
            await _manager.DownloadUpdatesAsync(info);
            _ready = info;
            _vm.UpdateVersion = info.TargetFullRelease.Version.ToString();
            Log.Info($"Atualização {_vm.UpdateVersion} baixada.");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "verificar atualização");
        }
    }

    void ApplyAndRestart()
    {
        if (_ready is null) return;
        _beforeRestart(); // devolve o espaço da barra antes do processo sair
        _manager.ApplyUpdatesAndRestart(_ready.TargetFullRelease);
    }

    public void Dispose() => _timer.Stop();
}
