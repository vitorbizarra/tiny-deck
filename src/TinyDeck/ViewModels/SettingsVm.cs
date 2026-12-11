using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using TinyDeck.Localization;

namespace TinyDeck.ViewModels;

public enum WidgetPlacement { NextToTray, Left }
/// <summary>
/// Pequeno: só a capa. Médio, grande e personalizado: a largura acompanha o texto até
/// um limite; o que não cabe rola em loop.
/// </summary>
public enum WidgetSizeMode { Small, Medium, Large, Custom }
public enum PanelTheme { System, Dark, Light }
/// <summary>Cor de destaque do painel e do widget. System = a cor de destaque do Windows.</summary>
public enum AccentChoice { Blue, Teal, Green, Orange, Red, Pink, Purple, System }

/// <summary>
/// Preferências do usuário, salvas em %AppData%\TinyDeck\settings.json a cada mudança.
/// Fica fora de %LocalAppData%\TinyDeck, que é a pasta de instalação do Velopack.
/// "Iniciar com o Windows" não fica aqui: vive no registro (ver AppInfoVm).
/// </summary>
public sealed class SettingsVm : ObservableObject
{
    static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TinyDeck", "settings.json");

    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    bool _loading;
    bool _showDevices = true, _showCover = true, _showTitle = true, _showArtist = true, _showControls = true;
    bool _overlay, _autoCheckUpdates = true;
    WidgetPlacement _placement = WidgetPlacement.NextToTray;
    WidgetSizeMode _widgetSize = WidgetSizeMode.Medium;
    double _customTextWidth = DefaultCustomTextWidth;
    PanelTheme _theme = PanelTheme.System;
    AccentChoice _accent = AccentChoice.Blue;
    AppLanguage _language = AppLanguage.System;
    string? _pinnedMediaApp;

    // ----- Idioma -----
    public AppLanguage Language
    {
        get => _language;
        set
        {
            if (!Change(ref _language, value)) return;
            OnPropertyChanged(nameof(LanguageSystem));
            OnPropertyChanged(nameof(LanguagePortuguese));
            OnPropertyChanged(nameof(LanguageEnglish));
        }
    }
    // Para RadioButtons no XAML.
    public bool LanguageSystem { get => _language == AppLanguage.System; set { if (value) Language = AppLanguage.System; } }
    public bool LanguagePortuguese { get => _language == AppLanguage.Portuguese; set { if (value) Language = AppLanguage.Portuguese; } }
    public bool LanguageEnglish { get => _language == AppLanguage.English; set { if (value) Language = AppLanguage.English; } }

    // ----- Itens do widget -----
    public bool ShowDevices { get => _showDevices; set => Change(ref _showDevices, value); }
    public bool ShowCover { get => _showCover; set => Change(ref _showCover, value); }
    public bool ShowTitle { get => _showTitle; set => Change(ref _showTitle, value); }
    public bool ShowArtist { get => _showArtist; set => Change(ref _showArtist, value); }
    public bool ShowControls { get => _showControls; set => Change(ref _showControls, value); }

    // ----- Tamanho -----
    public WidgetSizeMode WidgetSize
    {
        get => _widgetSize;
        set
        {
            if (!Change(ref _widgetSize, value)) return;
            OnPropertyChanged(nameof(SizeSmall));
            OnPropertyChanged(nameof(SizeMedium));
            OnPropertyChanged(nameof(SizeLarge));
            OnPropertyChanged(nameof(SizeCustom));
        }
    }
    // Para RadioButtons no XAML.
    public bool SizeSmall { get => _widgetSize == WidgetSizeMode.Small; set { if (value) WidgetSize = WidgetSizeMode.Small; } }
    public bool SizeMedium { get => _widgetSize == WidgetSizeMode.Medium; set { if (value) WidgetSize = WidgetSizeMode.Medium; } }
    public bool SizeLarge { get => _widgetSize == WidgetSizeMode.Large; set { if (value) WidgetSize = WidgetSizeMode.Large; } }
    public bool SizeCustom { get => _widgetSize == WidgetSizeMode.Custom; set { if (value) WidgetSize = WidgetSizeMode.Custom; } }

    public const double MinCustomTextWidth = 40, MaxCustomTextWidth = 300, DefaultCustomTextWidth = 100;

    /// <summary>Largura máxima do texto no tamanho personalizado (DIPs).</summary>
    public double CustomTextWidth
    {
        get => _customTextWidth;
        set => Change(ref _customTextWidth, Math.Round(Math.Clamp(value, MinCustomTextWidth, MaxCustomTextWidth)));
    }

    // ----- Posição -----
    public WidgetPlacement Placement
    {
        get => _placement;
        set
        {
            if (!Change(ref _placement, value)) return;
            OnPropertyChanged(nameof(PlaceNextToTray));
            OnPropertyChanged(nameof(PlaceLeft));
        }
    }
    // Para RadioButtons no XAML.
    public bool PlaceNextToTray { get => _placement == WidgetPlacement.NextToTray; set { if (value) Placement = WidgetPlacement.NextToTray; } }
    public bool PlaceLeft { get => _placement == WidgetPlacement.Left; set { if (value) Placement = WidgetPlacement.Left; } }

