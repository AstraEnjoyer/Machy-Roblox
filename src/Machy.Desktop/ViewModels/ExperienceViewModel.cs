using System.Text.Json;
using Machy.Core;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Machy.Desktop.ViewModels;

public sealed partial class MainViewModel
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ViewingGame), nameof(PageTitle), nameof(WindowTitle))]
    private ExperienceViewModel? _experience;
    public bool ViewingGame => Experience != null;

    private void ShowExperience(GameCard card)
    {
        Experience?.Dispose();
        Experience = new ExperienceViewModel(card, _discovery, StartExperience, CloseExperience,
            () => Tools.Shortcuts.Any(s => s.Place == card.Game.PlaceId),
            name => MakeRow(new Shortcut(card.Game.PlaceId, name)).Pin.Execute(null))
        {
            Artwork = Browse.Artwork,
            Rating = FeedHistory.Ratings.GetValueOrDefault(card.Identity.PlaceId)?.Stars ?? 0,
            SaveRating = stars => FeedHistory.Rate(card.Identity, stars),
            Website = Supported ? null : new AsyncRelayCommand(() => ToolAction(() =>
            {
                _bootstrapper.OpenGame(card.Game.PlaceId);
                RecordPlay(card.Game.PlaceId, FeedAction.Launch);
                return Task.CompletedTask;
            }))
        };
        RecordInterest(card.Game.PlaceId);
        Experience.Load();
    }

    public void CloseExperience()
    {
        Experience?.Dispose();
        Experience = null;
    }

    [RelayCommand]
    private Task PlayFeatured(GameCard? card) => card == null
        ? Task.CompletedTask : StartExperience(card.Game.PlaceId, null);

    private Task StartExperience(long place, Guid? instance) => ToolAction(async () =>
    {
        Detect();
        if (!Installed || _player == null)
            throw new InvalidOperationException(Supported ? "Install Roblox Player in Settings to play." : "Direct play requires Roblox Player on Windows.");
        var player = _player;
        if (!Running)
        {
            var snapshot = _preferences;
            await Task.Run(() => _bootstrapper.Configure(player, snapshot.Current.Graphics, snapshot.Tools, _store.Folder));
        }
        _bootstrapper.Join(player, place, instance);
        RecordPlay(place, FeedAction.Launch);
        if (Minimize) MinimizeRequested?.Invoke();
    });
}

public sealed partial class ExperienceViewModel : ObservableObject, IDisposable
{
    public string[] RatingOptions { get; } = ["No rating", "1 / 5", "2 / 5", "3 / 5", "4 / 5", "5 / 5"];
    [ObservableProperty] private int _rating;
    internal Action<int>? SaveRating { get; init; }
    partial void OnRatingChanged(int value) => SaveRating?.Invoke(value);
    private readonly GameCard _source;
    private readonly IDiscovery? _service;
    private readonly Func<long, Guid?, Task> _join;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly List<Bitmap> _gallery = [];
    private int _index;
    public bool HasGallery => _gallery.Count > 1;
    public (int Count, int Index) ImagePosition => (_gallery.Count, _index);
    public string Counter => $"{_index + 1}  /  {_gallery.Count}";
    internal int SlideDirection { get; private set; }
    [RelayCommand] private void PreviousImage() => SelectImage((_index + _gallery.Count - 1) % Math.Max(1, _gallery.Count), -1);
    [RelayCommand] private void NextImage() => SelectImage((_index + 1) % Math.Max(1, _gallery.Count), 1);

