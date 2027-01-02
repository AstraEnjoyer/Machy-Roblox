using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Machy.Core;
using Machy.Desktop.Expressive;
using Machy.Desktop.ViewModels;
using Machy.Desktop.Views;

namespace Machy.Tests;

public partial class ExpressiveWindowTests
{
    private sealed class GameService : IDiscovery
    {
        internal int Images = 3;
        internal bool Offline;
        internal List<(ServerOrder Order, bool Filter, int Limit, string? Cursor)> Requests = [];

        public Task<GameDetails[]> FetchAsync(Game[] games, CancellationToken token)
        {
            if (Offline) throw new HttpRequestException();
            var images = Enumerable.Range(0, Images).Select(i => new Uri($"https://tr.rbxcdn.com/cover{i}")).ToArray();
            return Task.FromResult(games.Select(g => new GameDetails(g.PlaceId, g.Name, 4260, images.FirstOrDefault())
            {
                Gallery = images, Creator = "Daybreak Studio", Genre = "Adventure", Visits = 12_460_000, MaxPlayers = 24,
                Favorites = 78_592, Description = "Follow the ridge trail through the pines and watch the valley change colour as the sun goes down."
            }).ToArray());
        }

        public Task<byte[]> DownloadAsync(Uri uri, CancellationToken token)
        {
            var color = uri.AbsolutePath.Last() switch { '0' => "#FF995C", '1' => "#51DEC3", _ => "#A987FF" };
            using var cover = new RenderTargetBitmap(new PixelSize(768, 432));
            using (var dc = cover.CreateDrawingContext())
            {
                dc.FillRectangle(new LinearGradientBrush
                {
                    StartPoint = RelativePoint.TopLeft, EndPoint = RelativePoint.BottomRight,
                    GradientStops = { new(Colors.MidnightBlue, 0), new(Color.Parse(color), .8) }
                }, new Rect(0, 0, 768, 432));
                dc.DrawEllipse(Brushes.LemonChiffon, null, new Point(540, 158), 78, 78);
                dc.DrawGeometry(Brushes.MidnightBlue, null, Geometry.Parse("M0 260L219 132L470 310L663 183L768 244V432H0Z"));
            }
            using var bytes = new MemoryStream();
            cover.Save(bytes);
            return Task.FromResult(bytes.ToArray());
        }

        public Task<GamePage> SearchAsync(string topic, string? cursor, CancellationToken token) => Task.FromResult(new GamePage([], null));

        public Task<ServerPage> ServersAsync(long place, string? cursor, CancellationToken token, ServerOrder order, bool excludeFull, int limit)
        {
            Requests.Add((order, excludeFull, limit, cursor));
            if (Offline) throw new HttpRequestException();
            var servers = Enumerable.Range(1, limit).Select(i => new Server(Guid.NewGuid(), i * 7 % 23 + 1, 24, 15 + 7 * i, 60)).ToArray();
            if (!excludeFull) servers[0] = new Server(Guid.NewGuid(), 24, 24, 12, 60);
            return Task.FromResult(new ServerPage(servers, cursor == null ? "more" : null));
        }
    }

    private (MainWindow, MainViewModel) DetailsWindow(GameService service)
    {
        PlayerService.SupportsPlayer = true;
        PlayerService.Installation = new Player("version-ready");
        var model = new MainViewModel(Store, PlayerService, service)
            { ReducedMotion = true, Minimize = false, ThemeIndex = (int)Appearance.Dark };
        var window = new MainWindow(model, expressive: true);
        window.Show();
        return (window, model);
    }

