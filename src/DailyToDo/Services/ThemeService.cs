using System.Collections.ObjectModel;
using System.Windows;

namespace DailyToDo.Services;

/// <summary>Swaps Light/Dark theme resource dictionaries at runtime.</summary>
public class ThemeService
{
    private readonly Collection<ResourceDictionary> _dicts;
    private readonly ResourceDictionary _light;
    private readonly ResourceDictionary _dark;

    public ThemeService(Collection<ResourceDictionary> mergedDictionaries)
    {
        _dicts = mergedDictionaries;
        _light = new ResourceDictionary { Source = new Uri("Themes/Light.xaml", UriKind.Relative) };
        _dark = new ResourceDictionary { Source = new Uri("Themes/Dark.xaml", UriKind.Relative) };
    }

    public void Apply(string theme)
    {
        var stale = _dicts
            .Where(d => d.Source?.OriginalString.StartsWith("Themes/", StringComparison.Ordinal) == true)
            .ToList();
        foreach (var d in stale) _dicts.Remove(d);
        _dicts.Add(string.Equals(theme, "Dark", StringComparison.OrdinalIgnoreCase) ? _dark : _light);
    }
}

