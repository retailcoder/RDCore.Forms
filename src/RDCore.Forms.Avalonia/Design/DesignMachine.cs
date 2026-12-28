using System.IO.Abstractions;

namespace RDCore.Forms.Avalonia.Design;

// The clock of a design form: no timer on it ever fires.
internal sealed class StoppedClock : TimeProvider, ITimer
{
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) => this;

    public bool Change(TimeSpan dueTime, TimeSpan period) => true;

    public void Dispose()
    {
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

// The file system a design form's file lists show: a root folder with nothing in it, and no drive. Nothing of the machine is read.
internal sealed class EmptyFileSystem : FileSystem
{
    public static readonly string Root = OperatingSystem.IsWindows() ? @"C:\" : "/";

    public EmptyFileSystem()
    {
        Directory = new NoDirectories(this);
        DriveInfo = new NoDrives(this);
    }

    public override IDirectory Directory { get; }

    public override IDriveInfoFactory DriveInfo { get; }

    private sealed class NoDirectories(IFileSystem fileSystem) : DirectoryWrapper(fileSystem)
    {
        public override string GetCurrentDirectory() => Root;

        public override bool Exists(string? path) => path == Root;

        public override IEnumerable<string> EnumerateDirectories(string path) => [];

        public override IEnumerable<string> EnumerateFiles(string path) => [];
    }

    private sealed class NoDrives(IFileSystem fileSystem) : IDriveInfoFactory
    {
        public IFileSystem FileSystem => fileSystem;

        public IDriveInfo[] GetDrives() => [];

        public IDriveInfo New(string driveName) => throw new DriveNotFoundException(driveName);

        public IDriveInfo? Wrap(DriveInfo? driveInfo) => null;
    }
}
