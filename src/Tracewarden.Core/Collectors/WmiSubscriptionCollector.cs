using System.Text.RegularExpressions;
using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Core.Collectors;

public sealed partial class WmiSubscriptionCollector(IWmiSubscriptionSource source) : IAutostartCollector
{
    public const string CommandConsumer = "CommandLineEventConsumer";
    public const string ScriptConsumer = "ActiveScriptEventConsumer";

    private const EntryCategory Category = EntryCategory.WmiSubscription;

    public IReadOnlyList<EntryCategory> Categories { get; } = [Category];

    public CollectorResult Collect()
    {
        var result = new CollectorResult();
        var listing = source.ReadSubscriptions();
        result.Gaps.AddRange(listing.Gaps.Select(gap => new ReadGap(Category, gap.Location, gap.Reason, gap.Detail)));
        result.NothingReadable = listing.Consumers.Count == 0 && listing.Gaps.Count > 0;

        foreach (var consumer in listing.Consumers)
        {
            result.Entries.Add(CreateEntry(consumer, BoundFilters(consumer, listing)));
        }

        return result;
    }

    private static List<WmiObject> BoundFilters(WmiObject consumer, WmiListing listing)
    {
        var filterPaths = listing.Bindings
            .Where(binding => SameNamespace(binding, consumer) && References(binding.Property("Consumer"), consumer))
            .Select(binding => binding.Property("Filter"))
            .ToList();
        return listing.Filters
            .Where(filter => SameNamespace(filter, consumer) && filterPaths.Any(path => References(path, filter)))
            .ToList();
    }

    private static EntryDraft CreateEntry(WmiObject consumer, List<WmiObject> filters)
    {
        var details = new Dictionary<string, string> { [DetailNames.ConsumerType] = consumer.ClassName };
        if (filters.Count > 0)
        {
            details[DetailNames.Filter] = string.Join("; ", filters.Select(filter => filter.Property("Name") ?? filter.RelativePath));
            details[DetailNames.Query] = string.Join("; ", filters.Select(filter => filter.Property("Query") ?? "No query"));
        }

        if (consumer.Property("ScriptText") is { } script)
        {
            details[DetailNames.Script] = script;
        }

        var command = CommandOf(consumer);
        return new EntryDraft
        {
            Category = Category,
            Name = consumer.Property("Name") ?? consumer.RelativePath,
            IdentityName = consumer.RelativePath,
            Location = consumer.Namespace,
            Command = command ?? consumer.ClassName,
            LaunchCommand = command ?? string.Empty,
            WorkingDirectory = consumer.Property("WorkingDirectory"),
            Principal = "LocalSystem",
            RunsPrivileged = true,
            Trigger = filters.Count == 0 ? "Not bound to an event" : "On a WMI event",
            State = filters.Count == 0 ? EntryState.Disabled : EntryState.Enabled,
            Details = details,
        };
    }

    private static string? CommandOf(WmiObject consumer) => consumer.ClassName switch
    {
        CommandConsumer => CommandLine(consumer),
        ScriptConsumer => consumer.Property("ScriptFileName"),
        _ => null,
    };

    private static string? CommandLine(WmiObject consumer)
    {
        var executable = consumer.Property("ExecutablePath");
        var template = consumer.Property("CommandLineTemplate");
        if (executable is null || template is null)
        {
            return template ?? executable;
        }

        var separator = template.StartsWith('"') ? template.IndexOf('"', 1) + 1 : template.IndexOf(' ', StringComparison.Ordinal);
        var arguments = separator <= 0 ? string.Empty : template[separator..].Trim();
        return $"\"{executable.Trim('"')}\" {arguments}".Trim();
    }

    private static bool SameNamespace(WmiObject left, WmiObject right) =>
        left.Namespace.Equals(right.Namespace, StringComparison.OrdinalIgnoreCase);

    private static bool References(string? path, WmiObject item) =>
        path is not null
        && NamespacePrefix().Replace(path, string.Empty).Equals(item.RelativePath, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"^\\\\[^\\]+\\[^:]+:")]
    private static partial Regex NamespacePrefix();
}
