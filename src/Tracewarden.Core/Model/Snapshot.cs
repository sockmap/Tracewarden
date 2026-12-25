namespace Tracewarden.Core.Model;

public sealed record Snapshot
{
    public const int CurrentSchemaVersion = 1;

    public required int SchemaVersion { get; init; }
    public required string ToolVersion { get; init; }
    public required DateTimeOffset CapturedAt { get; init; }
    public required MachineInfo Machine { get; init; }
    public required IReadOnlyList<Coverage> Coverage { get; init; }
    public required IReadOnlyList<ReadGap> Gaps { get; init; }
    public required IReadOnlyList<AutostartEntry> Entries { get; init; }
}

public sealed record MachineInfo(string Name, string User, string OperatingSystem, bool Elevated);

public sealed record Coverage(EntryCategory Category, CoverageStatus Status, int EntryCount, int GapCount);

public sealed record ReadGap(EntryCategory Category, string Location, GapReason Reason, string Detail);

public sealed record AutostartEntry
{
    public required string Id { get; init; }
    public required EntryCategory Category { get; init; }
    public required string Name { get; init; }
    public required string Location { get; init; }
    public required string Command { get; init; }
    public required EntryState State { get; init; }
    public required string Principal { get; init; }
    public required string Trigger { get; init; }
    public required string? HostProgram { get; init; }
    public required string? DecodedCommand { get; init; }
    public required TargetEvidence Target { get; init; }
    public required int Score { get; init; }
    public required RiskLevel Level { get; init; }
    public required IReadOnlyList<Finding> Findings { get; init; }
    public required IReadOnlyDictionary<string, string> Details { get; init; }
}

public sealed record TargetEvidence(
    TargetStatus Status,
    string? Path,
    string? Sha256,
    long? Size,
    DateTimeOffset? ModifiedAt,
    SignatureInfo Signature,
    string? Note);

public sealed record SignatureInfo(SignatureStatus Status, string? Publisher, string? Source, string? Detail)
{
    public static SignatureInfo NotChecked { get; } = new(SignatureStatus.NotChecked, null, null, null);
}

public sealed record Finding(string RuleId, string Title, int Points, string Reason);
