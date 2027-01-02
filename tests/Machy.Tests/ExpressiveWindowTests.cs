using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Machy.Core;
using Machy.Desktop.Expressive;
using Machy.Desktop.ViewModels;
using Machy.Desktop.Views;

namespace Machy.Tests;

public partial class ExpressiveWindowTests : Fixture
{
    [AvaloniaFact]
    public async Task HomeKeepsTheSelectedGameProfileAndArtTogether()
    {
        PlayerService.SupportsPlayer = true;
        PlayerService.Installation = new Player("version-ready");
        var model = new MainViewModel(Store, PlayerService)
            { Minimize = false, ReducedMotion = true, ThemeIndex = (int)Appearance.Dark };
        var games = model.Browse.VisibleGames;
        long opened = 0;
        foreach (var (index, name) in new[] { "Sunset Valley", "Alpine Run", "Moonrise" }.Index())
        {
            var id = index + 1;
            var uri = new Uri($"https://t0.rbxcdn.com/{id}");
            var card = new GameCard(new Game(id, id, name, "Adventure"), place => opened = place);
            card.Apply(new GameDetails(id, name, 4250, uri) { UniverseId = id, Visits = 12_300_000, MaxPlayers = 24 });
            var cover = new RenderTargetBitmap(new PixelSize(768, 432));
            using (var dc = cover.CreateDrawingContext())
            {
                Color sky = Color.Parse(index switch { 0 => "#FE805B", 1 => "#46DCC2", _ => "#8B80FF" });
                dc.FillRectangle(new LinearGradientBrush
                {
                    StartPoint = RelativePoint.TopLeft, EndPoint = RelativePoint.BottomRight,
                    GradientStops = { new(Colors.MidnightBlue, 0), new(sky, .78) }
                }, new Rect(0, 0, 768, 432));
                dc.DrawEllipse(Brushes.LemonChiffon, null, new Point(540, 158), 78, 78);
                dc.DrawGeometry(Brushes.MidnightBlue, null, Geometry.Parse("M0 260L219 132L470 310L663 183L768 244V432H0Z"));
            }
            card.ReplaceThumbnail(cover, uri);
            games.Add(card);
        }
        var window = new MainWindow(model, expressive: true);
        window.Show();
        try
        {
            var stage = window.HomeView.Stage!;
            Capture(window, "home");
            var tint = stage.Resources["CoverAction"];
            var first = Assert.IsType<HomeSlide>(Assert.Single(stage.Covers.Children));
            Assert.Same(games[0].Cover, first.Current.Source);
            Assert.Same(games[1].Cover, first.Next.Source);
            Assert.Same(games[2].Cover, first.Previous.Source);
            Assert.Equal(stage.Details.Bounds.Width, stage.Details.Bounds.Height);
            Assert.Equal(window.Scroll.Bounds.Height, window.HomeView.Front.Bounds.Height);
            Click(window, stage.Next);
            Assert.Same(games[1], stage.Play.CommandParameter);
            Click(window, stage.Details);
            Assert.Equal(2L, opened);
            Assert.Same(games[1].Cover, Assert.IsType<HomeSlide>(Assert.Single(stage.Covers.Children)).Artwork.Source);
            Assert.NotEqual(((ISolidColorBrush)tint!).Color, ((ISolidColorBrush)stage.Resources["CoverAction"]!).Color);
            window.MouseWheel(new Point(380, 240), new Vector(1, 0));
            Assert.Same(games[0], stage.Play.CommandParameter);
            Click(window, stage.Selector.Picker);
            var flyout = Assert.IsType<Flyout>(stage.Selector.Picker.Flyout);
            Assert.True(flyout.IsOpen);
            var content = (Control)flyout.Content!;
            var popup = TopLevel.GetTopLevel(content)!;
            Capture(popup, "profiles");
            var choice = content.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "Performance");
            Click(popup, choice.FindAncestorOfType<Button>()!);
            Assert.False(flyout.IsOpen);
            Assert.Equal("Performance", model.ActiveName);
            Click(window, stage.Play);
            if (model.PlayFeaturedCommand.ExecutionTask is { } task) await task;
            Assert.Equal(1L, PlayerService.Joined?.Place);
            Assert.Equal(Profile.Create(Preset.Performance).Graphics, PlayerService.Configured);
            model.ThemeIndex = (int)Appearance.Light;
            Capture(window, "home-light");
            window.Width = 720;
            window.Height = 590;
            model.Themes.Single(t => t.Family.Name == ColourScheme.Snow).Choose.Execute(null);
            Capture(window, "home-snow");
            Assert.Equal(window.Scroll.Bounds.Height, window.HomeView.Front.Bounds.Height);
            Click(window, window.Collapse);
            Capture(window, "home-expanded");
            Assert.True(stage.TranslatePoint(default, window)!.Value.X > window.Sidebar.Bounds.Right);
            Assert.True(stage.Details.TranslatePoint(new Point(stage.Details.Bounds.Width, 0), stage)!.Value.X <= stage.Bounds.Width);
            Click(window, window.Collapse);
            model.ReducedMotion = false;
            Capture(window, "home-motion");
            Assert.True(stage.Pause.IsEffectivelyVisible);
            Click(window, stage.Pause);
            Assert.True(window.HomeView.Paused);
            void AdvanceFrames()
            {
                for (int i = 0; i < 12; i++)
                {
                    stage.Advance(1d / 60);
                    Assert.InRange(stage.Covers.Children.OfType<HomeSlide>().Count(layer => layer.Copy.Opacity > 0), 0, 1);
                }
            }
            Click(window, stage.Next);
            AdvanceFrames();
            Assert.Same(games[1], stage.Play.CommandParameter);
            Click(window, stage.Previous);
            AdvanceFrames();
            Assert.Same(games[0], stage.Play.CommandParameter);
            model.ReducedMotion = true;
            Layout(window);
            Assert.Same(games[0], Assert.IsType<HomeSlide>(Assert.Single(stage.Covers.Children)).Card);
            Assert.Same(games[0].Cover, Assert.IsType<Image>(Assert.Single(stage.CurrentImages.Children)).Source);
            Click(window, stage.Browse);
            Assert.Equal(window.HomeView.Front.Bounds.Height, window.Scroll.Offset.Y);
            Capture(window, "library");
            var tile = window.HomeView.DiscoverCards.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("game"));
            Assert.Equal(new CornerRadius(22), tile.CornerRadius);
            Assert.Equal(14, tile.CornerRadius.TopLeft - tile.Padding.Left - tile.BorderThickness.Left);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task HomeReservesSpaceForLoadingRetryAndTheFirstCover()
    {
        var service = new RecommendationTests.RankedGames { Picture = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        var model = new MainViewModel(Store, PlayerService, service) { ReducedMotion = true };
        var window = new MainWindow(model, expressive: true);
        window.Show();
        try
        {
            var home = window.HomeView;
            var stage = home.Stage!;
            Capture(window, "loading");
            Assert.True(stage.Loading.IsEffectivelyVisible && stage.Sleep.IsEffectivelyVisible);
            Assert.True(stage.Browse.IsEffectivelyVisible && stage.Launch.IsEffectivelyVisible);
            var before = home.Library.Bounds.Y;
            service.Picture.SetException(new HttpRequestException());
            for (int i = 0; i < 150 && !stage.Unavailable.IsEffectivelyVisible; i++) await Task.Delay(10);
            window.Width = 720;
            model.Themes.Single(t => t.Family.Name == ColourScheme.Mono).Choose.Execute(null);
            Capture(window, "retry");
            Assert.True(stage.Unavailable.IsEffectivelyVisible);
            service.Picture = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Click(window, stage.Unavailable.GetVisualDescendants().OfType<Button>().Single());
            for (int i = 0; i < 150 && !stage.Loading.IsEffectivelyVisible; i++) await Task.Delay(10);
            Assert.True(stage.Loading.IsEffectivelyVisible);
            using var asset = Avalonia.Platform.AssetLoader.Open(new Uri("avares://Machy/Assets/Machy.png"));
            using var bytes = new MemoryStream();
            asset.CopyTo(bytes);
            service.Picture.SetResult(bytes.ToArray());
            for (int i = 0; i < 150 && !home.HasFeature; i++) await Task.Delay(10);
            Layout(window);
            Assert.True(home.HasFeature && stage.Play.IsEffectivelyVisible);
            Assert.False(stage.Waiting.IsVisible);
            Assert.Equal(before, home.Library.Bounds.Y);
            Assert.Equal(window.Scroll.Bounds.Height, before);
        }
        finally { window.Close(); }
    }

    private static void Capture(TopLevel root, string name)
    {
        Layout(root);
        using var frame = root.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("MACHY_CAPTURE_DIR") is { } dir)
            frame.Save(Path.Combine(dir, $"expressive-{name}.png"));
    }

