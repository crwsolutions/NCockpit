using System.Text.Json;
using NCockpit.Models;
using NCockpit.Repositories;

namespace NCockpit.Services;

/// <summary>
/// Service for reading project data and recording user actions on projects
/// (opening and favoriting). Projects are ordered by recent usage.
/// </summary>
public interface IProjectService
{
    /// <summary>
    /// Returns all projects ordered by recent usage (most recently used first).
    /// Supporting folders are not projects, so no filtering is needed.
    /// </summary>
    Task<List<Project>> GetProjectsAsync();

    /// <summary>
    /// Toggle the favorite flag for a project and return the new state.
    /// </summary>
    Task<bool> ToggleFavoriteAsync(int id);

    /// <summary>
    /// Record that a project was just opened/viewed, used for recent-usage ordering.
    /// </summary>
    Task TouchAsync(int id);

    /// <summary>
    /// Re-read the on-disk metadata for a single project (the solution files
    /// re-discovered on disk, every solution with its projects, the orphan
    /// project files, the solution last-write time, the root files and the git
    /// remote) and persist it. Stale favorite choices (a file that no longer
    /// exists) are re-guessed so one always exists. The filesystem is the
    /// source of truth; this is a lightweight refresh that only walks the
    /// project root. The input instance is not mutated: a refreshed copy is
    /// returned, so callers that assign it to an observable property see a
    /// changed reference and update their bindings.
    /// </summary>
    Task<Project> RefreshProjectAsync(Project project);

    /// <summary>
    /// Set the user's favorite solution (full path) for a project. The invariant
    /// is that exactly one favorite solution always exists: passing null
    /// re-establishes one via the smart guess. Returns the resulting favorite
    /// solution path.
    /// </summary>
    Task<string> SetFavoriteSolutionAsync(int projectId, string? solutionPath);

    /// <summary>
    /// Set the user's favorite project (full path) for a project. The invariant
    /// is that exactly one favorite project always exists: passing null
    /// re-establishes one via the smart guess. Returns the resulting favorite
    /// project path.
    /// </summary>
    Task<string?> SetFavoriteProjectAsync(int projectId, string? projectPath);
}

public class ProjectService : IProjectService
{
    private readonly IProjectRepository _repository;

    public ProjectService(IProjectRepository repository)
    {
        _repository = repository;
    }

    public Task<List<Project>> GetProjectsAsync()
    {
        return _repository.GetAllAsync();
    }

    public async Task<bool> ToggleFavoriteAsync(int id)
    {
        var projects = await _repository.GetAllAsync();
        var project = projects.FirstOrDefault(p => p.Id == id);
        if (project is null)
        {
            return false;
        }

        var newValue = !project.IsFavorite;
        await _repository.SetFavoriteAsync(id, newValue);
        return newValue;
    }

    public Task TouchAsync(int id)
    {
        return _repository.TouchAsync(id);
    }

    public async Task<Project> RefreshProjectAsync(Project project)
    {
        // Refresh works on a copy: the caller assigns the result to an
        // observable property, which only notifies on a changed reference.
        var refreshed = CloneProject(project);

        // Re-discover the solution files on disk instead of trusting the
        // persisted list: a rename (e.g. .sln -> .slnx) or a newly added
        // solution must show up on a refresh, not only on a full scan.
        var solutions = await SolutionFileParser.DiscoverSolutionFilesAsync(refreshed.FolderPath);
        refreshed.Type = solutions.Count > 0 ? ProjectType.Solution : ProjectType.Folder;
        refreshed.SolutionsJson = ProjectMetadataDiscovery.DiscoverSolutionsJson(solutions);

        if (solutions.Count > 0)
        {
            // Re-read every solution (not just the favorite one) and the orphan
            // project files. The walk is bounded to the project root and is
            // resilient by design.
            var withProjectsJson = await ProjectMetadataDiscovery.DiscoverSolutionProjectsJsonAsync(
                solutions);
            var withProjects = DeserializeSolutionProjects(withProjectsJson);

            var orphanProjectsJson = await ProjectMetadataDiscovery.DiscoverOrphanProjectsJsonAsync(
                refreshed.FolderPath, withProjects);

            // Re-resolve the favorites against the current on-disk state: a
            // stale choice (a file that no longer exists) falls back to the
            // smart guess so one always exists.
            var favoriteSolution = ScanService.ResolveFavoriteSolution(
                refreshed.FavoriteSolutionPath,
                refreshed.Name,
                solutions,
                withProjects,
                refreshed.SolutionLastUsedUnix,
                refreshed.SolutionPath);

            refreshed.SolutionPath = favoriteSolution;
            refreshed.SolutionLastWriteUnix = ProjectMetadataDiscovery.GetSolutionLastWriteUnix(favoriteSolution);
            refreshed.SolutionProjectsJson = withProjectsJson;
            refreshed.OrphanProjectsJson = orphanProjectsJson;

            var favoriteProject = ResolveFavoriteProject(refreshed, withProjects);
            if (favoriteProject is not null)
            {
                refreshed.FavoriteProjectPath = favoriteProject.ProjectPath;
            }
        }
        else
        {
            // Folder type: no solution file to read metadata from.
            refreshed.SolutionLastWriteUnix = null;
            refreshed.SolutionProjectsJson = null;
            refreshed.OrphanProjectsJson = null;
            refreshed.FavoriteProjectPath = null;
        }

        refreshed.FilesJson = ProjectMetadataDiscovery.DiscoverRootFilesJson(refreshed.FolderPath);
        refreshed.GitRepoUrl = ProjectMetadataDiscovery.GetGitRepoUrl(refreshed.FolderPath);

        // The icon files are not copied; re-verify the stored paths still
        // exist and clear them when they do not. The next scan re-discovers
        // them. A missing foreground leaves the background icon intact.
        if (refreshed.IconPath is { Length: > 0 } iconPath && !File.Exists(iconPath))
        {
            refreshed.IconPath = null;
        }

        if (refreshed.IconForegroundPath is { Length: > 0 } foregroundPath && !File.Exists(foregroundPath))
        {
            refreshed.IconForegroundPath = null;
        }

        // The refresh does not change discovery state; keep the original
        // LastSeenUnix/ScanUnix so the project is not pruned by the next scan.
        await _repository.UpsertAsync(refreshed);

        return refreshed;
    }

