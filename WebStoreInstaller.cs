using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CustomBrowser;

// Downloads an extension from the Chrome Web Store (CRX), unpacks it to a folder
// and returns that folder so WebView2 can load it as an unpacked extension.
public static class WebStoreInstaller
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

    // Accepts a full Web Store URL or a bare 32-letter extension ID.
    public static string? ExtractId(string? input)
    {
        var m = Regex.Match(input ?? "", "[a-p]{32}");
        return m.Success ? m.Value : null;
    }

    public static async Task<string> DownloadAndUnpackAsync(string id)
    {
        var url = "https://clients2.google.com/service/update2/crx?response=redirect&prodversion=131.0.0.0" +
                  "&acceptformat=crx2,crx3&x=id%3D" + id + "%26uc";
        var data = await Http.GetByteArrayAsync(url);
        if (data.Length < 16) throw new InvalidDataException("Extension not found in the Chrome Web Store.");

        int zipStart = ZipOffset(data);
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CustomBrowser", "Extensions", id);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);

        using var ms = new MemoryStream(data, zipStart, data.Length - zipStart);
        using var zip = new ZipArchive(ms);
        zip.ExtractToDirectory(dir);
        return dir;
    }

    // CRX2: "Cr24" ver(2) keyLen sigLen key sig zip   |   CRX3: "Cr24" ver(3) headerLen header zip
    static int ZipOffset(byte[] d)
    {
        if (d[0] != 'C' || d[1] != 'r' || d[2] != '2' || d[3] != '4')
            throw new InvalidDataException("Not a valid CRX file.");
        uint ver = BitConverter.ToUInt32(d, 4);
        if (ver == 3) return 12 + (int)BitConverter.ToUInt32(d, 8);
        if (ver == 2) return 16 + (int)BitConverter.ToUInt32(d, 8) + (int)BitConverter.ToUInt32(d, 12);
        throw new InvalidDataException("Unsupported CRX version " + ver);
    }
}
