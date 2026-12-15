using System.Runtime.InteropServices;
using System.Security.Principal;

namespace PatchPal.Core.Upgrading;

/// <summary>
/// Whether Patch Pal runs as the person signed in to this Windows session. After an over-the-shoulder
/// UAC prompt (a standard user types an admin's password) it runs as that admin instead, and an MSIX
/// update finished from here would close and install the app for the wrong account.
/// </summary>
public static class SignedInAccount
{
    /// <summary>True or false when the session's account is known; null when no one is signed in to it (a scheduled task).</summary>
    public static bool? RunsAsSignedInUser()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return IsSame(Query(WtsDomainName), Query(WtsUserName), identity.Name);
        }
        catch (Exception ex) when (ex is ExternalException or System.Security.SecurityException)
        {
            return null;
        }
    }

    public static bool? IsSame(string? sessionDomain, string? sessionUser, string processAccount)
    {
        if (string.IsNullOrEmpty(sessionUser)) return null;
        var session = string.IsNullOrEmpty(sessionDomain) ? sessionUser : $"{sessionDomain}\\{sessionUser}";
        return session.Equals(processAccount, StringComparison.OrdinalIgnoreCase);
    }

    private const int WtsUserName = 5;
    private const int WtsDomainName = 7;
    private const int CurrentSession = -1;

    private static string? Query(int infoClass)
    {
        if (!WTSQuerySessionInformation(IntPtr.Zero, CurrentSession, infoClass, out var buffer, out _))
            return null;
        try
        {
            return Marshal.PtrToStringUni(buffer);
        }
        finally
        {
            WTSFreeMemory(buffer);
        }
    }

    [DllImport("wtsapi32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "WTSQuerySessionInformationW")]
    private static extern bool WTSQuerySessionInformation(IntPtr server, int sessionId, int infoClass, out IntPtr buffer, out int bytes);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);
}
