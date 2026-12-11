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
/// Lê as mídias em reprodução pelo controle de mídia do sistema (o mesmo que aparece
/// no overlay de volume do Windows). Funciona com Spotify, navegadores, etc.
/// Acompanha todas as sessões ao mesmo tempo (ex.: música + vídeo no YouTube):
/// o popup controla todas e o widget mostra uma, escolhida pelo usuário ou automaticamente.
/// </summary>
public sealed class MediaService : IDisposable
{
    readonly AppState _state;
    readonly Dispatcher _ui;
    readonly DispatcherTimer _clock;
    GlobalSystemMediaTransportControlsSessionManager? _manager;
    // Uma por sessão do Windows, na ordem que o Windows informa.
    readonly List<Tracker> _trackers = [];
    // A sessão exata que o usuário fixou nesta execução (o app fica salvo nas configurações).
    Tracker? _pinned;
    int _syncQueued;

    public MediaService(AppState state, Dispatcher ui)
    {
        _state = state;
        _ui = ui;

        // A posição só é informada de vez em quando; interpolamos a cada segundo.
        _clock = new DispatcherTimer(DispatcherPriority.Background, ui) { Interval = TimeSpan.FromSeconds(1) };
        _clock.Tick += (_, _) =>
        {
            foreach (var t in _trackers) t.UpdatePosition();
        };

        // "Voltar ao automático" nas configurações.
        state.Settings.PropertyChanged += OnSettingsChanged;
    }

