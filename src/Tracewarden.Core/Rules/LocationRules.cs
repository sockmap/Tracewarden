using System.Text.RegularExpressions;
using Tracewarden.Core.Model;
using Tracewarden.Core.Resolution;

namespace Tracewarden.Core.Rules;

internal static partial class LocationRules
{
    private static readonly HashSet<string> SystemNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "svchost.exe", "lsass.exe", "csrss.exe", "smss.exe", "wininit.exe", "winlogon.exe", "services.exe", "explorer.exe",
        "spoolsv.exe", "taskhostw.exe", "dwm.exe", "conhost.exe", "rundll32.exe", "regsvr32.exe", "dllhost.exe", "sihost.exe",
        "ctfmon.exe", "userinit.exe", "runtimebroker.exe", "lsm.exe", "logonui.exe", "fontdrvhost.exe",
    };

    public static string? UserWritable(RuleContext context) =>
        context.Command.Target is { } path && IsInProfile(path) && !IsTemporaryOrShared(path)
            ? $"{path} is inside a user profile."
            : null;

    public static string? TemporaryOrShared(RuleContext context) =>
        context.Command.Target is { } path && IsTemporaryOrShared(path)
            ? $"{path} is in a temporary, download or shared folder."
            : null;

    public static string? PrivilegedFromProfile(RuleContext context) =>
        context.Entry.RunsPrivileged && context.Command.Target is { } path && (IsInProfile(path) || IsTemporaryOrShared(path))
            ? $"The entry runs as {context.Entry.Principal} with elevated rights, but {path} can be changed by a normal user."
            : null;

    public static string? NetworkTarget(RuleContext context) =>
        context.Target.Status == TargetStatus.NetworkPath
            ? $"{context.Target.Path} is on another machine. It was not opened."
            : null;

    public static string? Masquerade(RuleContext context)
    {
        var impostor = new[] { context.Command.Target, context.Command.HostProgram }
            .OfType<string>()
            .FirstOrDefault(path => IsImpostor(path, context.Machine.WindowsDirectory));
        return impostor is null
            ? null
            : $"{PathRules.FileName(impostor)} is a Windows program name, but this file is {impostor}.";
    }

    private static bool IsImpostor(string path, string windowsDirectory) =>
        PathRules.IsRooted(path)
        && SystemNames.Contains(PathRules.FileName(path))
        && !PathRules.IsInside(path, windowsDirectory);

    public static string? DoubleExtension(RuleContext context) =>
        DoubleExtensionPattern().IsMatch(context.ProgramName)
            ? $"{context.ProgramName} looks like a document but is a program or script."
            : null;

    private static bool IsInProfile(string path) => ProfilePattern().IsMatch(path);

    private static bool IsTemporaryOrShared(string path) => TemporaryPattern().IsMatch(path);

    [GeneratedRegex(@"^[a-z]:\\Users\\", RegexOptions.IgnoreCase)]
    private static partial Regex ProfilePattern();

    [GeneratedRegex(
        @"^[a-z]:\\(?:Temp|Windows\\Temp|Users\\Public|PerfLogs|\$Recycle\.Bin|Users\\[^\\]+\\(?:Downloads|AppData\\Local\\Temp))\\",
        RegexOptions.IgnoreCase)]
    private static partial Regex TemporaryPattern();

    [GeneratedRegex(
        @"\.(?:pdf|docx?|xlsx?|pptx?|txt|jpe?g|png|gif|mp[34]|zip|rtf)\s*\.(?:exe|scr|com|bat|cmd|vbs|vbe|js|jse|wsf|ps1|hta|pif|lnk)$",
        RegexOptions.IgnoreCase)]
    private static partial Regex DoubleExtensionPattern();
}
