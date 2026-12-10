using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TinyDeck.ViewModels;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace TinyDeck.Services;

using Session = GlobalSystemMediaTransportControlsSession;

/// <summary>
/// Lê a mídia em reprodução pelo controle de mídia do sistema (o mesmo que aparece
/// no overlay de volume do Windows). Funciona com Spotify, navegadores, etc.
/// </summary>
public sealed class MediaService : IDisposable
{
    readonly MediaVm _vm;
    readonly Dispatcher _ui;
    readonly DispatcherTimer _clock;
    GlobalSystemMediaTransportControlsSessionManager? _manager;
    Session? _session;
    GlobalSystemMediaTransportControlsSessionTimelineProperties? _timeline;
    double _rate = 1;
    int _mediaVersion;

    public MediaService(MediaVm vm, Dispatcher ui)
    {
        _vm = vm;
        _ui = ui;
        vm.PlayPauseCommand = new AsyncCommand(() => RunAsync(s => s.TryTogglePlayPauseAsync()));
        vm.NextCommand = new AsyncCommand(() => RunAsync(s => s.TrySkipNextAsync()));
        vm.PreviousCommand = new AsyncCommand(() => RunAsync(s => s.TrySkipPreviousAsync()));
        vm.SeekTo = SeekToAsync;

        // A posição só é informada de vez em quando; interpolamos a cada segundo.
        _clock = new DispatcherTimer(DispatcherPriority.Background, ui) { Interval = TimeSpan.FromSeconds(1) };
        _clock.Tick += (_, _) => UpdatePosition();
    }

    public async Task StartAsync()
    {
        _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        _manager.CurrentSessionChanged += (_, _) => _ui.InvokeAsync(SelectSession);
        _manager.SessionsChanged += (_, _) => _ui.InvokeAsync(SelectSession);
        SelectSession();
        _clock.Start();
        Log.Info("Mídia: monitorando sessões.");
    }

    async Task RunAsync(Func<Session, IAsyncOperation<bool>> action)
    {
        if (_session is { } s) await action(s);
    }

