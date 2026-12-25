using System.Text;

namespace Tracewarden.Core.Resolution;

public sealed record PowerShellInvocation(string? ScriptPath, string? DecodedCommand, bool Encoded, bool HiddenWindow)
{
    private static readonly HashSet<string> SwitchParameters = new(StringComparer.OrdinalIgnoreCase)
    {
        "nologo", "noexit", "sta", "mta", "noprofile", "nop", "noninteractive", "noni", "login", "l",
    };

    public static PowerShellInvocation Parse(string arguments)
    {
        var tokens = CommandTokens.Split(arguments).ToList();
        var hidden = false;
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            if (token.Length < 2 || token[0] is not ('-' or '/'))
            {
                var script = LooksLikeScript(token) ? token : null;
                return new PowerShellInvocation(script, null, false, hidden);
            }

            var name = token[1..];
            var value = index + 1 < tokens.Count ? tokens[index + 1] : null;
            if (Matches(name, "file", 1))
            {
                return new PowerShellInvocation(value, null, false, hidden);
            }

            if (Matches(name, "encodedcommand", 1) || name.Equals("ec", StringComparison.OrdinalIgnoreCase))
            {
                return new PowerShellInvocation(null, Decode(value), true, hidden);
            }

            if (Matches(name, "command", 1) || name.Equals("cwa", StringComparison.OrdinalIgnoreCase))
            {
                return new PowerShellInvocation(null, null, false, hidden);
            }

            if (Matches(name, "windowstyle", 1))
            {
                hidden = value is not null && (value == "1" || Matches(value, "hidden", 1));
            }

            if (!SwitchParameters.Contains(name))
            {
                index++;
            }
        }

        return new PowerShellInvocation(null, null, false, hidden);
    }

    private static bool Matches(string name, string parameter, int minimumLength) =>
        name.Length >= minimumLength && parameter.StartsWith(name, StringComparison.OrdinalIgnoreCase);

    private static bool LooksLikeScript(string token) => token.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase);

    private static string? Decode(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var buffer = new byte[value.Length];
        return Convert.TryFromBase64String(value, buffer, out var length) && length % 2 == 0
            ? Encoding.Unicode.GetString(buffer, 0, length)
            : null;
    }
}
