using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Screeny.Logging;

namespace Screeny.Themes;

/// <summary>
/// Accent of buttons, links and overlay highlights: Screeny blue (Theme.xaml) or the Windows accent color. The Windows color
/// goes into app resources over Theme.xaml brushes, so open windows repaint via DynamicResource.
/// Debug: environment variable SCREENY_ACCENT=#RRGGBB replaces the color read from Windows.
/// </summary>
public static class AccentManager
{
    private const string DwmKey = @"Software\Microsoft\Windows\DWM";
    public static readonly Color ScreenyBlue = Color.FromRgb(0x30, 0x78, 0xF6);
    private static readonly Color ScreenyHint = Color.FromRgb(0x4C, 0x9B, 0xFF);

    // Relative luminance limits. Below: the button merges with the dark toolbar (contrast under 3:1).
    // Above: white text on the button is hard to read (contrast under 3.9:1). Screeny blue is 0.21.
    private const double MinLuminance = 0.157, MaxLuminance = 0.22;

    private static bool _useWindows, _subscribed;

    /// <summary>Accent for layers that draw themselves.</summary>
    public static Color Accent { get; private set; } = ScreenyBlue;
    /// <summary>Highlight of the window under the cursor: lighter, it lies on a dimmed screen.</summary>
    public static Color Hint { get; private set; } = ScreenyHint;

    public static void Initialize(Application app, bool useWindows)
    {
        Use(app, useWindows);
        if (_subscribed) return;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        _subscribed = true;
    }

    public static void Shutdown()
    {
        if (!_subscribed) return;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _subscribed = false;
    }

    public static void Use(Application app, bool windows)
    {
        _useWindows = windows;
        if (windows && ReadWindowsAccent() is { } color)
        {
            Accent = Fit(color);
            Hint = Mix(Accent, Colors.White, 0.25);
            Set(app, "Brush.Accent", Accent);
            Set(app, "Brush.AccentHover", Mix(Accent, Colors.White, 0.14));
            Set(app, "Brush.AccentPressed", Mix(Accent, Colors.Black, 0.14));
            return;
        }
        Accent = ScreenyBlue;
        Hint = ScreenyHint;
        foreach (var key in new[] { "Brush.Accent", "Brush.AccentHover", "Brush.AccentPressed" }) app.Resources.Remove(key);
    }

    private static void Set(Application app, string key, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        app.Resources[key] = brush;
    }

    private static Color? ReadWindowsAccent()
    {
        try
        {
            if (Environment.GetEnvironmentVariable("SCREENY_ACCENT") is { Length: > 0 } forced) return (Color)ColorConverter.ConvertFromString(forced);
            using var key = Registry.CurrentUser.OpenSubKey(DwmKey);
            return FromRegistryValue(key?.GetValue("AccentColor"));
        }
        catch (Exception ex)
        {
            Log.Error("Windows accent detection failed", ex);
            return null;
        }
    }

    /// <summary>DWM AccentColor is 0xAABBGGRR.</summary>
    public static Color? FromRegistryValue(object? value)
        => value is int v ? Color.FromRgb((byte)v, (byte)(v >> 8), (byte)(v >> 16)) : null;

    /// <summary>Lightens or darkens the color just enough for the button to stand out and its white text to stay readable.</summary>
    public static Color Fit(Color color)
    {
        double luminance = Luminance(color);
        if (luminance is >= MinLuminance and <= MaxLuminance) return color;
        bool lighten = luminance < MinLuminance;
        var target = lighten ? Colors.White : Colors.Black;
        double low = 0, high = 1;
        for (int i = 0; i < 20; i++)
        {
            double middle = (low + high) / 2, l = Luminance(Mix(color, target, middle));
            if (lighten ? l < MinLuminance : l > MaxLuminance) low = middle; else high = middle;
        }
        return Mix(color, target, high);
    }

    public static double Luminance(Color c)
    {
        static double Linear(byte v) { double s = v / 255.0; return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    }

    private static Color Mix(Color from, Color to, double part)
    {
        byte Channel(byte a, byte b) => (byte)Math.Round(a + (b - a) * part);
        return Color.FromRgb(Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B));
    }

    /// <summary>Event from SystemEvents thread: switch in UI thread.</summary>
    private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.VisualStyle or UserPreferenceCategory.Color)) return;
        var app = Application.Current;
        if (app is null || app.Dispatcher.HasShutdownStarted) return;
        app.Dispatcher.BeginInvoke(() => { if (_useWindows) Use(app, windows: true); });
    }
}
