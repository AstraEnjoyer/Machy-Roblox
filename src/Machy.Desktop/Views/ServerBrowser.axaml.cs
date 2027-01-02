using System.ComponentModel;
using Machy.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Machy.Desktop.Views;

public partial class ServerBrowser : UserControl
{
    public ServerBrowser()
    {
        InitializeComponent();
        _ = new ServerListBehavior(List);
    }
}

// Both presentations use the same paging threshold and independent scrolling
// only after the user has expanded the list.
internal sealed class ServerListBehavior
{
    private readonly ScrollViewer _list;
    private readonly WheelMotion _scroll;
    private ServerBrowserModel? _browser;
    internal ServerListBehavior(ScrollViewer list)
    {
        _list = list;
        list.DataContextChanged += (_, _) => Attach(list.DataContext as ServerBrowserModel);
        list.Loaded += (_, _) => Attach(list.DataContext as ServerBrowserModel);
        list.Unloaded += (_, _) => Attach(null);
        list.SizeChanged += (_, _) => LayoutCards();
        _scroll = new WheelMotion(list, () => _browser?.Expanded == true &&
            TopLevel.GetTopLevel(list) is MainWindow window && window.Classes.Contains("motion"));
        _list.ScrollChanged += async (_, e) =>
        {
            if (_browser is { More: true } browser && e.OffsetDelta.Y > 0 &&
                _list.ScrollBarMaximum.Y - _list.Offset.Y < 300)
                await browser.LoadAsync(true);
        };
    }

    private void Attach(ServerBrowserModel? browser)
    {
        if (_browser == browser) return;
        if (_browser != null) _browser.PropertyChanged -= Changed;
        _scroll.Stop();
        _browser = browser;
        if (browser == null) return;
        browser.PropertyChanged += Changed;
        _list.Offset = default;
        LayoutCards();
    }

    private void Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ServerBrowserModel.Expanded) or nameof(ServerBrowserModel.Order)
            or nameof(ServerBrowserModel.ExcludeFull))
        {
            _scroll.Stop();
            _list.Offset = default;
            LayoutCards();
        }
    }

    private void LayoutCards()
    {
        if (_browser == null) return;
        _browser.Columns = _list.Bounds.Width >= 835 ? 3 : _list.Bounds.Width >= 555 ? 2 : 1;
        _list.MaxHeight = _browser.Expanded ? 450 : double.PositiveInfinity;
        _list.VerticalScrollBarVisibility = _browser.Expanded ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
    }
}
