using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;

namespace CustomBrowser;

public record ImportedCookie(
    string Domain, string Name, string Value, string Path,
    bool Secure, bool HttpOnly, DateTimeOffset? Expires, int SameSite);

// Reads saved cookies from another Chromium-based browser's profile on this
// same Windows account (same DPAPI-protected key as the saved passwords).
public static class CookieImporter
{
    // newer Chrome/Edge keep cookies under a "Network" subfolder; older ones keep them at the profile root
    public static string? FindDb(string profileDir)
    {
        var a = Path.Combine(profileDir, "Network", "Cookies");
        if (File.Exists(a)) return a;
        var b = Path.Combine(profileDir, "Cookies");
        return File.Exists(b) ? b : null;
    }

    public static List<ImportedCookie> Read(string profileDir, string dbPath)
    {
        var userData = Directory.GetParent(profileDir)!.FullName;
        var key = ChromiumCrypto.LoadKey(Path.Combine(userData, "Local State"));

        var tmp = Path.Combine(Path.GetTempPath(), "cb_cookies_" + Guid.NewGuid().ToString("N") + ".db");
        File.Copy(dbPath, tmp, true);
        var list = new List<ImportedCookie>();
        try
        {
            using var conn = new SqliteConnection("Data Source=" + tmp + ";Mode=ReadOnly;");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT host_key, name, encrypted_value, path, is_secure, is_httponly, expires_utc, samesite FROM cookies";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var domain = reader.GetString(0);
                var name = reader.GetString(1);
                var blob = (byte[])reader[2];
                var path = reader.IsDBNull(3) ? "/" : reader.GetString(3);
                bool secure = reader.GetInt32(4) != 0;
                bool httpOnly = reader.GetInt32(5) != 0;
                var expires = ChromiumCrypto.FromChromeTime(reader.IsDBNull(6) ? 0 : reader.GetInt64(6));
                int sameSite = reader.IsDBNull(7) ? -1 : reader.GetInt32(7);

                string value;
                try { value = ChromiumCrypto.DecryptString(blob, key); }
                catch { continue; }   // skip cookies we can't decrypt
                if (string.IsNullOrEmpty(value)) continue;

                list.Add(new ImportedCookie(domain, name, value, path, secure, httpOnly, expires, sameSite));
            }
        }
        finally { try { File.Delete(tmp); } catch { } }
        return list;
    }
}
