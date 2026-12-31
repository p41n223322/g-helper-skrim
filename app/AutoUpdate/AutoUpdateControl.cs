using GHelper.Helpers;
using System.Reflection;

namespace GHelper.AutoUpdate;

public class AutoUpdateControl
{
    readonly SettingsForm settings;
    readonly System.Windows.Forms.Timer timer = new() { Interval = 45000 };
    readonly ReleasePolicy policy;
    readonly ReleaseClient releases;
    readonly Version current = Assembly.GetExecutingAssembly().GetName().Version;
    readonly string label;
    static readonly System.Net.Http.HttpClient client = ReleaseClient.NewHttpClient();
    readonly UpdateSchedule schedule = new();
    bool busy, ready;

    public AutoUpdateControl(SettingsForm form)
    {
        settings = form;
        var metadata = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>();
        string Get(string key) => metadata.FirstOrDefault(a => a.Key == key)?.Value ?? "";
        long.TryParse(Get("UpdateRepositoryId"), out var id);
        policy = new(Get("UpdateRepository"), id);
        releases = new(client,policy);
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
        if (!policy.Configured || busy || ready || (!manual && AppConfig.Is("skip_updates"))) return;
        long now=Environment.TickCount64;
        if(!schedule.Allowed(now,manual))
        {
            if(manual && !settings.IsDisposed)
                settings.SetVersionLabel(label+$" (wait {Math.Ceiling((schedule.NextManual-now)/1000d)}s)");
            return;
        }
        schedule.Started(now);
        busy = true;
        try
        {
            if (manual) settings.SetVersionLabel(label + " …");
            var package=await releases.Latest(current);
            if (package != null)
            {
                PortableInstaller.CheckWritable();
                var data=await releases.Download(package);
                await Task.Run(() => PortableInstaller.Install(package,data));
                ready = true;
                timer.Stop();
                Logger.WriteLine($"SkriM {package.Version} installed for next start");
            }
            schedule.Success(Environment.TickCount64);
            if (!settings.IsDisposed) settings.SetVersionLabel(ready ? $"{package.Version.ToString(3)} ↻" : label + (manual ? " ✓" : ""), ready);
        }
        catch (Exception ex)
        {
            var delay=(ex as UpdateRateException)?.Delay;
            schedule.Failed(Environment.TickCount64,delay);
            Logger.WriteLine("SkriM update failed: " + ex.Message+(delay.HasValue?$"; retry after {Math.Ceiling(delay.Value.TotalSeconds)} seconds":""));
            if (!settings.IsDisposed) settings.SetVersionLabel(label + " !");
        }
        finally { busy = false; }
    }
}
