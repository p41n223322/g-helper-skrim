using GHelper.AutoUpdate;
using System.Text.Json;
using System.Security.Cryptography;

if (!UpdateRestart.MayInitialize([]) || !UpdateRestart.MayInitialize(["cpu"]) ||
    UpdateRestart.MayInitialize([UpdateRestart.Switch,"invalid"]) ||
    UpdateRestart.MayInitialize([UpdateRestart.Switch,Environment.ProcessId.ToString()]))
    throw new Exception("Invalid restart handling");
if (OperatingSystem.IsWindows())
{
    using var sleeper=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
        Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /c ping -n 2 127.0.0.1 >nul"){UseShellExecute=false,CreateNoWindow=true});
    string[] restartArgs=[UpdateRestart.Switch,sleeper.Id.ToString()];
    if(UpdateRestart.MayInitialize(restartArgs,0) || !UpdateRestart.MayInitialize(restartArgs,10000))
        throw new Exception("Restart must wait for old process");
}
Console.WriteLine("Restart handoff checks passed");
var policy = new ReleasePolicy("example/test", 123);
var repo = JsonSerializer.SerializeToElement(new { id = 123, full_name = policy.Repository });
byte[] data = [1,2,3];
var version = new Version(0,291,1,0);
var release = JsonSerializer.Serialize(new {
    draft = false, prerelease = false, tag_name = "skrim-v0.291.2",
    assets = new[] {new { name="GHelper.exe", size=3, state="uploaded",
        uploader=new { login="github-actions[bot]" },
        browser_download_url="https://github.com/example/test/releases/download/skrim-v0.291.2/GHelper.exe",
        digest="sha256:" + Convert.ToHexString(SHA256.HashData(data)) }}
});
ReleasePolicy.Package Read(string json, Version v) => policy.Select(repo, JsonSerializer.Deserialize<JsonElement>(json), v);
void Reject(Action act)
{
    try { act(); } catch (InvalidDataException) { return; }
    throw new Exception("Invalid release accepted");
}
var pkg = Read(release, version);
pkg.Verify(data);
if (pkg.Version != new Version(0,291,2,0) || Read(release,pkg.Version)!=null || Read(release,new Version(1,0,0,0))!=null ||
    Read(release.Replace("false","true"),version)!=null || Read(release.Replace("skrim-v","v"),version)!=null ||
    new ReleasePolicy("seerge/g-helper",123).Configured || new ReleasePolicy("",0).Configured) throw new Exception("Version or channel");
Reject(()=>pkg.Verify([1,2,4]));
Reject(()=>pkg.Verify([1,2]));
Reject(()=>Read(release.Replace("github.com","example.org"),version));
Reject(()=>Read(release.Replace("github-actions","other"),version));
Reject(()=>Read(release.Replace("sha256:",""),version));
policy = new("example/test",456);
Reject(()=>Read(release,version));
Console.WriteLine("Update policy checks passed");
FrequencyTests.Run();
await ManifestTests.Run();

// In CI this test host is published as a disposable, running GHelper.exe.
// Read an actual release but never start it or touch hardware on the runner.
if (args is [var verification, var repository, var id] && verification is "--verify-release" or "--verify-manifest-release")
{
    if (!OperatingSystem.IsWindows() || !Path.GetFileName(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)).Equals("update-probe"))
        throw new InvalidOperationException("Run only in the isolated Windows probe");
    ReleasePolicy.Package candidate;
    byte[] download;
    if (verification=="--verify-manifest-release")
    {
        using var directHttp=ReleaseClient.NewHttpClient();
        var direct=new ReleaseClient(directHttp,new ReleasePolicy(repository,long.Parse(id)));
        candidate=await direct.Latest(new Version(0,291,0,0));
        string expected = Environment.GetEnvironmentVariable("RELEASE_VERSION") ?? "";
        // The latest redirect can briefly lag behind publication.
        for(int retry=0;retry<5 && expected.Length>0 && candidate.Version<new Version(expected+".0");retry++)
        {
            await Task.Delay(TimeSpan.FromSeconds(10));
            candidate=await direct.Latest(new Version(0,291,0,0));
        }
        if (expected.Length > 0 && candidate.Version != new Version(expected+".0"))
            throw new Exception("Latest manifest is not the release just published");
        download=await direct.Download(candidate);
    }
    else
    {
        using var client = new HttpClient { MaxResponseContentBufferSize = ReleasePolicy.MaxBytes };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("GHelper-SkriM");
        var api = "https://api.github.com/repos/" + repository;
        using var metadata = JsonDocument.Parse(await client.GetStringAsync(api));
        using var latest = JsonDocument.Parse(await client.GetStringAsync(api + "/releases/latest"));
        candidate = new ReleasePolicy(repository, long.Parse(id)).Select(metadata.RootElement, latest.RootElement, new Version(0,291,0,0));
        download = await client.GetByteArrayAsync(candidate.Url);
    }
    string exe = Environment.ProcessPath;
    byte[] before = File.ReadAllBytes(exe);
    PortableInstaller.CheckWritable();
    PortableInstaller.Install(candidate, download);
    if (!File.ReadAllBytes(exe).SequenceEqual(download) || !File.ReadAllBytes(exe + ".previous").SequenceEqual(before))
        throw new Exception("Unexpected executable or backup");
    Console.WriteLine($"Verified replacement and backup with live release {candidate.Version}");
}
