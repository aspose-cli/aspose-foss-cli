using System.Runtime.InteropServices;

namespace Aspose.Foss.Cli.Host;

/// <summary>
/// One rename that never replaces the target. On Unix, .NET's own move checks that the target is absent
/// and then renames, so a target created in between is replaced (an empty directory always is). Linux
/// offers the atomic form, renameat2 with RENAME_NOREPLACE; Windows' move without replace is atomic already.
/// </summary>
internal static class NoReplaceRename
{
    private const int AtFdCwd = -100;
    private const uint RenameNoReplace = 1;

    private const int EEXIST = 17;
    private const int EINVAL = 22;
    private const int ENOSYS = 38;
    private const int ENOTSUP = 95;

    /// <summary>Throws an <see cref="IOException"/> when the target exists or the rename fails.</summary>
    public static void Move(string source, string target, bool directory)
    {
        if (OperatingSystem.IsLinux() && RenamedAtomically(source, target))
        {
            return;
        }

        if (directory)
        {
            Directory.Move(source, target);
            return;
        }

        File.Move(source, target, overwrite: false);
    }

    // False when the kernel or the file system lacks the call: the documented fallback to .NET's move.
    private static bool RenamedAtomically(string source, string target)
    {
        if (renameat2(AtFdCwd, source, AtFdCwd, target, RenameNoReplace) == 0)
        {
            return true;
        }

        int errno = Marshal.GetLastPInvokeError();
        if (errno is ENOSYS or EINVAL or ENOTSUP)
        {
            return false;
        }

        string message = errno == EEXIST ? $"'{target}' already exists." : Marshal.GetPInvokeErrorMessage(errno);
        throw new IOException(message, errno);
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int renameat2(
        int olddirfd,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string oldpath,
        int newdirfd,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string newpath,
        uint flags);
}
