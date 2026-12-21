using System.Windows;
using HaloDesk.App.Theming;
using HaloDesk.Core.Config;

namespace HaloDesk.App.Tour;

/// <summary>The first-run tour window. Code-behind only applies the theme; everything else is bound to <see cref="TourViewModel"/>.</summary>
internal sealed partial class TourWindow : Window
{
    public TourWindow(TourViewModel viewModel, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        InitializeComponent();
        DataContext = viewModel;
        FluentTheme.Apply(this, settings);
        Preview.Palette = ThemePalette.Resolve(settings);
    }
}
