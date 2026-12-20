using CommunityToolkit.Maui.Views;
using NCockpit.ViewModels.Popups;

namespace NCockpit.Popups;

/// <summary>
/// Overview filter popup. Live filtering: the checkboxes edit the shared
/// <see cref="ViewModels.OverviewFilterState"/>, so the project list behind the
/// popup updates with every change. Closed via the header ✕ or the Done button.
/// </summary>
public partial class FilterPopup : Popup
{
    public FilterPopup(FilterPopupViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}