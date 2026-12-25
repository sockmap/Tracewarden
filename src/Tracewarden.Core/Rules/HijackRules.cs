using Tracewarden.Core.Collectors;
using Tracewarden.Core.Model;
using Tracewarden.Core.Resolution;

namespace Tracewarden.Core.Rules;

internal static class HijackRules
{
    private static readonly HashSet<string> SignInTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "sethc.exe", "utilman.exe", "osk.exe", "magnify.exe", "narrator.exe", "displayswitch.exe", "atbroker.exe",
    };

    public static string? WinlogonChanged(RuleContext context)
    {
        if (context.Entry.Category != EntryCategory.Winlogon)
        {
            return null;
        }

        var name = context.Detail(DetailNames.ValueName);
        var expected = name switch
        {
            "Shell" => $@"{context.Machine.WindowsDirectory}\explorer.exe",
            "Userinit" => $@"{context.Machine.SystemDirectory}\userinit.exe",
            _ => null,
        };
        if (expected is null)
        {
            return null;
        }

        var isDefault = expected.Equals(context.Command.Target, StringComparison.OrdinalIgnoreCase) && context.Command.Arguments.Length == 0;
        return isDefault ? null : $"{name} is \"{context.Entry.Command}\". Windows sets it to {PathRules.FileName(expected)}.";
    }

    public static string? WinlogonExtension(RuleContext context) =>
        context.Entry.Category == EntryCategory.Winlogon
        && context.Detail(DetailNames.ValueName) is "Taskman" or "AppSetup" or "GinaDLL" or "DllName"
            ? $"{context.Detail(DetailNames.ValueName)} is set to \"{context.Entry.Command}\"."
            : null;

    public static string? DebuggerRedirect(RuleContext context) =>
        Kind(context) == ImageHijackCollector.Debugger
            ? $"Starting {context.Entry.Name} runs \"{context.Entry.Command}\"."
            : null;

    public static string? AccessibilityRedirect(RuleContext context) =>
        Kind(context) == ImageHijackCollector.Debugger && SignInTools.Contains(PathRules.FileName(context.Entry.Name))
            ? $"{context.Entry.Name} can be started before anyone signs in."
            : null;

    public static string? AttachedCode(RuleContext context) => Kind(context) switch
    {
        ImageHijackCollector.Verifier => $"{context.Entry.Command} is loaded into {context.Entry.Name}.",
        ImageHijackCollector.ExitMonitor => $"\"{context.Entry.Command}\" runs when {context.Entry.Name} exits.",
        _ => null,
    };

    public static string? WmiExecution(RuleContext context)
    {
        if (context.Detail(DetailNames.ConsumerType) is not (WmiSubscriptionCollector.CommandConsumer or WmiSubscriptionCollector.ScriptConsumer))
        {
            return null;
        }

        return context.Detail(DetailNames.Query) is { } query
            ? $"{context.Entry.Name} runs when this event query matches: {query}"
            : $"{context.Entry.Name} can run code, but it is not bound to an event at the moment.";
    }

    public static string? ComOverride(RuleContext context) =>
        context.Detail(DetailNames.ComOverride) is { } change ? $"{change}." : null;

    private static string? Kind(RuleContext context) => context.Detail(DetailNames.HijackKind);
}
