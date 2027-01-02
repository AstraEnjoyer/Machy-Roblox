using Avalonia.Controls;
using Avalonia.Input;
using Machy.Desktop.Expressive;
using Machy.Desktop.ViewModels;

namespace Machy.Desktop.Views;

public partial class ExperiencePage : UserControl
{
    private readonly SlideNavigation _slides = new();
    internal GameDetailsPage? Details { get; private set; }

    public ExperiencePage() => this.LoadOnFirstShow(() =>
    {
        if (TopLevel.GetTopLevel(this) is MainWindow { ExpressivePreview: not null })
        {
            Content = Details = new GameDetailsPage();
            return;
        }
        InitializeComponent();
        _slides.Attach(SlideControls);
        SlideControls.PointerMoved += (_, e) => SlideNavigation.Track(Previous, Next, e.GetPosition(SlideControls));
        SlideControls.PointerExited += (_, _) => SlideNavigation.Track(Previous, Next, null);
    });

    internal bool SlideWheel(PointerWheelEventArgs e)
    {
        if (DataContext is not ExperienceViewModel { HasGallery: true } game ||
            !(Details?.Gallery.IsPointerOver ?? Artwork.IsPointerOver)) return false;
        return _slides.Wheel(e, direction =>
            (direction > 0 ? game.NextImageCommand : game.PreviousImageCommand).Execute(null));
    }

    internal void Enter()
    {
        if (!IsEffectivelyVisible || TopLevel.GetTopLevel(this) is not MainWindow window) return;
        if (Details != null)
        {
            Details.Enter();
            return;
        }
        window.Motion.FlyIn(Actions, 0);
        window.Motion.FlyIn(Artwork, 40);
        window.Motion.FlyIn(GameTitle, 105);
        window.Motion.FlyIn(Creator, 135);
        window.Motion.FlyIn(PlaySlot, 170);
        window.Motion.FlyIn(Stats, 185);
        window.Motion.FlyIn(ServerSlot, 210);
        window.Motion.FlyIn(AboutGame, 245);
        window.Motion.FlyIn(Dates, 285);
    }
}