    [AvaloniaFact]
    public async Task DetailsKeepTheGalleryProfileAndLocalRatingTogether()
    {
        var (window, model) = DetailsWindow(new GameService());
        try
        {
            Assert.Null(window.ExperienceView.Content);
            var card = model.Browse.Card(new Game(123, 72, "Sunset Valley", "Adventure"));
            card.Open.Execute(null);
            var game = Assert.IsType<ExperienceViewModel>(model.Experience);
            await game.Pending;
            Capture(window, "details");
            var page = Assert.IsType<GameDetailsPage>(window.ExperienceView.Content);
            Assert.Same(game, page.DataContext);
            Assert.Same(model, page.Selector.DataContext);
            Assert.Equal((3, 0), game.ImagePosition);
            var color = Assert.IsType<SolidColorBrush>(page.Resources["CoverAction"]).Color;
            var right = game.RelativeImage(1);
            Assert.NotSame(game.Cover, right);
            Click(window, page.Next);
            Assert.Same(right, game.Cover);
            Assert.NotEqual(color, Assert.IsType<SolidColorBrush>(page.Resources["CoverAction"]).Color);
            Assert.True(page.Next.Focus(NavigationMethod.Tab));
            Press(window, PhysicalKey.ArrowLeft);
            Assert.Equal((3, 0), game.ImagePosition);
            var center = page.Strip.TranslatePoint(new Rect(page.Strip.Bounds.Size).Center, window)!.Value;
            window.MouseMove(center);
            window.MouseWheel(center, new Vector(0, -1), RawInputModifiers.Shift);
            Assert.Equal((3, 1), game.ImagePosition);
            window.MouseDown(center, MouseButton.Left);
            window.MouseMove(center + new Vector(185, 0));
            window.MouseUp(center + new Vector(185, 0), MouseButton.Left);
            Assert.Equal((3, 0), game.ImagePosition);
            Click(window, page.Zoom);
            Assert.True(page.Strip.Expanded);
            Assert.InRange(page.Strip.Bounds.Width / page.Strip.Bounds.Height, 1.77, 1.79);
            Click(window, page.Zoom);
            Click(window, page.Pin);
            Assert.Equal("Unpin", game.PinLabel);
            Assert.Contains("pinned", page.Pin.Classes);
            Click(window, (Button)page.Rating.Children[3]);
            Assert.Equal(4, game.Rating);
            Click(window, page.Selector.Picker);
            var menu = (Control)Assert.IsType<Flyout>(page.Selector.Picker.Flyout).Content!;
            var choice = menu.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "Quality");
            Click(TopLevel.GetTopLevel(menu)!, choice.FindAncestorOfType<Button>()!);
            Assert.Equal("Quality", model.ActiveName);
            window.Width = 720;
            window.Height = 590;
            model.ThemeIndex = (int)Appearance.Light;
            Layout(window);
            Capture(window, "details-compact");
            Assert.True(page.Servers.TranslatePoint(new Point(page.Servers.Bounds.Width, 0), page)!.Value.X <= page.Bounds.Width);
            Assert.True(page.Play.TranslatePoint(new Point(0, page.Play.Bounds.Height), window)!.Value.Y <= window.Bounds.Height);
            Click(window, page.Play);
            if (game.PlayCommand.ExecutionTask is { } play) await play;
            Assert.Equal(123, PlayerService.Joined?.Place);
            Assert.Equal(Profile.Create(Preset.Quality).Graphics, PlayerService.Configured);
            Click(window, page.Back);
            Assert.False(model.ViewingGame);
            card.Open.Execute(null);
            await model.Experience!.Pending;
            Assert.Equal(4, model.Experience.Rating);
            Assert.Equal("Unpin", model.Experience.PinLabel);
            Assert.Same(page, window.ExperienceView.Content);
            Layout(window);
            window.Scroll.ScrollToEnd();
            Layout(window);
            Click(window, (Button)page.Rating.Children[3]);
            Assert.Equal(0, model.Experience.Rating);
            Press(window, PhysicalKey.Escape);
            Assert.Null(model.Experience);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task DetailsServerActionsUseTheDisplayedInstanceAndRespectFullServers()
    {
        var service = new GameService();
        var (window, model) = DetailsWindow(service);
        try
        {
            model.Browse.Card(new Game(123, 72, "Sunset Valley", "Adventure")).Open.Execute(null);
            var game = model.Experience!;
            await game.Pending;
            Layout(window);
            var page = window.ExperienceView.Details!;
            Click(window, page.Servers);
            var shelf = page.Shelf;
            Assert.True(game.ShowServers);
            Capture(window, "servers");
            Assert.True(page.Heading.TranslatePoint(default, window.Scroll)!.Value.Y >= 16);
            Assert.Equal(6, game.Browser.Visible.Count);
            Assert.Equal(0, shelf.List.ScrollBarMaximum.Y);
            Button[] Joins() => shelf.List.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("joinServer")).ToArray();
            var join = Joins().First();
            var row = Assert.IsType<ServerRow>(join.DataContext);
            Click(window, join);
            if (row.Join is CommunityToolkit.Mvvm.Input.IAsyncRelayCommand { ExecutionTask: { } pending }) await pending;
            Assert.Equal(row.Server.Id, PlayerService.Joined?.Server);
            Assert.Equal(123, PlayerService.Joined?.Place);
            Click(window, (Button)shelf.Sort.Children[1]);
            Assert.Equal(ServerOrder.MostPlayers, service.Requests.Last().Order);
            shelf.Filter.IsChecked = false;
            Layout(window);
            Assert.False(service.Requests.Last().Filter);
            Assert.False(Joins().First().IsEnabled);
            Click(window, shelf.All);
            Assert.Equal(50, service.Requests.Last().Limit);
            Assert.True(shelf.List.ScrollBarMaximum.Y > 0);
            shelf.List.ScrollToEnd();
            Layout(window);
            Assert.Equal("more", service.Requests.Last().Cursor);
            Assert.Equal(100, game.Browser.Visible.Count);
            Click(window, page.Servers);
            Assert.False(game.ShowServers);
            Assert.Equal(0, window.Scroll.Offset.Y);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task GalleryCanReverseRetryAndSettleWithoutChangingTheSelection()
    {
        var service = new GameService { Offline = true };
        var (window, model) = DetailsWindow(service);
        try
        {
            model.Browse.Card(new Game(321, 43, "Sunset Valley", "Adventure")).Open.Execute(null);
            var game = model.Experience!;
            await game.Pending;
            Capture(window, "details-retry");
            var page = window.ExperienceView.Details!;
            Assert.True(page.Placeholder.IsEffectivelyVisible);
            Assert.False(page.Next.IsEffectivelyVisible);
            service.Offline = false;
            service.Images = 1;
            Click(window, page.Retry);
            await game.Pending;
            Capture(window, "details-single");
            Assert.False(page.Placeholder.IsVisible);
            Assert.False(page.Next.IsVisible);
            service.Images = 3;
            game.Load();
            await game.Pending;
            Layout(window);
            model.ReducedMotion = false;
            game.NextImageCommand.Execute(null);
            page.Strip.Advance(.055);
            var x = page.Strip.Offset;
            Assert.InRange(x, .1, .95);
            game.PreviousImageCommand.Execute(null);
            Assert.Equal(x - 1, page.Strip.Offset, 5);
            page.Strip.Advance(.001);
            Assert.True(page.Strip.Offset < x - 1);
            model.PerformanceMode = true;
            Layout(window);
            Assert.Equal(0, page.Strip.Offset);
            Assert.Equal((3, 0), game.ImagePosition);
            game.NextImageCommand.Execute(null);
            Assert.Equal(0, page.Strip.Offset);
            model.Themes.Single(t => t.Family.Name == ColourScheme.Mono).Choose.Execute(null);
            Assert.Equal(Colors.White, Assert.IsType<SolidColorBrush>(page.Resources["CoverAction"]).Color);
            game.NextImageCommand.Execute(null);
            Assert.Equal(0, page.Strip.Offset);
        }
        finally { window.Close(); }
    }
}
