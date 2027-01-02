using System.ComponentModel;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Machy.Core;
using Machy.Desktop.ViewModels;

namespace Machy.Desktop.Expressive;

// Let the command persist the choice before showing it as checked. The
// previous choice stays selected if the preferences store rejects a write.
public sealed class ThemeOption : RadioButton
{
    protected override Type StyleKeyOverride => typeof(RadioButton);
    protected override void Toggle() { }
}

public partial class SettingsPage : UserControl
{
    private MainViewModel? _model;
    private readonly List<(RadioButton Button, PaletteMark Mark, Func<bool> Selected)> _choices = [];

    public SettingsPage()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Classes.Set("compact", e.NewSize.Width < 790);
        Previous.Click += (_, _) => Scene.Step(-1);
        Next.Click += (_, _) => Scene.Step(1);
        Scene.PageChanged += page => PreviewTitle.Text = $"Preview · {page}";
        DataContextChanged += (_, _) => Connect(DataContext as MainViewModel);
    }

    private void Connect(MainViewModel? model)
    {
        if (_model != null) _model.PropertyChanged -= ModelChanged;
        _model = model;
        Families.Children.Clear();
        Highlights.Children.Clear();
        _choices.Clear();
        if (model == null) return;
        foreach (var choice in model.Themes)
        {
            string shape = choice.Family.Name switch
            {
                ColourScheme.Ocean => "Cookie9Sided",
                ColourScheme.Forest => "Clover4Leaf",
                ColourScheme.Dune => "Sunny",
                ColourScheme.Iris => "Gem",
                ColourScheme.Bloom => "Flower",
                ColourScheme.Snow => "SoftBurst",
                ColourScheme.Mono => "Diamond",
                _ => "Square"
            };
            var mark = new PaletteMark(choice.Family.Swatch, shape, choice.Family);
            var sample = new ThemeOption
            {
                GroupName = "Family", Command = choice.Choose, Height = 94,
                Content = new StackPanel
                {
                    Spacing = 6, Children = { mark, new TextBlock { Text = choice.Name, HorizontalAlignment = HorizontalAlignment.Center } }
                }
            };
            Add(Families, sample, choice.Label, mark, () => choice.Selected);
        }
        foreach (var colour in HighlightChoice.Palette)
        {
            var mark = new PaletteMark(colour.Colour, "Cookie7Sided");
            var sample = new ThemeOption
            {
                GroupName = "Highlight", Command = model.SetHighlightCommand, CommandParameter = colour.Value,
                Width = 48, Height = 48, Content = mark
            };
            ToolTip.SetTip(sample, colour.Value.ToString());
            Add(Highlights, sample, colour.Value.ToString(), mark, () => colour.Value == model.Highlight);
        }
        Sync(false);
        model.PropertyChanged += ModelChanged;
    }

    private void Add(Panel group, RadioButton sample, string label, PaletteMark mark, Func<bool> selected)
    {
        sample.Classes.Add("sample");
        AutomationProperties.SetName(sample, label);
        group.Children.Add(sample);
        _choices.Add((sample, mark, selected));
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.CurrentTheme) or nameof(MainViewModel.Highlight) or nameof(MainViewModel.ReducedMotion))
            Sync(_model is { ReducedMotion: false });
    }

    private void Sync(bool animate)
    {
        foreach (var (button, mark, selected) in _choices)
        {
            bool active = selected();
            button.IsChecked = active;
            mark.Select(active, animate);
        }
    }
}
