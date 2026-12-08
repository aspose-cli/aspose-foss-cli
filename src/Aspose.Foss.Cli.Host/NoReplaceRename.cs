using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>
/// Publication that never replaces the target. On Unix, .NET's own move checks that the target is
/// absent and then renames, so a file a concurrent invocation wrote in between would be lost.
/// - Windows: the system's move without replace is atomic already.
/// - Linux: renameat2 with RENAME_NOREPLACE, for a file and a directory.
/// - A file where that is missing (v9fs under WSL's /mnt, any other Unix): a hard link, which fails
///   atomically when the target exists; the staged name goes away with the stage. Where hard links are
///   missing too, the file is not published: this file system cannot publish without replacing.
/// - A directory where renameat2 is missing: the system's rename. It never replaces a non-empty
///   directory that appeared meanwhile; an empty one it does replace, which loses nothing.
/// </summary>
internal static class NoReplaceRename
{
    private const int AtFdCwd = -100;
    private const uint RenameNoReplace = 1;

    private const int EPERM = 1;
    private const int EEXIST = 17;
    private const int EINVAL = 22;
    private const int ENOSYS = 38;
    private const int ENOTSUP = 95;

    /// <summary>Throws an <see cref="IOException"/> when the target exists or the rename fails.</summary>
    public static void Move(string source, string target, bool directory)
    {
        if (OperatingSystem.IsLinux() && Renamed(source, target))
        {
            return;
        }

        if (directory)
        {
            Directory.Move(source, target);
            return;
        }

        if (OperatingSystem.IsWindows())
        {
            File.Move(source, target, overwrite: false);
            return;
        }

        Link(source, target);
    }

    // False when the kernel or the file system lacks the call.
    private static bool Renamed(string source, string target)
    {
        if (renameat2(AtFdCwd, source, AtFdCwd, target, RenameNoReplace) == 0)
        {
            return true;
        }

        int errno = Marshal.GetLastPInvokeError();
        return errno is ENOSYS or EINVAL or ENOTSUP ? false : throw Failure(errno, target);
    }

    private static void Link(string source, string target)
    {
        if (link(source, target) == 0)
        {
            return;
        }

        int errno = Marshal.GetLastPInvokeError();
        if (errno is EPERM or ENOSYS or ENOTSUP)
        {
            throw new CliError(ErrorCode.OUTPUT_UNWRITABLE,
                $"This file system cannot publish {target} without possibly replacing a file written meanwhile; --overwrite allows the replacement.",
                new JsonObject { ["path"] = target, ["os"] = Marshal.GetPInvokeErrorMessage(errno) });
        }

        throw Failure(errno, target);
    }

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
    private static extern int link(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string oldpath,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string newpath);
}
