using System.Text.Json;
using System.Text.Json.Serialization;
using Tracewarden.Core.Model;

namespace Tracewarden.Core.Reporting;

public sealed class SnapshotFormatException : Exception
{
    public SnapshotFormatException(string message)
        : base(message)
    {
    }

    public SnapshotFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public SnapshotFormatException()
    {
    }
}

public static class SnapshotSerializer
{
    public const long MaximumFileLength = 128L * 1024 * 1024;

    public static JsonSerializerOptions Options { get; } = CreateOptions(indented: true);

    public static JsonSerializerOptions CompactOptions { get; } = CreateOptions(indented: false);

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static Snapshot Load(string path)
    {
        if (new FileInfo(path).Length > MaximumFileLength)
        {
            throw new SnapshotFormatException($"{path} is larger than {MaximumFileLength / 1024 / 1024} MB.");
        }

        return Parse(File.ReadAllText(path));
    }

    public static Snapshot Parse(string json)
    {
        Snapshot? snapshot;
        try
        {
            snapshot = JsonSerializer.Deserialize<Snapshot>(json, Options);
        }
        catch (JsonException exception)
        {
            throw new SnapshotFormatException($"The file is not a Tracewarden snapshot: {exception.Message}", exception);
        }

        return Validate(snapshot);
    }

    private static Snapshot Validate(Snapshot? snapshot)
    {
        if (snapshot is null)
        {
            throw new SnapshotFormatException("The file is not a Tracewarden snapshot: it is empty.");
        }

        if (snapshot.SchemaVersion != Snapshot.CurrentSchemaVersion)
        {
            throw new SnapshotFormatException(
                $"The snapshot uses schema version {snapshot.SchemaVersion}. This version reads {Snapshot.CurrentSchemaVersion}.");
        }

        if (!IsComplete(snapshot))
        {
            throw new SnapshotFormatException("The file is not a complete Tracewarden snapshot: required fields are empty.");
        }

        if (snapshot.Entries.Select(entry => entry.Id).Distinct().Count() != snapshot.Entries.Count)
        {
            throw new SnapshotFormatException("The snapshot contains the same entry more than once.");
        }

        return snapshot;
    }

    private static bool IsComplete(Snapshot snapshot) =>
        snapshot is { Machine: { Name: not null, User: not null }, Coverage: not null, Gaps: not null }
        && (IEnumerable<AutostartEntry>?)snapshot.Entries is not null
        && snapshot.Coverage.All(coverage => (object?)coverage is not null)
        && snapshot.Gaps.All(gap => gap is { Location: not null, Detail: not null })
        && snapshot.Entries.All(IsComplete);

    private static bool IsComplete(AutostartEntry? entry) =>
        entry is
        {
            Id: not null,
            Name: not null,
            Location: not null,
            Command: not null,
            Principal: not null,
            Trigger: not null,
            Target.Signature: not null,
            Findings: not null,
            Details: not null,
        }
        && entry.Findings.All(finding => finding is { RuleId: not null, Title: not null, Reason: not null })
        && entry.Details.Values.All(value => value is not null);

    private static JsonSerializerOptions CreateOptions(bool indented)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            WriteIndented = indented,
            NumberHandling = JsonNumberHandling.Strict,
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
