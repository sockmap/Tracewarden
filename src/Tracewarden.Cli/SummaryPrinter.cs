using Tracewarden.Core.Comparison;
using Tracewarden.Core.Model;

namespace Tracewarden.Cli;

public sealed class SummaryPrinter(TextWriter output)
{
    private const int MaximumRows = 15;

    public void Print(Snapshot snapshot)
    {
        var rights = snapshot.Machine.Elevated ? "with administrator rights" : "without administrator rights";
        output.WriteLine($"{Clean(snapshot.Machine.Name)}, {snapshot.Entries.Count} entries, read {rights}");
        output.WriteLine();
        foreach (var coverage in snapshot.Coverage)
        {
            var gaps = coverage.GapCount == 0 ? string.Empty : $", {coverage.GapCount} not read";
            output.WriteLine($"  {coverage.Category,-16} {coverage.EntryCount,5}  {coverage.Status}{gaps}");
        }

        output.WriteLine();
        output.WriteLine($"  {string.Join("   ", Enum.GetValues<RiskLevel>().Reverse().Select(level => $"{level} {snapshot.Entries.Count(entry => entry.Level == level)}"))}");
        PrintFindings(snapshot.Entries.Where(entry => entry.Level >= RiskLevel.Review).ToList());
        PrintGaps(snapshot.Gaps);
    }

    public void Print(SnapshotDiff diff)
    {
        foreach (var warning in diff.Warnings)
        {
            output.WriteLine($"Note: {Clean(warning)}");
        }

        output.WriteLine($"Added {diff.Added.Count}, removed {diff.Removed.Count}, changed {diff.Changed.Count}, uncertain {diff.Uncertain.Count}, unchanged {diff.UnchangedCount}");
        PrintRows(diff.Added, entry => $"  + {Describe(entry)}");
        PrintRows(diff.Removed, entry => $"  - {Describe(entry)}");
        PrintRows(diff.Changed, change => $"  ~ {Describe(change.After)}: {string.Join(", ", change.Fields.Select(field => field.Field))}");
        PrintRows(diff.Uncertain, item => $"  ? {Describe(item.Entry)} ({item.Direction})");
    }

    private void PrintFindings(List<AutostartEntry> entries)
    {
        if (entries.Count == 0)
        {
            return;
        }

        output.WriteLine();
        output.WriteLine("Entries to look at first");
        foreach (var entry in entries.Take(MaximumRows))
        {
            output.WriteLine($"  {entry.Score,3} {entry.Level,-8} {Describe(entry)}");
            foreach (var finding in entry.Findings)
            {
                output.WriteLine($"      {finding.RuleId} +{finding.Points} {Clean(finding.Reason)}");
            }
        }

        PrintRemainder(entries.Count);
    }

    private void PrintGaps(IReadOnlyList<ReadGap> gaps)
    {
        if (gaps.Count == 0)
        {
            return;
        }

        output.WriteLine();
        output.WriteLine("Could not read");
        PrintRows(gaps, gap => $"  {gap.Category}: {Clean(gap.Location)} - {Clean(gap.Detail)}");
    }

    private void PrintRows<T>(IReadOnlyList<T> items, Func<T, string> format)
    {
        foreach (var item in items.Take(MaximumRows))
        {
            output.WriteLine(format(item));
        }

        PrintRemainder(items.Count);
    }

    private void PrintRemainder(int count)
    {
        if (count > MaximumRows)
        {
            output.WriteLine($"  and {count - MaximumRows} more in the report");
        }
    }

    private static string Describe(AutostartEntry entry) => $"{entry.Category} {Clean(entry.Name)}";

    private static string Clean(string text) =>
        new(text.Select(character => char.IsControl(character) ? ' ' : character).ToArray());
}
