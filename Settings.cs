
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace CustomBrowser;

public class Settings
{
    public string HomePage { get; set; } = "start";

    public string SearchEngine { get; set; } =
        "https://www.startpage.com/sp/search?query={0}";

    public string ThemeName { get; set; } = "Dark";
    public string Accent { get; set; } = "#7B68EE";

    public bool Animations { get; set; } = true;
    public bool AdBlockEnabled { get; set; } = true;
    public bool DoNotTrack { get; set; } = true;
    public bool BlockThirdPartyCookies { get; set; } = true;

    public List<Shortcut> Shortcuts { get; set; } = new();
    public List<Shortcut> Bookmarks { get; set; } = new();

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CustomBrowser",
        "settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                string json = File.ReadAllText(SettingsPath);

                var settings =
                    JsonSerializer.Deserialize<Settings>(json)
                    ?? new Settings();

                settings.Shortcuts ??= new List<Shortcut>();
                settings.Bookmarks ??= new List<Shortcut>();

                // Atualizar o motor antigo para Startpage.
                if (string.IsNullOrWhiteSpace(settings.SearchEngine) ||
                    settings.SearchEngine ==
                    "https://duckduckgo.com/?q={0}")
                {
                    settings.SearchEngine =
                        "https://www.startpage.com/sp/search?query={0}";
                }

                return settings;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                "Settings load error: " + ex.Message);
        }

        return new Settings();
    }

    public void Save()
    {
        try
        {
            string? directory = Path.GetDirectoryName(SettingsPath);

            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            string json = JsonSerializer.Serialize(
                this,
                new JsonSerializerOptions
                {
                    WriteIndented = true
                });

            File.WriteAllText(SettingsPath, json);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                "Settings save error: " + ex.Message);
        }
    }
}

public class Shortcut
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
}
