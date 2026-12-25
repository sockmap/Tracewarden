using Tracewarden.Core.Sources;

namespace Tracewarden.Fixtures;

public sealed class InMemoryTasks : IScheduledTaskSource
{
    public List<RegisteredTask> Tasks { get; } = [];

    public List<SourceGap> Gaps { get; } = [];

    public TaskListing ReadTasks() => new(Tasks, Gaps);
}

public sealed class InMemoryWmi : IWmiSubscriptionSource
{
    public const string Subscription = @"root\subscription";

    public List<WmiObject> Filters { get; } = [];

    public List<WmiObject> Consumers { get; } = [];

    public List<WmiObject> Bindings { get; } = [];

    public List<SourceGap> Gaps { get; } = [];

    public WmiListing ReadSubscriptions() => new(Filters, Consumers, Bindings, Gaps);

    public InMemoryWmi AddBound(string consumerClass, string name, string query, params (string Name, string Value)[] properties)
    {
        var filter = $"__EventFilter.Name=\"{name} Filter\"";
        var consumer = $"{consumerClass}.Name=\"{name}\"";
        Filters.Add(Create("__EventFilter", filter, ("Name", $"{name} Filter"), ("Query", query)));
        AddConsumer(consumerClass, name, properties);
        Bindings.Add(Create("__FilterToConsumerBinding", "binding", ("Filter", $@"\\.\root\subscription:{filter}"), ("Consumer", consumer)));
        return this;
    }

    public InMemoryWmi AddConsumer(string consumerClass, string name, params (string Name, string Value)[] properties)
    {
        Consumers.Add(Create(consumerClass, $"{consumerClass}.Name=\"{name}\"", [("Name", name), .. properties]));
        return this;
    }

    private static WmiObject Create(string className, string relativePath, params (string Name, string Value)[] properties) =>
        new(Subscription, className, relativePath, properties.ToDictionary(property => property.Name, property => property.Value));
}
