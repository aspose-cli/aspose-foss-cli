using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace Aspose.Foss.Cli.TestKit;

/// <summary>A file that notices being opened by anyone, this process included, without keeping the opener waiting.</summary>
internal abstract class FileCanary(string path) : IDisposable
{
    public string Path { get; } = path;

    /// <summary>Whether it was opened since it was planted.</summary>
    public abstract bool Opened { get; }

    /// <summary>An ordinary file at this path: an oplock watches it on Windows, inotify on Linux, access time on macOS.</summary>
    public static FileCanary At(string path)
    {
        File.WriteAllText(path, "canary");
        if (OperatingSystem.IsWindows())
        {
            return new OplockCanary(path);
        }

        return OperatingSystem.IsMacOS() ? new AccessTimeCanary(path) : new InotifyCanary(path);
    }

    /// <summary>A named pipe reached through the loopback SMB server, which stands for a file on another machine.</summary>
    [SupportedOSPlatform("windows")]
    public static FileCanary Unc() => new PipeCanary();

    public abstract void Dispose();
}

/// <summary>
/// Holds a read-write oplock, which the system breaks when another handle opens the file for its data.
/// The break is a kernel event, so it is seen the moment the open happens; closing the handle on the
/// break acknowledges it, and the opener goes on.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class OplockCanary : FileCanary
{
    private const uint RequestOplock = 0x00090240;
    private const uint ReadWriteCaching = 0x1 | 0x4;
    private const int Pending = 997;
    private static readonly int OverlappedSize = Marshal.SizeOf<NativeOverlapped>();
    private const int OutputSize = 24;

    private readonly ManualResetEvent broken = new(false);
    private readonly SafeFileHandle handle;
    private readonly IntPtr memory;
    private readonly RegisteredWaitHandle acknowledge;
    private bool disposed;

    public OplockCanary(string path)
        : base(path)
    {
        handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, FileOptions.Asynchronous);
        memory = Marshal.AllocHGlobal(OverlappedSize + OutputSize);
        // The low bit keeps the completion off any completion port the runtime may bind the handle to.
        Marshal.StructureToPtr(new NativeOverlapped { EventHandle = broken.SafeWaitHandle.DangerousGetHandle() | 1 }, memory, false);
        Marshal.Copy(new byte[] { 1, 0, OutputSize, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, 0, memory + OverlappedSize, OutputSize);
        byte[] input = [1, 0, 12, 0, (byte)ReadWriteCaching, 0, 0, 0, 1, 0, 0, 0];
        if (DeviceIoControl(handle, RequestOplock, input, input.Length, memory + OverlappedSize, OutputSize, IntPtr.Zero, memory) || Marshal.GetLastWin32Error() != Pending)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"no oplock on {path}");
        }

        acknowledge = ThreadPool.RegisterWaitForSingleObject(broken, (_, _) => handle.Dispose(), null, Timeout.Infinite, executeOnlyOnce: true);
    }

    public override bool Opened => !disposed && broken.WaitOne(0);

    public override void Dispose()
    {
        disposed = true;
        handle.Dispose();
        // Closing the handle completes the request; only then may its memory go.
        broken.WaitOne();
        acknowledge.Unregister(null);
        Marshal.FreeHGlobal(memory);
        broken.Dispose();
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize, IntPtr output, int outputSize, IntPtr returned, IntPtr overlapped);
}

/// <summary>A pipe server listening for one client; on its connection it closes, so the client's reads fail instead of waiting.</summary>
[SupportedOSPlatform("windows")]
internal sealed class PipeCanary : FileCanary
{
    // A connection completes on a pool thread a moment after the client's open returns.
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(200);

    private readonly NamedPipeServerStream server;
    private readonly Task connection;
    private bool disposed;

    public PipeCanary()
        : this("aspose-foss-canary-" + Guid.NewGuid().ToString("N"))
    {
    }

    private PipeCanary(string name)
        : base($@"\\127.0.0.1\pipe\{name}")
    {
        server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        connection = server.WaitForConnectionAsync().ContinueWith(_ => server.Dispose(), TaskScheduler.Default);
    }

    public override bool Opened => !disposed && connection.Wait(Settle);

    public override void Dispose()
    {
        disposed = true;
        server.Dispose();
    }
}

/// <summary>
/// An inotify watch for opens of the file. The kernel queues the event at the open, so a read of the
/// queue sees it; nobody is held up.
/// </summary>
internal sealed class InotifyCanary : FileCanary
{
    private const int NonBlocking = 0x800;
    private const int CloseOnExec = 0x80000;
    private const uint InOpen = 0x20;

    private readonly int queue;
    private bool opened;

    public InotifyCanary(string path)
        : base(path)
    {
        queue = inotify_init1(NonBlocking | CloseOnExec);
        if (queue < 0 || inotify_add_watch(queue, path, InOpen) < 0)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"no inotify watch on {path}");
        }
    }

    public override bool Opened => opened |= read(queue, new byte[4096], 4096) > 0;

    public override void Dispose() => close(queue);

    [DllImport("libc", SetLastError = true)]
    private static extern int inotify_init1(int flags);

    [DllImport("libc", SetLastError = true)]
    private static extern int inotify_add_watch(int queue, string path, uint mask);

    [DllImport("libc", SetLastError = true)]
    private static extern nint read(int file, byte[] buffer, nint count);

    [DllImport("libc")]
    private static extern int close(int file);
}

/// <summary>
/// Watches a file on macOS, which has no unprivileged kernel event for open. Setting atime before mtime
/// makes APFS relatime advance atime on the first read while leaving stat calls untouched.
/// </summary>
internal sealed class AccessTimeCanary : FileCanary
{
    private readonly DateTime planted;

    public AccessTimeCanary(string path)
        : base(path)
    {
        File.SetLastAccessTimeUtc(path, DateTime.UtcNow.AddHours(-1));
        planted = File.GetLastAccessTimeUtc(path);
    }

    public override bool Opened => File.GetLastAccessTimeUtc(Path) > planted;

    public override void Dispose()
    {
    }
}
