using System.Windows;
using System.Windows.Controls;
using TinyDeck.Taskbar;

namespace TinyDeck.Views;

/// <summary>Configurações, exibidas dentro do popup (DataContext = AppState).</summary>
public partial class SettingsPanel : UserControl
{
    public SettingsPanel()
    {
        InitializeComponent();
        Win11Hint.Visibility = TaskbarHost.IsWindows11 ? Visibility.Visible : Visibility.Collapsed;
    }
}
