using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Machy.Desktop.ViewModels;
using Machy.Desktop.Views;

namespace Machy.Desktop.Expressive;

public partial class HomeStage : UserControl
{
    private HomeSlide? _selected;
    private IImage? _artwork;
    private Color _accent;
    private bool _mono;
    private double _inset, _fontSize, _buttonHeight;
    private long _last, _started;
    private bool _pending;
    internal TranslateTransform Parallax { get; } = new();

    internal bool HasFeature => _selected != null;
    internal bool CanStep => Carousel.IsVisible;
    internal bool Interacting => Actions.IsPointerOver || Actions.IsKeyboardFocusWithin ||
        Selector.Picker.Flyout?.IsOpen == true || Carousel.IsPointerOver || Carousel.IsKeyboardFocusWithin;

    public HomeStage()
    {
        InitializeComponent();
        Selector.UseExpressiveMenu();
        Moon.SetOutline(Contours.Eligible.Single(x => x.Name == "Cookie9Sided").Points);
        Moon.Angle = -11;
        Badge.SetOutline(Contours.Eligible.Single(x => x.Name == "Flower").Points);
        SizeChanged += (_, _) => Fit();
        Unloaded += (_, _) => Settle();
    }

    private void Fit()
    {
        var width = Bounds.Width;
        bool compact = width < 760 || Bounds.Height < 620;
        Classes.Set("compact", compact);
        Classes.Set("narrow", width < 560);
        _inset = Math.Clamp((width - 400) * .08, 22, 52);
        _buttonHeight = compact ? 52 : 64;
        _fontSize = Math.Clamp(width * .069, 34, compact ? 46 : 74);
        double radius = Math.Clamp(width * .05, 32, 48);
        Panel.CornerRadius = new CornerRadius(radius);
        Header.Margin = new Thickness(_inset * .72);
        Pause.CornerRadius = SourcePill.CornerRadius = SurfaceGeometry.NestedRadius(radius, Header.Margin.Top, 22, 44);
        Actions.Margin = new Thickness(_inset, 0, 0, _inset);
        Message.Margin = new Thickness(_inset, 0, 0, _buttonHeight + _inset);
        Message.MaxWidth = Math.Max(210, width * .44 - _inset);
        Placeholder.Width = Math.Min(340, Message.MaxWidth);
        Sleep.Margin = new Thickness(width * .48, 0, _inset * .5, _buttonHeight + _inset);
        Winter.VerticalAlignment = compact ? Avalonia.Layout.VerticalAlignment.Top : Avalonia.Layout.VerticalAlignment.Bottom;
        Winter.Width = compact ? 106 : 156;
        Winter.Margin = compact ? new Thickness(0, Header.Margin.Top + 48, _inset, 0) : new Thickness(0, 0, _inset, _inset);
        foreach (HomeSlide slide in Covers.Children) slide.Fit(_inset, _fontSize, _buttonHeight);
    }

    internal void Reveal(double reveal)
    {
        Panel.Opacity = 1 - reveal;
        Panel.IsHitTestVisible = reveal < .9;
        if (reveal >= 1 && _started != 0) Settle();
    }

    internal void Present(GameCard? card, FeaturedGames rotation, bool loading, bool reduced, int direction)
    {
        var model = (MainViewModel)DataContext!;
        var feed = model.Browse;
        // Keep the actual placeholder under the first incoming cover until it is opaque.
        if (card == null)
        {
            Loading.IsVisible = loading;
            Unavailable.IsVisible = !loading;
            Status.Text = feed.Offline ? "You’re offline" : "No featured artwork available";
        }
        Launch.IsVisible = card == null;
        Play.IsVisible = Details.IsVisible = SourcePill.IsVisible = card != null;
        Play.CommandParameter = card;
        Details.Command = card?.Open;
        Source.Text = card != null && feed.Recent.Contains(card) ? "Recently played" : feed.Heading;
        var next = card == null ? null : rotation.Neighbor(1);
        var previous = card == null ? null : rotation.Neighbor(-1);
        Carousel.IsVisible = next != null;
        Pause.IsVisible = CanStep && !reduced;
        bool changed = _selected?.Card != card;
        if (changed) Select(card, direction, reduced);
        else if (reduced && _started != 0) Settle();
        if (_selected != null)
        {
            _selected.Previous.DataContext = previous;
            _selected.Next.DataContext = next;
            ToolTip.SetTip(Next, next?.Name);
            ToolTip.SetTip(Previous, previous?.Name);
        }

        if (changed || _artwork != card?.Cover)
        {
            _artwork = card?.Cover;
            UpdateColors();
        }
    }

