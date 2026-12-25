using Tracewarden.Core.Collectors;
using Tracewarden.Core.Model;
using Tracewarden.Core.Resolution;
using Tracewarden.Core.Sources;

namespace Tracewarden.Core.Rules;

public sealed record RuleContext(EntryDraft Entry, ResolvedCommand Command, TargetEvidence Target, MachineContext Machine)
{
    public string ProgramName => Command.Target is null ? string.Empty : PathRules.FileName(Command.Target);

    public string FullText => $"{Entry.Command} {Command.DecodedCommand} {Detail(DetailNames.Script)}";

    public string? Detail(string name) => Entry.Details.TryGetValue(name, out var value) ? value : null;
}

public sealed record Rule(string Id, string Title, int Points, string Rationale, Func<RuleContext, string?> Explain);

public static class RuleCatalog
{
    public static IReadOnlyList<Rule> All { get; } =
    [
        new("TW101", "Target file is missing", 15,
            "An entry whose file is gone does nothing today, but anyone who can create that file gets it started.",
            FileRules.MissingTarget),
        new("TW102", "Target is not signed", 20,
            "Without a signature there is no proof of who published the program.",
            FileRules.Unsigned),
        new("TW103", "Signature does not match the file", 60,
            "The file was changed after it was signed.",
            FileRules.HashMismatch),
        new("TW104", "Signature is not trusted", 35,
            "The signature exists, but Windows does not trust the certificate behind it.",
            FileRules.UntrustedSignature),
        new("TW105", "Target could not be identified", 10,
            "The command does not lead to a file that Tracewarden can find and check.",
            FileRules.Unidentified),

        new("TW201", "Runs from a folder any user can write to", 10,
            "A program in a profile folder can be replaced without administrator rights.",
            LocationRules.UserWritable),
        new("TW202", "Runs from a temporary or shared folder", 35,
            "Installed software does not normally start from temporary, download or public folders.",
            LocationRules.TemporaryOrShared),
        new("TW203", "Privileged entry uses a user-writable file", 40,
            "A user who replaces the file gets it run with higher rights.",
            LocationRules.PrivilegedFromProfile),
        new("TW204", "Runs from a network location", 35,
            "Whoever controls the remote host controls what runs here.",
            LocationRules.NetworkTarget),
        new("TW205", "System program name outside the Windows folder", 50,
            "Malware often borrows the name of a Windows program to look familiar.",
            LocationRules.Masquerade),
        new("TW206", "Misleading double file extension", 45,
            "A name such as invoice.pdf.exe hides that the file is a program.",
            LocationRules.DoubleExtension),

        new("TW301", "Encoded PowerShell command", 45,
            "Encoding hides what the command does from a casual look.",
            CommandRules.EncodedPowerShell),
        new("TW302", "Hidden script window", 15,
            "The script is started so that the user does not see it.",
            CommandRules.HiddenWindow),
        new("TW303", "Downloads or runs remote content", 45,
            "The code that runs can change at any time without a change on this machine.",
            CommandRules.RemoteContent),
        new("TW304", "Windows tool used to run script code", 40,
            "Signed Windows tools can run arbitrary script and so avoid simple allow lists.",
            CommandRules.ProxyExecution),
        new("TW305", "Execution policy is bypassed", 10,
            "The command turns off the PowerShell script policy for itself.",
            CommandRules.PolicyBypass),
        new("TW306", "Service path has spaces and no quotes", 20,
            "Windows tries each shorter path first, so a file planted there would run in place of the service.",
            CommandRules.UnquotedServicePath),

        new("TW401", "Winlogon shell or sign-in program changed", 60,
            "These values decide what runs for every sign-in and are rarely changed by normal software.",
            HijackRules.WinlogonChanged),
        new("TW402", "Legacy Winlogon extension", 40,
            "This extension point is not used by current Windows versions.",
            HijackRules.WinlogonExtension),
        new("TW403", "Program start is redirected", 35,
            "A debugger entry makes Windows start another program in place of the named one.",
            HijackRules.DebuggerRedirect),
        new("TW404", "Sign-in screen tool is redirected", 45,
            "Accessibility tools can be started from the lock screen with system rights.",
            HijackRules.AccessibilityRedirect),
        new("TW405", "Library or monitor attached to a program", 35,
            "The attached code runs whenever the named program starts or exits.",
            HijackRules.AttachedCode),
        new("TW406", "WMI event runs a command or script", 45,
            "This persistence method is invisible in the usual startup lists.",
            HijackRules.WmiExecution),
        new("TW407", "User setting replaces a system COM class", 45,
            "A per-user registration makes a scheduled task load a different file from the one Windows registered.",
            HijackRules.ComOverride),
    ];

    public static IReadOnlyList<Finding> Evaluate(RuleContext context) =>
        All.Select(rule => (Rule: rule, Reason: rule.Explain(context)))
            .Where(match => match.Reason is not null)
            .Select(match => new Finding(match.Rule.Id, match.Rule.Title, match.Rule.Points, match.Reason!))
            .ToList();
}

public static class RiskScale
{
    public const int Maximum = 100;

    public static int Score(IEnumerable<Finding> findings) => Math.Min(Maximum, findings.Sum(finding => finding.Points));

    public static RiskLevel LevelOf(int score) => score switch
    {
        <= 0 => RiskLevel.Clear,
        < 20 => RiskLevel.Notice,
        < 45 => RiskLevel.Review,
        < 70 => RiskLevel.High,
        _ => RiskLevel.Critical,
    };
}
