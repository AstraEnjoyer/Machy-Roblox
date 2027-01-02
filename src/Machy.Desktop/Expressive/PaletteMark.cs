using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Machy.Desktop.ViewModels;
using Machy.Desktop.Views;

namespace Machy.Desktop.Expressive;

// Paint a real sample of each family. Unlike the random navigation marker,
// palette samples keep their identity as you compare colours.
internal sealed class PaletteMark : Grid
{
    private readonly ContourView _shape;
    private readonly Border _tick;
    private readonly SpringValue _selection;
    private readonly Vector2[] _rest, _chosen, _outline = new Vector2[Contours.Segments * 3];

    internal PaletteMark(string colour, string shape, ThemeFamily? family = null)
    {
        var fill = Color.Parse(colour);
        Width = Height = family == null ? 34 : 52;
        var circle = Contours.Eligible.Single(c => c.Name == "Circle").Points;
        var contour = Contours.Eligible.Single(c => c.Name == shape).Points;
        (_rest, _chosen) = family == null ? (circle, contour) : (contour, circle);
        _shape = new() { Fill = new SolidColorBrush(fill) };
        if (family != null)
        {
            _shape.Fill = new LinearGradientBrush
            {
                StartPoint = RelativePoint.TopLeft, EndPoint = RelativePoint.BottomRight,
                GradientStops =
                {
                    new(((ISolidColorBrush)family.Light.Ring).Color, 0),
                    new(((ISolidColorBrush)family.Light.Ring).Color, .34),
                    new(fill, .34), new(fill, .66),
                    new(((ISolidColorBrush)family.Dark.Line).Color, .66),
                    new(((ISolidColorBrush)family.Dark.Line).Color, 1)
                }
            };
        }
        _tick = new Border
        {
            Width = 28, Height = 28, CornerRadius = new(14),
            Background = new SolidColorBrush(fill),
            Child = new Glyph { Kind = "Check", Width = 20, Height = 20, Foreground = MainWindow.Contrast(fill) }
        };
        Children.Add(_shape);
        Children.Add(_tick);
        _selection = new(this, 26, Draw);
    }

    internal void Select(bool selected, bool animate)
    {
        double target = selected ? 1 : 0;
        if (_shape.IsLoaded && _selection.Target == target && (animate || !_selection.Moving)) return;
        _selection.Move(target, animate);
    }

    private void Draw(double amount)
    {
        for (int i = 0; i < _outline.Length; i++)
            _outline[i] = Vector2.Lerp(_rest[i], _chosen[i], (float)amount);
        _shape.SetOutline(_outline);
        _tick.Opacity = amount;
    }
}
