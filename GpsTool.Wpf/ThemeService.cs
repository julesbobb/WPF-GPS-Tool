using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace GpsTool.Wpf;

#pragma warning disable WPF0001 // ThemeMode is experimental in .NET 10 but gives properly themed controls.
public static class ThemeService
{
    /// <summary>Reads the Windows "apps use light theme" preference; defaults to light.</summary>
    public static bool SystemPrefersDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static void Apply(bool dark)
    {
        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        app.ThemeMode = dark ? ThemeMode.Dark : ThemeMode.Light;
        app.Resources["PlotBackgroundBrush"] = Frozen(dark ? Color.FromRgb(0x25, 0x25, 0x26) : Color.FromRgb(0xF4, 0xF4, 0xF4));
        app.Resources["PlotLineBrush"] = Frozen(dark ? Color.FromRgb(0x60, 0x60, 0x60) : Color.FromRgb(0xC8, 0xC8, 0xC8));
        app.Resources["PlotMarkerBorderBrush"] = Frozen(dark ? Color.FromRgb(0xE0, 0xE0, 0xE0) : Colors.Black);
    }

    private static Brush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
