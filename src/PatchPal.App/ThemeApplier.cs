using System.Windows;
using PatchPal.Core.Settings;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace PatchPal.App;

/// <summary>
/// Maps the persisted ThemePreference onto WPF-UI's theme manager.
/// WPF-UI v4 removed ApplySystemTheme(), so for the System preference this reads the current
/// system theme and applies it, and SystemThemeWatcher follows later changes. The watcher is
/// started and stopped as the preference changes, so switching to System on the Settings page
/// follows Windows from then on, and switching away stops it overriding the chosen theme.
/// </summary>
public static class ThemeApplier
{
    private static Window? _window;
    private static bool _followingSystem;

    /// <summary>The window whose theme follows Windows while the preference is System.</summary>
    public static void Attach(Window window) => _window = window;

    public static void Apply(ThemePreference preference)
    {
        ApplyTheme(preference);
        FollowSystem(preference == ThemePreference.System);
    }

    private static void FollowSystem(bool follow)
    {
        if (_window is null || follow == _followingSystem) return;
        if (follow)
            // WPF-UI v4: Watch(window, backdropType, updateAccents) replaces ApplySystemTheme().
            SystemThemeWatcher.Watch(_window, WindowBackdropType.Mica, updateAccents: true);
        else
            SystemThemeWatcher.UnWatch(_window);
        _followingSystem = follow;
    }

    private static void ApplyTheme(ThemePreference preference)
    {
        switch (preference)
        {
            case ThemePreference.Light:
                ApplicationThemeManager.Apply(ApplicationTheme.Light);
                break;
            case ThemePreference.Dark:
                ApplicationThemeManager.Apply(ApplicationTheme.Dark);
                break;
            default:
                // For System: detect and apply the current OS theme.
                // SystemThemeWatcher.Watch() keeps it in sync after first application.
                var systemIsDark = SystemThemeManager.GetCachedSystemTheme()
                    is SystemTheme.Dark or SystemTheme.Flow or SystemTheme.Glow
                    or SystemTheme.CapturedMotion;
                ApplicationThemeManager.Apply(
                    systemIsDark ? ApplicationTheme.Dark : ApplicationTheme.Light);
                break;
        }
    }
}
