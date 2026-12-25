namespace Tracewarden.Core.Sources;

public enum ReadStatus
{
    Found,
    Missing,
    Denied,
    Failed,
}

public sealed record ReadOutcome<T>(ReadStatus Status, T? Value, string? Detail)
    where T : class;

public static class ReadOutcome
{
    public static ReadOutcome<T> Found<T>(T value) where T : class => new(ReadStatus.Found, value, null);

    public static ReadOutcome<T> Missing<T>() where T : class => new(ReadStatus.Missing, null, null);

    public static ReadOutcome<T> Denied<T>(string detail) where T : class => new(ReadStatus.Denied, null, detail);

    public static ReadOutcome<T> Failed<T>(string detail) where T : class => new(ReadStatus.Failed, null, detail);
}
