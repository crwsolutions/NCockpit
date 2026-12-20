using CommunityToolkit.Maui.Extensions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NCockpit.ViewModels.Popups;

/// <summary>
/// Filter popup view-model. It edits the shared <see cref="OverviewFilterState"/>
/// live — every checkbox change re-filters the overview list immediately — so
/// the popup has no apply step, only reset and close.
/// </summary>
public partial class FilterPopupViewModel : ObservableObject
{
    private readonly OverviewFilterState _filterState;

    public FilterPopupViewModel(OverviewFilterState filterState)
    {
        _filterState = filterState;
    }

    /// <summary>
    /// The shared filter state the checkboxes bind to.
    /// </summary>
    public OverviewFilterState Filter => _filterState;

    /// <summary>
    /// Whether the scan found any app types to offer as facets.
    /// </summary>
    public bool HasAppTypes => Filter.AppTypeOptions.Count > 0;

    /// <summary>
    /// Whether the scan found any .NET versions to offer as facets.
    /// </summary>
    public bool HasDotNetVersions => Filter.DotNetVersionOptions.Count > 0;

    /// <summary>
    /// Clear every criterion (favorites, app types, .NET versions).
    /// </summary>
    [RelayCommand]
    private void Reset() => _filterState.Reset();

    /// <summary>
    /// Close the popup; the filtering stays exactly as it was set.
    /// </summary>
    [RelayCommand]
    private async Task Close()
    {
        await Shell.Current.ClosePopupAsync();
    }
}