using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Machy.Desktop.Views;

public partial class LaunchPicker : UserControl
{
    public LaunchPicker() => InitializeComponent();

    internal void UseExpressiveMenu()
    {
        if (Picker.Flyout is Flyout profiles)
            profiles.FlyoutPresenterClasses.Add("expressiveProfiles");
        _ = new WheelMotion(ProfileList, () => DataContext is ViewModels.MainViewModel { ReducedMotion: false });
    }

    // Avalonia runs Button.Command after Click. Closing here would detach its binding first.
    private void HidePicker(object? sender, RoutedEventArgs e) =>
        Dispatcher.UIThread.Post(() => Picker.Flyout?.Hide());
}
