using Tracewarden.Core.Model;

namespace Tracewarden.Core.Collectors;

public sealed record EntryDraft
{
    public required EntryCategory Category { get; init; }
    public required string Name { get; init; }
    public required string Location { get; init; }
    public required string Command { get; init; }
    public required string Principal { get; init; }
    public required string Trigger { get; init; }
    public EntryState State { get; init; } = EntryState.Enabled;
    public string? IdentityName { get; init; }
    public string? LaunchCommand { get; init; }
    public string? PayloadPath { get; init; }
    public string? WorkingDirectory { get; init; }
    public string? Profile { get; init; }
    public string? UnidentifiedNote { get; init; }
    public bool RunsPrivileged { get; init; }
    public bool IsFileReference { get; init; }
    public IReadOnlyDictionary<string, string> Details { get; init; } = new Dictionary<string, string>();

    public string Identity => $"{Category}|{Location}|{IdentityName ?? Name}".ToLowerInvariant();
}

public sealed class CollectorResult
{
    public List<EntryDraft> Entries { get; } = [];

    public List<ReadGap> Gaps { get; } = [];

    public bool NothingReadable { get; set; }
}

public interface IAutostartCollector
{
    IReadOnlyList<EntryCategory> Categories { get; }

    CollectorResult Collect();
}

public static class DetailNames
{
    public const string Decoded = "Decoded command";
    public const string ServiceType = "Service type";
    public const string StartType = "Start type";
    public const string Account = "Account";
    public const string ValueName = "Registry value";
    public const string Hidden = "Hidden";
    public const string ConsumerType = "Consumer type";
    public const string Filter = "Event filter";
    public const string Query = "Event query";
    public const string Script = "Script text";
    public const string HijackKind = "Hijack kind";
    public const string ServiceLibrary = "Service library";
    public const string ComClass = "COM class";
    public const string ComOverride = "Per-user COM override";
}
