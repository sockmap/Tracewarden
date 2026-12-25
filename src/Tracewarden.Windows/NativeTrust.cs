using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Tracewarden.Windows;

internal static class NativeTrust
{
    public const uint NoUserInterface = 2;
    public const uint FileChoice = 1;
    public const uint CatalogChoice = 2;
    public const uint StateVerify = 1;
    public const uint StateClose = 2;
    public const uint RevocationCheckNone = 0x10;
    public const uint CacheOnlyUrlRetrieval = 0x1000;
    public const uint DisableWeakHashes = 0x2000;

    public static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct FileInfoBlock
    {
        public uint Size;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string FilePath;
        public IntPtr FileHandle;
        public IntPtr KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct CatalogInfoBlock
    {
        public uint Size;
        public uint CatalogVersion;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string CatalogPath;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string MemberTag;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string MemberPath;
        public IntPtr MemberHandle;
        public IntPtr Hash;
        public uint HashLength;
        public IntPtr CatalogContext;
        public IntPtr CatalogAdmin;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TrustData
    {
        public uint Size;
        public IntPtr PolicyCallbackData;
        public IntPtr SipClientData;
        public uint UserInterfaceChoice;
        public uint RevocationChecks;
        public uint UnionChoice;
        public IntPtr Subject;
        public uint StateAction;
        public IntPtr StateData;
        public IntPtr UrlReference;
        public uint ProviderFlags;
        public uint UserInterfaceContext;
        public IntPtr SignatureSettings;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct CatalogFile
    {
        public uint Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string Path;
    }

    [DllImport("wintrust.dll", ExactSpelling = true)]
    public static extern int WinVerifyTrust(IntPtr window, in Guid action, ref TrustData data);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    public static extern IntPtr WTHelperProvDataFromStateData(IntPtr stateData);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    public static extern IntPtr WTHelperGetProvSignerFromChain(
        IntPtr providerData,
        uint signerIndex,
        [MarshalAs(UnmanagedType.Bool)] bool counterSigner,
        uint counterSignerIndex);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    public static extern IntPtr WTHelperGetProvCertFromChain(IntPtr signer, uint certificateIndex);

    [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CryptCATAdminAcquireContext2(
        out IntPtr catalogAdmin,
        IntPtr subsystem,
        string hashAlgorithm,
        IntPtr strongHashPolicy,
        uint flags);

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CryptCATAdminCalcHashFromFileHandle2(
        IntPtr catalogAdmin,
        SafeFileHandle file,
        ref uint hashLength,
        [Out] byte[]? hash,
        uint flags);

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = true)]
    public static extern IntPtr CryptCATAdminEnumCatalogFromHash(
        IntPtr catalogAdmin,
        byte[] hash,
        uint hashLength,
        uint flags,
        IntPtr previousCatalog);

    [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CryptCATCatalogInfoFromContext(IntPtr catalog, ref CatalogFile info, uint flags);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CryptCATAdminReleaseCatalogContext(IntPtr catalogAdmin, IntPtr catalog, uint flags);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CryptCATAdminReleaseContext(IntPtr catalogAdmin, uint flags);
}
