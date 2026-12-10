namespace TinyDeck.ViewModels;

public sealed record DeviceSnapshot(string Key, string Name, string Glyph, int? Battery);

public sealed class BluetoothDeviceVm(string key) : ObservableObject
{
    string _name = "";
    string _glyph = Glyphs.Bluetooth;
    int? _battery;

    public string Key { get; } = key;

    public string Name { get => _name; set => Set(ref _name, value); }

    public string Glyph { get => _glyph; set => Set(ref _glyph, value); }

    public int? Battery
    {
        get => _battery;
        set
        {
            if (!Set(ref _battery, value)) return;
            OnPropertyChanged(nameof(BatteryText));
            OnPropertyChanged(nameof(BatteryValue));
            OnPropertyChanged(nameof(HasBattery));
            OnPropertyChanged(nameof(IsLow));
        }
    }

    public string BatteryText => _battery is int b ? $"{b}%" : "—";
    public int BatteryValue => _battery ?? 0;
    public bool HasBattery => _battery.HasValue;
    public bool IsLow => _battery is <= 20;

    public void Apply(DeviceSnapshot s)
    {
        Name = s.Name;
        Glyph = s.Glyph;
        Battery = s.Battery;
    }
}
