using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Rodaje.AiMedia;

// Linked into the add-on so it can read the current user's credential directly.
// The key never crosses the module protocol, command line, or project settings.
internal static unsafe partial class FalCredential
{
    internal const string Target = "RodajeEN/AI-Media/fal.ai";
    internal const int MaxLength = 1024;
    private const uint Generic = 1;
    private const uint LocalMachine = 2; // Persists for this Windows user on this machine.
    private const int NotFound = 1168;

    internal static string? Normalize(string? value)
    {
        string? key = value?.Trim();
        return key is { Length: > 0 and <= MaxLength } && !key.Any(char.IsWhiteSpace) &&
            !key.Any(char.IsControl) ? key : null;
    }

    internal static string? GetKey() => Read() ?? EnvironmentKey();

    internal static string? EnvironmentKey() => Normalize(Environment.GetEnvironmentVariable("FAL_KEY"));

    internal static string? Read(string target = Target)
    {
        if (!OperatingSystem.IsWindows()) return null;
        if (CredRead(target, Generic, 0, out nint pointer) == 0)
        {
            int error = Marshal.GetLastPInvokeError();
            if (error == NotFound) return null;
            throw new Win32Exception(error);
        }

        try
        {
            Credential credential = *(Credential*)pointer;
            return credential.Blob != 0 && credential.BlobSize is > 0 and <= MaxLength * sizeof(char) &&
                credential.BlobSize % sizeof(char) == 0
                ? Normalize(new string((char*)credential.Blob, 0, (int)credential.BlobSize / sizeof(char))) : null;
        }
        finally
        {
            CredFree(pointer);
        }
    }

    internal static void Save(string value, string target = Target)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        string key = Normalize(value) ?? throw new ArgumentException(null, nameof(value));
        fixed (char* name = target)
        fixed (char* blob = key)
        {
            var credential = new Credential
            {
                Type = Generic,
                TargetName = (nint)name,
                BlobSize = (uint)(key.Length * sizeof(char)),
                Blob = (nint)blob,
                Persist = LocalMachine,
            };
            if (CredWrite(ref credential, 0) == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    internal static void Remove(string target = Target)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if (CredDelete(target, Generic, 0) == 0)
        {
            int error = Marshal.GetLastPInvokeError();
            if (error != NotFound) throw new Win32Exception(error);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Credential
    {
        internal uint Flags, Type;
        internal nint TargetName, Comment;
        internal uint LastWrittenLow, LastWrittenHigh, BlobSize;
        internal nint Blob;
        internal uint Persist, AttributeCount;
        internal nint Attributes, TargetAlias, UserName;
    }

    [LibraryImport("advapi32.dll", EntryPoint = "CredReadW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial int CredRead(string target, uint type, uint flags, out nint credential);

    [LibraryImport("advapi32.dll", EntryPoint = "CredWriteW", SetLastError = true)]
    private static partial int CredWrite(ref Credential credential, uint flags);

    [LibraryImport("advapi32.dll", EntryPoint = "CredDeleteW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial int CredDelete(string target, uint type, uint flags);

    [LibraryImport("advapi32.dll")]
    private static partial void CredFree(nint credential);
}
