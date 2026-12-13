using System.Windows;
using MusicOrganizer.Core;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace MusicOrganizer;

public partial class App : Application
{
    public static AppSettings Settings { get; } = AppSettings.Load();

    /// <summary>0 = follow Windows, 1 = light, 2 = dark.</summary>
    public static void ApplyTheme(Window? window)
    {
        if (window != null) SystemThemeWatcher.UnWatch(window);
        if (Settings.Theme == 0)
        {
            ApplicationThemeManager.ApplySystemTheme(true);
            if (window != null) SystemThemeWatcher.Watch(window, WindowBackdropType.Mica, true);
        }
        else
        {
            ApplicationThemeManager.Apply(Settings.Theme == 1 ? ApplicationTheme.Light : ApplicationTheme.Dark,
                WindowBackdropType.Mica, true);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Settings.Save();
        base.OnExit(e);
    }
}
