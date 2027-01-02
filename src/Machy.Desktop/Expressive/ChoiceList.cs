using Avalonia.Controls;
using Machy.Desktop.ViewModels;
using Machy.Desktop.Views;

namespace Machy.Desktop.Expressive;

public sealed class ChoiceList : ScrollViewer
{
    protected override Type StyleKeyOverride => typeof(ScrollViewer);

    public ChoiceList() => _ = new WheelMotion(this, () => DataContext is MainViewModel { ReducedMotion: false });
}
