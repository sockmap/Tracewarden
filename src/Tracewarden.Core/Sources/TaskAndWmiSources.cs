using Tracewarden.Core.Model;

namespace Tracewarden.Core.Sources;

public sealed record RegisteredTask(string Path, string Xml, bool Enabled);

public sealed record SourceGap(string Location, GapReason Reason, string Detail);

public sealed record TaskListing(IReadOnlyList<RegisteredTask> Tasks, IReadOnlyList<SourceGap> Gaps);

public interface IScheduledTaskSource
{
    TaskListing ReadTasks();
}

public sealed record WmiObject(string Namespace, string ClassName, string RelativePath, IReadOnlyDictionary<string, string> Properties)
{
    public string? Property(string name) =>
        Properties.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
}

public sealed record WmiListing(
    IReadOnlyList<WmiObject> Filters,
    IReadOnlyList<WmiObject> Consumers,
    IReadOnlyList<WmiObject> Bindings,
    IReadOnlyList<SourceGap> Gaps);

public interface IWmiSubscriptionSource
{
    WmiListing ReadSubscriptions();
}
