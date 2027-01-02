using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Machy.Desktop.Expressive;

// Let ToggleSwitch own capture, drag threshold, checked state and automation.
// Its Canvas.Left is the destination. Apply only the difference visually.
public sealed class SwitchThumb : Grid
{
    public static readonly StyledProperty<bool> AnimateProperty =
        AvaloniaProperty.Register<SwitchThumb, bool>(nameof(Animate));
    public bool Animate { get => GetValue(AnimateProperty); set => SetValue(AnimateProperty, value); }

    private readonly SpringValue _position;

    public SwitchThumb()
    {
        var offset = new TranslateTransform();
        RenderTransform = offset;
        _position = new(this, 32, x => offset.X = x - Canvas.GetLeft(this));
        PropertyChanged += (_, e) =>
        {
            if (e.Property == Canvas.LeftProperty || e.Property == AnimateProperty)
            {
                double left = Canvas.GetLeft(this);
                if (double.IsFinite(left)) _position.Move(left, Animate && e.Property != AnimateProperty);
            }
        };
    }
}