    [AvaloniaFact]
    public void RailChangesOncePerDestinationAcrossInputMethods()
    {
        var model = new MainViewModel(Store, PlayerService) { ReducedMotion = true };
        var window = new MainWindow(model, expressive: true);
        window.Show();
        try
        {
            Layout(window);
            var preview = window.ExpressivePreview!;
            var previous = preview.TargetIndex;
            void ChangedTo(Section page)
            {
                Assert.Equal(page, model.Page);
                Assert.NotEqual(previous, preview.TargetIndex);
                previous = preview.TargetIndex;
            }

            var profiles = Link(window, "Profiles");
            var bounds = profiles.Bounds;
            window.MouseMove(profiles.TranslatePoint(new Rect(bounds.Size).Center, window)!.Value);
            Assert.Equal(previous, preview.TargetIndex);
            Assert.True(profiles.Focus(NavigationMethod.Tab));
            Assert.Equal(previous, preview.TargetIndex);
            Assert.Equal(1, profiles.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "FocusRing").Opacity);
            var start = preview.Rotation;
            Press(window, PhysicalKey.Space);
            ChangedTo(Section.Profiles);
            Assert.True(preview.Rotation > start);
            Assert.True(profiles.IsFocused);
            Assert.Equal(bounds, profiles.Bounds);
            Click(window, profiles);
            Assert.Equal(previous, preview.TargetIndex);

            Click(window, Link(window, "Settings"));
            ChangedTo(Section.Settings);
            var appearance = preview.Rotation;
            Click(window, Link(window, "Go to Roblox Player"));
            Assert.True(model.PlayerSection);
            ChangedTo(Section.Settings);
            Assert.True(preview.Rotation > appearance);
            AssertCentered(window, "Go to Roblox Player");
            Click(window, Link(window, "Go to Roblox Player"));
            Assert.Equal(previous, preview.TargetIndex);
            var player = preview.Rotation;
            var performance = Link(window, "Go to Performance");
            Assert.True(performance.Focus(NavigationMethod.Tab));
            Press(window, PhysicalKey.Space);
            Assert.True(model.PerformanceSection);
            ChangedTo(Section.Settings);
            Assert.True(preview.Rotation < player);
            AssertCentered(window, "Go to Performance");
            window.Scroll.ScrollToEnd();
            Layout(window);
            Assert.True(model.PlayerSection);
            ChangedTo(Section.Settings);
            Press(window, PhysicalKey.Escape);
            ChangedTo(Section.Profiles);
            Press(window, PhysicalKey.K, RawInputModifiers.Control);
            window.KeyTextInput("About Machy");
            Assert.Equal(previous, preview.TargetIndex);
            Press(window, PhysicalKey.Enter);
            ChangedTo(Section.About);

            // Reverse repeatedly before a frame can finish. Each draw excludes the last target.
            model.ReducedMotion = false;
            foreach (var page in new[] { Section.Home, Section.About, Section.Home, Section.Graphics, Section.Home })
            {
                var before = preview.TargetCenter.Y;
                model.NavigateCommand.Execute(page);
                ChangedTo(page);
                Assert.Equal(Math.Sign(preview.TargetCenter.Y - before), Math.Sign(preview.RotationTarget - preview.Rotation));
            }
            Assert.False(preview.AboutAnimating);
            model.ReducedMotion = true;
            Layout(window);
            Assert.Equal(previous, preview.TargetIndex);
            AssertCentered(window, "Home");
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AboutFollowsThemeLayoutAndWindowLifetimeWithoutPersistingPreview()
    {
        var model = new MainViewModel(Store, PlayerService) { ReducedMotion = true, ThemeIndex = (int)Appearance.Dark };
        var window = new MainWindow(model, expressive: true);
        window.Show();
        try
        {
            Layout(window);
            Click(window, Link(window, "About Machy"));
            var preview = window.ExpressivePreview!;
            var target = (preview.TargetIndex, preview.RotationTarget);
            void Check(string name)
            {
                window.MouseMove(new Point(360, 32));
                Layout(window);
                using var frame = window.CaptureRenderedFrame();
                Assert.NotNull(frame);
                if (Environment.GetEnvironmentVariable("MACHY_CAPTURE_DIR") is { } dir)
                    frame.Save(Path.Combine(dir, $"expressive-{name}.png"));
                Assert.Equal(target, (preview.TargetIndex, preview.RotationTarget));
                AssertCentered(window, "About Machy");
                Assert.False(preview.AboutAnimating);
                var about = window.Pages.Children.OfType<AboutPage>().Single();
                Assert.True(about.TranslatePoint(default, window)!.Value.X > window.Navigation.TranslatePoint(
                    new Point(window.Navigation.Bounds.Width, 0), window)!.Value.X);
                var machi = window.Pages.GetVisualDescendants().OfType<ContentControl>()
                    .Single(c => c.IsEffectivelyVisible && c.Classes.Contains("wave") && c.Classes.Contains("machi"));
                Assert.False(machi.IsHitTestVisible);
                var scarf = machi.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>()
                    .First(p => p.Classes.Contains("scarf"));
                Assert.Same(window.Resources["SolidAccent"], scarf.Fill);
            }

            Assert.True(window.SidebarCollapsed);
            Check("about-dark");
            Click(window, window.Collapse);
            Assert.False(window.SidebarCollapsed);
            Check("rail-expanded");
            var release = window.Pages.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("release"));
            var bounds = release.Bounds;
            window.MouseMove(release.TranslatePoint(new Rect(bounds.Size).Center, window)!.Value);
            Assert.True(release.IsPointerOver);
            Assert.Same(window.Resources["ExpressivePrimary"], release.Background);
            Assert.True(release.Focus(NavigationMethod.Tab));
            Layout(window);
            Assert.Equal(bounds, release.Bounds);
            Click(window, window.Collapse);
            model.ThemeIndex = (int)Appearance.Light;
            model.Colours.Single(c => c.Value == Highlight.Rose).Choose!.Execute(null);
            Check("about-light");
            model.Themes.Single(t => t.Family.Name == ColourScheme.Snow).Choose.Execute(null);
            Check("about-snow");
            window.Width = 720;
            window.Height = 590;
            model.Themes.Single(t => t.Family.Name == ColourScheme.Mono).Choose.Execute(null);
            Check("about-mono-compact");
            Click(window, window.Collapse);
            Check("rail-compact-expanded");

            var about = window.Pages.Children.OfType<AboutPage>().Single();
            var halo = about.GetVisualDescendants().OfType<ContourView>().Single();
            Assert.False(halo.IsHitTestVisible);
            Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(halo));
            var spin = (RotateTransform)halo.RenderTransform!;
            foreach (var seconds in new[] { 5.99, 6, 6.01, 35.99, 36, 36.01 })
            {
                about.Draw(seconds);
                Assert.Equal(seconds * 5 - 8, spin.Angle, 8);
            }

            model.ReducedMotion = false;
            Assert.True(preview.AboutAnimating);
            window.WindowState = WindowState.Minimized;
            Assert.False(preview.AboutAnimating);
            window.WindowState = WindowState.Normal;
            Assert.True(preview.AboutAnimating);
            model.PerformanceMode = true;
            Assert.False(preview.AboutAnimating);
            model.PerformanceMode = false;
            Assert.True(preview.AboutAnimating);
            window.Hide();
            Assert.False(preview.AboutAnimating);
        }
        finally { window.Close(); }