    /// <summary>Desenha o widget por cima da barra em vez de dentro dela.</summary>
    public bool Overlay { get => _overlay; set => Change(ref _overlay, value); }

    // ----- Tema -----
    public PanelTheme Theme
    {
        get => _theme;
        set
        {
            if (!Change(ref _theme, value)) return;
            OnPropertyChanged(nameof(ThemeSystem));
            OnPropertyChanged(nameof(ThemeDark));
            OnPropertyChanged(nameof(ThemeLight));
        }
    }
    public bool ThemeSystem { get => _theme == PanelTheme.System; set { if (value) Theme = PanelTheme.System; } }
    public bool ThemeDark { get => _theme == PanelTheme.Dark; set { if (value) Theme = PanelTheme.Dark; } }
    public bool ThemeLight { get => _theme == PanelTheme.Light; set { if (value) Theme = PanelTheme.Light; } }

    public AccentChoice Accent { get => _accent; set => Change(ref _accent, value); }

    // ----- Mídia -----
    /// <summary>
    /// App cuja mídia fica fixada na barra (AppUserModelId, ex.: "Spotify.exe").
    /// null = escolha automática.
    /// </summary>
    public string? PinnedMediaApp
    {
        get => _pinnedMediaApp;
        set { if (Change(ref _pinnedMediaApp, string.IsNullOrEmpty(value) ? null : value)) { OnPropertyChanged(nameof(HasPinnedMedia)); OnPropertyChanged(nameof(PinnedMediaName)); } }
    }
    public string PinnedMediaName => MediaVm.PrettyAppName(_pinnedMediaApp);
    public bool HasPinnedMedia => _pinnedMediaApp is not null;

    // ----- Atualizações -----
    public bool AutoCheckUpdates { get => _autoCheckUpdates; set => Change(ref _autoCheckUpdates, value); }

    bool Change<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (!Set(ref field, value, name)) return false;
        if (!_loading) Save();
        return true;
    }

    sealed class Dto
    {
        public bool ShowDevices { get; set; } = true;
        public bool ShowCover { get; set; } = true;
        public bool ShowTitle { get; set; } = true;
        public bool ShowArtist { get; set; } = true;
        public bool ShowControls { get; set; } = true;
        public WidgetSizeMode WidgetSize { get; set; } = WidgetSizeMode.Medium;
        public double CustomTextWidth { get; set; } = DefaultCustomTextWidth;
        public WidgetPlacement Placement { get; set; }
        public bool Overlay { get; set; }
        public PanelTheme Theme { get; set; }
        public AccentChoice Accent { get; set; }
        public AppLanguage Language { get; set; }
        public string? PinnedMediaApp { get; set; }
        public bool AutoCheckUpdates { get; set; } = true;
    }

    public static SettingsVm Load()
    {
        var vm = new SettingsVm { _loading = true };
        try
        {
            if (File.Exists(FilePath) && JsonSerializer.Deserialize<Dto>(File.ReadAllText(FilePath), Json) is { } d)
            {
                vm.ShowDevices = d.ShowDevices;
                vm.ShowCover = d.ShowCover;
                vm.ShowTitle = d.ShowTitle;
                vm.ShowArtist = d.ShowArtist;
                vm.ShowControls = d.ShowControls;
                vm.WidgetSize = Enum.IsDefined(d.WidgetSize) ? d.WidgetSize : WidgetSizeMode.Medium;
                vm.CustomTextWidth = d.CustomTextWidth;
                vm.Placement = d.Placement;
                vm.Overlay = d.Overlay;
                vm.Theme = d.Theme;
                vm.Accent = Enum.IsDefined(d.Accent) ? d.Accent : AccentChoice.Blue;
                vm.Language = Enum.IsDefined(d.Language) ? d.Language : AppLanguage.System;
                vm.PinnedMediaApp = d.PinnedMediaApp;
                vm.AutoCheckUpdates = d.AutoCheckUpdates;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "ler configurações");
        }
        vm._loading = false;
        return vm;
    }

    void Save()
    {
        try
        {
            var dto = new Dto
            {
                ShowDevices = _showDevices,
                ShowCover = _showCover,
                ShowTitle = _showTitle,
                ShowArtist = _showArtist,
                ShowControls = _showControls,
                WidgetSize = _widgetSize,
                CustomTextWidth = _customTextWidth,
                Placement = _placement,
                Overlay = _overlay,
                Theme = _theme,
                Accent = _accent,
                Language = _language,
                PinnedMediaApp = _pinnedMediaApp,
                AutoCheckUpdates = _autoCheckUpdates,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(dto, Json));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "salvar configurações");
        }
    }
}
