using System.Windows.Input;
using System.Windows.Media;

namespace TinyDeck.ViewModels;

public sealed class MediaVm : ObservableObject
{
    bool _hasSession, _isPlaying, _canPrevious, _canNext, _canPlayPause;
    string _title = "", _artist = "", _sourceApp = "";
    ImageSource? _thumbnail;
    TimeSpan _position, _duration;

    public bool HasSession
    {
        get => _hasSession;
        set { if (Set(ref _hasSession, value)) OnPropertyChanged(nameof(NoSession)); }
    }
    public bool NoSession => !_hasSession;

    public string Title { get => _title; set => Set(ref _title, value); }
    public string Artist { get => _artist; set => Set(ref _artist, value); }
    public string SourceApp { get => _sourceApp; set => Set(ref _sourceApp, value); }
    public ImageSource? Thumbnail
    {
        get => _thumbnail;
        set { if (Set(ref _thumbnail, value)) OnPropertyChanged(nameof(NoThumbnail)); }
    }
    public bool NoThumbnail => _thumbnail is null;

    public bool IsPlaying
    {
        get => _isPlaying;
        set { if (Set(ref _isPlaying, value)) OnPropertyChanged(nameof(PlayPauseGlyph)); }
    }
    public string PlayPauseGlyph => _isPlaying ? Glyphs.Pause : Glyphs.Play;

    public bool CanPrevious { get => _canPrevious; set => Set(ref _canPrevious, value); }
    public bool CanNext { get => _canNext; set => Set(ref _canNext, value); }
    public bool CanPlayPause { get => _canPlayPause; set => Set(ref _canPlayPause, value); }

    bool _canSeek;
    /// <summary>O app de música aceita mudar a posição (o Spotify, por exemplo, pode não aceitar).</summary>
    public bool CanSeek { get => _canSeek; set => Set(ref _canSeek, value); }

    /// <summary>Muda a posição para uma fração (0–1) da duração. Definido pelo MediaService.</summary>
    public Func<double, Task>? SeekTo { get; set; }
    public TimeSpan Duration => _duration;

    public bool HasTimeline => _duration > TimeSpan.Zero;
    public double Progress => HasTimeline ? Math.Clamp(_position / _duration, 0, 1) : 0;
    public string PositionText => Format(_position);
    public string DurationText => Format(_duration);

    // Definidos pelo MediaService depois que as janelas já existem: precisam notificar,
    // senão os botões ficam ligados a um comando nulo.
    ICommand? _playPauseCommand, _nextCommand, _previousCommand;
    public ICommand? PlayPauseCommand { get => _playPauseCommand; set => Set(ref _playPauseCommand, value); }
    public ICommand? NextCommand { get => _nextCommand; set => Set(ref _nextCommand, value); }
    public ICommand? PreviousCommand { get => _previousCommand; set => Set(ref _previousCommand, value); }

    public void SetTimeline(TimeSpan position, TimeSpan duration)
    {
        if (position == _position && duration == _duration) return;
        _position = position;
        _duration = duration;
        OnPropertyChanged(nameof(HasTimeline));
        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(PositionText));
        OnPropertyChanged(nameof(DurationText));
    }

    public void Clear()
    {
        HasSession = false;
        Title = Artist = SourceApp = "";
        Thumbnail = null;
        IsPlaying = CanPrevious = CanNext = CanPlayPause = CanSeek = false;
        SetTimeline(TimeSpan.Zero, TimeSpan.Zero);
    }

    static string Format(TimeSpan t) =>
        t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
}
