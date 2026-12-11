using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TinyDeck.Views;

/// <summary>
/// Texto de uma linha que, quando não cabe na largura disponível, rola em loop infinito
/// (como no Spotify): pausa no início, desliza até a segunda cópia e recomeça sem emenda.
/// Quando cabe, fica parado e alinhado à esquerda.
/// Fonte e cor são herdadas do controle (FontSize, Foreground, FontWeight...).
/// </summary>
public sealed class MarqueeText : UserControl
{
    const double Gap = 36;            // espaço entre o fim do texto e a cópia que vem atrás
    const double SpeedDipPerSec = 28; // velocidade da rolagem
    const double PauseSec = 2.5;      // parada no início de cada volta
    const double FadeDip = 10;        // esmaecimento nas bordas enquanto rola

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(MarqueeText),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure,
            (d, _) => ((MarqueeText)d).OnTextChanged()));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    readonly TextBlock _first = new();
    readonly TextBlock _second = new() { Visibility = Visibility.Collapsed };
    readonly StackPanel _strip = new() { Orientation = Orientation.Horizontal };
    readonly TranslateTransform _offset = new();
    readonly Canvas _viewport = new() { ClipToBounds = true };

    bool _scrolling;
    double _scrollWidth = double.NaN; // largura para a qual a animação atual foi montada

    public MarqueeText()
    {
        Focusable = false;
        IsTabStop = false;
        _second.Margin = new Thickness(Gap, 0, 0, 0);
        _strip.Children.Add(_first);
        _strip.Children.Add(_second);
        _strip.RenderTransform = _offset;
        _viewport.Children.Add(_strip);
        Content = _viewport;
        // Sem estar na tela não há o que animar.
        IsVisibleChanged += (_, _) => Restart();
    }

    void OnTextChanged()
    {
        _first.Text = _second.Text = Text ?? "";
        Restart();
    }

    void Restart()
    {
        _scrollWidth = double.NaN;
        InvalidateArrange();
    }

    // O UserControl desenha o conteúdo pelo seu template: a base precisa medir e posicionar
    // esse template, senão nada aparece. O Canvas não pede tamanho; o do texto vem daqui.
    protected override Size MeasureOverride(Size constraint)
    {
        base.MeasureOverride(constraint);
        _first.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var text = _first.DesiredSize;
        double width = double.IsInfinity(constraint.Width) ? text.Width : Math.Min(text.Width, constraint.Width);
        return new Size(width, text.Height);
    }

    protected override Size ArrangeOverride(Size arrangeBounds)
    {
        base.ArrangeOverride(arrangeBounds);

        double textWidth = _first.DesiredSize.Width;
        bool overflow = IsVisible && textWidth > arrangeBounds.Width + 0.5;
        if (overflow != _scrolling || (overflow && !SameWidth(arrangeBounds.Width)))
            UpdateScrolling(overflow, textWidth, arrangeBounds.Width);
        return arrangeBounds;
    }

    bool SameWidth(double w) => Math.Abs(_scrollWidth - w) < 0.5;

    void UpdateScrolling(bool overflow, double textWidth, double viewWidth)
    {
        _scrolling = overflow;
        _scrollWidth = viewWidth;
        _second.Visibility = overflow ? Visibility.Visible : Visibility.Collapsed;

        if (!overflow)
        {
            _offset.BeginAnimation(TranslateTransform.XProperty, null);
            _offset.X = 0;
            _viewport.OpacityMask = null;
            return;
        }

        // Ao fim de cada volta a segunda cópia está exatamente onde a primeira começou:
        // voltar ao zero não dá salto visível.
        double distance = textWidth + Gap;
        var pause = TimeSpan.FromSeconds(PauseSec);
        var end = pause + TimeSpan.FromSeconds(distance / SpeedDipPerSec);
        var anim = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
        anim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        anim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(pause)));
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(-distance, KeyTime.FromTimeSpan(end)));
        // Rolagem de texto não precisa de 60 fps; poupa CPU numa animação que fica sempre na tela.
        Timeline.SetDesiredFrameRate(anim, 30);
        _offset.BeginAnimation(TranslateTransform.XProperty, anim);

        // Esmaecimento nas bordas: a direita sempre (há mais texto adiante); a esquerda só
        // enquanto rola, para o começo do texto ficar nítido durante a pausa.
        double fade = Math.Min(0.25, FadeDip / Math.Max(1, viewWidth));
        var leftEdge = new GradientStop(Colors.Black, 0);
        var mask = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        mask.GradientStops.Add(leftEdge);
        mask.GradientStops.Add(new GradientStop(Colors.Black, fade));
        mask.GradientStops.Add(new GradientStop(Colors.Black, 1 - fade));
        mask.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
        _viewport.OpacityMask = mask;

        // Mesma duração da rolagem: as duas animações andam juntas a cada volta.
        var ramp = TimeSpan.FromSeconds(Math.Min(0.3, (end - pause).TotalSeconds / 3));
        var edge = new ColorAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
        edge.KeyFrames.Add(new DiscreteColorKeyFrame(Colors.Black, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        edge.KeyFrames.Add(new DiscreteColorKeyFrame(Colors.Black, KeyTime.FromTimeSpan(pause)));
        edge.KeyFrames.Add(new LinearColorKeyFrame(Colors.Transparent, KeyTime.FromTimeSpan(pause + ramp)));
        edge.KeyFrames.Add(new DiscreteColorKeyFrame(Colors.Transparent, KeyTime.FromTimeSpan(end - ramp)));
        edge.KeyFrames.Add(new LinearColorKeyFrame(Colors.Black, KeyTime.FromTimeSpan(end)));
        Timeline.SetDesiredFrameRate(edge, 30);
        leftEdge.BeginAnimation(GradientStop.ColorProperty, edge);
    }
}
