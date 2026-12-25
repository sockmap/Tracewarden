using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Tracewarden.Core.Collectors;
using Tracewarden.Core.Model;
using Tracewarden.Core.Resolution;
using Tracewarden.Core.Rules;
using Tracewarden.Core.Sources;

namespace Tracewarden.Core;

public sealed record AuditSources(
    MachineContext Machine,
    IRegistrySource Registry,
    IFileSource Files,
    ISignatureSource Signatures,
    IScheduledTaskSource Tasks,
    IWmiSubscriptionSource Wmi);

public sealed class Auditor(AuditSources sources, TimeProvider clock)
{
    private readonly CommandResolver _resolver = new(sources.Machine, sources.Files);

    public static string ToolVersion { get; } =
        typeof(Auditor).Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version ?? "0.0.0.0";

    public Snapshot Run(CancellationToken cancellation = default)
    {
        var categories = Enum.GetValues<EntryCategory>().ToHashSet();
        return Run(categories, cancellation);
    }

    public Snapshot Run(IReadOnlySet<EntryCategory> categories, CancellationToken cancellation = default)
    {
        var collectors = CreateCollectors().Where(collector => collector.Categories.Any(categories.Contains)).ToList();
        var results = collectors.Select(collector => Collect(collector, cancellation)).ToList();
        var drafts = results
            .SelectMany(result => result.Entries)
            .Where(draft => categories.Contains(draft.Category))
            .ToList();
        var gaps = results.SelectMany(result => result.Gaps).Where(gap => categories.Contains(gap.Category)).Distinct().ToList();
        var entries = AssignIds(drafts, Examine(drafts, cancellation));

        return new Snapshot
        {
            SchemaVersion = Snapshot.CurrentSchemaVersion,
            ToolVersion = ToolVersion,
            CapturedAt = clock.GetUtcNow(),
            Machine = sources.Machine.Info,
            Coverage = collectors.Zip(results).SelectMany(pair => Summarize(pair.First, pair.Second, categories)).ToList(),
            Gaps = gaps,
            Entries = entries.OrderByDescending(entry => entry.Score).ThenBy(entry => entry.Category).ThenBy(entry => entry.Id, StringComparer.Ordinal).ToList(),
        };
    }

    private IAutostartCollector[] CreateCollectors()
    {
        var users = new UserDirectory(sources.Machine, sources.Registry);
        return
        [
            new RunKeyCollector(sources.Registry, users),
            new StartupFolderCollector(sources.Machine, sources.Registry, sources.Files, users),
            new ServiceCollector(sources.Machine, sources.Registry),
            new ScheduledTaskCollector(sources.Machine, sources.Registry, sources.Tasks),
            new WinlogonCollector(sources.Registry, users),
            new ImageHijackCollector(sources.Registry),
            new WmiSubscriptionCollector(sources.Wmi),
        ];
    }

    private static CollectorResult Collect(IAutostartCollector collector, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        return collector.Collect();
    }

    private static IEnumerable<Coverage> Summarize(IAutostartCollector collector, CollectorResult result, IReadOnlySet<EntryCategory> categories)
    {
        foreach (var category in collector.Categories.Where(categories.Contains))
        {
            var gaps = result.Gaps.Distinct().Count(gap => gap.Category == category);
            var status = result.NothingReadable
                ? CoverageStatus.Unavailable
                : gaps > 0 ? CoverageStatus.Partial : CoverageStatus.Complete;
            yield return new Coverage(category, status, result.Entries.Count(entry => entry.Category == category), gaps);
        }
    }

