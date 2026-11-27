using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace CustomBrowser;

public record AppTheme(string Name, string Title, string Bar, string Surface, string Bg, string Fg, string Dim, bool Dark);

public static class ThemeManager
{
    // Add your own themes here - they show up automatically in Settings.
    public static readonly AppTheme[] Themes =
    {
        new("Dark",     "#121216", "#1E1E24", "#2B2B33", "#121216", "#F2F2F5", "#9A9AA5", true),
        new("Light",    "#DEE1E7", "#FFFFFF", "#EEF0F4", "#FFFFFF", "#1C1C22", "#6B6B76", false),
        new("Midnight", "#0B0F1E", "#141A33", "#1F2747", "#0B0F1E", "#E8ECFF", "#8D97C2", true),
        new("Rose",     "#2A1620", "#3A1E2B", "#4B2838", "#2A1620", "#FFE9F1", "#C79AAE", true),
    };

    public static readonly string[] Accents =
        { "#4C8DFF", "#8B5CF6", "#22C55E", "#F97316", "#EC4899", "#EAB308" };

    public static AppTheme Find(string name) => Themes.FirstOrDefault(t => t.Name == name) ?? Themes[0];

    public static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    static EventHandler? _tick;

    public static void Apply(AppTheme t, string accent, bool animate)
    {
        var fg = Parse(t.Fg);
        var targets = new Dictionary<string, Color>
        {
            ["TitleBrush"] = Parse(t.Title),
            ["BarBrush"] = Parse(t.Bar),
            ["SurfaceBrush"] = Parse(t.Surface),
            ["BgBrush"] = Parse(t.Bg),
            ["FgBrush"] = fg,
            ["FgDimBrush"] = Parse(t.Dim),
            ["HoverBrush"] = Color.FromArgb(0x26, fg.R, fg.G, fg.B),
            ["AccentBrush"] = Parse(accent),
        };

        var res = Application.Current.Resources;

        // stop a transition that is still running
        if (_tick != null) { CompositionTarget.Rendering -= _tick; _tick = null; }

        if (!animate)
        {
            foreach (var kv in targets) res[kv.Key] = new SolidColorBrush(kv.Value);
            return;
        }

        // WPF freezes brushes stored in resources, so we can't animate them directly.
        // Instead we blend the colours ourselves and swap in a new brush every frame
        // (DynamicResource updates everything that uses them).
        var from = targets.ToDictionary(kv => kv.Key, kv => ((SolidColorBrush)res[kv.Key]).Color);
        var sw = Stopwatch.StartNew();
        const double duration = 320;

        _tick = (_, _) =>
        {
            double p = Math.Min(sw.Elapsed.TotalMilliseconds / duration, 1.0);
            double e = 1 - Math.Pow(1 - p, 3);   // ease-out cubic
            foreach (var kv in targets)
                res[kv.Key] = new SolidColorBrush(Lerp(from[kv.Key], kv.Value, e));

            if (p >= 1.0 && _tick != null)
            {
                CompositionTarget.Rendering -= _tick;
                _tick = null;
            }
        };
        CompositionTarget.Rendering += _tick;
    }

    static Color Lerp(Color a, Color b, double t) => Color.FromArgb(
        (byte)Math.Round(a.A + (b.A - a.A) * t),
        (byte)Math.Round(a.R + (b.R - a.R) * t),
        (byte)Math.Round(a.G + (b.G - a.G) * t),
        (byte)Math.Round(a.B + (b.B - a.B) * t));
}