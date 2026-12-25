using System.Text.RegularExpressions;
using Tracewarden.Core.Model;

namespace Tracewarden.Core.Sources;

public sealed partial record MachineContext
{
    public required MachineInfo Info { get; init; }
    public required string UserSid { get; init; }
    public required string UserProfile { get; init; }
    public required string WindowsDirectory { get; init; }
    public required IReadOnlyDictionary<string, string> Variables { get; init; }

    public string SystemDirectory => $@"{WindowsDirectory}\System32";

    public string SystemDrive => WindowsDirectory[..2];

    public IEnumerable<string> SearchDirectories
    {
        get
        {
            yield return SystemDirectory;
            yield return WindowsDirectory;
            foreach (var directory in PathDirectories())
            {
                yield return directory;
            }
        }
    }

    public string Expand(string text, string? profile)
    {
        return VariablePattern().Replace(text, match => Lookup(match.Groups[1].Value, profile) ?? match.Value);
    }

    private string? Lookup(string name, string? profile)
    {
        var belongsToOtherUser = profile is not null && !profile.Equals(UserProfile, StringComparison.OrdinalIgnoreCase);
        if (belongsToOtherUser && ProfileVariable(name, profile!) is { } profileValue)
        {
            return profileValue;
        }

        return Variables.TryGetValue(name, out var value) ? value : null;
    }

    private static string? ProfileVariable(string name, string profile) => name.ToUpperInvariant() switch
    {
        "USERPROFILE" => profile,
        "APPDATA" => $@"{profile}\AppData\Roaming",
        "LOCALAPPDATA" => $@"{profile}\AppData\Local",
        "TEMP" or "TMP" => $@"{profile}\AppData\Local\Temp",
        _ => null,
    };

    private IEnumerable<string> PathDirectories()
    {
        var path = Variables.TryGetValue("PATH", out var value) ? value : string.Empty;
        return path
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(directory => directory.Trim('"').TrimEnd('\\'))
            .Where(directory => directory.Length > 2 && directory[1] == ':');
    }

    [GeneratedRegex("%([^%]+)%")]
    private static partial Regex VariablePattern();
}
