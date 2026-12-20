using CommunityToolkit.Maui;
using NCockpit.ViewModels;

namespace NCockpit.Pages;

public partial class OverviewPage : ContentPage
{
    private readonly OverviewPageViewModel _viewModel;

    public OverviewPage()
    {
        InitializeComponent();

        _viewModel = IPlatformApplication.Current!.Services.GetService<OverviewPageViewModel>()
            ?? throw new InvalidOperationException("OverviewPageViewModel not found in services");

        BindingContext = _viewModel;
    }

    protected override async void OnNavigatedTo(NavigatedToEventArgs args)
    {
        base.OnNavigatedTo(args);
        await _viewModel.LoadProjectsCommand.ExecuteAsync(null);

        // Focus the search box so the user can start typing right away.
        // At app start the native control is not keyboard-focusable yet during
        // the first layout pass, so retry a few times until it accepts focus.
        for (var remainingRetries = 3; !ProjectSearchBar.Focus() && remainingRetries > 0; remainingRetries--)
        {
            await Task.Delay(250);
        }
    }
}
