using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Machy.Core;
using Machy.Desktop.ViewModels;

namespace Machy.Desktop.Expressive;

public partial class AppearanceScene : UserControl
{
    private readonly DispatcherTimer _dwell = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly SpringValue _position;
    private Window? _host;
    private MainViewModel? _model;
    private bool _inView;
    internal event Action<string>? PageChanged;

    public AppearanceScene()
    {
        InitializeComponent();
        Sun.SetOutline(Contours.Eligible.Single(c => c.Name == "Sunny").Points);
        _position = new(this, 16, Display);
        _dwell.Tick += (_, _) => Step(1);
        EffectiveViewportChanged += (_, e) =>
        {
            var visible = e.EffectiveViewport.Intersects(new Rect(Bounds.Size));
            if (_inView == visible) return;
            _inView = visible;
            UpdatePlayback();
        };
        Loaded += (_, _) =>
        {
            _host = (Window)TopLevel.GetTopLevel(this)!;
            _model = (MainViewModel)DataContext!;
            _host.PropertyChanged += WindowChanged;
            _model.PropertyChanged += ModelChanged;
            UpdatePlayback();
        };
        Unloaded += (_, _) =>
        {
            _dwell.Stop();
            if (_host != null) _host.PropertyChanged -= WindowChanged;
            if (_model != null) _model.PropertyChanged -= ModelChanged;
            _host = null;
            _model = null;
        };
    }

    private void WindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.WindowStateProperty || e.Property == IsVisibleProperty) UpdatePlayback();
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.ThemeIndex))
        {
            Miniature.Mode = (Appearance)_model!.ThemeIndex;
            Miniature.InvalidateVisual();
        }
        if (e.PropertyName is nameof(MainViewModel.ReducedMotion)
            or nameof(MainViewModel.Page) or nameof(MainViewModel.Experience)) UpdatePlayback();
    }

    private bool CanPlay => _inView && _model is { Settings: true, ReducedMotion: false, ViewingGame: false }
        && _host is { IsVisible: true, WindowState: not WindowState.Minimized };

    private void UpdatePlayback()
    {
        _dwell.Stop();
        if (_model == null) return;
        Miniature.Mode = (Appearance)_model.ThemeIndex;
        if (!_position.Moving || !CanPlay) _position.Move(_model.Settings ? _position.Target : 0, false);
        if (CanPlay) _dwell.Start();
    }

    internal void Step(int direction)
    {
        _dwell.Stop();
        _position.Move(_position.Target + direction, CanPlay);
        if (CanPlay) _dwell.Start();
    }

    private void Display(double position)
    {
        var pages = NavigationItem.Pages;
        int Wrap(int i) => (i % pages.Count + pages.Count) % pages.Count;
        int from = (int)Math.Floor(position);
        double offset = position - from;
        Miniature.SetFrame(Wrap(from), Wrap(from + 1), offset);
        PageChanged?.Invoke(NavigationItem.Label(pages[Wrap((int)Math.Round(position))]));
    }
}
