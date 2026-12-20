using System.Windows;
using Microsoft.Win32;
using Color = System.Windows.Media.Color;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using SystemColors = System.Windows.SystemColors;

namespace FixKey.Themes;

internal static class ThemeService
{
    private static volatile string choice = "System";
    private static event Action? Changed;

    static ThemeService()
    {
        SystemEvents.UserPreferenceChanged += (_, _) => Changed?.Invoke();
        SystemParameters.StaticPropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SystemParameters.HighContrast)) Changed?.Invoke();
        };
    }

    internal static void Select(string theme)
    {
        choice = theme;
        Changed?.Invoke();
    }

    private static bool IsDark()
    {
        if (choice != "System") return choice == "Dark";
        try
        {
            return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is 0;
        }
        catch { return false; }
    }

    // Each STA owns its brushes and templates. Dispatch changes to the owning window.
    internal static void Attach(Window window, Action<bool>? titleBar = null)
    {
        ResourceDictionary Load(string file) => new()
        {
            Source = new Uri($"/FixKey;component/Themes/{file}.xaml", UriKind.Relative)
        };
        var resources = window.Resources.MergedDictionaries;
        if (resources.Count == 0) resources.Add(Load("Shared"));
        int paletteIndex = resources.Count;
        resources.Add(new ResourceDictionary());
        void Apply()
        {
            bool dark = IsDark();
            var palette = Load(dark ? "Dark" : "Light");
            if (SystemParameters.HighContrast)
            {
                void Set(Color color, params string[] names)
                {
                    foreach (string name in names) palette[name] = new SolidColorBrush(color);
                }
                Set(SystemColors.WindowColor, "Canvas", "Surface", "Field", "Subtle");
                Set(SystemColors.WindowTextColor, "Ink", "Muted", "Line", "Danger");
                Set(SystemColors.HighlightColor, "Accent", "Selection");
                Set(SystemColors.HighlightTextColor, "OnAccent", "OnSelection");
            }
            resources[paletteIndex] = palette;
            if (PresentationSource.FromVisual(window) != null) titleBar?.Invoke(dark && !SystemParameters.HighContrast);
        }
        void Refresh()
        {
            if (window.Dispatcher.CheckAccess()) Apply();
            else window.Dispatcher.InvokeAsync(Apply);
        }
        Apply();
        if (titleBar != null)
            window.SourceInitialized += (_, _) => titleBar(IsDark() && !SystemParameters.HighContrast);
        Changed += Refresh;
        window.Closed += (_, _) => Changed -= Refresh;
    }
}
