using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Machy.Desktop.ViewModels;
using Machy.Desktop.Views;

namespace Machy.Desktop.Expressive;

// Slide a continuous strip through three masks. The gaps and hit targets
// stay fixed while the image entering the centre opens to its full width.
public sealed class ArtworkCarousel : Control
{
    private static readonly IBrush Shade = new SolidColorBrush(Color.FromArgb(76, 0, 0, 0));
    private ExperienceViewModel? _game;
    private double _offset, _velocity, _spread, _spreadSpeed, _zoom, _zoomSpeed;
    private double _fadeSpeed;
    private int _index;
    private bool _pending, _moving;
    private long _last;
    private IPointer? _drag;
    private double _start, _origin;

    internal bool Expanded { get; private set; }
    internal double Offset => _offset;
    internal double Zoom => _zoom;
    internal double SideWidth => Math.Round(Bounds.Width * .126);
    internal double Inset => (SideWidth + Gap) * _spread * (1 - _zoom);
    private double Gap => Bounds.Width < 750 ? 8 : 12;
    private double SpreadTarget => _game?.HasGallery == true ? 1 : 0;
    private double ArtTarget => _game?.Cover == null ? 0 : 1;
    internal event Action? LayoutChanged;

    public ArtworkCarousel()
    {
        ClipToBounds = true;
        SizeChanged += (_, _) => LayoutChanged?.Invoke();
        DetachedFromVisualTree += (_, _) => Finish();
    }

    internal void SetGame(ExperienceViewModel? game)
    {
        _drag?.Capture(null);
        _game = game;
        _index = game?.ImagePosition.Index ?? 0;
        Expanded = false;
        Finish();
    }

    internal void ImageChanged()
    {
        if (_game == null) return;
        int index = _game.ImagePosition.Index;
        if (index != _index)
        {
            // The view model commits immediately. Rebase the strip around the
            // new origin without altering its position or current velocity.
            if (_game.SlideDirection == 0) _offset = _velocity = 0;
            else _offset += _game.SlideDirection;
            _index = index;
        }
        InvalidateVisual();
        if (Opacity != ArtTarget || _spread != SpreadTarget || _offset != 0 || _moving) Start();
    }

    internal void ToggleZoom()
    {
        Expanded = !Expanded;
        Start();
    }

    private void Start()
    {
        if (TopLevel.GetTopLevel(this) is not MainWindow window || !CanMove(window))
        {
            Finish();
            return;
        }
        if (!_moving) _last = Stopwatch.GetTimestamp();
        _moving = true;
        if (_pending) return;
        _pending = true;
        window.RequestAnimationFrame(Frame);
    }

    private bool CanMove(MainWindow window) => IsEffectivelyVisible && window.IsVisible &&
        window.WindowState != WindowState.Minimized && window.Classes.Contains("motion");

    private void Frame(TimeSpan _)
    {
        _pending = false;
        if (!_moving) return;
        if (TopLevel.GetTopLevel(this) is not MainWindow window || !CanMove(window))
        {
            Finish();
            return;
        }
        var now = Stopwatch.GetTimestamp();
        Advance(Stopwatch.GetElapsedTime(_last, now).TotalSeconds);
        _last = now;
        if (_moving) Start();
    }

    internal void Advance(double elapsed)
    {
        double zoom = Expanded ? 1 : 0;
        var spring = new Spring(20, elapsed);
        if (_drag == null) (_offset, _velocity) = spring.Step(_offset, _velocity, 0);
        if (Opacity != ArtTarget || _spread != SpreadTarget || _zoom != zoom || _spreadSpeed != 0 || _zoomSpeed != 0)
        {
            (Opacity, _fadeSpeed) = spring.Step(Opacity, _fadeSpeed, ArtTarget);
            (_spread, _spreadSpeed) = spring.Step(_spread, _spreadSpeed, SpreadTarget);
            (_zoom, _zoomSpeed) = spring.Step(_zoom, _zoomSpeed, zoom);
            LayoutChanged?.Invoke();
        }
        InvalidateVisual();
        if (Math.Abs(Opacity - ArtTarget) + Math.Abs(_zoom - zoom) + Math.Abs(_spread - SpreadTarget) < .0005 &&
            Math.Abs(_zoomSpeed) + Math.Abs(_spreadSpeed) < .01)
        {
            if (_drag != null) _moving = false;
            else if (Math.Abs(_offset) < .0005 && Math.Abs(_velocity) < .01) Finish();
        }
    }

    internal void Finish()
    {
        _moving = false;
        Opacity = ArtTarget;
        _fadeSpeed = 0;
        _offset = _velocity = _spreadSpeed = _zoomSpeed = 0;
        _zoom = Expanded ? 1 : 0;
        _spread = SpreadTarget;
        LayoutChanged?.Invoke();
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_game?.HasGallery != true || _drag != null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _start = e.GetPosition(this).X;
        _origin = _offset;
        _velocity = 0;
        _drag = e.Pointer;
        _drag.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_drag != e.Pointer || TopLevel.GetTopLevel(this) is not MainWindow window || !CanMove(window)) return;
        _offset = _origin + Math.Clamp((e.GetPosition(this).X - _start) / Math.Max(1, Bounds.Width * .65), -1, 1);
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_drag != e.Pointer) return;
        var distance = e.GetPosition(this).X - _start;
        _drag = null;
        e.Pointer.Capture(null);
        if (_game is { HasGallery: true } game && Math.Abs(distance) >= Math.Min(64, Bounds.Width * .09))
            (distance < 0 ? game.NextImageCommand : game.PreviousImageCommand).Execute(null);
        Start();
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_drag != e.Pointer) return;
        _drag = null;
        Start();
    }

    // Interpolate the shared edges, so a growing centre and a shrinking
    // neighbour can never overlap or open a seam during a reversal.
    private double Edge(double slot)
    {
        double width = Bounds.Width, inset = Inset;
        if (slot < 0) return (slot + 1) * inset;
        if (slot > 1) return width + Gap + (slot - 2) * inset;
        return inset + slot * (width + Gap - 2 * inset);
    }

    public override void Render(DrawingContext context)
    {
        if (_game?.Cover == null || Bounds.Width <= 0 || Bounds.Height <= 0) return;
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        int first = (int)Math.Floor(-_offset);
        for (int i = first - 1; i <= first + 2; ++i)
        {
            double slot = i + _offset;
            var x = Edge(slot);
            var width = Edge(slot + 1) - x - Gap;
            if (width < 1 || x >= Bounds.Width || x + width <= 0 || _game.RelativeImage(i) is not { } image) continue;
            var depth = Math.Min(1, Math.Abs(slot));
            var y = depth * Bounds.Height * .081;
            var rect = new Rect(x, y, width, Bounds.Height - 2 * y);
            double radius = Math.Min(Math.Min(width, rect.Height) / 2, Math.Clamp(Bounds.Width * .046, 30, 48));
            double scale = Math.Max(width / image.Size.Width, rect.Height / image.Size.Height);
            double w = width / scale, h = rect.Height / scale;
            var crop = new Rect((image.Size.Width - w) * (.5 - Math.Clamp(slot, -1, 1) * .11),
                (image.Size.Height - h) / 2, w, h);
            using (context.PushClip(new RoundedRect(rect, radius)))
            {
                context.DrawImage(image, crop, rect);
                if (depth > 0)
                    using (context.PushOpacity(depth)) context.FillRectangle(Shade, rect);
            }
        }
    }
}
