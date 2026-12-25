using Tracewarden.Core.Model;
using Tracewarden.Core.Resolution;

namespace Tracewarden.Core.Rules;

internal static class FileRules
{
    public static string? MissingTarget(RuleContext context) =>
        context.Target.Status == TargetStatus.Missing ? $"{context.Target.Path} does not exist." : null;

    public static string? Unsigned(RuleContext context) =>
        context.Target.Signature.Status == SignatureStatus.NotSigned
            ? $"{context.ProgramName} has no embedded signature and is not listed in a Windows catalog."
            : null;

    public static string? HashMismatch(RuleContext context) =>
        context.Target.Signature.Status == SignatureStatus.HashMismatch
            ? $"The content of {context.ProgramName} differs from what its publisher signed."
            : null;

    public static string? UntrustedSignature(RuleContext context) => context.Target.Signature.Status switch
    {
        SignatureStatus.UntrustedChain => $"{Signer(context)} is not trusted by this machine.",
        SignatureStatus.Expired => $"{Signer(context)} has expired and the signature has no valid timestamp.",
        SignatureStatus.Revoked => $"{Signer(context)} was revoked.",
        SignatureStatus.Distrusted => $"{Signer(context)} is explicitly blocked on this machine.",
        _ => null,
    };

    public static string? Unidentified(RuleContext context) =>
        context.Command.Kind == ResolutionKind.Unresolved && context.Target.Status == TargetStatus.Unresolved
            ? $"No file was found for \"{context.Entry.Command}\"."
            : null;

    private static string Signer(RuleContext context) =>
        context.Target.Signature.Publisher is { } publisher ? $"The certificate of {publisher}" : "The signing certificate";
}
