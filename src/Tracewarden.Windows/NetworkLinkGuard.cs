using System.Collections.Concurrent;
using Tracewarden.Core.Resolution;

namespace Tracewarden.Windows;

public sealed class NetworkLinkGuard
{
    private const int MaximumLinks = 8;

    private readonly ConcurrentDictionary<string, bool> _directories = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<char, bool> _drives = new();

    public bool LeadsToNetwork(string path) => LeadsToNetwork(path, 0);

    private bool LeadsToNetwork(string path, int links)
    {
        if (PathRules.IsNetworkPath(path) || links > MaximumLinks)
        {
            return true;
        }

        if (!PathRules.IsRooted(path) || IsNetworkDrive(path[0]))
        {
            return PathRules.IsRooted(path);
        }

        var parent = Path.GetDirectoryName(path);
        if (parent is null)
        {
            return false;
        }

        var parentIsRemote = links == 0
            ? _directories.GetOrAdd(parent, directory => LeadsToNetwork(directory, 0))
            : LeadsToNetwork(parent, links);
        return parentIsRemote || LinkLeadsToNetwork(path, links);
    }

    private bool LinkLeadsToNetwork(string path, int links)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            if (!attributes.HasFlag(FileAttributes.ReparsePoint) || new FileInfo(path).LinkTarget is not { } target)
            {
                return false;
            }

            var local = target.StartsWith(@"\\?\", StringComparison.Ordinal) ? target[4..] : target;
            if (local.StartsWith(@"UNC\", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var absolute = PathRules.IsNetworkPath(local) || PathRules.IsRooted(local)
                ? local
                : Path.GetFullPath(local, Path.GetDirectoryName(path)!);
            return LeadsToNetwork(absolute, links + 1);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private bool IsNetworkDrive(char letter) =>
        _drives.GetOrAdd(char.ToUpperInvariant(letter), drive => new DriveInfo(drive.ToString()).DriveType == DriveType.Network);
}
