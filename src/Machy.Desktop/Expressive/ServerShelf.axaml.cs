using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Machy.Desktop.ViewModels;
using Machy.Desktop.Views;

namespace Machy.Desktop.Expressive;

public partial class ServerShelf : UserControl
{
    private ServerBrowserModel? _browser;

    public ServerShelf()
    {
        InitializeComponent();
        _ = new ServerListBehavior(List);
        DataContextChanged += (_, _) => Follow(DataContext as ServerBrowserModel);
        Loaded += (_, _) => Follow(DataContext as ServerBrowserModel);
        Unloaded += (_, _) => Follow(null);
    }

    private void Follow(ServerBrowserModel? browser)
    {
        if (_browser == browser) return;
        if (_browser != null) _browser.PropertyChanged -= Changed;
        _browser = browser;
        Sort.Children.Clear();
        if (browser == null) return;
        browser.PropertyChanged += Changed;
        foreach (var (index, name) in browser.Orders.Index())
        {
            var option = new Button
            {
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 6,
                    Children = { new Glyph { Kind = "Check" }, new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center } }
                }
            };
            option.Classes.Add("sort");
            option.Classes.Set("first", index == 0);
            option.Classes.Set("last", index == browser.Orders.Length - 1);
            option.Click += (_, _) => browser.Order = index;
            AutomationProperties.SetName(option, name);
            Sort.Children.Add(option);
        }
        SelectOrder();
    }

    private void Changed(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(ServerBrowserModel.Order)) SelectOrder();
    }

    private void SelectOrder()
    {
        foreach (var (index, button) in Sort.Children.Index())
        {
            bool selected = index == _browser?.Order;
            button.Classes.Set("selected", selected);
            AutomationProperties.SetHelpText(button, selected ? "Selected sort order" : "Sort servers");
        }
    }

    private void RevealCard(object? sender, EffectiveViewportChangedEventArgs e)
    {
        if (sender is not Border card || !e.EffectiveViewport.Intersects(new Rect(card.Bounds.Size)) ||
            card.FindAncestorOfType<ServerPanel>() is not { Expanded: true } ||
            TopLevel.GetTopLevel(this) is not MainWindow window) return;
        card.EffectiveViewportChanged -= RevealCard;
        var list = card.FindAncestorOfType<ItemsControl>();
        var presenter = card.FindAncestorOfType<ContentPresenter>();
        int index = presenter == null ? 0 : list?.IndexFromContainer(presenter) ?? 0;
        window.Motion.FlyIn(card, 24 * Math.Clamp(index, 0, 5));
    }
}
