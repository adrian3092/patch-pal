namespace PatchPal.Core.Settings;

public enum ThemePreference { System, Light, Dark }

/// <summary>User preferences persisted to %APPDATA%\PatchPal\settings.json.</summary>
public sealed record AppSettings
{
    public ThemePreference Theme { get; init; } = ThemePreference.System;
    public bool ScanOnLaunch { get; init; } = true;
    public bool IncludeSystemComponents { get; init; }

    /// <summary>
    /// Close a running Store (MSIX) app when Windows holds its update until it closes, so the update
    /// finishes in the same batch. Off: the row offers a button for it instead.
    /// </summary>
    public bool CloseAppsToFinishUpdates { get; init; } = true;

    /// <summary>Sources the user switched off. Default: none (all detected sources active).</summary>
    public List<string> DisabledSources { get; init; } = [];
}