    /// <summary>
    /// Shallow copy of a project row.
    /// </summary>
    private static Project CloneProject(Project source) => new()
    {
        Id = source.Id,
        Name = source.Name,
        Type = source.Type,
        SolutionPath = source.SolutionPath,
        FolderPath = source.FolderPath,
        LastSeenUnix = source.LastSeenUnix,
        ScanUnix = source.ScanUnix,
        FolderId = source.FolderId,
        IsFavorite = source.IsFavorite,
        LastUsedUnix = source.LastUsedUnix,
        SolutionLastWriteUnix = source.SolutionLastWriteUnix,
        FilesJson = source.FilesJson,
        GitRepoUrl = source.GitRepoUrl,
        SolutionProjectsJson = source.SolutionProjectsJson,
        OrphanProjectsJson = source.OrphanProjectsJson,
        SolutionsJson = source.SolutionsJson,
        SolutionLastUsedUnix = source.SolutionLastUsedUnix,
        FavoriteSolutionPath = source.FavoriteSolutionPath,
        FavoriteProjectPath = source.FavoriteProjectPath,
        IconPath = source.IconPath,
        IconForegroundPath = source.IconForegroundPath
    };

    public async Task<string> SetFavoriteSolutionAsync(int projectId, string? solutionPath)
    {
        var project = (await _repository.GetAllAsync()).FirstOrDefault(p => p.Id == projectId)
            ?? throw new InvalidOperationException("Project not found.");

        var solutions = ParseSolutionPaths(project.SolutionsJson);

        // An invalid choice (a path that is not one of the project's solutions)
        // falls back to the smart guess.
        if (solutionPath is not null && !solutions.Contains(solutionPath, StringComparer.OrdinalIgnoreCase))
        {
            solutionPath = null;
        }

        var withProjects = DeserializeSolutionProjects(project.SolutionProjectsJson);
        var favorite = ScanService.ResolveFavoriteSolution(
            solutionPath, project.Name, solutions, withProjects,
            project.SolutionLastUsedUnix, project.SolutionPath);

        await _repository.SetFavoriteSolutionAsync(projectId, favorite);

        // Keep the in-memory model in sync for the caller.
        project.FavoriteSolutionPath = favorite;
        project.SolutionPath = favorite;

        return favorite;
    }

    public async Task<string?> SetFavoriteProjectAsync(int projectId, string? projectPath)
    {
        var project = (await _repository.GetAllAsync()).FirstOrDefault(p => p.Id == projectId)
            ?? throw new InvalidOperationException("Project not found.");

        var withProjects = DeserializeSolutionProjects(project.SolutionProjectsJson);

        // The favorite project must be one of the projects referenced by a
        // solution (an orphan project can be favorited as well).
        var allProjects = withProjects
            .SelectMany(s => s.Projects)
            .Concat(DeserializeOrphanProjects(project.OrphanProjectsJson))
            .ToList();

        if (projectPath is not null
            && !allProjects.Any(p => string.Equals(p.ProjectPath, projectPath, StringComparison.OrdinalIgnoreCase)))
        {
            projectPath = null;
        }

        var favoriteProject = ScanService.ResolveFavoriteProject(
            projectPath, project.Name,
            project.SolutionPath is { Length: > 0 } s
                ? System.IO.Path.GetFileNameWithoutExtension(s)
                : null,
            allProjects);

        var favoritePath = favoriteProject?.ProjectPath;
        await _repository.SetFavoriteProjectAsync(projectId, favoritePath);

        project.FavoriteProjectPath = favoritePath;

        return favoritePath;
    }

    private static SolutionProject? ResolveFavoriteProject(
        Project project,
        IReadOnlyList<SolutionWithProjects> withProjects)
    {
        var allProjects = withProjects
            .SelectMany(s => s.Projects)
            .Concat(DeserializeOrphanProjects(project.OrphanProjectsJson))
            .ToList();

        if (allProjects.Count == 0)
        {
            return null;
        }

        return ScanService.ResolveFavoriteProject(
            project.FavoriteProjectPath,
            project.Name,
            project.SolutionPath is { Length: > 0 } s
                ? System.IO.Path.GetFileNameWithoutExtension(s)
                : null,
            allProjects);
    }

    private static List<string> ParseSolutionPaths(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json)
                ?.Where(p => p.Length > 0)
                .ToList()
                ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static List<SolutionWithProjects> DeserializeSolutionProjects(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<SolutionWithProjects>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static List<SolutionProject> DeserializeOrphanProjects(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<SolutionProject>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }
}
