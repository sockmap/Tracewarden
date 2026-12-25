using System.Security.Cryptography;
using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Windows;

public sealed class WindowsFileSource : IFileSource
{
    private const FileAttributes RecallOnOpen = (FileAttributes)0x00040000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x00400000;
    private const FileAttributes RemoteContent = FileAttributes.Offline | RecallOnOpen | RecallOnDataAccess;

    private readonly NetworkLinkGuard _network = new();

    public bool Exists(string path) => !_network.LeadsToNetwork(path) && File.Exists(path);

    public FileFacts Inspect(string path)
    {
        if (_network.LeadsToNetwork(path))
        {
            return Without(TargetStatus.NetworkPath, "Network files are never opened.");
        }

        try
        {
            var attributes = File.GetAttributes(path);
            if (attributes.HasFlag(FileAttributes.Directory))
            {
                return Without(TargetStatus.Unresolved, "The path is a folder.");
            }

            var file = new FileInfo(path);
            return (attributes & RemoteContent) != 0
                ? new FileFacts(TargetStatus.CloudPlaceholder, null, file.Length, file.LastWriteTimeUtc, "Reading this file would download it, so it was not hashed.")
                : new FileFacts(TargetStatus.Present, Hash(path), file.Length, file.LastWriteTimeUtc, null);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return Without(TargetStatus.Missing, null);
        }
        catch (UnauthorizedAccessException)
        {
            return Without(TargetStatus.AccessDenied, "This account may not read the file.");
        }
        catch (IOException exception)
        {
            return Without(TargetStatus.Unreadable, exception.Message);
        }
    }

    public ReadOutcome<byte[]> ReadBytes(string path, int maximumLength)
    {
        if (_network.LeadsToNetwork(path))
        {
            return ReadOutcome.Failed<byte[]>("Network files are never opened.");
        }

        try
        {
            if ((File.GetAttributes(path) & RemoteContent) != 0)
            {
                return ReadOutcome.Failed<byte[]>("Reading this file would download it.");
            }

            using var stream = OpenForReading(path);
            if (stream.Length > maximumLength)
            {
                return ReadOutcome.Failed<byte[]>($"The file is larger than {maximumLength} bytes.");
            }

            var content = new byte[stream.Length];
            stream.ReadExactly(content);
            return ReadOutcome.Found(content);
        }
        catch (UnauthorizedAccessException)
        {
            return ReadOutcome.Denied<byte[]>("This account may not read the file.");
        }
        catch (IOException exception)
        {
            return ReadOutcome.Failed<byte[]>(exception.Message);
        }
    }

    public ReadOutcome<IReadOnlyList<string>> ListFiles(string directory)
    {
        if (_network.LeadsToNetwork(directory))
        {
            return ReadOutcome.Failed<IReadOnlyList<string>>("Network folders are never opened.");
        }

        try
        {
            return ReadOutcome.Found<IReadOnlyList<string>>(Directory.GetFiles(directory));
        }
        catch (DirectoryNotFoundException)
        {
            return ReadOutcome.Missing<IReadOnlyList<string>>();
        }
        catch (UnauthorizedAccessException)
        {
            return ReadOutcome.Denied<IReadOnlyList<string>>("This account may not list the folder.");
        }
        catch (IOException exception)
        {
            return ReadOutcome.Failed<IReadOnlyList<string>>(exception.Message);
        }
    }

    internal static FileStream OpenForReading(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 128 * 1024, FileOptions.SequentialScan);

    private static string Hash(string path)
    {
        using var stream = OpenForReading(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static FileFacts Without(TargetStatus status, string? note) => new(status, null, null, null, note);
}
