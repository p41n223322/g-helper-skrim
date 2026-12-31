using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace GHelper.Mode.Frequency;

    internal static class FrequencyPower
    {
        internal static readonly Guid OriginalPlan = new("381b4222-f694-41f0-9685-ff5bb260df2e");
        public static readonly string[] Names = { "PROCFREQMAX", "PROCFREQMAX1", "PROCFREQMAX2" };
        private static readonly Guid Processor = new Guid("54533251-82be-4824-96c1-47b60b740d00");
        private static readonly Guid[] Settings = {
            new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e100"),
            new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e101"),
            new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e102")
        };

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid subgroup, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")]
        private static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid subgroup, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr active);
        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr pointer);

        private static void EnsureSuccess(uint code, string operation)
        {
            if (code != 0) throw new Win32Exception((int)code, operation + ": " + new Win32Exception((int)code).Message);
        }
        public static Guid GetActive()
        {
            IntPtr pointer = IntPtr.Zero;
            try
            {
                EnsureSuccess(PowerGetActiveScheme(IntPtr.Zero, out pointer), "Active plan");
                if (pointer == IntPtr.Zero) throw new InvalidOperationException("Unknown power plan.");
                return (Guid)Marshal.PtrToStructure(pointer, typeof(Guid));
            }
            finally { if (pointer != IntPtr.Zero) LocalFree(pointer); }
        }
        public static uint Read(Guid scheme, int index, FrequencySource source)
        {
            Guid subgroup = Processor, setting = Settings[index];
            uint value, code;
            if (source == FrequencySource.AC) code = PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, out value);
            else code = PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, out value);
            EnsureSuccess(code, Names[index] + " (" + source + ")");
            return value;
        }

        // Match the manually verified procedure on the ORIGINAL plan.
        // Never set the cloned plans or the global power-mode overlay.
        private static void RunPowerCfg(string args)
        {
            string path = Path.Combine(Environment.SystemDirectory, "powercfg.exe");
            ProcessStartInfo psi = new ProcessStartInfo(path, args) {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (Process proc = Process.Start(psi))
            {
                var outputTask = proc.StandardOutput.ReadToEndAsync();
                var errorTask = proc.StandardError.ReadToEndAsync();
                if (!proc.WaitForExit(5000)) { proc.Kill(); throw new TimeoutException("powercfg timed out"); }
                string output = outputTask.GetAwaiter().GetResult();
                string errors = errorTask.GetAwaiter().GetResult();
                if (proc.ExitCode != 0) throw new InvalidOperationException("powercfg " + args + "\n" + output + errors);
            }
        }
        private static void Write(int index, FrequencySource source, uint value)
        {
            string verb = source == FrequencySource.AC ? "/setacvalueindex" : "/setdcvalueindex";
            RunPowerCfg(verb + " " + OriginalPlan.ToString() + " SUB_PROCESSOR " + Names[index] + " " + value.ToString(CultureInfo.InvariantCulture));
        }

        private sealed class Entry
        {
            public int Index;
            public FrequencySource Source;
            public uint Before;
            public uint Target;
        }

        // Presets are always rewritten (even unchanged values) when applying
        // a profile. That mirrors the explicit powercfg workaround.
        // Profile changes abort the transaction; rollback is best-effort.
        public static string Apply(int profile, FrequencyPresets store, FrequencySource? oneSource, Func<bool> stable)
        {
            GuardActive(profile, stable);
            List<Entry> all = new List<Entry>();
            foreach (FrequencySource source in new FrequencySource[] { FrequencySource.AC, FrequencySource.DC })
            {
                if (oneSource.HasValue && oneSource.Value != source) continue;
                var preset = store.Get(profile, source);
                if (!preset.HasValue) continue;
                for (int i = 0; i < 3; ++i)
                    all.Add(new Entry { Source = source, Index = i, Target = preset.Value.At(i),
                        Before = Read(OriginalPlan, i, source) });
            }
            if (all.Count == 0) return null;
            List<Entry> written = new List<Entry>();
            try
            {
                foreach (Entry entry in all)
                {
                    GuardActive(profile, stable);
                    Write(entry.Index, entry.Source, entry.Target);
                    written.Add(entry);
                }
                GuardActive(profile, stable);
                RunPowerCfg("/setactive " + OriginalPlan.ToString());
            }
            catch (Exception ex)
            {
                bool full = true;
                for (int i = written.Count - 1; i >= 0; --i)
                {
                    Entry entry = written[i];
                    try
                    {
                        uint current = Read(OriginalPlan, entry.Index, entry.Source);
                        if (current == entry.Target) Write(entry.Index, entry.Source, entry.Before);
                        else if (current != entry.Before) full = false;
                        if (Read(OriginalPlan, entry.Index, entry.Source) != entry.Before) full = false;
                    }
                    catch { full = false; }
                }
                try
                {
                    if (GetActive() == OriginalPlan && Modes.GetCurrent() == profile && stable())
                        RunPowerCfg("/setactive " + OriginalPlan.ToString());
                }
                catch { full = false; }
                foreach (Entry entry in written)
                {
                    try { if (Read(OriginalPlan, entry.Index, entry.Source) != entry.Before) full = false; }
                    catch { full = false; }
                }
                throw new InvalidOperationException(ex.Message + (full ? "\nWrite interrupted; previous stored values restored."
                    : "\nCould not verify complete rollback."));
            }

            // Stored values are verified, not the physical core clock.
            List<string> mismatches = new List<string>();
            foreach (Entry entry in all)
            {
                try
                {
                    if (Read(OriginalPlan, entry.Index, entry.Source) != entry.Target)
                        mismatches.Add(entry.Source + " " + Names[entry.Index]);
                }
                catch { mismatches.Add(entry.Source + " " + Names[entry.Index]); }
            }
            if (GetActive() != OriginalPlan || Modes.GetCurrent() != profile || !stable())
                mismatches.Add("profile changed during write");
            return mismatches.Count == 0 ? null : string.Join(", ", mismatches.ToArray());
        }

        private static void GuardActive(int profile, Func<bool> stable)
        {
            if (profile < 0 || Modes.GetCurrent() != profile || !stable())
                throw new InvalidOperationException("Profile changed or is not stable.");
            if (GetActive() != OriginalPlan)
                throw new InvalidOperationException("Expected the original Windows Balanced plan.");
        }
    }
