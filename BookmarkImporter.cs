using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CustomBrowser;

// Reads bookmarks from other browsers.
// - Chromium based (Chrome, Edge, Brave, Vivaldi, Opera...): the "Bookmarks" JSON file of each profile
// - Any browser (Firefox included): the bookmarks .html file the browser can export
public static class BookmarkImporter
{
    public static List<(string Name, string Path)> FindInstalled()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var found = new List<(string, string)>();

        // browsers that keep profiles inside "User Data"
        var userData = new (string Name, string Dir)[]
        {
            ("Chrome",   System.IO.Path.Combine(local, "Google", "Chrome", "User Data")),
            ("Edge",     System.IO.Path.Combine(local, "Microsoft", "Edge", "User Data")),
            ("Brave",    System.IO.Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data")),
            ("Vivaldi",  System.IO.Path.Combine(local, "Vivaldi", "User Data")),
            ("Chromium", System.IO.Path.Combine(local, "Chromium", "User Data")),
        };
        foreach (var (name, dir) in userData)
        {
            if (!Directory.Exists(dir)) continue;
            foreach (var profile in Directory.GetDirectories(dir))
            {
                var pn = System.IO.Path.GetFileName(profile);
                if (pn != "Default" && !pn.StartsWith("Profile ")) continue;
                var file = System.IO.Path.Combine(profile, "Bookmarks");
                if (File.Exists(file)) found.Add((pn == "Default" ? name : name + " (" + pn + ")", file));
            }
        }

        // Opera keeps the file directly in its folder
        var opera = new (string Name, string File)[]
        {
            ("Opera",    System.IO.Path.Combine(roaming, "Opera Software", "Opera Stable", "Bookmarks")),
            ("Opera GX", System.IO.Path.Combine(roaming, "Opera Software", "Opera GX Stable", "Bookmarks")),
        };
        foreach (var (name, file) in opera)
            if (File.Exists(file)) found.Add((name, file));

        return found;
    }

    public static List<Shortcut> ParseChromium(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var doc = JsonDocument.Parse(fs);
        var list = new List<Shortcut>();
        if (doc.RootElement.TryGetProperty("roots", out var roots))
            foreach (var root in roots.EnumerateObject())
                if (root.Value.ValueKind == JsonValueKind.Object) Walk(root.Value, list);
        return list;
    }

    static void Walk(JsonElement node, List<Shortcut> list)
    {
        if (node.TryGetProperty("type", out var t) && t.GetString() == "url" && node.TryGetProperty("url", out var u))
            Add(list, node.TryGetProperty("name", out var nm) ? nm.GetString() : null, u.GetString());
        if (node.TryGetProperty("children", out var ch) && ch.ValueKind == JsonValueKind.Array)
            foreach (var c in ch.EnumerateArray()) Walk(c, list);
    }

    public static List<Shortcut> ParseHtml(string path)
    {
        var list = new List<Shortcut>();
        var html = File.ReadAllText(path);
        foreach (Match m in Regex.Matches(html, "<A\\s[^>]*?HREF\\s*=\\s*\"([^\"]+)\"[^>]*>(.*?)</A>",
                     RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            var name = WebUtility.HtmlDecode(Regex.Replace(m.Groups[2].Value, "<.*?>", ""));
            Add(list, name, WebUtility.HtmlDecode(m.Groups[1].Value));
        }
        return list;
    }

    static void Add(List<Shortcut> list, string? name, string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)) return;
        list.Add(new Shortcut { Name = string.IsNullOrWhiteSpace(name) ? uri.Host : name.Trim(), Url = url });
    }
}
