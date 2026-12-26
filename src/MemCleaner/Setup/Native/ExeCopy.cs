using System.Diagnostics;
using System.IO;

namespace MemCleaner.Setup.Native;

internal sealed class ExeCopy : IExeCopy, IDisposable
{
    private const string LibraryExtension = ".dll";
    private const string TemporaryExtension = ".tmp";

    private FileStream? _locked;

    public void Dispose()
    {
        _locked?.Dispose();
    }

    public bool Exists(string exe)
    {
        return File.Exists(exe);
    }

    public Version VersionOf(string exe)
    {
        var info = FileVersionInfo.GetVersionInfo(exe);
        return new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart);
    }

    public bool WorksAlone(string exe)
    {
        return !File.Exists(Path.ChangeExtension(exe, LibraryExtension));
    }

    public void Lock(string exe)
    {
        _locked = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    public void Copy(string to)
    {
        if (_locked is not { } source)
            throw new InvalidOperationException($"{App.Name}.exe could not be locked when it started.");

        if (Path.GetDirectoryName(to) is { } folder)
            Directory.CreateDirectory(folder);

        var temporary = to + TemporaryExtension;
        File.Delete(temporary);
        try
        {
            using (var target = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                source.Position = 0;
                source.CopyTo(target);
            }

            if (File.Exists(to))
                File.SetAttributes(to, FileAttributes.Normal);

            File.Move(temporary, to, true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
