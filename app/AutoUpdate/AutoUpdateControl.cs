using GHelper.Helpers;
using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace GHelper.AutoUpdate;

public class AutoUpdateControl
{
    readonly SettingsForm settings;
    readonly System.Windows.Forms.Timer timer = new() { Interval = 45000 };
    readonly ReleasePolicy policy;
    readonly Version current = Assembly.GetExecutingAssembly().GetName().Version;
    readonly string label;
    static readonly HttpClient client = new() { MaxResponseContentBufferSize = ReleasePolicy.MaxBytes,
        Timeout = TimeSpan.FromMinutes(2), DefaultRequestHeaders = { { "User-Agent", "GHelper-SkriM" } } };
    long nextCheck;
    bool busy, ready;

    public AutoUpdateControl(SettingsForm form)
    {
        settings = form;
        var metadata = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>();
        string Get(string key) => metadata.FirstOrDefault(a => a.Key == key)?.Value ?? "";
        long.TryParse(Get("UpdateRepositoryId"), out var id);
        policy = new(Get("UpdateRepository"), id);
        label = "SkriM " + current.ToString(3);
        settings.SetVersionLabel(label + (policy.Configured ? "" : " (local)"));
        timer.Tick += (_, _) => CheckForUpdates();
        settings.Disposed += (_, _) => timer.Dispose();
        if (policy.Configured) timer.Start();
    }

    public void CheckForUpdates() => Check(false);
    public void Update() => Check(true);

    async void Check(bool manual)
    {
        if (!policy.Configured || busy || ready || (!manual && (AppConfig.Is("skip_updates") ||
            Environment.TickCount64 < nextCheck))) return;
        busy = true;
        try
        {
            if (manual) settings.SetVersionLabel(label + " …");
            string api = $"https://api.github.com/repos/{policy.Repository}";
            using var repo = JsonDocument.Parse(await client.GetStringAsync(api));
            using var latest = JsonDocument.Parse(await client.GetStringAsync(api + "/releases/latest"));
            var package = policy.Select(repo.RootElement, latest.RootElement, current);
            if (package != null)
            {
                var data = await client.GetByteArrayAsync(package.Url);
                await Task.Run(() => Install(package, data));
                ready = true;
                timer.Stop();
                Logger.WriteLine($"SkriM {package.Version} installed for next start");
            }
            nextCheck = Environment.TickCount64 + 43200000;
            if (!settings.IsDisposed) settings.SetVersionLabel(ready ? $"{package.Version.ToString(3)} ↻" : label + (manual ? " ✓" : ""), ready);
        }
        catch (Exception ex)
        {
            nextCheck = Environment.TickCount64 + 3600000;
            Logger.WriteLine("SkriM update failed: " + ex.Message);
            if (!settings.IsDisposed) settings.SetVersionLabel(label + " !");
        }
        finally { busy = false; }
    }

    static void Install(ReleasePolicy.Package package, byte[] data)
    {
        package.Verify(data);
        string exe = Environment.ProcessPath;
        if (!string.Equals(Path.GetFileName(exe), "GHelper.exe", StringComparison.OrdinalIgnoreCase)
            || File.Exists(Path.ChangeExtension(exe, ".dll")))
            throw new InvalidOperationException("Requires portable GHelper.exe");
        string temp = exe + "." + Guid.NewGuid().ToString("N") + ".tmp";
        string backup = exe + ".previous";
        using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            output.Write(data);
            output.Flush(true);
        }
        try
        {
            using var guard = new FileStream(temp, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            var info = FileVersionInfo.GetVersionInfo(temp);
            if (new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart) != package.Version)
                throw new InvalidDataException("Unexpected executable version");
            // Windows permits a running image to be renamed. Keep the existing process alive.
            File.Move(exe, backup, true);
            try { File.Move(temp, exe); }
            catch { File.Move(backup, exe); throw; }
        }
        finally { File.Delete(temp); }
    }
}
