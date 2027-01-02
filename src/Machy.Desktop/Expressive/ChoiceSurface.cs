using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using Machy.Desktop.ViewModels;

namespace Machy.Desktop.Expressive;

// The native popup relinquishes focus and pointer capture immediately. Only
// its drawing stays on the overlay for the last fraction of the spring.
public sealed class ChoiceSurface : Border
{
    private OverlayLayer? _layer;
    private SpringValue? _reveal;
    private Border? _exit;
    private Point? _position;

    public ChoiceSurface() => Opacity = 0;

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        ClearExit();
        _layer = this.FindAncestorOfType<OverlayLayer>();
        if (_layer == null)
        {
            Opacity = 1;
            return;
        }
        _reveal ??= new(_layer, 40, Draw);
        LayoutUpdated += Locate;
        Locate(this, EventArgs.Empty);
        _reveal.Move(1, DataContext is MainViewModel { ReducedMotion: false });
    }

    private void Locate(object? sender, EventArgs e) => _position = this.TranslatePoint(default, _layer!);

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        LayoutUpdated -= Locate;
        base.OnUnloaded(e);
        if (_layer == null || _reveal == null) return;
        if (_position is { } p && _layer.IsLoaded && Bounds.Width > 0 &&
            DataContext is MainViewModel { ReducedMotion: false } && TopLevel.GetTopLevel(_layer) is Window { IsVisible: true })
        {
            Opacity = 1;
            _exit = new Border
            {
                Background = new VisualBrush(this) { Stretch = Stretch.Fill },
                Width = Bounds.Width, Height = Bounds.Height, BoxShadow = BoxShadow,
                CornerRadius = CornerRadius, IsHitTestVisible = false
            };
            AutomationProperties.SetAccessibilityView(_exit, AccessibilityView.Raw);
            Canvas.SetLeft(_exit, p.X);
            Canvas.SetTop(_exit, p.Y);
            _layer.Children.Add(_exit);
        }
        _reveal.Move(0, _exit != null);
    }

    private void Draw(double value)
    {
        (_exit ?? this).Opacity = value;
        if (value == 0) ClearExit();
    }

    private void ClearExit()
    {
        if (_exit == null) return;
        _layer?.Children.Remove(_exit);
        _exit = null;
    }
}
