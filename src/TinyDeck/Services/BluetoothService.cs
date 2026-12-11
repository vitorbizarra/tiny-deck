using System.Globalization;
using System.Windows.Threading;
using TinyDeck.ViewModels;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace TinyDeck.Services;

/// <summary>
/// Lista os dispositivos Bluetooth conectados e lê a bateria.
///
/// Lê os nós PnP dos aparelhos (BTHLE\Dev_… e BTHENUM\Dev_…) numa única consulta,
/// em vez da lista de "pareados" do serviço de associação do Windows (AEP): esse
/// serviço às vezes trava e deixava a lista vazia para sempre.
///
/// A bateria vem da mesma propriedade PnP que a tela "Configurações → Bluetooth" usa,
/// no próprio nó ou em outro nó do mesmo aparelho (ContainerId). Para BLE sem ela,
/// tenta o GATT Battery Service. Dispositivos que não informam bateria aparecem com "—".
/// Toda chamada ao Windows tem limite de tempo.
/// </summary>
public sealed class BluetoothService : IDisposable
{
    const string BluetoothClass = "{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}";
    const string IsConnectedKey = "{83DA6326-97A6-4088-9453-A1923F573B29} 15";
    const string BatteryKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
    const string ClassOfDeviceKey = "{2BD67D8B-8BEB-48D5-87E0-6CDA3428040A} 10";
    const string ContainerIdKey = "System.Devices.ContainerId";
    const string ClassGuidKey = "System.Devices.ClassGuid";

    static readonly string[] DeviceProps = [IsConnectedKey, BatteryKey, ClassOfDeviceKey, ContainerIdKey];
    static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(10);

    // Classes PnP dos sub-dispositivos que o Windows cria para cada aparelho.
    static readonly Guid KeyboardClass = new("4d36e96b-e325-11ce-bfc1-08002be10318");
    static readonly Guid MouseClass = new("4d36e96f-e325-11ce-bfc1-08002be10318");
    static readonly Guid MediaClass = new("4d36e96c-e325-11ce-bfc1-08002be10318");
    static readonly Guid AudioEndpointClass = new("c166523c-fe0c-4a94-a586-f1a80cfbbf3e");

    static string Aqs => $"{ClassGuidKey}:=\"{BluetoothClass}\"";

    readonly AppState _state;
    readonly Dispatcher _ui;
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly DispatcherTimer _poll;
    DeviceWatcher? _watcher;
    CancellationTokenSource? _debounce;
    int _lastCount = -1;

    public BluetoothService(AppState state, Dispatcher ui)
    {
        _state = state;
        _ui = ui;
        // A bateria não gera evento confiável: relemos periodicamente.
        _poll = new DispatcherTimer(DispatcherPriority.Background, ui) { Interval = TimeSpan.FromSeconds(60) };
        _poll.Tick += (_, _) => _ = RefreshAsync();
    }

