using System.Windows.Threading;
using TinyDeck.ViewModels;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;

namespace TinyDeck.Services;

/// <summary>
/// Lista os dispositivos Bluetooth pareados e conectados e lê a bateria.
///
/// A bateria vem da mesma propriedade PnP que a tela "Configurações → Bluetooth" usa.
/// Para dispositivos BLE sem essa propriedade, tenta o GATT Battery Service.
/// Dispositivos que não informam bateria ao Windows aparecem com "—".
/// </summary>
public sealed class BluetoothService : IDisposable
{
    const string ClassicProtocol = "{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}";
    const string LeProtocol = "{bb7bb05e-5972-42b5-94fc-76eaa7084d49}";

    const string IsConnectedKey = "System.Devices.Aep.IsConnected";
    const string ContainerIdKey = "System.Devices.Aep.ContainerId";
    const string CodMajorKey = "System.Devices.Aep.Bluetooth.Cod.Major";
    const string BatteryKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
    const string ClassGuidKey = "System.Devices.ClassGuid";

    // Classes PnP dos sub-dispositivos que o Windows cria para cada aparelho.
    static readonly Guid KeyboardClass = new("4d36e96b-e325-11ce-bfc1-08002be10318");
    static readonly Guid MouseClass = new("4d36e96f-e325-11ce-bfc1-08002be10318");
    static readonly Guid MediaClass = new("4d36e96c-e325-11ce-bfc1-08002be10318");
    static readonly Guid AudioEndpointClass = new("c166523c-fe0c-4a94-a586-f1a80cfbbf3e");

    static readonly (string Protocol, string[] Props, bool IsLe)[] Sources =
    [
        (ClassicProtocol, [IsConnectedKey, ContainerIdKey, CodMajorKey], false),
        (LeProtocol, [IsConnectedKey, ContainerIdKey], true),
    ];

    readonly AppState _state;
    readonly Dispatcher _ui;
    readonly List<DeviceWatcher> _watchers = [];
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly DispatcherTimer _poll;
    CancellationTokenSource? _debounce;

    public BluetoothService(AppState state, Dispatcher ui)
    {
        _state = state;
        _ui = ui;
        // A bateria não gera evento confiável: relemos periodicamente.
        _poll = new DispatcherTimer(DispatcherPriority.Background, ui) { Interval = TimeSpan.FromSeconds(60) };
        _poll.Tick += (_, _) => _ = RefreshAsync();
    }

    static string Aqs(string protocol) =>
        $"System.Devices.Aep.ProtocolId:=\"{protocol}\" AND System.Devices.Aep.IsPaired:=System.StructuredQueryType.Boolean#True";

    public async Task StartAsync()
    {
        foreach (var (protocol, props, _) in Sources)
        {
            // O watcher só serve de gatilho (conectou/desconectou); a leitura é feita em RefreshAsync.
            var w = DeviceInformation.CreateWatcher(Aqs(protocol), props, DeviceInformationKind.AssociationEndpoint);
            w.Added += (_, _) => ScheduleRefresh();
            w.Updated += (_, _) => ScheduleRefresh();
            w.Removed += (_, _) => ScheduleRefresh();
            w.Start();
            _watchers.Add(w);
        }
        _poll.Start();
        await RefreshAsync();
    }

    void ScheduleRefresh()
    {
        var cts = new CancellationTokenSource();
        Interlocked.Exchange(ref _debounce, cts)?.Cancel();
        Task.Delay(1500, cts.Token).ContinueWith(t =>
        {
            if (!t.IsCanceled) _ = RefreshAsync();
        }, TaskScheduler.Default);
    }

