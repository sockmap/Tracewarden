using System.Text;

namespace Tracewarden.Core.Reporting;

public sealed class OutputFolder
{
    private readonly string _root;

    public OutputFolder(string path, IEnumerable<string> protectedDirectories)
    {
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var conflict = protectedDirectories.FirstOrDefault(directory => IsSameOrInside(_root, directory));
        if (conflict is not null)
        {
            throw new InvalidOperationException($"Output cannot be written to {_root}, because {conflict} is a protected location.");
        }
    }

    public string Write(string baseName, string extension, string content)
    {
        if (baseName.AsSpan().IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("The file name is not valid.", nameof(baseName));
        }

        Directory.CreateDirectory(_root);
        for (var attempt = 1; ; attempt++)
        {
            var suffix = attempt == 1 ? string.Empty : $"-{attempt}";
            var path = Path.Combine(_root, $"{baseName}{suffix}.{extension}");
            if (File.Exists(path))
            {
                continue;
            }

            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            stream.Write(new UTF8Encoding(false).GetBytes(content));
            return path;
        }
    }

    private static bool IsSameOrInside(string path, string directory)
    {
        var parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        return path.Equals(parent, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
