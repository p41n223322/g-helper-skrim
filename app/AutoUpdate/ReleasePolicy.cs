using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GHelper.AutoUpdate;

internal sealed record ReleasePolicy(string Repository, long Id)
{
    internal const int MaxBytes = 50 * 1024 * 1024;
    internal bool Configured => Id > 0 && Regex.IsMatch(Repository, @"\A[A-Za-z0-9-]+/[A-Za-z0-9_-][A-Za-z0-9_.-]*\z")
        && !Repository.Equals("seerge/g-helper", StringComparison.OrdinalIgnoreCase);

    internal record Package(Version Version, string Url, int Size, string Digest)
    {
        internal void Verify(byte[] data)
        {
            if (data.Length != Size || !Digest.Equals("sha256:" + Convert.ToHexString(SHA256.HashData(data)), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Release size or SHA-256 mismatch");
        }
    }

    internal Package Select(JsonElement repo, JsonElement release, Version current)
    {
        if (!Configured || repo.GetProperty("id").GetInt64() != Id ||
            !Repository.Equals(repo.GetProperty("full_name").GetString(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unexpected repository");
        if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean()) return null;
        var tag = release.GetProperty("tag_name").GetString() ?? "";
        if (!Regex.IsMatch(tag, @"\Askrim-v[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z") ||
            !Version.TryParse(tag[7..] + ".0", out var version) || version <= current) return null;
        var asset = release.GetProperty("assets").EnumerateArray().Single(a => a.GetProperty("name").GetString() == "GHelper.exe");
        var url = $"https://github.com/{Repository}/releases/download/{tag}/GHelper.exe";
        int size = asset.GetProperty("size").GetInt32();
        string digest = asset.GetProperty("digest").GetString() ?? "";
        if (size <= 0 || size > MaxBytes || !Regex.IsMatch(digest, @"\Asha256:[0-9a-fA-F]{64}\z") ||
            asset.GetProperty("state").GetString() != "uploaded" ||
            asset.GetProperty("uploader").GetProperty("login").GetString() != "github-actions[bot]" ||
            !url.Equals(asset.GetProperty("browser_download_url").GetString(), StringComparison.Ordinal))
            throw new InvalidDataException("Unexpected GitHub release asset");
        return new(version, url, size, digest);
    }
}
