using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CustomBrowser;

public class SavedCredential
{
    public string Website { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
}

public class SavedAutofillEntry
{
    public string Field { get; set; } = "";
    public string Value { get; set; } = "";
}

public class VaultData
{
    public List<SavedCredential> Credentials { get; set; } = new();
    public List<SavedAutofillEntry> Autofill { get; set; } = new();
}

// Stores imported logins and autofill entries on disk, encrypted with DPAPI so
// only this Windows account can read the file back. Cookies are NOT kept here:
// they are written straight into the browser's own cookie store on import.
public static class PasswordVault
{
    static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CustomBrowser");
    static string FilePath => Path.Combine(Dir, "vault.dat");

    public static VaultData Load()
    {
        try
        {
            var enc = File.ReadAllBytes(FilePath);
            var json = ProtectedData.Unprotect(enc, null, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<VaultData>(json) ?? new();
        }
        catch { return new(); }
    }

    public static void Save(VaultData data)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var json = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data));
            var enc = ProtectedData.Protect(json, null, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(FilePath, enc);
        }
        catch { /* ignore disk errors */ }
    }
}
