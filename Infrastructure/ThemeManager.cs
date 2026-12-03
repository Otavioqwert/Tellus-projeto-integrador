using System.Windows;

namespace Tellus.Desktop.Infrastructure;

public static class ThemeManager
{
    public static void ApplyTheme(string themeName)
    {
        var app = Application.Current;
        if (app == null) return;

        var novo = new ResourceDictionary
        {
            Source = new Uri($"Styles/{themeName}Theme.xaml", UriKind.Relative)
        };

        var antigo = app.Resources.MergedDictionaries.FirstOrDefault(d =>
            d.Source != null && d.Source.OriginalString.Contains("Theme.xaml"));

        if (antigo != null)
            app.Resources.MergedDictionaries.Remove(antigo);

        app.Resources.MergedDictionaries.Insert(0, novo);
    }
}