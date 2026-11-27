using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace CustomBrowser;

public record ImportedCredential(string Website, string Username, string Password);

// Reads saved logins from other Chromium-based browsers on this same Windows account.
// This only works for the profile of the person currently logged into Windows - the
// encryption key is unlocked with DPAPI, which is tied to that Windows user.
public static class PasswordImporter
{
    public static List<(string Name, string ProfileDir)> FindInstalled()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var found = new List<(string, string)>();

        var userData = new (string Name, string Dir)[]
        {
            ("Chrome",   Path.Combine(local, "Google", "Chrome", "User Data")),
            ("Edge",     Path.Combine(local, "Microsoft", "Edge", "User Data")),
            ("Brave",    Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data")),
            ("Vivaldi",  Path.Combine(local, "Vivaldi", "User Data")),
        };
        foreach (var (name, dir) in userData)
        {
            if (!File.Exists(Path.Combine(dir, "Local State"))) continue;
            foreach (var profile in Directory.GetDirectories(dir))
            {
                var pn = Path.GetFileName(profile);
                if (pn != "Default" && !pn.StartsWith("Profile ")) continue;
                if (File.Exists(Path.Combine(profile, "Login Data")))
                    found.Add((pn == "Default" ? name : name + " (" + pn + ")", profile));
            }
        }
        return found;
    }

    public static List<ImportedCredential> Read(string profileDir)
    {
        var userData = Directory.GetParent(profileDir)!.FullName;
        var key = ChromiumCrypto.LoadKey(Path.Combine(userData, "Local State"));

        // The browser keeps the file open, so work on a copy
        var tmp = Path.Combine(Path.GetTempPath(), "cb_import_" + Guid.NewGuid().ToString("N") + ".db");
        File.Copy(Path.Combine(profileDir, "Login Data"), tmp, true);
        var list = new List<ImportedCredential>();
        try
        {
            using var conn = new SqliteConnection("Data Source=" + tmp + ";Mode=ReadOnly;");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT origin_url, username_value, password_value FROM logins";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var url = reader.GetString(0);
                var user = reader.IsDBNull(1) ? "" : reader.GetString(1);
                if (string.IsNullOrEmpty(url)) continue;
                var blob = (byte[])reader[2];
                string? pwd = null;
                try { pwd = ChromiumCrypto.DecryptString(blob, key); } catch { /* skip entries we can't decrypt */ }
                if (pwd != null) list.Add(new ImportedCredential(url, user, pwd));
            }
        }
        finally { try { File.Delete(tmp); } catch { } }
        return list;
    }


}
