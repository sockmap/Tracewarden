using System.Text;
using System.Text.RegularExpressions;
using Tracewarden.Core.Sources;

namespace Tracewarden.Core.Resolution;

public enum ResolutionKind
{
    File,
    NetworkPath,
    Inline,
    Unresolved,
}

public sealed record ResolvedCommand(
    ResolutionKind Kind,
    string? Target,
    string? HostProgram,
    string Arguments,
    string? DecodedCommand,
    bool UnquotedPathWithSpaces);

public sealed partial class CommandResolver(MachineContext machine, IFileSource files)
{
    private const int MaximumDepth = 4;
    private const int MaximumCandidates = 32;

    private static readonly HashSet<string> PowerShellNames = new(StringComparer.OrdinalIgnoreCase) { "powershell", "pwsh" };

    public ResolvedCommand Resolve(string command, string? profile = null, string? workingDirectory = null)
    {
        return Resolve(command, profile, workingDirectory, 0);
    }

    public ResolvedCommand ResolveFile(string path, string? profile = null)
    {
        var expanded = NormalizePrefix(machine.Expand(path.Trim().Trim('"'), profile));
        if (PathRules.IsNetworkPath(expanded))
        {
            return new ResolvedCommand(ResolutionKind.NetworkPath, expanded, null, string.Empty, null, false);
        }

        var located = Locate(expanded, null);
        var kind = located is null ? ResolutionKind.Unresolved : ResolutionKind.File;
        return new ResolvedCommand(kind, located ?? expanded, null, string.Empty, null, false);
    }

    private ResolvedCommand Resolve(string command, string? profile, string? workingDirectory, int depth)
    {
        var expanded = NormalizePrefix(machine.Expand(command.Replace("\0", string.Empty, StringComparison.Ordinal).Trim(), profile));
        if (expanded.Length == 0)
        {
            return new ResolvedCommand(ResolutionKind.Unresolved, null, null, string.Empty, null, false);
        }

        var parts = SplitProgram(expanded, workingDirectory);
        if (PathRules.IsUrl(parts.Program))
        {
            return new ResolvedCommand(ResolutionKind.Inline, null, null, expanded, null, false);
        }

        if (PathRules.IsNetworkPath(parts.Program))
        {
            return new ResolvedCommand(ResolutionKind.NetworkPath, parts.Program, null, parts.Arguments, null, false);
        }

        var program = Locate(parts.Program, workingDirectory);
        var direct = new ResolvedCommand(
            program is null ? ResolutionKind.Unresolved : ResolutionKind.File,
            program ?? parts.Program,
            null,
            parts.Arguments,
            null,
            parts.Unquoted && PathRules.IsRooted(parts.Program) && parts.Program.Contains(' ', StringComparison.Ordinal));

        return depth >= MaximumDepth || parts.Arguments.Length == 0
            ? direct
            : ResolveHosted(direct, profile, workingDirectory, depth) ?? direct;
    }

    private ResolvedCommand? ResolveHosted(ResolvedCommand host, string? profile, string? workingDirectory, int depth)
    {
        var name = PathRules.FileNameWithoutExtension(host.Target!).ToLowerInvariant();
        var arguments = host.Arguments;

        if (PowerShellNames.Contains(name))
        {
            return ResolvePowerShell(host, profile, workingDirectory);
        }

        return name switch
        {
            "rundll32" => Delegate(host, RundllLibrary(arguments), profile, workingDirectory, depth),
            "regsvr32" => Delegate(host, FirstPlainToken(arguments, '/', '-'), profile, workingDirectory, depth),
            "wscript" or "cscript" => Delegate(host, FirstPlainToken(arguments, '/'), profile, workingDirectory, depth),
            "mshta" => ResolveMshta(host, profile, workingDirectory, depth),
            "cmd" => ResolveCommandShell(host, profile, workingDirectory, depth),
            "conhost" => Delegate(host, ConhostPattern().Replace(arguments, string.Empty), profile, workingDirectory, depth),
            "python" or "pythonw" or "py" or "node" => ResolveInterpreter(host, profile, workingDirectory, depth),
            _ => null,
        };
    }

