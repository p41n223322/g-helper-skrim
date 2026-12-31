namespace GHelper.Mode.Frequency;

// The editor is intentionally independent of live hardware so its layout and
// source/profile switching can be exercised on a disposable Windows runner.
internal interface IFrequencyPanelBackend
{
    int CurrentMode { get; }
    string CurrentName { get; }
    string CurrentSource { get; }
    string Status { get; }
    bool CanEdit { get; }
    bool CanImport { get; }
    FrequencyLimits? Get(int mode, FrequencySource source);
    FrequencyLimits ReadWindows(FrequencySource source);
    void Save(int mode, FrequencySource source, FrequencyLimits limits);
    void Reset(FrequencySource source);
    void Import();
}

internal sealed class FrequencyPanelBackend : IFrequencyPanelBackend
{
    public int CurrentMode => Modes.GetCurrent();
    public string CurrentName => Modes.GetCurrentName();
    public string CurrentSource => SystemInformation.PowerStatus.PowerLineStatus switch
    {
        PowerLineStatus.Online => "AC",
        PowerLineStatus.Offline => "DC",
        _ => "?"
    };
    public string Status => FrequencyMonitor.Status;
    public bool CanEdit => FrequencyMonitor.Presets.Error == null;
    public bool CanImport => FrequencyMonitor.Presets.CanImport(FrequencyMonitor.LegacyFile);
    public FrequencyLimits? Get(int mode, FrequencySource source) => FrequencyMonitor.Presets.Get(mode,source);
    public FrequencyLimits ReadWindows(FrequencySource source) => FrequencyMonitor.Read(FrequencyPower.GetActive(),source);
    static void CheckLegacy()
    {
        if (FrequencyMonitor.LegacyRunning()) throw new InvalidOperationException("Exit the old Power Profile Manager first.");
    }
    public void Save(int mode, FrequencySource source, FrequencyLimits limits)
    {
        CheckLegacy();
        FrequencyMonitor.Presets.Save(mode,source,limits);
        if(mode==CurrentMode)FrequencyMonitor.Changed();
    }
    public void Reset(FrequencySource source)
    {
        CheckLegacy();
        FrequencyMonitor.Presets.Reset(source);
        FrequencyMonitor.Changed();
    }
    public void Import()
    {
        CheckLegacy();
        FrequencyMonitor.Presets.Import(FrequencyMonitor.LegacyFile);
        FrequencyMonitor.Changed();
    }
}
