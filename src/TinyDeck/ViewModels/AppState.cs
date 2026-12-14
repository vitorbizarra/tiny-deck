using System.Collections.ObjectModel;
using System.ComponentModel;

namespace TinyDeck.ViewModels;

/// <summary>Estado compartilhado entre o widget da barra, o popup e as configurações.</summary>
public sealed class AppState : ObservableObject
{
    public ObservableCollection<BluetoothDeviceVm> Devices { get; } = [];
    /// <summary>Todas as mídias em curso, controláveis pelo popup.</summary>
    public ObservableCollection<MediaVm> Sessions { get; } = [];

    // Usado quando não há mídia: HasSession = false.
    readonly MediaVm _noMedia = new();
    MediaVm _media;

    /// <summary>A mídia mostrada na barra de tarefas (nunca nula).</summary>
    public MediaVm Media
    {
        get => _media;
        set
        {
            value ??= _noMedia;
            if (ReferenceEquals(value, _media)) return;
            _media.PropertyChanged -= OnChildChanged;
            _media = value;
            _media.PropertyChanged += OnChildChanged;
            OnPropertyChanged();
            RaiseDerived();
        }
    }

    public bool HasMedia => Sessions.Count > 0;
    public bool NoMedia => Sessions.Count == 0;
    public AppInfoVm AppInfo { get; } = new();
    public SettingsVm Settings { get; }

    public bool HasDevices => Devices.Count > 0;
    public bool NoDevices => Devices.Count == 0;

    // ----- O que o widget mostra (dados disponíveis + configurações) -----
    public bool WidgetShowDevices => HasDevices && Settings.ShowDevices;
    public bool WidgetShowCover => Media.HasSession && Settings.ShowCover;
    // No tamanho pequeno o widget mostra só a capa (e os botões, se ligados).
    bool WidgetHasText => Media.HasSession && Settings.WidgetSize != WidgetSizeMode.Small;
    public bool WidgetShowTitle => WidgetHasText && Settings.ShowTitle;
    public bool WidgetShowArtist => WidgetHasText && Settings.ShowArtist && !string.IsNullOrWhiteSpace(Media.Artist);
    /// <summary>
    /// Largura máxima da área de texto. Abaixo dela o widget acompanha o nome da música;
    /// acima, o texto rola em loop.
    /// </summary>
    public double WidgetTextMaxWidth => Settings.WidgetSize switch
    {
        WidgetSizeMode.Large => 130,
        WidgetSizeMode.Custom => Settings.CustomTextWidth,
        _ => 80,
    };
    public bool WidgetShowText => WidgetShowTitle || WidgetShowArtist;
    public bool WidgetShowControls => Media.HasSession && Settings.ShowControls;
    public bool WidgetShowMedia => WidgetShowCover || WidgetShowText || WidgetShowControls;
    public bool WidgetShowSeparator => WidgetShowDevices && WidgetShowMedia;
    /// <summary>Nada para mostrar: o widget some da barra até aparecer mídia ou dispositivo.</summary>
    public bool WidgetIsIdle => !WidgetShowDevices && !WidgetShowMedia;

    public AppState(SettingsVm settings)
    {
        Settings = settings;
        _media = _noMedia;
        Devices.CollectionChanged += (_, _) => RaiseDerived();
        Sessions.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasMedia));
            OnPropertyChanged(nameof(NoMedia));
        };
        _media.PropertyChanged += OnChildChanged;
        Settings.PropertyChanged += OnChildChanged;
    }

    void OnChildChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MediaVm.HasSession) or nameof(MediaVm.Artist)
            or nameof(SettingsVm.ShowDevices) or nameof(SettingsVm.ShowCover) or nameof(SettingsVm.ShowTitle)
            or nameof(SettingsVm.ShowArtist) or nameof(SettingsVm.ShowControls) or nameof(SettingsVm.WidgetSize) or nameof(SettingsVm.CustomTextWidth))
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
        OnPropertyChanged(nameof(WidgetTextMaxWidth));
        OnPropertyChanged(nameof(WidgetShowControls));
        OnPropertyChanged(nameof(WidgetShowMedia));
        OnPropertyChanged(nameof(WidgetShowSeparator));
        OnPropertyChanged(nameof(WidgetIsIdle));
    }
}
