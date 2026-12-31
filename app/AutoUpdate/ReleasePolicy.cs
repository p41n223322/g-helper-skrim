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

    static bool ValidTag(string tag) => Regex.IsMatch(tag, @"\Askrim-v[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z");

    static bool GitHubHttps(Uri uri, string host) => uri.IsAbsoluteUri && uri.Scheme=="https" &&
        uri.Host.Equals(host,StringComparison.OrdinalIgnoreCase) && uri.IsDefaultPort && uri.UserInfo.Length==0;

    // First redirect must stay on the configured repository and exact manifest name.
    internal string ManifestTag(Uri uri)
    {
        string prefix=$"/{Repository}/releases/download/";
        string suffix="/"+ReleaseClient.ManifestName;
        if (!Configured || !GitHubHttps(uri,"github.com") || uri.Query.Length!=0 || uri.Fragment.Length!=0 ||
            !uri.AbsolutePath.StartsWith(prefix,StringComparison.Ordinal) || !uri.AbsolutePath.EndsWith(suffix,StringComparison.Ordinal))
            throw new InvalidDataException("Unexpected manifest URL");
        string tag=uri.AbsolutePath[prefix.Length..^suffix.Length];
        if(!ValidTag(tag))throw new InvalidDataException("Unexpected manifest tag");
        return tag;
    }

    // Public GitHub CDN includes the numerical repository ID in the asset path.
    // Reject redirects to other owners, non-GitHub servers, or another repository ID.
    internal void VerifyAssetRedirect(Uri uri)
    {
        if (!Configured || !GitHubHttps(uri,"release-assets.githubusercontent.com") ||
            !uri.AbsolutePath.StartsWith($"/github-production-release-asset/{Id}/",StringComparison.Ordinal) ||
            uri.Fragment.Length!=0)
            throw new InvalidDataException("Unexpected GitHub asset repository");
    }

    internal Package SelectManifest(JsonElement manifest,string tag,Version current)
    {
        if (!Configured || manifest.GetProperty("repositoryId").GetInt64()!=Id ||
            !Repository.Equals(manifest.GetProperty("repository").GetString(),StringComparison.OrdinalIgnoreCase) ||
            !ValidTag(tag) || manifest.GetProperty("tag").GetString()!=tag ||
            !Version.TryParse(tag[7..]+".0",out var version))
            throw new InvalidDataException("Unexpected update manifest");
        if(version<=current)return null;
        int size=manifest.GetProperty("size").GetInt32();
        string digest=manifest.GetProperty("digest").GetString()??"";
        if(size<=0 || size>MaxBytes || !Regex.IsMatch(digest,@"\Asha256:[0-9a-fA-F]{64}\z"))
            throw new InvalidDataException("Invalid update checksum or size");
        return new(version,$"https://github.com/{Repository}/releases/download/{tag}/GHelper.exe",size,digest);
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
