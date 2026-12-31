using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GHelper.AutoUpdate;

// No REST quota is consumed. GitHub serves both release assets over HTTPS.
internal sealed class ReleaseClient(HttpClient client, ReleasePolicy policy)
{
    internal const string ManifestName = "skrim-update.json";
    const int ManifestLimit = 16 * 1024;
    internal static HttpClient NewHttpClient() => new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromMinutes(2),
        DefaultRequestHeaders = { { "User-Agent", "GHelper-SkriM" }, { "Cache-Control", "no-cache" } }
    };

    internal async Task<ReleasePolicy.Package> Latest(Version current)
    {
        if (!policy.Configured) throw new InvalidOperationException("Update channel is not configured");
        var latest = new Uri($"https://github.com/{policy.Repository}/releases/latest/download/{ManifestName}");
        var tagged = await Redirect(latest);
        string tag = policy.ManifestTag(tagged);
        var data = await ReadAsset(tagged, ManifestLimit);
        using var manifest = JsonDocument.Parse(data);
        return policy.SelectManifest(manifest.RootElement,tag,current);
    }

    internal async Task<byte[]> Download(ReleasePolicy.Package package)
    {
        byte[] data = await ReadAsset(new Uri(package.Url),package.Size);
        package.Verify(data);
        return data;
    }

    static bool IsRedirect(HttpStatusCode code) => (int)code is 301 or 302 or 303 or 307 or 308;
    async Task<Uri> Redirect(Uri original)
    {
        using var response = await client.GetAsync(original,HttpCompletionOption.ResponseHeadersRead);
        if (!IsRedirect(response.StatusCode))
        {
            EnsureSuccess(response);
            throw new InvalidDataException("Expected a GitHub release redirect");
        }
        var location=response.Headers.Location;
        if (location == null) throw new InvalidDataException("Missing release redirect");
        return location.IsAbsoluteUri ? location : new Uri(original,location);
    }

    async Task<byte[]> ReadAsset(Uri tagged,int limit)
    {
        var url=await Redirect(tagged);
        policy.VerifyAssetRedirect(url);
        using var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead);
        EnsureSuccess(response);
        if (response.Headers.Location != null || response.Content.Headers.ContentLength > limit)
            throw new InvalidDataException("Unexpected release asset response");
        using var stream=await response.Content.ReadAsStreamAsync();
        using var buffer=new MemoryStream();
        byte[] chunk=new byte[32768];
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(2));
        int count;
        while((count=await stream.ReadAsync(chunk.AsMemory(),timeout.Token))!=0)
        {
            if(buffer.Length+count>limit)throw new InvalidDataException("Release asset too large");
            buffer.Write(chunk,0,count);
        }
        return buffer.ToArray();
    }
    static void EnsureSuccess(HttpResponseMessage response)
    {
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
        {
            var now=DateTimeOffset.UtcNow;
            var retry=response.Headers.RetryAfter?.Delta ??
                (response.Headers.RetryAfter?.Date is DateTimeOffset date ? date-now : TimeSpan.Zero);
            if (response.Headers.TryGetValues("X-RateLimit-Reset",out var reset) &&
                long.TryParse(reset.FirstOrDefault(),out long epoch) && epoch is > 0 and < 253402300800)
                retry=TimeSpan.FromSeconds(Math.Max(retry.TotalSeconds,(DateTimeOffset.FromUnixTimeSeconds(epoch)-now).TotalSeconds));
            if (retry <= TimeSpan.Zero) retry=TimeSpan.FromMinutes(15);
            throw new UpdateRateException(retry);
        }
        if(!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Release download returned HTTP {(int)response.StatusCode}",null,response.StatusCode);
    }
}
internal sealed class UpdateRateException(TimeSpan delay) : IOException("GitHub temporarily refused the update request")
{
    internal TimeSpan Delay { get; } = delay<TimeSpan.FromMinutes(1)?TimeSpan.FromMinutes(1):delay;
}

// Shared between the button and scheduled checks so neither can defeat backoff.
internal sealed class UpdateSchedule
{
    internal long NextAutomatic { get; private set; }
    internal long NextManual { get; private set; }
    internal bool Allowed(long now,bool manual) => now >= (manual?NextManual:NextAutomatic);
    internal void Started(long now) { NextManual=now+60000; NextAutomatic=now+60000; }
    internal void Success(long now) { NextManual=now+60000; NextAutomatic=now+43200000; }
    internal void Failed(long now, TimeSpan? wait=null)
    {
        long delay=wait.HasValue?(long)Math.Max(60000,wait.Value.TotalMilliseconds):60000;
        NextManual=now+delay;
        NextAutomatic=now+Math.Max(delay,3600000);
    }
}