    private ResolvedCommand? Delegate(ResolvedCommand host, string? payload, string? profile, string? workingDirectory, int depth)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            return null;
        }

        var resolved = Resolve(payload, profile, workingDirectory, depth + 1);
        return resolved with
        {
            HostProgram = host.Target,
            Arguments = host.Arguments,
            UnquotedPathWithSpaces = host.UnquotedPathWithSpaces,
        };
    }

    private ResolvedCommand? ResolveCommandShell(ResolvedCommand host, string? profile, string? workingDirectory, int depth)
    {
        var match = CommandShellPattern().Match(host.Arguments);
        if (!match.Success)
        {
            return null;
        }

        var body = match.Groups[1].Value.Trim();
        if (body.Length > 1 && body.StartsWith('"') && body.EndsWith('"') && body.Count(character => character == '"') != 2)
        {
            body = body[1..^1];
        }

        var payload = Delegate(host, body, profile, workingDirectory, depth);
        return payload is null or { Kind: ResolutionKind.Unresolved } ? Inline(host, null) : payload;
    }

    private ResolvedCommand? ResolveMshta(ResolvedCommand host, string? profile, string? workingDirectory, int depth)
    {
        return InlineScriptPattern().IsMatch(host.Arguments)
            ? Inline(host, null)
            : Delegate(host, host.Arguments, profile, workingDirectory, depth);
    }

    private ResolvedCommand? ResolveInterpreter(ResolvedCommand host, string? profile, string? workingDirectory, int depth)
    {
        if (host.Arguments.StartsWith('-'))
        {
            return Inline(host, null);
        }

        var script = CommandTokens.First(host.Arguments);
        return Delegate(host, $"\"{script}\"", profile, workingDirectory, depth);
    }

    private ResolvedCommand ResolvePowerShell(ResolvedCommand host, string? profile, string? workingDirectory)
    {
        var invocation = PowerShellInvocation.Parse(host.Arguments);
        if (invocation.ScriptPath is null)
        {
            return Inline(host, invocation.DecodedCommand);
        }

        var path = NormalizePrefix(machine.Expand(invocation.ScriptPath, profile));
        if (PathRules.IsNetworkPath(path))
        {
            return host with { Kind = ResolutionKind.NetworkPath, HostProgram = host.Target, Target = path };
        }

        var located = Locate(path, workingDirectory);
        return host with
        {
            Kind = located is null ? ResolutionKind.Unresolved : ResolutionKind.File,
            HostProgram = host.Target,
            Target = located ?? path,
        };
    }

    private static ResolvedCommand Inline(ResolvedCommand host, string? decoded)
    {
        return host with { Kind = ResolutionKind.Inline, HostProgram = host.Target, Target = null, DecodedCommand = decoded };
    }

    private string NormalizePrefix(string command)
    {
        var quote = command.StartsWith('"') ? "\"" : string.Empty;
        var body = command[quote.Length..];

        if (body.StartsWith(@"\??\UNC\", StringComparison.OrdinalIgnoreCase) || body.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
        {
            body = @"\\" + body[8..];
        }
        else if (body.StartsWith(@"\??\", StringComparison.Ordinal) || body.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            body = body[4..];
        }
        else if (body.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase))
        {
            body = $@"{machine.WindowsDirectory}\{body[12..]}";
        }
        else if (body.StartsWith(@"system32\", StringComparison.OrdinalIgnoreCase))
        {
            body = $@"{machine.WindowsDirectory}\{body}";
        }
        else if (body.StartsWith('\\') && !body.StartsWith(@"\\", StringComparison.Ordinal))
        {
            body = machine.SystemDrive + body;
        }

        return quote + body;
    }

    private ProgramParts SplitProgram(string command, string? workingDirectory)
    {
        if (command.StartsWith('"'))
        {
            var end = command.IndexOf('"', 1);
            return end < 0
                ? new ProgramParts(command[1..].Trim(), string.Empty, false)
                : new ProgramParts(command[1..end].Trim(), command[(end + 1)..].Trim(), false);
        }

        return SplitExistingProgram(command, workingDirectory) ?? SplitByShape(command);
    }

    private ProgramParts? SplitExistingProgram(string command, string? workingDirectory)
    {
        if (PathRules.IsNetworkPath(command))
        {
            return null;
        }

        var end = command.IndexOf(' ', StringComparison.Ordinal);
        for (var attempt = 0; attempt < MaximumCandidates; attempt++)
        {
            var candidate = end < 0 ? command : command[..end];
            if (Locate(candidate, workingDirectory) is not null)
            {
                return new ProgramParts(candidate, end < 0 ? string.Empty : command[end..].Trim(), true);
            }

            if (end < 0)
            {
                return null;
            }

            end = command.IndexOf(' ', end + 1);
        }

        return null;
    }

    private static ProgramParts SplitByShape(string command)
    {
        var match = ExecutablePattern().Match(command);
        if (match.Success)
        {
            return new ProgramParts(match.Groups[1].Value, command[match.Groups[1].Length..].Trim(), true);
        }

        var space = command.IndexOf(' ', StringComparison.Ordinal);
        return space < 0
            ? new ProgramParts(command, string.Empty, true)
            : new ProgramParts(command[..space], command[space..].Trim(), true);
    }

    private string? Locate(string program, string? workingDirectory)
    {
        if (program.Length == 0 || PathRules.IsNetworkPath(program) || PathRules.IsUrl(program))
        {
            return null;
        }

        if (PathRules.IsRooted(program))
        {
            return FirstExisting(program) ?? FirstExisting(WowPath(program));
        }

        if (program.Contains(':', StringComparison.Ordinal))
        {
            return null;
        }

        var directories = workingDirectory is null || !PathRules.IsRooted(workingDirectory)
            ? machine.SearchDirectories
            : machine.SearchDirectories.Prepend(workingDirectory.TrimEnd('\\'));
        return directories.Select(directory => FirstExisting($@"{directory}\{program}")).FirstOrDefault(path => path is not null);
    }

    private string? WowPath(string path)
    {
        var prefix = machine.SystemDirectory + @"\";
        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? $@"{machine.WindowsDirectory}\SysWOW64\{path[prefix.Length..]}"
            : null;
    }

    private string? FirstExisting(string? path)
    {
        if (path is null)
        {
            return null;
        }

        var normalized = PathRules.Normalize(path);
        if (normalized is null)
        {
            return null;
        }

        if (files.Exists(normalized))
        {
            return normalized;
        }

        var withExtension = normalized + ".exe";
        return PathRules.HasExtension(normalized) || !files.Exists(withExtension) ? null : withExtension;
    }

    private static string RundllLibrary(string commandLine)
    {
        var arguments = RundllOptionPattern().Replace(commandLine, string.Empty);
        if (arguments.StartsWith('"'))
        {
            var end = arguments.IndexOf('"', 1);
            return end < 0 ? arguments : arguments[..(end + 1)];
        }

        var comma = arguments.IndexOf(',', StringComparison.Ordinal);
        return comma < 0 ? CommandTokens.First(arguments) : arguments[..comma].Trim();
    }

    private static string? FirstPlainToken(string arguments, params char[] optionPrefixes)
    {
        var token = CommandTokens.Split(arguments).FirstOrDefault(value => value.Length > 0 && !optionPrefixes.Contains(value[0]));
        return token is null ? null : $"\"{token}\"";
    }

    private sealed record ProgramParts(string Program, string Arguments, bool Unquoted);

    [GeneratedRegex(@"^(.+?\.(?:exe|dll|sys|cmd|bat|com|scr|cpl|vbs|vbe|js|jse|wsf|ps1|hta|msc))(?=\s|,|$)", RegexOptions.IgnoreCase)]
    private static partial Regex ExecutablePattern();

    [GeneratedRegex(@"(?:^|\s)/[ckr]\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex CommandShellPattern();

    [GeneratedRegex(@"^(?:\s*/\w+\s+)+")]
    private static partial Regex RundllOptionPattern();

    [GeneratedRegex(@"^(?:\s*--\S+)+\s*", RegexOptions.IgnoreCase)]
    private static partial Regex ConhostPattern();

    [GeneratedRegex(@"(?:javascript|vbscript|about|https?):", RegexOptions.IgnoreCase)]
    private static partial Regex InlineScriptPattern();
}

public static class CommandTokens
{
    public static string First(string text) => Split(text).FirstOrDefault() ?? string.Empty;

    public static IEnumerable<string> Split(string text)
    {
        var token = new StringBuilder();
        var quoted = false;
        var started = false;
        foreach (var character in text)
        {
            if (character == '"')
            {
                quoted = !quoted;
                started = true;
            }
            else if (char.IsWhiteSpace(character) && !quoted)
            {
                if (started)
                {
                    yield return token.ToString();
                    token.Clear();
                    started = false;
                }
            }
            else
            {
                token.Append(character);
                started = true;
            }
        }

        if (started)
        {
            yield return token.ToString();
        }
    }
}
