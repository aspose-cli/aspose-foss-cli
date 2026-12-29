using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>
/// Publication that never replaces the target. On Unix, .NET's own move checks that the target is
/// absent and then renames, so a file a concurrent invocation wrote in between would be lost.
/// - Windows: the system's move without replace is atomic already.
/// - Linux: renameat2 with RENAME_NOREPLACE, for a file and a directory.
/// - macOS: renamex_np with RENAME_EXCL, for a file and a directory.
/// - A file where that is missing (v9fs under WSL's /mnt, a macOS volume without RENAME_EXCL, any other Unix):
///   a hard link, which fails atomically when the target exists; the staged name goes away with the stage.
///   Where hard links are missing too, the file is not published.
/// - A directory where atomic no-replace rename is missing: mkdir takes the name, failing when it is taken,
///   and the stage is then renamed onto the empty directory this invocation just made. Invocations of the CLI
///   never overwrite each other this way, as long as no other process swaps the target in between; the
///   empty directory is visible for a moment, and stays when the process dies between the two steps.
/// </summary>
internal static class NoReplaceRename
{
    private const int AtFdCwd = -100;
    private const uint RenameNoReplace = 1;
    private const uint RenameExcl = 4;

    // The process's umask still applies, as to any directory it makes.
    private const uint AllPermissions = 0x1FF;

    private const int EPERM = 1;
    private const int EEXIST = 17;
    private const int EINVAL = 22;
    private const int DarwinEopnotsupp = 102;

    // Darwin and Linux define different errno numbers for ENOSYS and ENOTSUP (and Darwin distinguishes EOPNOTSUPP).
    private static int Enosys => OperatingSystem.IsMacOS() ? 78 : 38;
    private static bool IsUnsupported(int errno) => OperatingSystem.IsMacOS() ? errno is 45 or DarwinEopnotsupp : errno == 95;

    /// <summary>Throws an <see cref="IOException"/> when the target exists or the rename fails.</summary>
    public static void Move(string source, string target, bool directory)
    {
        if (OperatingSystem.IsWindows())
        {
            MoveOnWindows(source, target, directory);
            return;
        }

        if ((OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()) && Renamed(source, target))
        {
            return;
        }

        if (directory)
        {
            RenameOntoOwnDirectory(source, target);
            return;
        }

        Link(source, target);
    }

    private static void RenameOntoOwnDirectory(string source, string target)
    {
        if (mkdir(target, AllPermissions) != 0)
        {
            throw Failure(Marshal.GetLastPInvokeError(), target);
        }

        if (rename(source, target) != 0)
        {
            int errno = Marshal.GetLastPInvokeError();
            try
            {
                Directory.Delete(target);
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                // Best-effort cleanup of the empty placeholder; do not mask the rename error if a rival wrote into it.
            }

            throw Failure(errno, target);
        }
    }

    private static void MoveOnWindows(string source, string target, bool directory)
    {
        if (directory)
        {
            Directory.Move(source, target);
            return;
        }

        File.Move(source, target, overwrite: false);
    }

    // False when the kernel or the file system lacks the call.
    private static bool Renamed(string source, string target)
    {
        int result = OperatingSystem.IsMacOS()
            ? renamex_np(source, target, RenameExcl)
            : renameat2(AtFdCwd, source, AtFdCwd, target, RenameNoReplace);
        if (result == 0)
        {
            return true;
        }

        int errno = Marshal.GetLastPInvokeError();
        return errno == Enosys || errno == EINVAL || IsUnsupported(errno) ? false : throw Failure(errno, target);
    }

    private static void Link(string source, string target)
    {
        if (link(source, target) == 0)
        {
            return;
        }

        int errno = Marshal.GetLastPInvokeError();
        if (errno == EPERM || errno == Enosys || IsUnsupported(errno))
        {
            throw Unsupported($"This file system cannot publish {target} without possibly replacing a file written meanwhile; --overwrite allows the replacement.", target, errno);
        }

        throw Failure(errno, target);
    }

    private static CliError Unsupported(string message, string target, int errno) =>
        new(ErrorCode.OUTPUT_UNWRITABLE, message, new JsonObject { ["path"] = target, ["os"] = Marshal.GetPInvokeErrorMessage(errno) });

    private static IOException Failure(int errno, string target) =>
        new(errno == EEXIST ? $"'{target}' already exists." : Marshal.GetPInvokeErrorMessage(errno), errno);

    [DllImport("libc", SetLastError = true)]
    private static extern int renameat2(
        int olddirfd,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string oldpath,
        int newdirfd,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string newpath,
        uint flags);

    [DllImport("libc", SetLastError = true)]
    private static extern int renamex_np(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string oldpath,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string newpath,
        uint flags);

    [DllImport("libc", SetLastError = true)]
    private static extern int mkdir([MarshalAs(UnmanagedType.LPUTF8Str)] string path, uint mode);

    [DllImport("libc", SetLastError = true)]
    private static extern int rename(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string oldpath,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string newpath);

    [DllImport("libc", SetLastError = true)]
    private static extern int link(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string oldpath,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string newpath);
}
