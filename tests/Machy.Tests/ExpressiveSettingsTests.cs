using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Machy.Core;
using Machy.Desktop.Expressive;
using Machy.Desktop.ViewModels;
using Machy.Desktop.Views;

namespace Machy.Tests;

public partial class ExpressiveWindowTests
{
    [AvaloniaFact]
    public async Task ExpressiveSettingsReverseWithoutHoldingPopupInput()
    {
        var model = new MainViewModel(Store, PlayerService) { ReducedMotion = true };
        var window = new MainWindow(model, expressive: true);
        window.Show();
        try
        {
            Layout(window);
            Click(window, Link(window, "Settings"));
            var page = window.PreferencesView.ExpressivePage!;
            model.ReducedMotion = false;
            Layout(window);
            Click(window, page.Next);
            Click(window, page.Next);
            Click(window, page.Previous);
            model.ReducedMotion = true;
            Layout(window);
            Assert.Equal("Preview · Profiles", page.PreviewTitle.Text);
            var shortcut = page.GetVisualDescendants().OfType<ComboBox>()
                .Single(c => AutomationProperties.GetName(c) == "Spotlight game search shortcut");
            model.ReducedMotion = false;
            Layout(window);
            shortcut.IsDropDownOpen = true;
            Layout(window);
            var layer = OverlayLayer.GetOverlayLayer(window)!;
            var surface = Assert.Single(layer.GetVisualDescendants().OfType<ChoiceSurface>());
            for (int i = 0; i < 100 && surface.Opacity < 1; i++) { await Task.Delay(10); Layout(window); }
            Assert.Equal(1, surface.Opacity);
            Capture(window, "settings-menu");
            shortcut.IsDropDownOpen = false;
            Layout(window);
            Assert.False(shortcut.IsDropDownOpen);
            Assert.False(surface.IsAttachedToVisualTree());
            Assert.DoesNotContain(layer.Children, child => child is Border { Background: Avalonia.Media.VisualBrush, IsHitTestVisible: true });
            shortcut.IsDropDownOpen = true;
            Layout(window);
            Assert.Single(layer.GetVisualDescendants().OfType<ChoiceSurface>());
            model.ReducedMotion = true;
            shortcut.IsDropDownOpen = false;
            Layout(window);
            Assert.DoesNotContain(layer.Children, child => child is Border { Background: Avalonia.Media.VisualBrush });
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExpressiveAppearanceKeepsPreferencesAndPreviewInSync()
    {
        var model = new MainViewModel(Store, PlayerService) { ReducedMotion = true, ThemeIndex = (int)Appearance.Light };
        var window = new MainWindow(model, expressive: true);
        window.Show();
        try
        {
            Layout(window);
            Assert.Null(window.PreferencesView.Content);
            Click(window, Link(window, "Settings"));
            var page = Assert.IsType<SettingsPage>(window.PreferencesView.Content);
            RadioButton Choice(string name) => page.GetVisualDescendants().OfType<RadioButton>()
                .Single(b => AutomationProperties.GetName(b) == name);
            var target = window.ExpressivePreview!.TargetIndex;
            Assert.Equal(ThemeFamily.All.Count, page.Families.Children.Count);
            Assert.Equal(HighlightChoice.Palette.Length, page.Highlights.Children.Count);
            Assert.NotEmpty(page.Fonts.Items);
            Assert.True(Choice("Light theme").IsChecked);
            Assert.Equal("Preview · Home", page.PreviewTitle.Text);
            Click(window, page.Next);
            Assert.Equal("Preview · Profiles", page.PreviewTitle.Text);
            Click(window, page.Previous);
            Click(window, Choice("Iris colour theme"));
            Click(window, Choice("Violet"));
            window.MouseMove(new Point(4, 4));
            Capture(window, "settings-light");
            Assert.Equal(ColourScheme.Iris, Store.Load().Scheme);
            Assert.Equal(Highlight.Violet, Store.Load().Highlight);
            Assert.True(Choice("Dark theme").Focus(NavigationMethod.Tab));
            Press(window, PhysicalKey.Space);
            Assert.Equal(Appearance.Dark, page.Scene.Miniature.Mode);
            Assert.True(Choice("Dark theme").IsChecked);
            Assert.False(Choice("Light theme").IsChecked);
            Capture(window, "settings-dark");
            Click(window, Choice("Mono colour theme"));
            Assert.False(page.Highlights.IsVisible);
            Assert.Equal(Highlight.Violet, Store.Load().Highlight);
            Capture(window, "settings-mono");
            Click(window, Choice("Snow colour theme"));
            Assert.True(page.Highlights.IsVisible);
            Assert.True(Choice("Violet").IsChecked);
            Click(window, Choice("System theme"));
            Assert.Equal(Appearance.System, Store.Load().Theme);
            Assert.Equal(Appearance.System, page.Scene.Miniature.Mode);
            Assert.Equal(target, window.ExpressivePreview.TargetIndex);
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            Layout(window);
            window.MouseMove(new Point(4, 4));
            Capture(window, "settings-small");
            Assert.True(page.Families.Children.All(button => button.Bounds.Width >= 48));
            Click(window, Choice("Ocean colour theme"));
            Assert.True(Choice("Ocean colour theme").IsChecked);
            Assert.False(Choice("Snow colour theme").IsChecked);
            var reopened = new MainViewModel(Store, PlayerService);
            Assert.Equal(ColourScheme.Ocean, reopened.CurrentTheme.Name);
            Assert.Equal(Highlight.Violet, reopened.Highlight);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExpressiveSettingsUseNativeInputAndCommitOnRelease()
    {
        var model = new MainViewModel(Store, PlayerService) { ReducedMotion = true, MotionBlur = 35 };
        var window = new MainWindow(model, expressive: true);
        window.Show();
        try
        {
            Layout(window);
            Click(window, Link(window, "Settings"));
            var page = window.PreferencesView.ExpressivePage!;
            var slider = page.MotionSlider;
            Assert.True(slider.Focus(NavigationMethod.Tab));
            Press(window, PhysicalKey.ArrowRight);
            Assert.Equal(36, Store.Load().Tools.MotionBlur);
            var thumb = slider.GetVisualDescendants().OfType<Thumb>().Single();
            var track = slider.GetVisualDescendants().OfType<Track>().Single();
            Assert.Equal(Avalonia.Layout.Orientation.Horizontal, track.Orientation);
            Assert.InRange(track.DecreaseButton!.Bounds.Width, 72, 75);
            Assert.InRange(track.IncreaseButton!.Bounds.Width, 129, 132);
            var start = thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value;
            var end = start + new Vector(48, 0);
            window.MouseMove(start);
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            Layout(window);
            Assert.True(slider.Value > 50);
            Assert.Equal(36, Store.Load().Tools.MotionBlur);
            window.MouseUp(end, MouseButton.Left);
            Layout(window);
            var saved = Store.Load().Tools.MotionBlur;
            Assert.Equal(slider.Value, saved);
            var shortcut = page.GetVisualDescendants().OfType<ComboBox>()
                .Single(c => AutomationProperties.GetName(c) == "Spotlight game search shortcut");
            Assert.True(shortcut.Focus(NavigationMethod.Tab));
            Press(window, PhysicalKey.F4);
            Assert.True(shortcut.IsDropDownOpen);
            Assert.Single(window.GetVisualDescendants().OfType<ChoiceList>());
            Press(window, PhysicalKey.Escape);
            Assert.False(shortcut.IsDropDownOpen);
            Assert.True(model.Settings);
            Press(window, PhysicalKey.F4);
            var entry = Assert.IsType<ComboBoxItem>(shortcut.ContainerFromIndex(2));
            var pick = entry.TranslatePoint(new Rect(entry.Bounds.Size).Center, window)!.Value;
            window.MouseMove(pick);
            window.MouseDown(pick, MouseButton.Left);
            window.MouseUp(pick, MouseButton.Left);
            Layout(window);
            Assert.False(shortcut.IsDropDownOpen);
            Assert.Equal(2, Store.Load().GameShortcut);
            Click(window, Link(window, "Go to Performance"));
            Capture(window, "settings-performance");
            var toggle = page.GetVisualDescendants().OfType<ToggleSwitch>()
                .Single(t => AutomationProperties.GetName(t) == "Performance mode");
            Assert.True(toggle.Focus(NavigationMethod.Tab));
            Press(window, PhysicalKey.Space);
            Assert.True(model.PerformanceMode);
            Assert.False(slider.IsEnabled);
            Assert.Equal(0, slider.Value);
            Assert.Equal(saved, Store.Load().Tools.MotionBlur);
            var knob = toggle.GetVisualDescendants().OfType<SwitchThumb>().Single();
            Assert.Equal(20, Canvas.GetLeft(knob));
            var center = knob.TranslatePoint(new Rect(knob.Bounds.Size).Center, window)!.Value;
            window.MouseMove(center);
            window.MouseDown(center, MouseButton.Left);
            window.MouseMove(center - new Vector(19, 0), RawInputModifiers.LeftMouseButton);
            window.MouseUp(center - new Vector(19, 0), MouseButton.Left);
            Layout(window);
            Assert.False(model.PerformanceMode);
            Assert.True(slider.IsEnabled);
            Assert.Equal(saved, slider.Value);
            Click(window, Link(window, "Go to Music Player"));
            Assert.True(model.MusicSection);
            Capture(window, "settings-music");
            Click(window, Link(window, "Go to Roblox Player"));
            Capture(window, "settings-player");
        }
        finally { window.Close(); }
    }
}
