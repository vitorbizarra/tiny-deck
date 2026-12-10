using System.Collections.ObjectModel;

namespace TinyDeck.ViewModels;

/// <summary>Estado compartilhado entre o widget da barra e o popup.</summary>
public sealed class AppState : ObservableObject
{
    public ObservableCollection<BluetoothDeviceVm> Devices { get; } = [];
    public MediaVm Media { get; } = new();
    public AppInfoVm AppInfo { get; } = new();

    public bool HasDevices => Devices.Count > 0;
    public bool NoDevices => Devices.Count == 0;
    public bool ShowSeparator => HasDevices && Media.HasSession;
    public bool IsIdle => !HasDevices && !Media.HasSession;

    public AppState()
    {
        Devices.CollectionChanged += (_, _) => RaiseDerived();
        Media.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MediaVm.HasSession)) RaiseDerived();
        };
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
        OnPropertyChanged(nameof(ShowSeparator));
        OnPropertyChanged(nameof(IsIdle));
    }
}
