using System.Diagnostics;

namespace GHelper.AutoUpdate;

internal static class UpdateRestart
{
    internal const string Switch = "--after-update";
    internal static Process Start(string executable)
    {
        var info = new ProcessStartInfo(executable) {
            UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(executable)!
        };
        info.ArgumentList.Add(Switch);
        info.ArgumentList.Add(Environment.ProcessId.ToString());
        return Process.Start(info) ?? throw new IOException("Could not start the updated application.");
    }

    internal static bool MayInitialize(string[] args, int timeout = 30000)
    {
        if (args.Length == 0 || args[0] != Switch) return true;
        if (args.Length != 2 || !int.TryParse(args[1],out int pid) || pid <= 0 || pid == Environment.ProcessId) return false;
        try
        {
            using var old = Process.GetProcessById(pid);
            return old.WaitForExit(timeout);
        }
        catch (ArgumentException) { return true; } // Already exited
        catch (InvalidOperationException) { return true; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }
}