    private AutostartEntry[] Examine(List<EntryDraft> drafts, CancellationToken cancellation)
    {
        var commands = drafts.Select(Resolve).ToArray();
        var paths = commands
            .Where(command => command.Kind == ResolutionKind.File)
            .Select(command => command.Target!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var evidence = paths
            .AsParallel()
            .WithCancellation(cancellation)
            .Select(path => (Path: path, Evidence: Inspect(path)))
            .ToDictionary(item => item.Path, item => item.Evidence, StringComparer.OrdinalIgnoreCase);
        return drafts.Select((draft, index) => CreateEntry(draft, commands[index], evidence)).ToArray();
    }

    private ResolvedCommand Resolve(EntryDraft draft)
    {
        var launch = draft.LaunchCommand ?? draft.Command;
        if (draft.PayloadPath is not null)
        {
            var payload = _resolver.ResolveFile(draft.PayloadPath, draft.Profile);
            var host = draft.PayloadPath == launch ? null : _resolver.Resolve(launch, draft.Profile).Target;
            return payload with { HostProgram = host == payload.Target ? null : host };
        }

        if (draft.IsFileReference)
        {
            return _resolver.ResolveFile(launch, draft.Profile);
        }

        return launch.Length == 0
            ? new ResolvedCommand(ResolutionKind.Inline, null, null, string.Empty, null, false)
            : _resolver.Resolve(launch, draft.Profile, draft.WorkingDirectory);
    }

    private TargetEvidence Inspect(string path)
    {
        var facts = sources.Files.Inspect(path);
        var signature = facts.Status == TargetStatus.Present ? sources.Signatures.Verify(path) : SignatureInfo.NotChecked;
        return new TargetEvidence(facts.Status, path, facts.Sha256, facts.Size, facts.ModifiedAt, signature, facts.Note);
    }

    private AutostartEntry CreateEntry(EntryDraft draft, ResolvedCommand command, Dictionary<string, TargetEvidence> evidence)
    {
        var target = command.Kind switch
        {
            ResolutionKind.File => evidence[command.Target!],
            ResolutionKind.NetworkPath => WithoutFile(TargetStatus.NetworkPath, command.Target, "Network files are never opened."),
            ResolutionKind.Inline when draft.UnidentifiedNote is not null => WithoutFile(TargetStatus.Unresolved, null, draft.UnidentifiedNote),
            ResolutionKind.Inline => WithoutFile(TargetStatus.NotApplicable, null, "The entry does not start a separate file."),
            _ when command.Target is not null && PathRules.IsRooted(command.Target) => UnlocatedFile(command.Target),
            _ => WithoutFile(TargetStatus.Unresolved, command.Target, "No matching file was found in the search path."),
        };
        var findings = RuleCatalog.Evaluate(new RuleContext(draft, command, target, sources.Machine));
        var score = RiskScale.Score(findings);

        return new AutostartEntry
        {
            Id = string.Empty,
            Category = draft.Category,
            Name = draft.Name,
            Location = draft.Location,
            Command = draft.Command,
            State = draft.State,
            Principal = draft.Principal,
            Trigger = draft.Trigger,
            HostProgram = command.HostProgram,
            DecodedCommand = command.DecodedCommand,
            Target = target,
            Score = score,
            Level = RiskScale.LevelOf(score),
            Findings = findings,
            Details = draft.Details,
        };
    }

    private TargetEvidence UnlocatedFile(string path)
    {
        var normalized = PathRules.Normalize(path);
        if (normalized is null)
        {
            return WithoutFile(TargetStatus.Unresolved, path, "The path is not a valid file path.");
        }

        var facts = sources.Files.Inspect(normalized);
        return new TargetEvidence(facts.Status, normalized, facts.Sha256, facts.Size, facts.ModifiedAt, SignatureInfo.NotChecked, facts.Note);
    }

    private static TargetEvidence WithoutFile(TargetStatus status, string? path, string note) =>
        new(status, path, null, null, null, SignatureInfo.NotChecked, note);

    private static List<AutostartEntry> AssignIds(List<EntryDraft> drafts, AutostartEntry[] entries)
    {
        var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        var identified = new List<AutostartEntry>(entries.Length);
        for (var index = 0; index < entries.Length; index++)
        {
            var identity = drafts[index].Identity;
            var count = occurrences.GetValueOrDefault(identity) + 1;
            occurrences[identity] = count;
            identified.Add(entries[index] with { Id = Hash(count == 1 ? identity : $"{identity}#{count}") });
        }

        return identified;
    }

    private static string Hash(string identity) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)), 0, 12).ToLowerInvariant();
}
