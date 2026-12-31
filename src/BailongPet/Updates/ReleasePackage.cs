using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace BailongPet;

internal sealed class ReleasePackage
{
    // Eight character variants and the print-size portrait already exceed 128 MiB.
    // Both the streamed download and all expanded entries stay bounded.
    private const int MaxPackageBytes = 192 * 1024 * 1024;
    private const string Manifest = "app/SHA256SUMS";
    private static readonly string[] Layout =
    [
        "安装.cmd", "Install.ps1", Manifest, "app/BailongPet.exe", "app/bailong_pixels.dll",
        "app/libwebp-LICENSE.txt", "app/LICENSE", "app/THIRD-PARTY-NOTICES.md",
        "app/libwebp-sys-LICENSE.txt", "app/portrait-8k.png", "app/Uninstall.ps1"
    ];

    private readonly Uri url;
    private readonly string name, digest;
    private readonly long? size;

    private ReleasePackage(string tag, string name, string digest, long? size)
    {
        url = new($"https://github.com/{ReleaseMonitor.Repository}/releases/download/{tag}/{name}");
        this.name = name;
        this.digest = digest;
        this.size = size;
    }

    internal static ReleasePackage? Find(JsonElement release, string tag, Version version)
    {
        if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;

        string name = $"BailongPet-{version}-win-x64.zip";
        ReleasePackage? package = null;
        foreach (var asset in assets.EnumerateArray())
        {
            if (asset.ValueKind != JsonValueKind.Object || !asset.TryGetProperty("name", out var file) ||
                file.ValueKind != JsonValueKind.String || !file.ValueEquals(name)) continue;
            if (package != null || !asset.TryGetProperty("digest", out var hash) || hash.ValueKind != JsonValueKind.String ||
                hash.GetString() is not { Length: 71 } digest || !digest.StartsWith("sha256:", StringComparison.Ordinal) ||
                digest.AsSpan(7).ContainsAnyExcept("0123456789abcdefABCDEF")) return null;

            long? size = null;
            if (asset.TryGetProperty("size", out var bytes))
            {
                if (bytes.ValueKind != JsonValueKind.Number || !bytes.TryGetInt64(out long length) ||
                    length is <= 0 or > MaxPackageBytes) return null;
                size = length;
            }
            package = new(tag, name, digest[7..], size);
        }
        return package;
    }

    internal async Task<string> SaveAsync(HttpClient client, Func<string> downloads,
        IProgress<string> progress, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        using var zip = new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()),
            FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        var buffer = new byte[65536];
        using (var response = await OpenAsync(client, cancel))
        {
            var length = response.Content.Headers.ContentLength;
            if (length is <= 0 or > MaxPackageBytes || size.HasValue && length.HasValue && size != length)
                throw new InvalidDataException("Package length mismatch.");
            using var network = await response.Content.ReadAsStreamAsync(cancel);
            var actual = await CopyAsync(network, zip, buffer, size ?? length, progress, cancel);
            if (!string.Equals(actual, digest, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Package SHA-256 mismatch.");
        }

        progress.Report("正在校验并解压安装包…");
        cancel.ThrowIfCancellationRequested();
        zip.Position = 0;
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read);
        var missing = new HashSet<string>(Layout, StringComparer.Ordinal);
        long remaining = MaxPackageBytes;
        foreach (var entry in archive.Entries)
        {
            if (!missing.Remove(entry.FullName) || entry.Length <= 0 || entry.Length > remaining ||
                entry.FullName == Manifest && entry.Length > 4096 || entry.ExternalAttributes != 0 || entry.IsEncrypted)
                throw new InvalidDataException("Unexpected release entry.");
            remaining -= entry.Length;
        }
        if (missing.Count != 0) throw new InvalidDataException("Incomplete release package.");

        string root = Path.GetFullPath(downloads());
        string suffix = Guid.NewGuid().ToString("N")[..12];
        string stage = Path.Combine(root, $".BailongPet-{suffix}.partial");
        string folder = Path.Combine(root, $"{Path.GetFileNameWithoutExtension(name)}-{suffix}");
        if (!CreateDirectoryW(stage, 0)) throw new IOException("Cannot create a fresh download directory.");
        bool completed = false;
        try
        {
            Directory.CreateDirectory(Path.Combine(stage, "app"));
            var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in archive.Entries)
            {
                cancel.ThrowIfCancellationRequested();
                using var input = entry.Open();
                using var file = new FileStream(Path.Combine(stage, entry.FullName), FileMode.CreateNew,
                    FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous);
                string hash = await CopyAsync(input, file, buffer, entry.Length, null, cancel);
                if (entry.FullName.StartsWith("app/", StringComparison.Ordinal) && entry.FullName != Manifest)
                    expected.Add($"{hash}  {entry.Name}");
            }
            var lines = await File.ReadAllLinesAsync(Path.Combine(stage, Manifest), cancel);
            if (lines.Length != expected.Count || !expected.SetEquals(lines))
                throw new InvalidDataException("Payload SHA-256 mismatch.");
            cancel.ThrowIfCancellationRequested();
            Directory.Move(stage, folder);
            completed = true;
            return folder;
        }
        finally
        {
            if (!completed) Directory.Delete(stage, recursive: true);
        }
    }

    private async Task<HttpResponseMessage> OpenAsync(HttpClient client, CancellationToken cancel)
    {
        Uri target = url;
        for (int hops = 0; hops <= 3; hops++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, target);
            request.Headers.UserAgent.ParseAdd("BailongPet");
            var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel);
            if (response.StatusCode == HttpStatusCode.OK) return response;
            using (response)
            {
                if (response.StatusCode is not (HttpStatusCode.MovedPermanently or HttpStatusCode.Found or
                    HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect) ||
                    response.Headers.Location is not { IsAbsoluteUri: true } next || next.Scheme != Uri.UriSchemeHttps ||
                    !next.IsDefaultPort || next.UserInfo.Length != 0 ||
                    next.IdnHost is not ("release-assets.githubusercontent.com" or "objects.githubusercontent.com"
                        or "github-releases.githubusercontent.com"))
                    throw new HttpRequestException("Release download unavailable.");
                target = next;
            }
        }
        throw new HttpRequestException("Too many redirects.");
    }

    private static async Task<string> CopyAsync(Stream source, Stream target, byte[] buffer, long? length,
        IProgress<string>? progress, CancellationToken cancel)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long total = 0, next = 2 * 1024 * 1024;
        int count;
        while ((count = await source.ReadAsync(buffer, cancel)) != 0)
        {
            total += count;
            if (total > (length ?? MaxPackageBytes)) throw new InvalidDataException("Oversized package or entry.");
            hash.AppendData(buffer, 0, count);
            await target.WriteAsync(buffer.AsMemory(0, count), cancel);
            if (progress != null && total >= next)
            {
                progress.Report(length.HasValue ? $"正在下载更新 · {total * 100 / length.Value}%" :
                    $"正在下载更新 · {total / 1048576} MB");
                next += 2 * 1024 * 1024;
            }
        }
        if (total == 0 || length.HasValue && total != length) throw new InvalidDataException("Incomplete transfer.");
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    internal static string Downloads()
    {
        var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        if (SHGetKnownFolderPath(in id, 0, 0, out string folder) < 0)
            throw new IOException("Cannot locate Downloads.");
        return folder;
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHGetKnownFolderPath(in Guid id, uint flags, nint token,
        [MarshalAs(UnmanagedType.LPWStr)] out string folder);

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateDirectoryW(string path, nint security);
}