    async Task SeekToAsync(double fraction)
    {
        if (_session is not { } s || _timeline is not { } t) return;
        var duration = t.EndTime - t.StartTime;
        if (duration <= TimeSpan.Zero) return;

        var target = t.StartTime + duration * Math.Clamp(fraction, 0, 1);
        // Mostra a nova posição na hora; o evento de timeline confirma em seguida.
        _seekOverride = (target - t.StartTime, DateTimeOffset.Now);
        UpdatePosition();
        try
        {
            if (!await s.TryChangePlaybackPositionAsync(target.Ticks))
                Log.Info($"O app {s.SourceAppUserModelId} recusou mudar a posição.");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "mídia: mudar posição");
        }
    }

    // Posição pedida pelo usuário, válida até o app mandar uma timeline nova.
    (TimeSpan Position, DateTimeOffset At)? _seekOverride;

    // Sessões que estamos observando para reavaliar a escolha quando o estado delas muda.
    readonly List<Session> _watched = [];

    /// <summary>
    /// Escolhe a sessão a mostrar. Abas de navegador (ex.: WhatsApp Web) costumam deixar
    /// sessões paradas e sem nenhum controle; essas são ignoradas.
    /// Preferência: a sessão atual do Windows, se usável; uma que esteja tocando; qualquer usável.
    /// </summary>
    void SelectSession()
    {
        if (_manager is null) return;
        IReadOnlyList<Session> all;
        try { all = _manager.GetSessions(); }
        catch (Exception ex) { Log.Error(ex, "mídia: listar sessões"); return; }

        foreach (var w in _watched) w.PlaybackInfoChanged -= OnAnyPlaybackChanged;
        _watched.Clear();
        foreach (var s in all)
        {
            s.PlaybackInfoChanged += OnAnyPlaybackChanged;
            _watched.Add(s);
        }

        Session? current = null;
        try { current = _manager.GetCurrentSession(); } catch { /* sem sessão atual */ }
        var usable = all.Where(IsUsable).ToList();
        var chosen = usable.FirstOrDefault(s => s.SourceAppUserModelId == current?.SourceAppUserModelId)
                     ?? usable.FirstOrDefault(IsPlaying)
                     ?? usable.FirstOrDefault();

        if (chosen is not null && _session is not null && chosen.SourceAppUserModelId == _session.SourceAppUserModelId) return;
        if (chosen is null && _session is null && !_vm.HasSession) return;
        Attach(chosen);
    }

    void OnAnyPlaybackChanged(Session s, PlaybackInfoChangedEventArgs e) => _ui.InvokeAsync(SelectSession);

    static bool IsPlaying(Session s)
    {
        try { return s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; }
        catch { return false; }
    }

    static bool IsUsable(Session s)
    {
        try
        {
            if (s.GetPlaybackInfo() is not { } info) return false;
            if (info.PlaybackStatus is GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed) return false;
            if (info.PlaybackStatus is GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) return true;
            var c = info.Controls;
            return c is not null && (c.IsPlayEnabled || c.IsPauseEnabled || c.IsPlayPauseToggleEnabled
                                     || c.IsNextEnabled || c.IsPreviousEnabled);
        }
        catch { return false; }
    }

    void Attach(Session? session)
    {
        Detach();
        _session = session;
        if (_session is null)
        {
            _timeline = null;
            _vm.Clear();
            return;
        }

        _session.MediaPropertiesChanged += OnMediaPropertiesChanged;
        _session.PlaybackInfoChanged += OnPlaybackInfoChanged;
        _session.TimelinePropertiesChanged += OnTimelineChanged;

        _vm.SourceApp = PrettyAppName(_session.SourceAppUserModelId);
        _vm.HasSession = true;
        RefreshPlayback();
        RefreshTimeline();
        _ = RefreshMediaPropertiesAsync();
    }

    void Detach()
    {
        if (_session is null) return;
        _session.MediaPropertiesChanged -= OnMediaPropertiesChanged;
        _session.PlaybackInfoChanged -= OnPlaybackInfoChanged;
        _session.TimelinePropertiesChanged -= OnTimelineChanged;
        _session = null;
    }

    // Eventos WinRT chegam em threads do pool: voltamos para a thread da UI.
    void OnMediaPropertiesChanged(Session s, MediaPropertiesChangedEventArgs e) =>
        _ui.InvokeAsync(() => _ = RefreshMediaPropertiesAsync());

    void OnPlaybackInfoChanged(Session s, PlaybackInfoChangedEventArgs e) =>
        _ui.InvokeAsync(RefreshPlayback);

    void OnTimelineChanged(Session s, TimelinePropertiesChangedEventArgs e) =>
        _ui.InvokeAsync(RefreshTimeline);

    async Task RefreshMediaPropertiesAsync()
    {
        if (_session is not { } s) return;
        int version = ++_mediaVersion;
        try
        {
            var p = await s.TryGetMediaPropertiesAsync();
            if (version != _mediaVersion || p is null) return;
            _vm.Title = string.IsNullOrWhiteSpace(p.Title) ? "Sem título" : p.Title;
            _vm.Artist = p.Artist ?? "";

            var thumb = await LoadThumbnailAsync(p.Thumbnail);
            if (version == _mediaVersion) _vm.Thumbnail = thumb;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "mídia: propriedades");
        }
    }

    void RefreshPlayback()
    {
        if (_session is not { } s) return;
        try
        {
            // Quando o app de música está fechando, o Windows pode devolver dados vazios.
            if (s.GetPlaybackInfo() is not { Controls: { } c } info) return;
            _vm.IsPlaying = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            _vm.CanPrevious = c.IsPreviousEnabled;
            _vm.CanNext = c.IsNextEnabled;
            _vm.CanPlayPause = c.IsPlayPauseToggleEnabled || c.IsPlayEnabled || c.IsPauseEnabled;
            _vm.CanSeek = c.IsPlaybackPositionEnabled;
            _rate = info.PlaybackRate ?? 1.0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "mídia: playback");
        }
        UpdatePosition();
    }

    void RefreshTimeline()
    {
        _seekOverride = null;
        try { _timeline = _session?.GetTimelineProperties(); }
        catch (Exception ex) { Log.Error(ex, "mídia: timeline"); _timeline = null; }
        UpdatePosition();
    }

    void UpdatePosition()
    {
        if (_timeline is not { } t || _session is null)
        {
            _vm.SetTimeline(TimeSpan.Zero, TimeSpan.Zero);
            return;
        }

        var duration = t.EndTime - t.StartTime;
        TimeSpan position;
        if (_seekOverride is { } o)
        {
            position = o.Position;
            if (_vm.IsPlaying) position += (DateTimeOffset.Now - o.At) * _rate;
        }
        else
        {
            position = t.Position - t.StartTime;
            if (_vm.IsPlaying && t.LastUpdatedTime.Year > 2000)
                position += (DateTimeOffset.Now - t.LastUpdatedTime) * _rate;
        }

        if (duration < TimeSpan.Zero) duration = TimeSpan.Zero;
        position = position < TimeSpan.Zero ? TimeSpan.Zero : position > duration ? duration : position;

        // Segundos inteiros: evita notificações de mudança desnecessárias.
        _vm.SetTimeline(TimeSpan.FromSeconds(Math.Floor(position.TotalSeconds)),
                        TimeSpan.FromSeconds(Math.Floor(duration.TotalSeconds)));
    }

    static async Task<BitmapSource?> LoadThumbnailAsync(IRandomAccessStreamReference? reference)
    {
        if (reference is null) return null;
        try
        {
            using var ras = await reference.OpenReadAsync();
            using var source = ras.AsStreamForRead();
            var memory = new MemoryStream();
            await source.CopyToAsync(memory);
            memory.Position = 0;

            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 160;
            bmp.StreamSource = memory;
            bmp.EndInit();
            bmp.Freeze();
            return CropToArtwork(bmp);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "mídia: capa");
            return null;
        }
    }

    /// <summary>
    /// Alguns apps entregam a capa "emoldurada". O Spotify, por exemplo, manda 300×300
    /// com a arte num quadrado no topo, laterais transparentes e o logo embaixo.
    /// Se houver margens transparentes, recorta só o quadrado da arte.
    /// Imagens totalmente opacas voltam intactas.
    /// </summary>
    static BitmapSource CropToArtwork(BitmapSource source)
    {
        var bgra = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int w = bgra.PixelWidth, h = bgra.PixelHeight;
        var px = new byte[w * h * 4];
        bgra.CopyPixels(px, w * 4, 0);
        byte Alpha(int x, int y) => px[(y * w + x) * 4 + 3];

        // Linha a 1/3 da altura e coluna central: cruzam a arte, não o logo.
        int row = h / 3, col = w / 2;
        int left = 0;
        while (left < w && Alpha(left, row) == 0) left++;
        int right = w - 1;
        while (right > left && Alpha(right, row) == 0) right--;
        int top = 0;
        while (top < h && Alpha(col, top) == 0) top++;

        if (left >= w || top >= h) return source;                 // totalmente transparente
        if (left == 0 && right == w - 1 && top == 0) return source; // sem moldura

        int size = Math.Min(right - left + 1, h - top);
        if (size < Math.Min(w, h) / 2) return source;             // detecção suspeita: não arrisca

        var cropped = new CroppedBitmap(bgra, new Int32Rect(left, top, size, size));
        cropped.Freeze();
        return cropped;
    }

    /// <summary>"Spotify.exe" → "Spotify"; "Pacote_xyz!App" → "App".</summary>
    static string PrettyAppName(string? aumid)
    {
        if (string.IsNullOrWhiteSpace(aumid)) return "";
        var name = aumid;
        int bang = name.LastIndexOf('!');
        if (bang >= 0) name = name[(bang + 1)..];
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];

        return name.ToLowerInvariant() switch
        {
            "msedge" => "Microsoft Edge",
            "chrome" => "Google Chrome",
            "firefox" or "308046b0af4a39cb" => "Firefox",
            _ => char.ToUpperInvariant(name[0]) + name[1..],
        };
    }

    public void Dispose()
    {
        foreach (var w in _watched) w.PlaybackInfoChanged -= OnAnyPlaybackChanged;
        _watched.Clear();
        _clock.Stop();
        Detach();
    }
}