    async Task RefreshAsync()
    {
        if (!await _gate.WaitAsync(0))
        {
            ScheduleRefresh();
            return;
        }

        try
        {
            var found = new Dictionary<string, DeviceSnapshot>();
            foreach (var (protocol, props, isLe) in Sources)
            {
                DeviceInformationCollection devices;
                try
                {
                    devices = await DeviceInformation.FindAllAsync(Aqs(protocol), props, DeviceInformationKind.AssociationEndpoint);
                }
                catch (Exception ex)
                {
                    Log.Error(ex, $"bluetooth: enumerar {(isLe ? "LE" : "clássico")}");
                    continue;
                }

                foreach (var d in devices)
                {
                    if (!(d.Properties.TryGetValue(IsConnectedKey, out var c) && c is true)) continue;

                    Guid? container = d.Properties.TryGetValue(ContainerIdKey, out var g) && g is Guid guid ? guid : null;
                    string key = container?.ToString() ?? d.Id;

                    var (battery, classes) = container is Guid cg ? await ReadContainerAsync(cg) : (null, []);
                    if (battery is null && isLe) battery = await ReadGattBatteryAsync(d.Id);

                    int? major = d.Properties.TryGetValue(CodMajorKey, out var m) && m is not null ? Convert.ToInt32(m) : null;
                    string name = string.IsNullOrWhiteSpace(d.Name) ? "Dispositivo Bluetooth" : d.Name;
                    var snap = new DeviceSnapshot(key, name, GlyphFor(name, classes, major), battery);

                    // Dispositivos dual-mode aparecem nas duas listas: fica a entrada com bateria.
                    if (!found.TryGetValue(key, out var prev) || (prev.Battery is null && battery is not null))
                        found[key] = snap;
                }
            }

            await _ui.InvokeAsync(() => _state.ApplyDevices(found.Values));
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Lê, dos nós PnP do mesmo aparelho (mesmo ContainerId), a bateria e as
    /// classes de dispositivo (teclado, mouse, áudio...).
    /// </summary>
    static async Task<(int? Battery, HashSet<Guid> Classes)> ReadContainerAsync(Guid container)
    {
        int? battery = null;
        var classes = new HashSet<Guid>();
        try
        {
            var aqs = $"System.Devices.ContainerId:=\"{{{container}}}\"";
            var nodes = await DeviceInformation.FindAllAsync(aqs, [BatteryKey, ClassGuidKey], DeviceInformationKind.Device);
            foreach (var n in nodes)
            {
                if (n.Properties.TryGetValue(ClassGuidKey, out var cls) && cls is Guid g) classes.Add(g);
                if (battery is null && n.Properties.TryGetValue(BatteryKey, out var v) && v is not null)
                {
                    int level = Convert.ToInt32(v);
                    if (level is >= 0 and <= 100) battery = level;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "bluetooth: nós PnP");
        }
        return (battery, classes);
    }

    static async Task<int?> ReadGattBatteryAsync(string deviceId)
    {
        try
        {
            using var le = await BluetoothLEDevice.FromIdAsync(deviceId);
            if (le is null) return null;

            var services = await le.GetGattServicesForUuidAsync(GattServiceUuids.Battery, BluetoothCacheMode.Cached);
            if (services.Status != GattCommunicationStatus.Success) return null;

            int? result = null;
            foreach (var service in services.Services)
            {
                using (service)
                {
                    if (result is not null) continue;
                    var chars = await service.GetCharacteristicsForUuidAsync(GattCharacteristicUuids.BatteryLevel, BluetoothCacheMode.Cached);
                    if (chars.Status != GattCommunicationStatus.Success || chars.Characteristics.Count == 0) continue;

                    var read = await chars.Characteristics[0].ReadValueAsync(BluetoothCacheMode.Uncached);
                    if (read.Status == GattCommunicationStatus.Success && read.Value.Length > 0)
                        result = DataReader.FromBuffer(read.Value).ReadByte();
                }
            }
            return result;
        }
        catch
        {
            // Teclados/mouses HID costumam bloquear o acesso GATT: é esperado.
            return null;
        }
    }

    static string GlyphFor(string name, HashSet<Guid> classes, int? codMajor)
    {
        string n = name.ToLowerInvariant();

        // 1º: a classe PnP que o próprio Windows atribuiu (não depende do nome).
        bool keyboard = classes.Contains(KeyboardClass);
        bool mouse = classes.Contains(MouseClass);
        if (keyboard && !mouse) return Glyphs.Keyboard;
        if (mouse && !keyboard) return Glyphs.Mouse;
        if (keyboard && mouse) // combos e alguns mouses expõem os dois
            return n.Contains("mouse") || n.Contains("master") || n.Contains("anywhere") ? Glyphs.Mouse : Glyphs.Keyboard;
        if (classes.Contains(AudioEndpointClass) || classes.Contains(MediaClass))
            return n.Contains("speaker") || n.Contains("caixa") || n.Contains("soundbar") ? Glyphs.Speaker : Glyphs.Headphone;

        // 2º: pistas no nome; 3º: classe Bluetooth (CoD) para dispositivos clássicos.
        if (n.Contains("mouse") || n.Contains("mx master") || n.Contains("mx anywhere")) return Glyphs.Mouse;
        if (n.Contains("keyboard") || n.Contains("teclado") || n.Contains("keys")) return Glyphs.Keyboard;
        if (n.Contains("controller") || n.Contains("gamepad") || n.Contains("xbox") || n.Contains("dualsense")) return Glyphs.Gamepad;
        if (n.Contains("bud") || n.Contains("pods") || n.Contains("headphone") || n.Contains("headset")
            || n.Contains("fone") || n.Contains("wh-") || n.Contains("wf-")) return Glyphs.Headphone;
        if (n.Contains("speaker") || n.Contains("caixa") || n.Contains("jbl")) return Glyphs.Speaker;

        return codMajor switch
        {
            1 => Glyphs.Laptop,
            2 => Glyphs.Phone,
            4 => Glyphs.Headphone,
            _ => Glyphs.Bluetooth,
        };
    }

    public void Dispose()
    {
        _poll.Stop();
        _debounce?.Cancel();
        foreach (var w in _watchers)
        {
            try
            {
                if (w.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted) w.Stop();
            }
            catch { /* encerrando */ }
        }
    }
}
