using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using TinyDeck.Native;
using TinyDeck.ViewModels;

namespace TinyDeck.Views;

public partial class TaskbarWidgetWindow : Window
{
    public event EventHandler? Clicked;
    public event EventHandler? ExitRequested;

    public TaskbarWidgetWindow(AppState state)
    {
        InitializeComponent();
        DataContext = state;
        SourceInitialized += (_, _) =>
        {
            // Fora do Alt+Tab e sem roubar o foco ao clicar.
            var hwnd = new WindowInteropHelper(this).Handle;
            uint ex = Win32.GetStyle(hwnd, Win32.GWL_EXSTYLE);
            Win32.SetStyle(hwnd, Win32.GWL_EXSTYLE, ex | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE);
        };
    }

    /// <summary>Largura que o conteúdo atual precisa (em DIPs), usada pelo TaskbarHost.</summary>
    public double PreferredWidthDip
    {
        get
        {
            ContentPanel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return Math.Ceiling(ContentPanel.DesiredSize.Width + Root.Padding.Left + Root.Padding.Right + 2);
        }
    }

    public void ApplyTheme(bool lightTaskbar)
    {
        var fg = lightTaskbar ? Colors.Black : Colors.White;
        Resources["Fg"] = Brush(fg, 0xFF);
        Resources["HoverBrush"] = Brush(fg, 0x1A);
        Resources["PressedBrush"] = Brush(fg, 0x33);
    }

    static SolidColorBrush Brush(Color c, byte alpha)
    {
        var b = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        b.Freeze();
        return b;
    }

    // Os botões marcam o evento como tratado, então isto só dispara fora deles.
    void Root_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => Clicked?.Invoke(this, EventArgs.Empty);

    void Exit_Click(object sender, RoutedEventArgs e) => ExitRequested?.Invoke(this, EventArgs.Empty);

    // O ContextMenu abre numa janela própria, fora da árvore visual do widget, e não
    // herda o DataContext de forma confiável: atribuímos aqui, a cada abertura.
    void ContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.ContextMenu menu && DataContext is AppState state)
            menu.DataContext = state.AppInfo;
    }
}
