using System.Security.Cryptography;
using System.Text;
using Tracewarden.Core.Model;
using Tracewarden.Core.Resolution;
using Tracewarden.Core.Sources;

namespace Tracewarden.Fixtures;

public sealed class InMemoryFiles : IFileSource, ISignatureSource
{
    private static readonly DateTimeOffset DefaultModified = new(2026, 3, 4, 9, 30, 0, TimeSpan.Zero);

    private readonly Dictionary<string, FakeFile> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _deniedFolders = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Accessed { get; } = [];

    public InMemoryFiles Add(string path, string content, SignatureStatus status = SignatureStatus.NotSigned, string? publisher = null)
    {
        return Add(path, Encoding.UTF8.GetBytes(content), status, publisher);
    }

    public InMemoryFiles Add(string path, byte[] content, SignatureStatus status = SignatureStatus.NotSigned, string? publisher = null)
    {
        var source = status == SignatureStatus.NotSigned ? null : publisher == "Microsoft Windows" ? "Catalog" : "Embedded";
        _files[path] = new FakeFile(content, new SignatureInfo(status, publisher, source, null), TargetStatus.Present);
        return this;
    }

    public InMemoryFiles AddWindows(string path) => Add(path, $"windows:{path}", SignatureStatus.Trusted, "Microsoft Windows");

    public InMemoryFiles AddUnreadable(string path, TargetStatus status)
    {
        _files[path] = new FakeFile([], SignatureInfo.NotChecked, status);
        return this;
    }

    public InMemoryFiles Remove(string path)
    {
        _files.Remove(path);
        return this;
    }

    public InMemoryFiles DenyFolder(string path)
    {
        _deniedFolders.Add(path);
        return this;
    }

    public bool Exists(string path)
    {
        Record(path);
        return _files.ContainsKey(path);
    }

    public FileFacts Inspect(string path)
    {
        Record(path);
        if (!_files.TryGetValue(path, out var file))
        {
            return new FileFacts(TargetStatus.Missing, null, null, null, null);
        }

        return file.Status == TargetStatus.Present
            ? new FileFacts(TargetStatus.Present, Hash(file.Content), file.Content.Length, DefaultModified, null)
            : new FileFacts(file.Status, null, null, null, "This account may not read the file.");
    }

    public ReadOutcome<byte[]> ReadBytes(string path, int maximumLength)
    {
        Record(path);
        if (!_files.TryGetValue(path, out var file))
        {
            return ReadOutcome.Missing<byte[]>();
        }

        return file.Status == TargetStatus.Present
            ? ReadOutcome.Found(file.Content)
            : ReadOutcome.Denied<byte[]>("This account may not read the file.");
    }

    public ReadOutcome<IReadOnlyList<string>> ListFiles(string directory)
    {
        Record(directory);
        if (_deniedFolders.Contains(directory))
        {
            return ReadOutcome.Denied<IReadOnlyList<string>>("This account may not list the folder.");
        }

        return ReadOutcome.Found<IReadOnlyList<string>>(_files.Keys
            .Where(path => PathRules.IsInside(path, directory) && !path[(directory.Length + 1)..].Contains('\\', StringComparison.Ordinal))
            .ToList());
    }

    public SignatureInfo Verify(string path)
    {
        Record(path);
        return _files[path].Signature;
    }

    private void Record(string path)
    {
        lock (Accessed)
        {
            Accessed.Add(path);
        }
    }

    private static string Hash(byte[] content) => Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

    private sealed record FakeFile(byte[] Content, SignatureInfo Signature, TargetStatus Status);
}