    private void SelectImage(int index, int direction = 0)
    {
        SlideDirection = direction;
        _index = index;
        OnPropertyChanged(nameof(Cover));
        OnPropertyChanged(nameof(MissingArt));
        OnPropertyChanged(nameof(ImagePosition));
        OnPropertyChanged(nameof(Counter));
    }
    internal GameArtwork Artwork { get; init; } = new();
    private bool _firstLoad = true;
    internal GameCard SourceCard => _source;
    public long Place => _source.Game.PlaceId;
    public IImage? Cover => _gallery.ElementAtOrDefault(_index) ?? _source.Cover;
    // Borrow the decoded artwork for this render only. The gallery owns its lifetime.
    internal IImage? RelativeImage(int offset) => _gallery.Count == 0 ? Cover :
        _gallery[(_index + offset % _gallery.Count + _gallery.Count) % _gallery.Count];
    public bool MissingArt => Cover == null;
    public IRelayCommand? Website { get; init; }
    public IRelayCommand Back { get; }
    public IRelayCommand Pin { get; }
    public Task Pending { get; private set; } = Task.CompletedTask;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PinLabel))] private bool _isPinned;
    public string PinLabel => IsPinned ? "Unpin" : "Pin";
    [ObservableProperty] private string _name;
    [ObservableProperty] private string _byline;
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _playing = "—", _visits = "—", _favorites = "—", _capacity = "—";
    [ObservableProperty] private string _dates = "";
    [ObservableProperty] private bool _showServers;
    public ServerBrowserModel Browser { get; }
    public System.Collections.ObjectModel.ObservableCollection<ServerRow> Servers => Browser.Rows;
    public string ServerStatus => Browser.Status;
    [ObservableProperty] private bool _loading;

    public ExperienceViewModel(GameCard source, IDiscovery? service, Func<long, Guid?, Task> join, Action back,
        Func<bool> pinned, Action<string> pin)
    {
        _source = source;
        _service = service;
        _join = join;
        Browser = new(service, Place, join);
        _name = source.Name;
        _byline = source.Game.Genre;
        _isPinned = pinned();
        Back = new RelayCommand(back);
        Pin = new RelayCommand(() => { pin(Name); IsPinned = pinned(); });
        if (source.Details != null) Apply(source.Details);
    }

    private void Apply(GameDetails d)
    {
        Name = d.Name;
        Byline = string.Join("   ·   ", new[] { d.Creator is { Length: > 0 } ? $"By {d.Creator}" : null,
            d.Genre ?? _source.Game.Genre }.Where(x => !string.IsNullOrWhiteSpace(x)));
        Description = d.Description?.Trim() ?? "";
        Playing = d.Playing.ToString("N0");
        Visits = d.Visits?.ToString("N0") ?? "—";
        Favorites = d.Favorites?.ToString("N0") ?? "—";
        Capacity = d.MaxPlayers?.ToString() ?? "—";
        Dates = string.Join("      ", new[] { d.Created == null ? null : $"Created  {d.Created:d}",
            d.Updated == null ? null : $"Updated  {d.Updated:d}", $"Place ID  {Place}" }.OfType<string>());
    }

    [RelayCommand] public void Load()
    {
        if (!Loading) Pending = LoadAsync(_lifetime.Token);
    }

    private async Task LoadAsync(CancellationToken token)
    {
        Loading = true;
        Status = "Loading experience…";
        try
        {
            if (_service == null) throw new HttpRequestException();
            // Newly loaded feed cards already have the complete response. A manual
            // retry always revalidates, even if the previous failure was the image.
            bool retry = !_firstLoad;
            var details = retry ? null : _source.FreshDetails;
            _firstLoad = false;
            if (details == null)
            {
                var results = await _service.FetchAsync([_source.Game], token);
                token.ThrowIfCancellationRequested();
                details = results.FirstOrDefault(d => d.PlaceId == Place) ?? throw new InvalidDataException();
            }
            Apply(details);
            Status = "";
            bool first = true;
            foreach (var url in details.Gallery.Length > 0 ? details.Gallery :
                     details.Thumbnail == null ? Array.Empty<Uri>() : new[] { details.Thumbnail })
            {
                try
                {
                    var image = await Artwork.LoadAsync(_service, url, static () => 768, token, refresh: retry);
                    if (token.IsCancellationRequested) { image.Dispose(); return; }
                    if (first)
                    {
                        foreach (var old in _gallery) old.Dispose();
                        _gallery.Clear();
                        _index = 0;
                        first = false;
                    }
                    _gallery.Add(image);
                    SelectImage(_index);
                    OnPropertyChanged(nameof(HasGallery));
                }
                catch (Exception e) when (!token.IsCancellationRequested &&
                    e is HttpRequestException or IOException or InvalidDataException or ArgumentException or InvalidOperationException or OperationCanceledException)
                { /* A single unavailable image should not block the rest of the gallery. */ }
            }
            if (first && details.Thumbnail != null) Status = "Game image unavailable.";
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or IOException or InvalidDataException
                                    or OperationCanceledException or ArgumentException or InvalidOperationException)
        {
            if (!token.IsCancellationRequested) Status = "Some details are unavailable.";
        }
        finally { if (!token.IsCancellationRequested) Loading = false; }
    }

    [RelayCommand] private Task Play() => _join(Place, null);
    [RelayCommand] private async Task ToggleServers()
    {
        ShowServers = !ShowServers;
        if (ShowServers && Servers.Count == 0) await Browser.LoadAsync();
    }

    public void Dispose()
    {
        Browser.Dispose();
        _lifetime.Cancel();
        _lifetime.Dispose();
        foreach (var image in _gallery) image.Dispose();
    }
}
