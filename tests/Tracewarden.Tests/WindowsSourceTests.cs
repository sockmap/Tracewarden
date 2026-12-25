using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;
using Tracewarden.Windows;

namespace Tracewarden.Tests;

public sealed class WindowsSourceTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("tracewarden-");
    private readonly WindowsFileSource _files = new();
    private readonly AuthenticodeSignatureSource _signatures = new();

    private static string SignedProgram { get; } = Path.GetFullPath(Path.Combine(
        Path.GetDirectoryName(typeof(object).Assembly.Location)!, "..", "..", "..", "dotnet.exe"));

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void VerifiesCatalogSignatures()
    {
        var signature = _signatures.Verify(Path.Combine(Environment.SystemDirectory, "notepad.exe"));

        Assert.Equal(SignatureStatus.Trusted, signature.Status);
        Assert.Equal("Catalog", signature.Source);
        Assert.StartsWith("Microsoft", signature.Publisher, StringComparison.Ordinal);
    }

    [Fact]
    public void VerifiesEmbeddedSignatures()
    {
        var signature = _signatures.Verify(SignedProgram);

        Assert.Equal(SignatureStatus.Trusted, signature.Status);
        Assert.Equal("Embedded", signature.Source);
    }

    [Fact]
    public void DetectsChangedFiles()
    {
        var content = File.ReadAllBytes(SignedProgram);
        content[content.Length / 2] ^= 0xFF;
        var path = Create("changed.exe", content);

        Assert.Equal(SignatureStatus.HashMismatch, _signatures.Verify(path).Status);
    }

    [Fact]
    public void ReportsUnsignedFiles()
    {
        Assert.Equal(SignatureStatus.NotSigned, _signatures.Verify(Create("plain.txt", [1, 2, 3])).Status);
        Assert.Equal(SignatureStatus.NotSigned, _signatures.Verify(Create("empty.exe", [])).Status);
    }

    [Fact]
    public void HashesFilesThatOthersKeepOpen()
    {
        var path = Create("open.bin", "abc"u8.ToArray());
        using var writer = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

        var facts = _files.Inspect(path);

        Assert.Equal(TargetStatus.Present, facts.Status);
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", facts.Sha256);
    }

    [Fact]
    public void ReportsLockedMissingAndFolderTargets()
    {
        var path = Create("locked.bin", [1]);
        using var exclusive = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.Equal(TargetStatus.Unreadable, _files.Inspect(path).Status);
        Assert.Equal(TargetStatus.Missing, _files.Inspect(Path.Combine(_folder.FullName, "none.exe")).Status);
        Assert.Equal(TargetStatus.Unresolved, _files.Inspect(_folder.FullName).Status);
    }

    [Fact]
    public void TreatsNetworkPathsAsRemote()
    {
        const string path = @"\\tracewarden.invalid\share\tool.exe";

        Assert.False(_files.Exists(path));
        Assert.Equal(TargetStatus.NetworkPath, _files.Inspect(path).Status);
        Assert.Equal(ReadStatus.Failed, _files.ReadBytes(path, 10).Status);
        Assert.Equal(ReadStatus.Failed, _files.ListFiles(@"\\tracewarden.invalid\share").Status);
    }

    [Fact]
    public void LimitsHowMuchIsRead()
    {
        var path = Create("large.bin", new byte[100]);

        Assert.Equal(ReadStatus.Failed, _files.ReadBytes(path, 99).Status);
        Assert.Equal(100, _files.ReadBytes(path, 100).Value!.Length);
    }

    [Fact]
    public void ReadsTheRegistryWithoutExpandingValues()
    {
        var registry = new WindowsRegistrySource();
        var profiles = registry.Read(new RegistryPath(RegistryRoot.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList"));
        var missing = registry.Read(new RegistryPath(RegistryRoot.LocalMachine, @"SOFTWARE\Tracewarden-does-not-exist"));

        Assert.Contains("%", profiles.Value!.Text("ProfilesDirectory"), StringComparison.Ordinal);
        Assert.Equal(ReadStatus.Missing, missing.Status);
    }

    private string Create(string name, byte[] content)
    {
        var path = Path.Combine(_folder.FullName, name);
        File.WriteAllBytes(path, content);
        return path;
    }
}
