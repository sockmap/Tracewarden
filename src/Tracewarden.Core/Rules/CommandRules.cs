using System.Text.RegularExpressions;
using Tracewarden.Core.Model;
using Tracewarden.Core.Resolution;

namespace Tracewarden.Core.Rules;

internal static partial class CommandRules
{
    public static string? EncodedPowerShell(RuleContext context)
    {
        if (PowerShell(context) is not { Encoded: true } invocation)
        {
            return null;
        }

        return invocation.DecodedCommand is { } decoded
            ? $"The command is Base64 encoded. It decodes to: {Shorten(decoded)}"
            : "The command uses the encoded command option, but its content is not valid Base64 text.";
    }

    public static string? HiddenWindow(RuleContext context) =>
        PowerShell(context) is { HiddenWindow: true }
            ? "PowerShell is started with a hidden window."
            : null;

    public static string? RemoteContent(RuleContext context)
    {
        if (context.Command.HostProgram is null && context.Command.Kind != ResolutionKind.Inline && context.Detail(Collectors.DetailNames.Script) is null)
        {
            return null;
        }

        var match = RemotePattern().Match(context.FullText);
        return match.Success ? $"The command contains \"{Shorten(match.Value)}\"." : null;
    }

    public static string? ProxyExecution(RuleContext context)
    {
        var match = ProxyPattern().Match(context.Entry.Command);
        return match.Success ? $"The command contains \"{Shorten(match.Value)}\"." : null;
    }

    public static string? PolicyBypass(RuleContext context)
    {
        if (PowerShell(context) is null)
        {
            return null;
        }

        var match = BypassPattern().Match(context.Command.Arguments);
        return match.Success ? $"The command contains \"{match.Value.Trim()}\"." : null;
    }

    public static string? UnquotedServicePath(RuleContext context) =>
        context.Entry.Category == EntryCategory.Service && context.Command.UnquotedPathWithSpaces
            ? $"The service path \"{context.Entry.Command}\" is not in quotes."
            : null;

    private static PowerShellInvocation? PowerShell(RuleContext context)
    {
        var host = context.Command.HostProgram;
        return host is not null && PathRules.FileNameWithoutExtension(host).ToUpperInvariant() is "POWERSHELL" or "PWSH"
            ? PowerShellInvocation.Parse(context.Command.Arguments)
            : null;
    }

    private static string Shorten(string text)
    {
        const int limit = 160;
        var line = WhitespacePattern().Replace(text, " ").Trim();
        return line.Length <= limit ? line : line[..limit] + "…";
    }

    [GeneratedRegex(
        @"https?://[^\s""']+|DownloadString|DownloadFile|DownloadData|Invoke-WebRequest|Invoke-RestMethod|\biwr\b|\birm\b|Start-BitsTransfer|Net\.WebClient|certutil[^|&]*-urlcache|bitsadmin[^|&]*/transfer",
        RegexOptions.IgnoreCase)]
    private static partial Regex RemotePattern();

    [GeneratedRegex(
        @"\bmshta(?:\.exe)?""?\s+""?(?:javascript|vbscript|about|https?):|\brundll32(?:\.exe)?""?\s+""?javascript:|\bregsvr32\b[^|&]*(?:/i:https?:|scrobj)|\bcertutil\b[^|&]*-decode|\bmsbuild(?:\.exe)?""?\s[^|&]*\.(?:xml|csproj)\b|\bInstallUtil\b[^|&]*/U\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex ProxyPattern();

    [GeneratedRegex(@"(?:^|\s)[-/](?:ep|ex\w*)\s+(?:bypass|unrestricted)\b", RegexOptions.IgnoreCase)]
    private static partial Regex BypassPattern();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespacePattern();
}