    public async Task StartAsync()
    {
        try
        {
            // O watcher só serve de gatilho (conectou/desconectou); a leitura é feita em RefreshAsync.
            _watcher = DeviceInformation.CreateWatcher(Aqs, [IsConnectedKey], DeviceInformationKind.Device);
            _watcher.Added += (_, _) => ScheduleRefresh();
            _watcher.Updated += (_, _) => ScheduleRefresh();
            _watcher.Removed += (_, _) => ScheduleRefresh();
            _watcher.Start();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "bluetooth: watcher");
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
            var nodes = await WithTimeout(DeviceInformation.FindAllAsync(Aqs, DeviceProps, DeviceInformationKind.Device), "listar dispositivos");
            if (nodes is null) return; // mantém a lista atual e tenta de novo no próximo ciclo

            var found = new Dictionary<string, DeviceSnapshot>();
            foreach (var node in nodes)
            {
                // Só o nó "do aparelho"; os demais (serviços GATT, perfis) ficam de fora.
                bool isLe = node.Id.StartsWith(@"BTHLE\Dev_", StringComparison.OrdinalIgnoreCase);
                bool isClassic = node.Id.StartsWith(@"BTHENUM\Dev_", StringComparison.OrdinalIgnoreCase);
                if (!isLe && !isClassic) continue;
                if (!(node.Properties.TryGetValue(IsConnectedKey, out var c) && c is true)) continue;

                Guid? container = node.Properties.TryGetValue(ContainerIdKey, out var g) && g is Guid guid ? guid : null;
                string key = container?.ToString() ?? node.Id;

                int? battery = ToBattery(node.Properties.TryGetValue(BatteryKey, out var b) ? b : null);
                var classes = new HashSet<Guid>();
                if (container is Guid cg)
                {
                    var (containerBattery, containerClasses) = await ReadContainerAsync(cg);
                    battery ??= containerBattery;
                    classes = containerClasses;
                }
                if (battery is null && isLe) battery = await ReadGattBatteryAsync(node.Id);

                int? major = node.Properties.TryGetValue(ClassOfDeviceKey, out var cod) && cod is not null
                    ? (Convert.ToInt32(cod) >> 8) & 0x1F
                    : null;
                string name = string.IsNullOrWhiteSpace(node.Name) ? Localization.Loc.T("BluetoothDevice") : node.Name;
                var snap = new DeviceSnapshot(key, name, GlyphFor(name, classes, major), battery);

                // Dispositivos dual-mode têm nó clássico e LE: fica a entrada com bateria.
                if (!found.TryGetValue(key, out var prev) || (prev.Battery is null && battery is not null))
                    found[key] = snap;
            }

            if (found.Count != _lastCount)
            {
                _lastCount = found.Count;
                Log.Info($"Bluetooth: {found.Count} dispositivo(s) conectado(s).");
            }
            await _ui.InvokeAsync(() => _state.ApplyDevices(found.Values));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "bluetooth: atualizar");
        }
        finally
        {
            _gate.Release();
        }
    }

    static int? ToBattery(object? value)
    {
        if (value is null) return null;
        int level = Convert.ToInt32(value, CultureInfo.InvariantCulture);
        return level is >= 0 and <= 100 ? level : null;
    }

    /// <summary>
    /// Lê, dos nós PnP do mesmo aparelho (mesmo ContainerId), a bateria e as
    /// classes de dispositivo (teclado, mouse, áudio...).
    /// </summary>
    static async Task<(int? Battery, HashSet<Guid> Classes)> ReadContainerAsync(Guid container)
    {
        int? battery = null;
        var classes = new HashSet<Guid>();
        var aqs = $"System.Devices.ContainerId:=\"{{{container}}}\"";
        var nodes = await WithTimeout(DeviceInformation.FindAllAsync(aqs, [BatteryKey, ClassGuidKey], DeviceInformationKind.Device), "nós do aparelho");
        foreach (var n in nodes ?? Enumerable.Empty<DeviceInformation>())
        {
            if (n.Properties.TryGetValue(ClassGuidKey, out var cls) && cls is Guid g) classes.Add(g);
            battery ??= ToBattery(n.Properties.TryGetValue(BatteryKey, out var v) ? v : null);
        }
        return (battery, classes);
    }

    /// <summary>BTHLE\Dev_dcea5b2214a2\... → endereço Bluetooth 0xDCEA5B2214A2.</summary>
    static ulong? AddressFromId(string id)
    {
        var parts = id.Split('\\');
        if (parts.Length < 2 || !parts[1].StartsWith("Dev_", StringComparison.OrdinalIgnoreCase)) return null;
        return ulong.TryParse(parts[1][4..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var a) ? a : null;
    }

    static async Task<int?> ReadGattBatteryAsync(string nodeId)
    {
        if (AddressFromId(nodeId) is not ulong address) return null;
        try
        {
            using var le = await WithTimeout(BluetoothLEDevice.FromBluetoothAddressAsync(address), "GATT: abrir");
            if (le is null) return null;

            var services = await WithTimeout(le.GetGattServicesForUuidAsync(GattServiceUuids.Battery, BluetoothCacheMode.Cached), "GATT: serviços");
            if (services is null || services.Status != GattCommunicationStatus.Success) return null;

            int? result = null;
            foreach (var service in services.Services)
            {
                using (service)
                {
                    if (result is not null) continue;
                    var chars = await WithTimeout(service.GetCharacteristicsForUuidAsync(GattCharacteristicUuids.BatteryLevel, BluetoothCacheMode.Cached), "GATT: características");
                    if (chars is null || chars.Status != GattCommunicationStatus.Success || chars.Characteristics.Count == 0) continue;

                    var read = await WithTimeout(chars.Characteristics[0].ReadValueAsync(BluetoothCacheMode.Uncached), "GATT: ler");
                    if (read is not null && read.Status == GattCommunicationStatus.Success && read.Value.Length > 0)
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

    /// <summary>Espera a operação do Windows por no máximo 10 s; null se estourar.</summary>
    static async Task<T?> WithTimeout<T>(IAsyncOperation<T> operation, string what) where T : class
    {
        var task = operation.AsTask();
        if (await Task.WhenAny(task, Task.Delay(QueryTimeout)) == task) return await task;
        try { operation.Cancel(); } catch { /* já terminou */ }
        Log.Info($"Bluetooth: tempo esgotado em \"{what}\".");
        return null;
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
        try
        {
            if (_watcher?.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted) _watcher.Stop();
        }
        catch { /* encerrando */ }
    }
}
