using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Machy.Desktop.ViewModels;
using Machy.Desktop.Views;

namespace Machy.Desktop.Expressive;

public partial class GameDetailsPage : UserControl
{
    private ExperienceViewModel? _game;
    private Color _accent;
    private bool _mono, _dark;
    private double _beforeServers;
    private static readonly Geometry Expand = Geometry.Parse("M1 7V1H7M13 1H19V7M19 13V19H13M7 19H1V13");
    private static readonly Geometry Restore = Geometry.Parse("M1 7H7V1M13 1V7H19M19 13H13V19M7 19V13H1");

    public GameDetailsPage()
    {
        InitializeComponent();
        Cushion.SetOutline(Contours.Eligible.Single(x => x.Name == "Cookie9Sided").Points);
        Cushion.Angle = -12;
        Selector.UseExpressiveMenu();
        foreach (var value in Enumerable.Range(1, 5))
        {
            var button = new Button { Content = new Glyph { Kind = "Rating" } };
            button.Classes.Add("star");
            button.Click += (_, _) =>
            {
                if (_game != null) _game.Rating = _game.Rating == value ? 0 : value;
            };
            Rating.Children.Add(button);
        }
        Strip.LayoutChanged += FitGallery;
        SizeChanged += (_, _) => Fit();
        DataContextChanged += (_, _) => Follow(DataContext as ExperienceViewModel);
        Loaded += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is MainWindow window && window.DataContext is MainViewModel model)
                ApplyTheme(((ISolidColorBrush)window.Resources["Accent"]!).Color, model.Mono, model.Dark);
            Follow(DataContext as ExperienceViewModel);
        };
        Unloaded += (_, _) => Follow(null);
    }

    private void Follow(ExperienceViewModel? game)
    {
        if (game == _game) return;
        if (_game != null) _game.PropertyChanged -= Changed;
        _game = game;
        _beforeServers = 0;
        Strip.SetGame(game);
        UpdateZoom();
        if (game == null) return;
        game.PropertyChanged += Changed;
        UpdateStatus();
        UpdateRating();
        UpdateTint();
    }

    private void Changed(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ExperienceViewModel.Cover):
                Strip.ImageChanged();
                UpdateTint();
                UpdateStatus();
                break;
            case nameof(ExperienceViewModel.Loading):
            case nameof(ExperienceViewModel.Status): UpdateStatus(); break;
            case nameof(ExperienceViewModel.Rating): UpdateRating(); break;
            case nameof(ExperienceViewModel.ShowServers): RevealServers(); break;
        }
    }

    private void UpdateStatus()
    {
        if (_game == null) return;
        Notice.IsVisible = !_game.MissingArt && _game.Status.Length > 0;
        if (_game.MissingArt)
            Hint.Text = _game.Loading ? "Loading artwork…" :
                _game.Status.Length > 0 ? _game.Status : "No artwork available";
    }

    private void UpdateRating()
    {
        int rating = _game?.Rating ?? 0;
        for (int i = 0; i < Rating.Children.Count; ++i)
        {
            var button = (Button)Rating.Children[i];
            ((Glyph)button.Content!).Filled = i < rating;
            button.Classes.Set("lit", i < rating);
            var label = i + 1 == rating ? $"Clear rating of {rating} out of 5" : $"Rate {i + 1} out of 5";
            AutomationProperties.SetName(button, label);
            ToolTip.SetTip(button, $"{label}  ·  Saved on this device");
        }
    }

    internal void ApplyTheme(Color accent, bool mono, bool dark)
    {
        (_accent, _mono, _dark) = (accent, mono, dark);
        UpdateTint();
    }

    private void UpdateTint()
    {
        if (_game == null) return;
        var tone = _game.Cover is Bitmap bitmap && !_mono ? ArtworkColor.For(bitmap, _accent) : _accent;
        var action = _mono ? (_dark ? Colors.White : Colors.Black) : ArtworkColor.Action(tone, _accent, _dark);
        Resources["CoverAction"] = new SolidColorBrush(action);
        Resources["CoverInk"] = MainWindow.Contrast(action);
    }

    private void Fit()
    {
        bool stacked = Bounds.Width < 946;
        Classes.Set("compact", Bounds.Width < 760);
        Grid.SetColumnSpan(Identity, stacked ? 2 : 1);
        Grid.SetColumn(Actions, stacked ? 0 : 1);
        Grid.SetColumnSpan(Actions, stacked ? 2 : 1);
        Grid.SetRow(Actions, stacked ? 1 : 0);
        Heading.RowSpacing = stacked ? 16 : 0;
        Body.Spacing = Bounds.Width < 760 ? 16 : 22;
        Title.FontSize = Math.Clamp(Bounds.Width * .041, 30, 46);
        Title.LetterSpacing = -.04 * Title.FontSize;
        FitGallery();
    }

    private void FitGallery()
    {
        double width = Bounds.Width;
        if (width <= 0) return;
        var height = Math.Clamp(width * .35, 212, 392);
        Rest.Width = Math.Clamp(width * .19, 118, 210);
        Placeholder.IsVisible = Strip.Opacity < 1;
        Placeholder.IsHitTestVisible = _game?.MissingArt == true;
        Placeholder.Opacity = 1 - Strip.Opacity;
        Gallery.Height = height + (width * 9 / 16 - height) * Strip.Zoom;
        Next.Width = Previous.Width = Strip.SideWidth;
        var gap = Math.Clamp(width * .019, 12, 20);
        Overlay.Margin = new Thickness(gap + Strip.Inset, gap);
        var radius = Math.Clamp(width * .046, 30, 48);
        Placeholder.CornerRadius = new CornerRadius(radius);
        Back.CornerRadius = Zoom.CornerRadius = SurfaceGeometry.NestedRadius(radius, gap, 22, 44);
    }

    private void GalleryKey(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || _game is not { HasGallery: true } game ||
            e.Key is not (Key.Left or Key.Right)) return;
        (e.Key == Key.Right ? game.NextImageCommand : game.PreviousImageCommand).Execute(null);
        e.Handled = true;
    }

    private void ToggleZoom(object? sender, RoutedEventArgs e)
    {
        Strip.ToggleZoom();
        UpdateZoom();
    }

    private void UpdateZoom()
    {
        var name = Strip.Expanded ? "Restore gallery" : "Expand game image";
        ZoomIcon.Data = Strip.Expanded ? Restore : Expand;
        AutomationProperties.SetName(Zoom, name);
        ToolTip.SetTip(Zoom, name);
    }

    internal void Enter()
    {
        if (TopLevel.GetTopLevel(this) is not MainWindow window) return;
        window.Motion.FlyIn(Heading, 0);
        window.Motion.FlyIn(Stats, 45);
        window.Motion.FlyIn(About, 80);
    }

    private void RevealServers()
    {
        if (_game is not { } game || TopLevel.GetTopLevel(this) is not MainWindow window) return;
        bool open = game.ShowServers;
        if (open) _beforeServers = window.Scroll.Offset.Y;
        // Wait for the natural list height to be measured. Use the same
        // interruptible scroll as Browse games so wheel input always wins.
        Dispatcher.UIThread.Post(() =>
        {
            if (_game != game || game.ShowServers != open || !IsEffectivelyVisible) return;
            window.Scroll.UpdateLayout();
            window.ScrollTo(open ? Math.Max(0, Heading.Bounds.Top - Body.Spacing) : _beforeServers);
        }, DispatcherPriority.Loaded);
    }
}
