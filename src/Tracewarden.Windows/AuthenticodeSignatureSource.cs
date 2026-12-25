using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Windows;

public sealed class AuthenticodeSignatureSource : ISignatureSource
{
    private const string Embedded = "Embedded";
    private const string Catalog = "Catalog";

    private static readonly string[] CatalogAlgorithms = ["SHA256", "SHA1"];
    private static readonly IntPtr NoWindow = new(-1);

    public SignatureInfo Verify(string path)
    {
        try
        {
            var embedded = VerifyEmbedded(path);
            return embedded.Status is SignatureStatus.Trusted or SignatureStatus.HashMismatch
                ? embedded
                : VerifyCatalog(path) ?? embedded;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException or Win32Exception)
        {
            return new SignatureInfo(SignatureStatus.Error, null, null, exception.Message);
        }
    }

    private static SignatureInfo VerifyEmbedded(string path)
    {
        var file = new NativeTrust.FileInfoBlock
        {
            Size = (uint)Marshal.SizeOf<NativeTrust.FileInfoBlock>(),
            FilePath = path,
        };
        return VerifySubject(file, NativeTrust.FileChoice, Embedded);
    }

    private static SignatureInfo? VerifyCatalog(string path)
    {
        using var stream = WindowsFileSource.OpenForReading(path);
        return CatalogAlgorithms
            .Select(algorithm => VerifyCatalog(path, stream, algorithm))
            .FirstOrDefault(signature => signature is not null);
    }

    private static SignatureInfo? VerifyCatalog(string path, FileStream stream, string algorithm)
    {
        if (!NativeTrust.CryptCATAdminAcquireContext2(out var admin, IntPtr.Zero, algorithm, IntPtr.Zero, 0))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        try
        {
            stream.Position = 0;
            var hash = CalculateHash(admin, stream);
            return hash is null ? null : VerifyMember(admin, path, hash);
        }
        finally
        {
            NativeTrust.CryptCATAdminReleaseContext(admin, 0);
        }
    }

    private static byte[]? CalculateHash(IntPtr admin, FileStream stream)
    {
        uint length = 64;
        var buffer = new byte[length];
        return NativeTrust.CryptCATAdminCalcHashFromFileHandle2(admin, stream.SafeFileHandle, ref length, buffer, 0)
            ? buffer[..(int)length]
            : null;
    }

    private static SignatureInfo? VerifyMember(IntPtr admin, string path, byte[] hash)
    {
        var catalog = NativeTrust.CryptCATAdminEnumCatalogFromHash(admin, hash, (uint)hash.Length, 0, IntPtr.Zero);
        if (catalog == IntPtr.Zero)
        {
            return null;
        }

        var pinnedHash = GCHandle.Alloc(hash, GCHandleType.Pinned);
        try
        {
            var file = new NativeTrust.CatalogFile { Size = (uint)Marshal.SizeOf<NativeTrust.CatalogFile>() };
            if (!NativeTrust.CryptCATCatalogInfoFromContext(catalog, ref file, 0))
            {
                return null;
            }

            var member = new NativeTrust.CatalogInfoBlock
            {
                Size = (uint)Marshal.SizeOf<NativeTrust.CatalogInfoBlock>(),
                CatalogPath = file.Path,
                MemberTag = Convert.ToHexString(hash),
                MemberPath = path,
                Hash = pinnedHash.AddrOfPinnedObject(),
                HashLength = (uint)hash.Length,
                CatalogAdmin = admin,
            };
            return VerifySubject(member, NativeTrust.CatalogChoice, Catalog);
        }
        finally
        {
            pinnedHash.Free();
            NativeTrust.CryptCATAdminReleaseCatalogContext(admin, catalog, 0);
        }
    }

    private static SignatureInfo VerifySubject<T>(T subject, uint choice, string source)
        where T : struct
    {
        var pointer = Marshal.AllocHGlobal(Marshal.SizeOf<T>());
        var written = false;
        try
        {
            Marshal.StructureToPtr(subject, pointer, false);
            written = true;
            return VerifyPointer(pointer, choice, source);
        }
        finally
        {
            if (written)
            {
                Marshal.DestroyStructure<T>(pointer);
            }

            Marshal.FreeHGlobal(pointer);
        }
    }

    private static SignatureInfo VerifyPointer(IntPtr subject, uint choice, string source)
    {
        var data = new NativeTrust.TrustData
        {
            Size = (uint)Marshal.SizeOf<NativeTrust.TrustData>(),
            UserInterfaceChoice = NativeTrust.NoUserInterface,
            UnionChoice = choice,
            Subject = subject,
            StateAction = NativeTrust.StateVerify,
            ProviderFlags = NativeTrust.RevocationCheckNone | NativeTrust.CacheOnlyUrlRetrieval | NativeTrust.DisableWeakHashes,
        };

        var code = NativeTrust.WinVerifyTrust(NoWindow, NativeTrust.GenericVerifyV2, ref data);
        try
        {
            var status = TranslateStatus(unchecked((uint)code));
            var signed = status != SignatureStatus.NotSigned;
            var detail = code == 0 || !signed ? null : $"0x{code:X8} {new Win32Exception(code).Message}";
            return new SignatureInfo(status, signed ? ReadPublisher(data.StateData) : null, signed ? source : null, detail);
        }
        finally
        {
            data.StateAction = NativeTrust.StateClose;
            _ = NativeTrust.WinVerifyTrust(NoWindow, NativeTrust.GenericVerifyV2, ref data);
        }
    }

    private static SignatureStatus TranslateStatus(uint code) => code switch
    {
        0 => SignatureStatus.Trusted,
        0x800B0100 or 0x800B0001 or 0x800B0003 => SignatureStatus.NotSigned,
        0x80096010 => SignatureStatus.HashMismatch,
        0x800B0109 or 0x800B010A or 0x800B0112 or 0x800B0110 => SignatureStatus.UntrustedChain,
        0x800B0101 => SignatureStatus.Expired,
        0x800B010C => SignatureStatus.Revoked,
        0x800B0111 or 0x800B0004 => SignatureStatus.Distrusted,
        _ => SignatureStatus.Error,
    };

    private static string? ReadPublisher(IntPtr stateData)
    {
        if (stateData == IntPtr.Zero)
        {
            return null;
        }

        var provider = NativeTrust.WTHelperProvDataFromStateData(stateData);
        var signer = provider == IntPtr.Zero ? IntPtr.Zero : NativeTrust.WTHelperGetProvSignerFromChain(provider, 0, false, 0);
        var entry = signer == IntPtr.Zero ? IntPtr.Zero : NativeTrust.WTHelperGetProvCertFromChain(signer, 0);
        var context = entry == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(entry, IntPtr.Size);
        if (context == IntPtr.Zero)
        {
            return null;
        }

        using var certificate = new X509Certificate2(context);
        return certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false);
    }
}
