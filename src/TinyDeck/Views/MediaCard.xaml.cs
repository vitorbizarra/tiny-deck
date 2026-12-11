using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using TinyDeck.ViewModels;

namespace TinyDeck.Views;

/// <summary>Cartão de uma mídia no popup: capa, textos, barra de progresso e controles.</summary>
public partial class MediaCard : UserControl
{
    MediaVm? _vm;
    bool _seeking;

    public MediaCard()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Bind(DataContext as MediaVm);
        // O popup fica escondido boa parte do tempo: ao reaparecer, pega a posição atual.
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) SyncSeekBar();
            else _seeking = false;
        };
        Unloaded += (_, _) => Bind(null);
        Loaded += (_, _) => Bind(DataContext as MediaVm);
        // Clicar na barra (fora da bolinha) faz o Slider pular para o ponto e marcar o
        // evento como tratado; sem handledEventsToo, o clique não iniciaria o seek.
        SeekBar.AddHandler(PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler(SeekBar_MouseDown), handledEventsToo: true);
        SeekBar.ValueChanged += (_, _) =>
        {
            // Enquanto arrasta, o tempo mostra para onde a mídia vai.
            if (_seeking && _vm is not null)
                PositionLabel.SetCurrentValue(TextBlock.TextProperty, Format(_vm.Duration * SeekBar.Value));
        };
    }

    void Bind(MediaVm? vm)
    {
        if (ReferenceEquals(vm, _vm)) return;
        if (_vm is not null) _vm.PropertyChanged -= OnMediaChanged;
        _vm = vm;
        _seeking = false;
        if (_vm is not null) _vm.PropertyChanged += OnMediaChanged;
        SyncSeekBar();
    }

    void OnMediaChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MediaVm.Progress)) SyncSeekBar();
    }

    void SyncSeekBar()
    {
        if (_seeking) return;
        SeekBar.SetCurrentValue(RangeBase.ValueProperty, _vm?.Progress ?? 0);
    }

    void SeekBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (SeekBar.IsEnabled) _seeking = true;
    }

    async void SeekBar_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_seeking) return;
        _seeking = false;
        if (_vm?.SeekTo is { } seek) await seek(SeekBar.Value);
    }

    void SeekBar_LostMouseCapture(object sender, MouseEventArgs e)
    {
        // Arraste cancelado (ex.: o popup perdeu o foco): volta a seguir a mídia.
        if (_seeking && Mouse.LeftButton != MouseButtonState.Pressed) _seeking = false;
    }

    static string Format(TimeSpan t) =>
        t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
}