        var normal = new MainWindow(new MainViewModel(Store, PlayerService));
        normal.Show();
        try { Assert.Null(normal.ExpressivePreview); }
        finally { normal.Close(); }
    }

    private static Button Link(MainWindow window, string name) => window.Navigation.GetVisualDescendants()
        .OfType<Button>().Single(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == name);

    private static void AssertCentered(MainWindow window, string name)
    {
        var icon = Link(window, name).GetVisualDescendants().OfType<Glyph>().First();
        var center = icon.TranslatePoint(new Rect(icon.Bounds.Size).Center, window.Navigation)!.Value;
        Assert.InRange(((Vector)(window.ExpressivePreview!.TargetCenter - center)).Length, 0, 1);
        var shape = window.Navigation.GetVisualDescendants().OfType<ContourView>().Single();
        var actual = shape.TranslatePoint(new Rect(shape.Bounds.Size).Center, window.Navigation)!.Value;
        Assert.InRange(((Vector)(actual - center)).Length, 0, 1);
    }

    private static void Click(TopLevel window, Button button)
    {
        var point = button.TranslatePoint(new Rect(button.Bounds.Size).Center, window)!.Value;
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Layout(window);
    }

    private static void Press(MainWindow window, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, modifiers);
        window.KeyReleaseQwerty(key, modifiers);
        Layout(window);
    }

    private static void Layout(TopLevel window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }
}
