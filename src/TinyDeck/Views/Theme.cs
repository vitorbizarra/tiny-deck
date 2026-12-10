using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using TinyDeck.ViewModels;

namespace TinyDeck.Views;

/// <summary>
/// Cores do popup (incluindo as configurações). As janelas usam {DynamicResource ...}
/// com estas chaves; Apply() troca os pincéis e a interface atualiza na hora.
/// </summary>
public static class Theme
{
    const string PersonalizeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>Tema dos apps no Windows (Configurações → Cores → modo de app).</summary>
    public static bool SystemAppsLight =>
        Registry.GetValue(PersonalizeKey, "AppsUseLightTheme", 0) is int v && v == 1;

    /// <summary>Tema da barra de tarefas (modo do Windows), usado pelo widget.</summary>
    public static bool SystemTaskbarLight =>
        Registry.GetValue(PersonalizeKey, "SystemUsesLightTheme", 0) is int v && v == 1;

    public static bool IsLight(PanelTheme mode) => mode switch
    {
        PanelTheme.Light => true,
        PanelTheme.Dark => false,
        _ => SystemAppsLight,
    };

    public static void Apply(FrameworkElement root, bool light)
    {
        var r = root.Resources;
        if (light)
        {
            r["Surface"] = Brush(0xF5, 0xF9, 0xF9, 0xF9);
            r["SurfaceSolid"] = Brush(0xFF, 0xF9, 0xF9, 0xF9);
            r["SurfaceBorder"] = Brush(0x1F, 0x00, 0x00, 0x00);
            r["TextPrimary"] = Brush(0xE6, 0x00, 0x00, 0x00);
            r["Divider"] = Brush(0x1A, 0x00, 0x00, 0x00);
            r["Placeholder"] = Brush(0x14, 0x00, 0x00, 0x00);
            r["Track"] = Brush(0x26, 0x00, 0x00, 0x00);
            r["HoverBrush"] = Brush(0x14, 0x00, 0x00, 0x00);
            r["PressedBrush"] = Brush(0x26, 0x00, 0x00, 0x00);
            r["Accent"] = Brush(0xFF, 0x00, 0x5F, 0xB8);
            r["OnAccent"] = Brush(0xFF, 0xFF, 0xFF, 0xFF);
        }
        else
        {
            r["Surface"] = Brush(0xF2, 0x20, 0x20, 0x20);
            r["SurfaceSolid"] = Brush(0xFF, 0x20, 0x20, 0x20);
            r["SurfaceBorder"] = Brush(0x33, 0xFF, 0xFF, 0xFF);
            r["TextPrimary"] = Brush(0xF2, 0xFF, 0xFF, 0xFF);
            r["Divider"] = Brush(0x22, 0xFF, 0xFF, 0xFF);
            r["Placeholder"] = Brush(0x22, 0xFF, 0xFF, 0xFF);
            r["Track"] = Brush(0x33, 0xFF, 0xFF, 0xFF);
            r["HoverBrush"] = Brush(0x26, 0xFF, 0xFF, 0xFF);
            r["PressedBrush"] = Brush(0x40, 0xFF, 0xFF, 0xFF);
            r["Accent"] = Brush(0xFF, 0x60, 0xCD, 0xFF);
            r["OnAccent"] = Brush(0xFF, 0x00, 0x00, 0x00);
        }
    }

    static SolidColorBrush Brush(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}
