using System.Buffers;

namespace Tracewarden.Core.Resolution;

public static class PathRules
{
    private static readonly SearchValues<char> ForbiddenCharacters = SearchValues.Create("<>|?*\"");

    public static bool IsRooted(string path) =>
        path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '\\' or '/';

    public static bool IsNetworkPath(string path) =>
        path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal);

    public static bool IsUrl(string path) =>
        path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || path.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    public static bool IsInside(string path, string directory) =>
        path.StartsWith(directory.TrimEnd('\\') + @"\", StringComparison.OrdinalIgnoreCase);

    public static string FileName(string path) => path[(path.LastIndexOfAny(['\\', '/']) + 1)..];

    public static string FileNameWithoutExtension(string path)
    {
        var name = FileName(path);
        var dot = name.LastIndexOf('.');
        return dot <= 0 ? name : name[..dot];
    }

    public static bool HasExtension(string path)
    {
        var name = FileName(path);
        var dot = name.LastIndexOf('.');
        return dot > 0 && name.Length - dot is > 1 and <= 5;
    }

    public static string? Normalize(string path)
    {
        if (path.AsSpan().IndexOfAny(ForbiddenCharacters) >= 0 || path.Any(char.IsControl) || path.LastIndexOf(':') > 1)
        {
            return null;
        }

        var segments = new List<string>();
        foreach (var segment in path.Replace('/', '\\').Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == "..")
            {
                if (segments.Count > 1)
                {
                    segments.RemoveAt(segments.Count - 1);
                }
            }
            else if (segment != ".")
            {
                segments.Add(segment);
            }
        }

        return segments.Count < 2 ? null : string.Join('\\', segments);
    }
}
