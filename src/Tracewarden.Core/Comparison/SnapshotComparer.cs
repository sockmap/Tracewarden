using Tracewarden.Core.Model;

namespace Tracewarden.Core.Comparison;

public sealed record SnapshotLabel(DateTimeOffset CapturedAt, MachineInfo Machine, int EntryCount, int GapCount);

public sealed record FieldChange(string Field, string Before, string After);

public sealed record EntryChange(AutostartEntry Before, AutostartEntry After, IReadOnlyList<FieldChange> Fields);

public sealed record UncertainEntry(AutostartEntry Entry, string Direction, string Reason);

public sealed record SnapshotDiff(
    SnapshotLabel Before,
    SnapshotLabel After,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<AutostartEntry> Added,
    IReadOnlyList<AutostartEntry> Removed,
    IReadOnlyList<EntryChange> Changed,
    IReadOnlyList<UncertainEntry> Uncertain,
    int UnchangedCount)
{
    public bool HasDifferences => Added.Count + Removed.Count + Changed.Count + Uncertain.Count > 0;
}

public static class SnapshotComparer
{
    public static SnapshotDiff Compare(Snapshot before, Snapshot after)
    {
        var earlier = before.Entries.ToDictionary(entry => entry.Id);
        var later = after.Entries.ToDictionary(entry => entry.Id);
        var blindBefore = NewlyBlindCategories(after, before);
        var blindAfter = NewlyBlindCategories(before, after);

        var added = after.Entries.Where(entry => !earlier.ContainsKey(entry.Id)).ToList();
        var removed = before.Entries.Where(entry => !later.ContainsKey(entry.Id)).ToList();
        var changed = before.Entries
            .Where(entry => later.ContainsKey(entry.Id))
            .Select(entry => new EntryChange(entry, later[entry.Id], Differences(entry, later[entry.Id])))
            .Where(change => change.Fields.Count > 0)
            .ToList();
        var uncertain = added
            .Where(entry => blindBefore.Contains(entry.Category))
            .Select(entry => new UncertainEntry(entry, "added", "The earlier snapshot could not read all of this area, so the entry may have existed before."))
            .Concat(removed
                .Where(entry => blindAfter.Contains(entry.Category))
                .Select(entry => new UncertainEntry(entry, "removed", "The later snapshot could not read all of this area, so the entry may still exist.")))
            .ToList();

        return new SnapshotDiff(
            Label(before),
            Label(after),
            Warnings(before, after),
            added.Where(entry => !blindBefore.Contains(entry.Category)).ToList(),
            removed.Where(entry => !blindAfter.Contains(entry.Category)).ToList(),
            changed,
            uncertain,
            before.Entries.Count - removed.Count - changed.Count);
    }

    private static HashSet<EntryCategory> NewlyBlindCategories(Snapshot reference, Snapshot candidate)
    {
        var known = reference.Gaps.Select(gap => (gap.Category, gap.Location)).ToHashSet();
        var blind = candidate.Gaps
            .Where(gap => !known.Contains((gap.Category, gap.Location)))
            .Select(gap => gap.Category)
            .ToHashSet();
        blind.UnionWith(reference.Coverage.Select(item => item.Category).Except(candidate.Coverage.Select(item => item.Category)));
        if (blind.Contains(EntryCategory.Service))
        {
            blind.Add(EntryCategory.Driver);
        }

        return blind;
    }

    private static SnapshotLabel Label(Snapshot snapshot) =>
        new(snapshot.CapturedAt, snapshot.Machine, snapshot.Entries.Count, snapshot.Gaps.Count);

    private static List<string> Warnings(Snapshot before, Snapshot after)
    {
        var warnings = new List<string>();
        if (!before.Machine.Name.Equals(after.Machine.Name, StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add($"The snapshots come from different machines: {before.Machine.Name} and {after.Machine.Name}.");
        }

        if (before.Machine.Elevated != after.Machine.Elevated)
        {
            warnings.Add("Only one of the snapshots was taken with administrator rights, so they do not cover the same areas.");
        }

        if (before.CapturedAt > after.CapturedAt)
        {
            warnings.Add("The first snapshot is newer than the second. Additions and removals are reversed.");
        }

        return warnings;
    }

    private static List<FieldChange> Differences(AutostartEntry before, AutostartEntry after)
    {
        var changes = new List<FieldChange>();
        AddWhenDifferent(changes, "Command", before.Command, after.Command);
        AddWhenDifferent(changes, "State", before.State.ToString(), after.State.ToString());
        AddWhenDifferent(changes, "Runs as", before.Principal, after.Principal);
        AddWhenDifferent(changes, "Trigger", before.Trigger, after.Trigger);
        AddWhenDifferent(changes, "Target", before.Target.Path, after.Target.Path);
        AddWhenDifferent(changes, "Target status", before.Target.Status.ToString(), after.Target.Status.ToString());
        if (before.Target.Status == TargetStatus.Present && after.Target.Status == TargetStatus.Present)
        {
            AddWhenDifferent(changes, "SHA-256", before.Target.Sha256, after.Target.Sha256);
            AddWhenDifferent(changes, "Signature", before.Target.Signature.Status.ToString(), after.Target.Signature.Status.ToString());
            AddWhenDifferent(changes, "Publisher", before.Target.Signature.Publisher, after.Target.Signature.Publisher);
        }

        foreach (var name in before.Details.Keys.Union(after.Details.Keys).Order(StringComparer.Ordinal))
        {
            AddWhenDifferent(changes, name, before.Details.GetValueOrDefault(name), after.Details.GetValueOrDefault(name));
        }

        return changes;
    }

    private static void AddWhenDifferent(List<FieldChange> changes, string field, string? before, string? after)
    {
        if (!string.Equals(before, after, StringComparison.Ordinal))
        {
            changes.Add(new FieldChange(field, before ?? "None", after ?? "None"));
        }
    }
}
