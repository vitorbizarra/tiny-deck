using System.Collections.ObjectModel;
using System.ComponentModel;

namespace TinyDeck.ViewModels;

/// <summary>Estado compartilhado entre o widget da barra, o popup e as configurações.</summary>
public sealed class AppState : ObservableObject
{
    public ObservableCollection<BluetoothDeviceVm> Devices { get; } = [];
    public MediaVm Media { get; } = new();
    public AppInfoVm AppInfo { get; } = new();
    public SettingsVm Settings { get; }

    public bool HasDevices => Devices.Count > 0;
    public bool NoDevices => Devices.Count == 0;

    // ----- O que o widget mostra (dados disponíveis + configurações) -----
    public bool WidgetShowDevices => HasDevices && Settings.ShowDevices;
    public bool WidgetShowCover => Media.HasSession && Settings.ShowCover;
    public bool WidgetShowTitle => Media.HasSession && Settings.ShowTitle;
    public bool WidgetShowArtist => Media.HasSession && Settings.ShowArtist && !string.IsNullOrWhiteSpace(Media.Artist);
    public bool WidgetShowText => WidgetShowTitle || WidgetShowArtist;
    public bool WidgetShowControls => Media.HasSession && Settings.ShowControls;
    public bool WidgetShowMedia => WidgetShowCover || WidgetShowText || WidgetShowControls;
    public bool WidgetShowSeparator => WidgetShowDevices && WidgetShowMedia;
    /// <summary>Nada para mostrar: só o ícone, para o widget continuar clicável.</summary>
    public bool WidgetIsIdle => !WidgetShowDevices && !WidgetShowMedia;

    public AppState(SettingsVm settings)
    {
        Settings = settings;
        Devices.CollectionChanged += (_, _) => RaiseDerived();
        Media.PropertyChanged += OnChildChanged;
        Settings.PropertyChanged += OnChildChanged;
    }

    void OnChildChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MediaVm.HasSession) or nameof(MediaVm.Artist)
            or nameof(SettingsVm.ShowDevices) or nameof(SettingsVm.ShowCover) or nameof(SettingsVm.ShowTitle)
            or nameof(SettingsVm.ShowArtist) or nameof(SettingsVm.ShowControls))
            RaiseDerived();
    }

    /// <summary>Sincroniza a lista sem recriar itens existentes (evita piscar).</summary>
    public void ApplyDevices(IEnumerable<DeviceSnapshot> snapshots)
    {
        var incoming = snapshots.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        var keys = incoming.Select(s => s.Key).ToHashSet();

        for (int i = Devices.Count - 1; i >= 0; i--)
            if (!keys.Contains(Devices[i].Key)) Devices.RemoveAt(i);

        for (int i = 0; i < incoming.Count; i++)
        {
            var snap = incoming[i];
            var existing = Devices.FirstOrDefault(d => d.Key == snap.Key);
            if (existing is null)
            {
                existing = new BluetoothDeviceVm(snap.Key);
                Devices.Insert(Math.Min(i, Devices.Count), existing);
            }
            else
            {
                int at = Devices.IndexOf(existing);
                if (at != i && i < Devices.Count) Devices.Move(at, i);
            }
            existing.Apply(snap);
        }
    }

    void RaiseDerived()
    {
        OnPropertyChanged(nameof(HasDevices));
        OnPropertyChanged(nameof(NoDevices));
        OnPropertyChanged(nameof(WidgetShowDevices));
        OnPropertyChanged(nameof(WidgetShowCover));
        OnPropertyChanged(nameof(WidgetShowTitle));
        OnPropertyChanged(nameof(WidgetShowArtist));
        OnPropertyChanged(nameof(WidgetShowText));
        OnPropertyChanged(nameof(WidgetShowControls));
        OnPropertyChanged(nameof(WidgetShowMedia));
        OnPropertyChanged(nameof(WidgetShowSeparator));
        OnPropertyChanged(nameof(WidgetIsIdle));
    }
}
