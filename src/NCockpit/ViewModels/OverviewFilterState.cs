using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace NCockpit.ViewModels;

/// <summary>
/// One selectable facet value (an app type or a .NET version) in the overview
/// filter popup. Observable so the popup checkbox can toggle it and the shared
/// filter state can recount the active criteria.
/// </summary>
public partial class FilterOption : ObservableObject
{
    /// <summary>
    /// The facet value as shown and matched, e.g. "Console app" or "net9".
    /// </summary>
    public required string Label { get; init; }

    /// <summary>
    /// Whether this value is part of the active filter.
    /// </summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

/// <summary>
/// The overview list's filter criteria, shared between the overview page
/// view-model (applies them to the project list and shows the header badge)
/// and the filter popup view-model (edits them live). Every change recounts
/// <see cref="ActiveFilterCount"/>, which is what the page view-model reacts
/// to when it re-filters the list.
/// </summary>
public partial class OverviewFilterState : ObservableObject
{
    /// <summary>
    /// Show favorites only; unchecked means no favorites criterion.
    /// </summary>
    [ObservableProperty]
    public partial bool FavoritesOnly { get; set; }

    /// <summary>
    /// The app type facet values found in the scanned projects.
    /// </summary>
    [ObservableProperty]
    public partial List<FilterOption> AppTypeOptions { get; private set; } = [];

    /// <summary>
    /// The .NET version facet values found in the scanned projects.
    /// </summary>
    [ObservableProperty]
    public partial List<FilterOption> DotNetVersionOptions { get; private set; } = [];

    /// <summary>
    /// How many criteria are active: the favorites toggle plus every selected
    /// facet value. Drives the header badge and the popup's reset button.
    /// </summary>
    [ObservableProperty]
    public partial int ActiveFilterCount { get; private set; }

    /// <summary>
    /// Whether at least one criterion is active.
    /// </summary>
    public bool HasActiveFilters => ActiveFilterCount > 0;

    /// <summary>
    /// Replace the facet values (after a scan or project reload), keeping the
    /// selection of values whose labels survive the reload.
    /// </summary>
    public void SetFacets(IReadOnlyList<string> appTypes, IReadOnlyList<string> dotNetVersions)
    {
        var selectedAppTypes = SelectedLabels(AppTypeOptions);
        var selectedVersions = SelectedLabels(DotNetVersionOptions);

        foreach (var option in AppTypeOptions.Concat(DotNetVersionOptions))
        {
            option.PropertyChanged -= OnOptionPropertyChanged;
        }

        AppTypeOptions = BuildOptions(appTypes, selectedAppTypes);
        DotNetVersionOptions = BuildOptions(dotNetVersions, selectedVersions);

        foreach (var option in AppTypeOptions.Concat(DotNetVersionOptions))
        {
            option.PropertyChanged += OnOptionPropertyChanged;
        }

        RecountActiveFilters();
    }

    /// <summary>
    /// Clear every criterion (favorites, app types, .NET versions).
    /// </summary>
    public void Reset()
    {
        FavoritesOnly = false;

        foreach (var option in AppTypeOptions.Concat(DotNetVersionOptions))
        {
            option.IsSelected = false;
        }
    }

    /// <summary>
    /// Whether a project passes all active criteria. A facet with no selected
    /// value does not filter, so an untouched popup leaves everything in.
    /// </summary>
    public bool MatchesFilters(ProjectListItem item)
    {
        return (!FavoritesOnly || item.IsFavorite)
            && FacetMatches(item.AppTypes, AppTypeOptions)
            && FacetMatches(item.DotNetVersions, DotNetVersionOptions);
    }

    partial void OnFavoritesOnlyChanged(bool value) => RecountActiveFilters();

    partial void OnActiveFilterCountChanged(int value) => OnPropertyChanged(nameof(HasActiveFilters));

    private static HashSet<string> SelectedLabels(List<FilterOption> options)
        => options.Where(o => o.IsSelected).Select(o => o.Label).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static List<FilterOption> BuildOptions(IReadOnlyList<string> labels, HashSet<string> previouslySelected)
        => [.. labels.Select(label => new FilterOption { Label = label, IsSelected = previouslySelected.Contains(label) })];

    private static bool FacetMatches(IReadOnlySet<string> itemValues, List<FilterOption> options)
    {
        // No selected value means the facet is inactive and everything passes.
        var selected = options.Where(o => o.IsSelected).Select(o => o.Label).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return selected.Count == 0 || selected.Any(label => itemValues.Contains(label));
    }

    private void OnOptionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FilterOption.IsSelected))
        {
            RecountActiveFilters();
        }
    }

    private void RecountActiveFilters()
        => ActiveFilterCount = (FavoritesOnly ? 1 : 0)
            + AppTypeOptions.Count(o => o.IsSelected)
            + DotNetVersionOptions.Count(o => o.IsSelected);
}