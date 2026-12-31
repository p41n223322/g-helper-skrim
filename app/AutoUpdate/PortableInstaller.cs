using System.Diagnostics;

namespace GHelper.AutoUpdate;

internal static class PortableInstaller
{
    static string PortableExe()
    {
        string exe = Environment.ProcessPath;
        if (!string.Equals(Path.GetFileName(exe), "GHelper.exe", StringComparison.OrdinalIgnoreCase)
            || File.Exists(Path.ChangeExtension(exe, ".dll")))
            throw new InvalidOperationException("Requires portable GHelper.exe");
        return exe;
    }

    internal static void CheckWritable()
    {
        string path=PortableExe()+"."+Guid.NewGuid().ToString("N")+".probe";
        try
        {
            using var probe=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose);
        }
        catch(UnauthorizedAccessException ex)
        {
            throw new IOException("Cannot create update files in the GHelper folder. Move GHelper.exe into a dedicated writable folder.",ex);
        }
    }

    internal static void Install(ReleasePolicy.Package package, byte[] data)
    {
        package.Verify(data);
        string exe=PortableExe();
        string temp = exe + "." + Guid.NewGuid().ToString("N") + ".tmp";
        string backup = exe + ".previous";
        bool created=false;
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created=true;
                output.Write(data);
                output.Flush(true);
            }
            using var guard = new FileStream(temp, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            var info = FileVersionInfo.GetVersionInfo(temp);
            if (new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart) != package.Version)
                throw new InvalidDataException("Unexpected executable version");
            // Windows permits a running image to be renamed. Keep the existing process alive.
            File.Move(exe, backup, true);
            try { File.Move(temp, exe); }
            catch { File.Move(backup, exe); throw; }
        }
        finally { if (created) File.Delete(temp); }
    }
}
