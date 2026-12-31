using System.Globalization;
using System.Text.Json;

namespace GHelper.Mode.Frequency;

internal enum FrequencySource { AC, DC }
internal readonly record struct FrequencyLimits(uint Max, uint Max1, uint Max2)
{
    internal static bool Valid(uint value) => value == 0 || value is >= 100 and <= 64000;
    internal bool IsValid => Valid(Max) && Valid(Max1) && Valid(Max2);
    internal uint At(int index) => index switch { 0 => Max, 1 => Max1, 2 => Max2, _ => throw new ArgumentOutOfRangeException() };
    internal string Display => $"{Max} / {Max1} / {Max2}";
    internal static FrequencyLimits Parse(string text)
    {
        var parts = text.Split(',');
        if (parts.Length != 3) throw new FormatException("Expected 3 limits");
        var v = parts.Select(s => uint.Parse(s.Trim(), NumberStyles.None, CultureInfo.InvariantCulture)).ToArray();
        var result = new FrequencyLimits(v[0], v[1], v[2]);
        if (!result.IsValid) throw new FormatException("Limit must be 0 or 100–64000 MHz");
        return result;
    }
}

internal sealed class FrequencyPresets
{
    internal static readonly (int Id, string Name)[] Profiles = [(2, "Silent"), (0, "Balanced"), (1, "Turbo")];
    internal static string Key(int mode, FrequencySource source) => $"{mode}.{source}";
    readonly string path;
    readonly object gate = new();
    Dictionary<string, FrequencyLimits> values = new();
    internal string Error { get; private set; }
    internal FrequencyPresets(string path)
    {
        this.path = path;
        if (!File.Exists(path)) return;
        try
        {
            values = JsonSerializer.Deserialize<Dictionary<string, FrequencyLimits>>(File.ReadAllText(path)) ?? throw new FormatException("Empty JSON");
            if (values.Any(p => !Profiles.Any(m => Enum.GetValues<FrequencySource>().Any(s => p.Key == Key(m.Id,s))) || !p.Value.IsValid))
                throw new FormatException("Invalid stored limits");
        }
        catch (Exception ex) { values.Clear(); Error = ex.Message; }
    }

    internal FrequencyLimits? Get(int mode, FrequencySource source)
    {
        lock (gate) return values.TryGetValue(Key(mode,source),out var value) ? value : null;
    }
    internal bool HasAny { get { lock (gate) return values.Count > 0; } }
    internal void Save(int mode, FrequencySource source, FrequencyLimits limits)
    {
        if (!Profiles.Any(p => p.Id == mode) || !limits.IsValid || !Enum.IsDefined(source))
            throw new ArgumentException("Invalid preset");
        lock (gate) { var next = new Dictionary<string, FrequencyLimits>(values) { [Key(mode,source)] = limits }; SaveAll(next); }
    }

    internal void Reset(FrequencySource source)
    {
        lock (gate)
        {
            var next = new Dictionary<string, FrequencyLimits>(values);
            foreach (var m in Profiles) next[Key(m.Id,source)] = new(0,0,0);
            SaveAll(next);
        }
    }

    internal static Dictionary<string, FrequencyLimits> ParseLegacy(string contents)
    {
        var entries = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in contents.Split('\n'))
        {
            var line = row.Trim().TrimStart('\ufeff').Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var pair = line.Split('=',2);
            if (pair.Length != 2) throw new FormatException("Invalid legacy preset row");
            entries.Add(pair[0].Trim(),pair[1].Trim());
        }
        var result = new Dictionary<string,FrequencyLimits>();
        foreach (var m in Profiles)
            foreach (var source in Enum.GetValues<FrequencySource>())
                result.Add(Key(m.Id,source), FrequencyLimits.Parse(entries[$"{m.Name}.{source}"]));
        return result;
    }

    internal bool CanImport(string legacyPath)
    {
        lock (gate)
            return Error == null && values.Count < Profiles.Length * Enum.GetValues<FrequencySource>().Length
                && File.Exists(legacyPath);
    }

    internal void Import(string path)
    {
        var incoming = ParseLegacy(File.ReadAllText(path));
        lock (gate)
        {
            // A saved zero is an explicit unlimited preset, not a missing value.
            var next = new Dictionary<string,FrequencyLimits>(values);
            foreach (var pair in incoming) next.TryAdd(pair.Key, pair.Value);
            if (next.Count != values.Count) SaveAll(next);
        }
    }
    void SaveAll(Dictionary<string,FrequencyLimits> next)
    {
        if (Error != null) throw new InvalidOperationException("Stored presets unreadable: " + Error);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp,JsonSerializer.Serialize(next,new JsonSerializerOptions{WriteIndented=true}));
            if (File.Exists(path)) File.Replace(temp,path,path+".bak"); else File.Move(temp,path);
            values = next;
        }
        finally { File.Delete(temp); }
    }
}
