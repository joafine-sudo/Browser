using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CustomBrowser;

// Shared DPAPI/AES-GCM handling for reading encrypted values out of a Chromium
// browser's profile (passwords, cookies). The key is unlocked with DPAPI, which
// only works for the Windows account that is currently logged in.
public static class ChromiumCrypto
{
    public static byte[]? LoadKey(string localStatePath)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(localStatePath));
        if (!doc.RootElement.TryGetProperty("os_crypt", out var osCrypt) ||
            !osCrypt.TryGetProperty("encrypted_key", out var ek)) return null;
        var raw = Convert.FromBase64String(ek.GetString()!);
        // the base64 blob starts with the literal ASCII prefix "DPAPI" before the real DPAPI payload
        var dpapi = raw.Skip(5).ToArray();
        return ProtectedData.Unprotect(dpapi, null, DataProtectionScope.CurrentUser);
    }

    public static byte[] DecryptBytes(byte[] blob, byte[]? aesKey)
    {
        bool v10 = blob.Length > 3 && blob[0] == 'v' && blob[1] == '1' && (blob[2] == '0' || blob[2] == '1');
        if (!v10)
            return ProtectedData.Unprotect(blob, null, DataProtectionScope.CurrentUser);

        if (aesKey == null) throw new InvalidOperationException("No decryption key.");
        var nonce = blob[3..15];
        var cipher = blob[15..^16];
        var tag = blob[^16..];
        var plain = new byte[cipher.Length];
        using var gcm = new AesGcm(aesKey, 16);
        gcm.Decrypt(nonce, cipher, tag, plain);
        return plain;
    }

    public static string DecryptString(byte[] blob, byte[]? aesKey) => Encoding.UTF8.GetString(DecryptBytes(blob, aesKey));

    // Chrome/Edge store cookie expiry as microseconds since 1601-01-01 (Windows FILETIME epoch)
    public static DateTimeOffset? FromChromeTime(long value)
    {
        if (value <= 0) return null;
        try { return new DateTimeOffset(1601, 1, 1, 0, 0, 0, TimeSpan.Zero).AddTicks(value * 10); }
        catch { return null; }
    }
}
