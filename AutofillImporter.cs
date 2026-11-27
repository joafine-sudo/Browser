using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;

namespace CustomBrowser;

public record ImportedAutofillEntry(string Field, string Value);

// Reads the "typed into a form before" suggestions Chromium browsers keep
// (names, emails, addresses, etc.). Unlike passwords and cookies, this table
// is not encrypted.
public static class AutofillImporter
{
    public static string? FindDb(string profileDir)
    {
        var p = Path.Combine(profileDir, "Web Data");
        return File.Exists(p) ? p : null;
    }

    public static List<ImportedAutofillEntry> Read(string dbPath)
    {
        var tmp = Path.Combine(Path.GetTempPath(), "cb_autofill_" + Guid.NewGuid().ToString("N") + ".db");
        File.Copy(dbPath, tmp, true);
        var list = new List<ImportedAutofillEntry>();
        try
        {
            using var conn = new SqliteConnection("Data Source=" + tmp + ";Mode=ReadOnly;");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT name, value FROM autofill";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var field = reader.IsDBNull(0) ? "" : reader.GetString(0);
                var value = reader.IsDBNull(1) ? "" : reader.GetString(1);
                if (string.IsNullOrWhiteSpace(value)) continue;
                list.Add(new ImportedAutofillEntry(field, value));
            }
        }
        finally { try { File.Delete(tmp); } catch { } }
        return list;
    }
}
