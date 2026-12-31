using System.Diagnostics;
using System.Threading;

namespace GHelper.Mode.Frequency;

internal static class FrequencyMonitor
{
    static string DirectoryPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"GHelper");
    internal static readonly string LegacyFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"SkriM","PowerProfileManager","presets.ini");
    internal static readonly FrequencyPresets Presets = new(Path.Combine(DirectoryPath,"frequency-limits.json"));
    static System.Threading.Timer? timer;
    static readonly Stopwatch uptime = Stopwatch.StartNew();
    static readonly LimitGuard guard = new();
    static int revision, running, corrections;
    static volatile bool stopped;
    static string context = "";
    static double lastTick = -1, retryAt, logAt;
    static int stable;
    static bool initial;
    static string priorStatus = "";
    internal static string Status { get { return Volatile.Read(ref status); } }
    static string status = "No preset configured";

    internal static void Start()
    {
        if (timer != null) return;
        stopped = false;
        timer = new System.Threading.Timer(_ => Tick(),null,1000,1000);
    }
    internal static void Stop() { stopped = true; timer?.Dispose(); timer = null; }
    internal static void Changed() => Interlocked.Increment(ref revision);
    internal static bool LegacyRunning()
    {
        var list = Process.GetProcessesByName("PowerProfileManager");
        try { return list.Length != 0; }
        finally { foreach(var p in list) p.Dispose(); }
    }

    static void SetStatus(string message, bool log = false)
    {
        Volatile.Write(ref status,message);
        var now = uptime.Elapsed.TotalSeconds;
        if(log || (Presets.HasAny && (message != priorStatus && now - logAt >= 15)))
        {
            Logger.WriteLine("CPU frequency: " + message);
            priorStatus = message;
            logAt = now;
        }
    }

    static void Tick()
    {
        if (stopped || Interlocked.Exchange(ref running,1) != 0) return;
        try { Observe(); }
        catch (Exception ex)
        {
            var now = uptime.Elapsed.TotalSeconds;
            // Do not retry failed powercfg writes in a tight loop.
            retryAt = Math.Max(retryAt,now+60);
            SetStatus("Error: " + ex.Message,now-logAt>=15);
        }
        finally { Volatile.Write(ref running,0); }
    }

    static void Observe()
    {
        if (Presets.Error != null) { SetStatus("Preset error: "+Presets.Error); return; }
        if (!Presets.HasAny) { SetStatus("Import or save your limits to enable monitoring."); return; }

        var now = uptime.Elapsed.TotalSeconds;
        int mode = Modes.GetCurrent();
        var line = SystemInformation.PowerStatus.PowerLineStatus;
        Guid plan = FrequencyPower.GetActive();
        int epoch = Volatile.Read(ref revision);
        bool original = plan == FrequencyPower.OriginalPlan;
        bool legacy = LegacyRunning();
        bool transitioning = ModeControl.FrequencyModePending;
        var signature = $"{mode}/{line}/{plan}/{epoch}/{legacy}/{transitioning}";
        if (signature != context || (lastTick>=0 && now-lastTick>10))
        {
            context=signature; stable=0; initial=true; retryAt=0; guard.Reset();
        }
        lastTick=now;
        if (legacy) { SetStatus("Paused: exit Power Profile Manager first."); return; }
        if (!original) { SetStatus("Paused: use the original Windows Balanced plan."); return; }
        if (line == PowerLineStatus.Unknown || transitioning) { SetStatus("Waiting for profile / power source."); return; }
        var source = line == PowerLineStatus.Online ? FrequencySource.AC : FrequencySource.DC;
        var target = Presets.Get(mode,source);
        if (!target.HasValue && !Presets.Get(mode,source==FrequencySource.AC?FrequencySource.DC:FrequencySource.AC).HasValue)
        {
            SetStatus("No limits saved for active profile."); return;
        }
        if (++stable < 3) { SetStatus("Waiting for profile to settle."); return; }
        if (now < retryAt) return;
        bool Stable() => !stopped && Modes.GetCurrent()==mode && SystemInformation.PowerStatus.PowerLineStatus==line &&
            !ModeControl.FrequencyModePending && Volatile.Read(ref revision)==epoch && !LegacyRunning();

        string why = initial ? "PROFILE" : null;
        ClockSample sample = ClockSample.Read();
        FrequencyLimits live = default;
        if (target.HasValue)
        {
            live = Read(plan,source);
            why ??= guard.Check(now,live!=target.Value,target.Value.Max,target.Value.Max1,sample);
        }
        string sensor = guard.Stale || sample.Count==0 ? (guard.Stale?"HWiNFO stale":sample.Note) : sample.Note;
        string details = $"{Modes.GetCurrentName()} {source} | {sensor} | {(target.HasValue ? guard.State : "Unmanaged source")} | fixes {corrections}";
        if (why == null) { SetStatus(details); return; }
        if (!Stable()) return;
        SetStatus($"Applying {why}: {details}",true);
        try
        {
            string mismatch = FrequencyPower.Apply(mode,Presets,initial?null:source,Stable);
            if (mismatch != null) throw new InvalidOperationException("Read-back mismatch: "+mismatch);
            if (!initial) corrections++;
            guard.Written(uptime.Elapsed.TotalSeconds,!initial);
            initial=false;
            SetStatus($"Applied and verified | {details}",true);
        }
        catch (Exception ex)
        {
            retryAt=uptime.Elapsed.TotalSeconds+60;
            initial=true;
            SetStatus("Apply failed (retry in 60s): " + ex.Message,true);
        }
    }
    internal static FrequencyLimits Read(Guid scheme, FrequencySource source) => new(
        FrequencyPower.Read(scheme,0,source),FrequencyPower.Read(scheme,1,source),FrequencyPower.Read(scheme,2,source));
}
