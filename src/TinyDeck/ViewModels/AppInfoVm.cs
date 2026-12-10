using System.Reflection;
using System.Windows.Input;

namespace TinyDeck.ViewModels;

/// <summary>Versão, inicialização com o Windows e atualização: o que o menu do widget mostra.</summary>
public sealed class AppInfoVm : ObservableObject
{
    bool _startWithWindows = StartupRegistration.IsEnabled;
    string? _updateVersion;

    public string Version { get; } = CurrentVersion();
    public string VersionText => $"TinyDeck {Version}";

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (!Set(ref _startWithWindows, value)) return;
            if (value) StartupRegistration.Enable();
            else StartupRegistration.Disable();
        }
    }

    /// <summary>Versão já baixada e pronta para instalar (null se não houver).</summary>
    public string? UpdateVersion
    {
        get => _updateVersion;
        set
        {
            if (!Set(ref _updateVersion, value)) return;
            OnPropertyChanged(nameof(HasUpdate));
            OnPropertyChanged(nameof(UpdateText));
        }
    }
    public bool HasUpdate => _updateVersion is not null;
    public string UpdateText => $"Atualizar para a versão {_updateVersion} e reiniciar";

    ICommand? _applyUpdateCommand;
    public ICommand? ApplyUpdateCommand { get => _applyUpdateCommand; set => Set(ref _applyUpdateCommand, value); }

    ICommand? _checkUpdatesCommand;
    public ICommand? CheckUpdatesCommand { get => _checkUpdatesCommand; set => Set(ref _checkUpdatesCommand, value); }

    bool _isChecking;
    public bool IsChecking { get => _isChecking; set => Set(ref _isChecking, value); }

    string _updateStatus = "";
    /// <summary>Resultado da última verificação, mostrado nas configurações.</summary>
    public string UpdateStatus { get => _updateStatus; set => Set(ref _updateStatus, value); }

    bool _isInstalled;
    /// <summary>Instalado pelo Velopack (rodando do código, as atualizações não funcionam).</summary>
    public bool IsInstalled { get => _isInstalled; set => Set(ref _isInstalled, value); }

    static string CurrentVersion()
    {
        var info = Assembly.GetEntryAssembly()?
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";
        int plus = info.IndexOf('+'); // o SDK anexa "+<commit>"
        return plus >= 0 ? info[..plus] : info;
    }
}
