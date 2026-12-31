using System.Diagnostics;

namespace GHelper.AutoUpdate;

internal static class PortableInstaller
{
    internal static void Install(ReleasePolicy.Package package, byte[] data)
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