    void OnSettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SettingsVm.PinnedMediaApp)) return;
        if (_state.Settings.PinnedMediaApp is null) _pinned = null;
        QueueSync();
    }

    public async Task StartAsync()
    {
        _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        _manager.CurrentSessionChanged += (_, _) => QueueSync();
        _manager.SessionsChanged += (_, _) => QueueSync();
        Sync();
        _clock.Start();
        Log.Info("Mídia: monitorando sessões.");
    }

    /// <summary>Junta rajadas de eventos (vêm de várias threads) numa só reavaliação.</summary>
    void QueueSync()
    {
        if (Interlocked.Exchange(ref _syncQueued, 1) == 1) return;
        _ui.InvokeAsync(() =>
        {
            Volatile.Write(ref _syncQueued, 0);
            Sync();
        }, DispatcherPriority.Background);
    }

    /// <summary>
    /// Atualiza a lista de sessões e escolhe a que vai para a barra.
    /// Abas de navegador (ex.: WhatsApp Web) costumam deixar sessões paradas e sem nenhum
    /// controle; essas são ignoradas.
    /// </summary>
    void Sync()
    {
        if (_manager is null) return;
        IReadOnlyList<Session> all;
        try { all = _manager.GetSessions(); }
        catch (Exception ex) { Log.Error(ex, "mídia: listar sessões"); return; }

        // Reaproveita os trackers existentes: primeiro pelo mesmo objeto, depois pelo mesmo app.
        var leftovers = _trackers.ToList();
        var matched = new Tracker?[all.Count];
        for (int i = 0; i < all.Count; i++)
        {
            var t = leftovers.FirstOrDefault(x => ReferenceEquals(x.Session, all[i]));
            if (t is null) continue;
            matched[i] = t;
            leftovers.Remove(t);
        }
        for (int i = 0; i < all.Count; i++)
        {
            if (matched[i] is not null) continue;
            var t = leftovers.FirstOrDefault(x => x.AppId == (all[i].SourceAppUserModelId ?? ""));
            if (t is not null)
            {
                leftovers.Remove(t);
                t.Rebind(all[i]);
            }
            matched[i] = t ?? new Tracker(this, all[i]);
        }
        foreach (var gone in leftovers)
        {
            gone.Dispose();
            if (gone == _pinned) _pinned = null;
        }
        _trackers.Clear();
        _trackers.AddRange(matched!);

        var usable = _trackers.Where(t => IsUsable(t.Session)).ToList();
        // Mídias em curso: tocando, ou que tocaram e foram pausadas (o cartão não some ao
        // pausar). Apps costumam deixar sessões paradas que nunca tocaram (ex.: um áudio
        // do WhatsApp): essas não contam.
        var active = usable.Where(t => IsPlaying(t.Session) || (t.EverPlayed && IsPaused(t.Session))).ToList();

        // Mídia da barra: a fixada pelo usuário; senão a sessão atual do Windows, uma que
        // esteja tocando ou qualquer uma em curso. Se nada está em curso (ex.: Spotify
        // pausado quando o TinyDeck abriu), a sessão atual do Windows, para poder retomá-la.
        string? pinnedApp = _state.Settings.PinnedMediaApp;
        var pinned = (_pinned is not null && usable.Contains(_pinned) ? _pinned : null)
                     ?? (pinnedApp is null ? null : usable.FirstOrDefault(t => t.AppId == pinnedApp));

        Session? current = null;
        try { current = _manager.GetCurrentSession(); } catch { /* sem sessão atual */ }
        Tracker? IsCurrent(List<Tracker> list) =>
            list.FirstOrDefault(t => ReferenceEquals(t.Session, current))
            ?? list.FirstOrDefault(t => current is not null && t.AppId == current.SourceAppUserModelId);
        var featured = pinned
                       ?? IsCurrent(active)
                       ?? active.FirstOrDefault(t => IsPlaying(t.Session))
                       ?? active.FirstOrDefault()
                       ?? IsCurrent(usable)
                       ?? usable.FirstOrDefault();

        // Um cartão por mídia em curso, mais a da barra (mantendo a ordem do Windows).
        var listed = usable.Where(t => active.Contains(t) || t == featured).ToList();

        foreach (var t in _trackers)
        {
            t.Vm.IsFeatured = t == featured;
            t.Vm.IsPinned = t == pinned;
            t.Vm.CanPin = listed.Count > 1 || t == pinned;
            t.Vm.HasDivider = listed.IndexOf(t) > 0;
        }

        SyncCollection(_state.Sessions, listed.Select(t => t.Vm).ToList());
        _state.Media = featured?.Vm!;
    }

    /// <summary>Deixa a coleção igual à lista sem recriá-la (evita piscar o popup).</summary>
    static void SyncCollection(System.Collections.ObjectModel.ObservableCollection<MediaVm> target, List<MediaVm> wanted)
    {
        for (int i = target.Count - 1; i >= 0; i--)
            if (!wanted.Contains(target[i])) target.RemoveAt(i);
        for (int i = 0; i < wanted.Count; i++)
        {
            int at = target.IndexOf(wanted[i]);
            if (at < 0) target.Insert(i, wanted[i]);
            else if (at != i) target.Move(at, i);
        }
    }

    /// <summary>Fixa a mídia na barra; se já estava fixada, volta para a escolha automática.</summary>
    void TogglePin(Tracker t)
    {
        if (t.Vm.IsPinned)
        {
            _pinned = null;
            _state.Settings.PinnedMediaApp = null;
        }
        else
        {
            _pinned = t;
            _state.Settings.PinnedMediaApp = t.AppId;
        }
        Sync();
    }

    static bool IsPlaying(Session s)
    {
        try { return s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; }
        catch { return false; }
    }

    static bool IsPaused(Session s)
    {
        try { return s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused; }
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

    /// <summary>Acompanha uma sessão e mantém o MediaVm dela atualizado.</summary>
    sealed class Tracker : IDisposable
    {
        readonly MediaService _owner;
        GlobalSystemMediaTransportControlsSessionTimelineProperties? _timeline;
        double _rate = 1;
        int _mediaVersion;
        // Posição pedida pelo usuário, válida até o app mandar uma timeline nova.
        (TimeSpan Position, DateTimeOffset At)? _seekOverride;

        public Session Session { get; private set; }
        public MediaVm Vm { get; } = new();
        public string AppId => Session.SourceAppUserModelId ?? "";
        /// <summary>Tocou alguma vez enquanto o TinyDeck acompanha a sessão.</summary>
        public bool EverPlayed { get; private set; }

        public Tracker(MediaService owner, Session session)
        {
            _owner = owner;
            Session = session;
            Vm.PlayPauseCommand = new AsyncCommand(() => RunAsync(s => s.TryTogglePlayPauseAsync()));
            Vm.NextCommand = new AsyncCommand(() => RunAsync(s => s.TrySkipNextAsync()));
            Vm.PreviousCommand = new AsyncCommand(() => RunAsync(s => s.TrySkipPreviousAsync()));
            Vm.TogglePinCommand = new AsyncCommand(() =>
            {
                _owner.TogglePin(this);
                return Task.CompletedTask;
            });
            Vm.SeekTo = SeekToAsync;
            Attach();
        }

        /// <summary>Passa a acompanhar outro objeto de sessão do mesmo app.</summary>
        public void Rebind(Session session)
        {
            if (ReferenceEquals(session, Session)) return;
            Detach();
            Session = session;
            Attach();
        }

        void Attach()
        {
            Session.MediaPropertiesChanged += OnMediaPropertiesChanged;
            Session.PlaybackInfoChanged += OnPlaybackInfoChanged;
            Session.TimelinePropertiesChanged += OnTimelineChanged;

            Vm.SourceApp = MediaVm.PrettyAppName(Session.SourceAppUserModelId);
            Vm.HasSession = true;
            RefreshPlayback();
            RefreshTimeline();
            _ = RefreshMediaPropertiesAsync();
        }

        void Detach()
        {
            Session.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            Session.PlaybackInfoChanged -= OnPlaybackInfoChanged;
            Session.TimelinePropertiesChanged -= OnTimelineChanged;
        }

        public void Dispose() => Detach();

        async Task RunAsync(Func<Session, IAsyncOperation<bool>> action) => await action(Session);

        async Task SeekToAsync(double fraction)
        {
            if (_timeline is not { } t) return;
            var s = Session;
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

        // Eventos WinRT chegam em threads do pool: voltamos para a thread da UI.
        void OnMediaPropertiesChanged(Session s, MediaPropertiesChangedEventArgs e) =>
            _owner._ui.InvokeAsync(() => _ = RefreshMediaPropertiesAsync());

        void OnPlaybackInfoChanged(Session s, PlaybackInfoChangedEventArgs e)
        {
            _owner._ui.InvokeAsync(RefreshPlayback);
            // Tocar/pausar pode mudar quais sessões valem a pena e qual vai para a barra.
            _owner.QueueSync();
        }

        void OnTimelineChanged(Session s, TimelinePropertiesChangedEventArgs e) =>
            _owner._ui.InvokeAsync(RefreshTimeline);

        async Task RefreshMediaPropertiesAsync()
        {
            var s = Session;
            int version = ++_mediaVersion;
            try
            {
                var p = await s.TryGetMediaPropertiesAsync();
                if (version != _mediaVersion || p is null) return;
                Vm.Title = string.IsNullOrWhiteSpace(p.Title) ? Localization.Loc.T("Untitled") : p.Title;
                Vm.Artist = p.Artist ?? "";

                var thumb = await LoadThumbnailAsync(p.Thumbnail);
                if (version == _mediaVersion) Vm.Thumbnail = thumb;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "mídia: propriedades");
            }
        }

        void RefreshPlayback()
        {
            try
            {
                // Quando o app de música está fechando, o Windows pode devolver dados vazios.
                if (Session.GetPlaybackInfo() is not { Controls: { } c } info) return;
                Vm.IsPlaying = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                if (Vm.IsPlaying) EverPlayed = true;
                Vm.CanPrevious = c.IsPreviousEnabled;
                Vm.CanNext = c.IsNextEnabled;
                Vm.CanPlayPause = c.IsPlayPauseToggleEnabled || c.IsPlayEnabled || c.IsPauseEnabled;
                Vm.CanSeek = c.IsPlaybackPositionEnabled;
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
            try { _timeline = Session.GetTimelineProperties(); }
            catch (Exception ex) { Log.Error(ex, "mídia: timeline"); _timeline = null; }
            UpdatePosition();
        }

        public void UpdatePosition()
        {
            if (_timeline is not { } t)
            {
                Vm.SetTimeline(TimeSpan.Zero, TimeSpan.Zero);
                return;
            }

            var duration = t.EndTime - t.StartTime;
            TimeSpan position;
            if (_seekOverride is { } o)
            {
                position = o.Position;
                if (Vm.IsPlaying) position += (DateTimeOffset.Now - o.At) * _rate;
            }
            else
            {
                position = t.Position - t.StartTime;
                if (Vm.IsPlaying && t.LastUpdatedTime.Year > 2000)
                    position += (DateTimeOffset.Now - t.LastUpdatedTime) * _rate;
            }

            if (duration < TimeSpan.Zero) duration = TimeSpan.Zero;
            position = position < TimeSpan.Zero ? TimeSpan.Zero : position > duration ? duration : position;

            // Segundos inteiros: evita notificações de mudança desnecessárias.
            Vm.SetTimeline(TimeSpan.FromSeconds(Math.Floor(position.TotalSeconds)),
                           TimeSpan.FromSeconds(Math.Floor(duration.TotalSeconds)));
        }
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

    public void Dispose()
    {
        _state.Settings.PropertyChanged -= OnSettingsChanged;
        _clock.Stop();
        foreach (var t in _trackers) t.Dispose();
        _trackers.Clear();
    }
}
