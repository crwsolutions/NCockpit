namespace NCockpit.Models;

/// <summary>
/// A build output folder shortcut shown in the Project info panel: the
/// project's <c>obj</c>, <c>bin\Debug</c> and <c>bin\Release</c> folders,
/// plus a target framework folder (e.g. <c>net11.0</c>) under bin when one
/// exists. The label is the path relative to the project folder, as shown.
/// </summary>
public sealed record BuildFolderShortcut(string Label, string Path);