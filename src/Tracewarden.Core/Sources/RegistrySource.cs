using System.Globalization;

namespace Tracewarden.Core.Sources;

public enum RegistryRoot
{
    LocalMachine,
    Users,
}

public sealed record RegistryPath(RegistryRoot Root, string SubPath)
{
    public RegistryPath Child(string name) => this with { SubPath = SubPath.Length == 0 ? name : $@"{SubPath}\{name}" };

    public override string ToString()
    {
        var prefix = Root == RegistryRoot.LocalMachine ? "HKLM" : "HKU";
        return SubPath.Length == 0 ? prefix : $@"{prefix}\{SubPath}";
    }
}

public sealed record RegistryKeyData(IReadOnlyDictionary<string, object> Values, IReadOnlyList<string> SubKeys)
{
    public string? Text(string name) => Values.TryGetValue(name, out var value) ? ToText(value) : null;

    public int? Number(string name) => Values.TryGetValue(name, out var value) && value is int number ? number : null;

    public byte[]? Bytes(string name) => Values.TryGetValue(name, out var value) ? value as byte[] : null;

    public static string? ToText(object value) => value switch
    {
        string text => text.TrimEnd('\0'),
        string[] lines => string.Join(' ', lines),
        int number => number.ToString(CultureInfo.InvariantCulture),
        long number => number.ToString(CultureInfo.InvariantCulture),
        _ => null,
    };
}

public interface IRegistrySource
{
    ReadOutcome<RegistryKeyData> Read(RegistryPath path);
}
