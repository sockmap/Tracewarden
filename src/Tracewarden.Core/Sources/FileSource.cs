using Tracewarden.Core.Model;

namespace Tracewarden.Core.Sources;

public sealed record FileFacts(TargetStatus Status, string? Sha256, long? Size, DateTimeOffset? ModifiedAt, string? Note);

public interface IFileSource
{
    bool Exists(string path);

    FileFacts Inspect(string path);

    ReadOutcome<byte[]> ReadBytes(string path, int maximumLength);

    ReadOutcome<IReadOnlyList<string>> ListFiles(string directory);
}

public interface ISignatureSource
{
    SignatureInfo Verify(string path);
}