    internal void ApplyTheme(Color accent, bool mono)
    {
        (_accent, _mono) = (accent, mono);
        UpdateColors();
    }

    private void UpdateColors()
    {
        if (_artwork is not Bitmap bitmap)
        {
            Resources["CoverAction"] = new SolidColorBrush(_accent);
            Resources["CoverInk"] = MainWindow.Contrast(_accent);
            return;
        }

        var tone = _mono ? Colors.White : ArtworkColor.For(bitmap, _accent);
        _selected?.Tint(_mono ? Colors.Black : tone);
        var action = _mono ? Colors.White : ArtworkColor.Action(tone, _accent);
        Resources["CoverAction"] = new SolidColorBrush(action);
        Resources["CoverInk"] = MainWindow.Contrast(action);
    }

    internal void SetPaused(bool paused) =>
        PauseMark.Data = Geometry.Parse(paused ? "M2 0L14 7L2 14Z" : "M1 0H5V14H1Z M9 0H13V14H9Z");

    private void Select(GameCard? card, int direction, bool reduced)
    {
        if (card == null)
        {
            _selected = null;
            Settle();
            return;
        }
        // Preserve the current composite on interruption. Returning to a slide
        // already in the stack simply reverses the fades above it.
        _selected = Covers.Children.OfType<HomeSlide>().FirstOrDefault(layer => layer.Card == card);
        if (_selected == null)
        {
            _selected = new HomeSlide();
            _selected.Parallax.RenderTransform = Parallax;
            _selected.Prepare(card, direction);
            _selected.Fit(_inset, _fontSize, _buttonHeight);
            Covers.Children.Add(_selected);
            BackImages.Children.Add(_selected.Previous);
            CurrentImages.Children.Add(_selected.Current);
            NextImages.Children.Add(_selected.Next);
        }
        foreach (HomeSlide layer in Covers.Children)
        {
            layer.IsHitTestVisible = layer == _selected;
            AutomationProperties.SetAccessibilityView(layer, layer == _selected ? AccessibilityView.Content : AccessibilityView.Raw);
        }
        Waiting.IsHitTestVisible = false;
        if (reduced || !IsEffectivelyVisible || TopLevel.GetTopLevel(this) is not MainWindow window ||
            window.Scroll.Offset.Y >= window.Scroll.Bounds.Height)
        {
            Settle();
            return;
        }
        var now = Stopwatch.GetTimestamp();
        if (_started == 0) _last = now;
        _started = now;
        if (_pending) return;
        _pending = true;
        window.RequestAnimationFrame(Frame);
    }

    private void Frame(TimeSpan _)
    {
        _pending = false;
        if (_started == 0 || _selected == null) return;
        var now = Stopwatch.GetTimestamp();
        if (TopLevel.GetTopLevel(this) is not MainWindow window || !IsEffectivelyVisible ||
            !window.IsVisible || window.WindowState == WindowState.Minimized ||
            DataContext is not MainViewModel { ReducedMotion: false } ||
            Stopwatch.GetElapsedTime(_started, now).TotalSeconds >= .62)
        {
            Settle();
            return;
        }
        Advance(Stopwatch.GetElapsedTime(_last, now).TotalSeconds);
        _last = now;
        _pending = true;
        window.RequestAnimationFrame(Frame);
    }

    internal void Advance(double elapsed)
    {
        var spring = new Spring(17, elapsed);
        double exposure = 1;
        bool show = false;
        for (int i = Covers.Children.Count - 1; i >= 0; i--)
        {
            var layer = (HomeSlide)Covers.Children[i];
            if (layer == _selected) show = true;
            layer.Step(spring, show, exposure);
            exposure *= 1 - layer.Opacity;
        }
        if (Waiting.IsVisible) Message.Opacity = HomeSlide.CaptionOpacity(exposure);
    }

    private void Settle()
    {
        _started = 0;
        for (int i = Covers.Children.Count - 1; i >= 0; i--)
        {
            if (Covers.Children[i] == _selected) continue;
            Covers.Children.RemoveAt(i);
            BackImages.Children.RemoveAt(i);
            CurrentImages.Children.RemoveAt(i);
            NextImages.Children.RemoveAt(i);
        }
        _selected?.Finish();
        Waiting.IsVisible = Waiting.IsHitTestVisible = _selected == null;
        Message.Opacity = 1;
    }
}
