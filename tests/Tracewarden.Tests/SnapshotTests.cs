using System.Text.Json;
using Tracewarden.Core.Comparison;
using Tracewarden.Core.Model;
using Tracewarden.Core.Reporting;
using Tracewarden.Fixtures;

namespace Tracewarden.Tests;

public sealed class SnapshotTests
{
    [Fact]
    public void RoundTripsThroughJson()
    {
        var json = SnapshotSerializer.Serialize(SampleScenario.Later());

        Assert.Equal(json, SnapshotSerializer.Serialize(SnapshotSerializer.Parse(json)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"schemaVersion\":1")]
    public void RejectsOtherJson(string json)
    {
        Assert.Throws<SnapshotFormatException>(() => SnapshotSerializer.Parse(json));
    }

    [Theory]
    [InlineData("\"schemaVersion\": 1", "\"schemaVersion\": 2")]
    [InlineData("\"category\": \"runKey\"", "\"category\": \"other\"")]
    [InlineData("\"category\": \"runKey\"", "\"category\": 3")]
    [InlineData("\"entries\": [", "\"entries\": [null,")]
    [InlineData("\"gaps\": [", "\"gaps\": [null,")]
    [InlineData("\"coverage\": [", "\"coverage\": [null,")]
    [InlineData("\"principal\": \"robin\"", "\"principal\": null")]
    public void RejectsDamagedSnapshots(string original, string damaged)
    {
        var json = SnapshotSerializer.Serialize(SampleScenario.Baseline());
        Assert.Contains(original, json, StringComparison.Ordinal);

        Assert.Throws<SnapshotFormatException>(() => SnapshotSerializer.Parse(json.Replace(original, damaged, StringComparison.Ordinal)));
    }

    [Fact]
    public void RejectsDuplicateEntries()
    {
        var snapshot = SampleScenario.Baseline();
        var duplicated = snapshot with { Entries = [snapshot.Entries[0], .. snapshot.Entries] };

        Assert.Throws<SnapshotFormatException>(() => SnapshotSerializer.Parse(SnapshotSerializer.Serialize(duplicated)));
    }

    [Fact]
    public void IdenticalSnapshotsHaveNoDifferences()
    {
        var diff = SnapshotComparer.Compare(SampleScenario.Baseline(), SampleScenario.Baseline());

        Assert.False(diff.HasDifferences);
        Assert.Equal(SampleScenario.Baseline().Entries.Count, diff.UnchangedCount);
    }

    [Fact]
    public void FindsTheIncident()
    {
        var diff = SnapshotComparer.Compare(SampleScenario.Baseline(), SampleScenario.Later());

        Assert.Equal(
            ["Disk Watch", "Invoice.lnk", "Shell [2]", "Telemetry Refresh", "Windows Host", "sethc.exe"],
            diff.Added.Select(entry => entry.Name).Order(StringComparer.Ordinal));
        Assert.Equal("OldSync", Assert.Single(diff.Removed).Name);
        Assert.Equal(["FernhillBackup", "Notes.lnk", "Update"], diff.Changed.Select(change => change.After.Name).Order());
        Assert.Equal(["SHA-256"], diff.Changed.Single(change => change.After.Name == "FernhillBackup").Fields.Select(field => field.Field));
        Assert.Empty(diff.Uncertain);
        Assert.Equal(9, diff.UnchangedCount);
    }

    [Fact]
    public void DoesNotClaimRemovalWhenTheAreaBecameUnreadable()
    {
        var before = new FixtureMachine();
        before.Registry.Set(FixtureMachine.UserRun, "App", @"C:\App\app.exe");
        var after = new FixtureMachine();
        after.Registry.Deny(FixtureMachine.UserRun);

        var forward = SnapshotComparer.Compare(before.Scan(), after.Scan());
        var backward = SnapshotComparer.Compare(after.Scan(), before.Scan());

        Assert.Empty(forward.Removed);
        Assert.Equal("removed", Assert.Single(forward.Uncertain).Direction);
        Assert.Empty(backward.Added);
        Assert.Equal("added", Assert.Single(backward.Uncertain).Direction);
    }

    [Fact]
    public void DriversAreUncertainWhenServicesAreUnreadable()
    {
        var before = new FixtureMachine().AddService("disk", @"System32\drivers\disk.sys", 1, 0, null);
        var after = new FixtureMachine();
        after.Registry.Deny(FixtureMachine.Services);

        Assert.Equal(EntryCategory.Driver, Assert.Single(SnapshotComparer.Compare(before.Scan(), after.Scan()).Uncertain).Entry.Category);
    }

    [Fact]
    public void WarnsAboutSnapshotsThatDoNotMatch()
    {
        var before = SampleScenario.Later();
        var after = SampleScenario.Baseline() with { Machine = new MachineInfo("OTHER", "robin", "Windows", true) };

        Assert.Equal(3, SnapshotComparer.Compare(before, after).Warnings.Count);
    }

    [Fact]
    public void ReportEmbedsDataWithoutBreakingOutOfTheScript()
    {
        var machine = new FixtureMachine();
        machine.Registry.Set(FixtureMachine.UserRun, "</script><script>alert(1)</script>", "<!-- x");
        var snapshot = machine.Scan();

        var html = new HtmlReport($"<head>{HtmlReport.DataSlot}</head>").Render(snapshot);

        Assert.Equal(2, html.Split("</script>").Length);
        Assert.DoesNotContain("<!--", html, StringComparison.Ordinal);
        var start = html.IndexOf("json\">", StringComparison.Ordinal) + 6;
        using var document = JsonDocument.Parse(html[start..html.IndexOf("</script>", StringComparison.Ordinal)]);
        Assert.Equal("snapshot", document.RootElement.GetProperty("kind").GetString());
        Assert.Equal(snapshot.Entries.Count, document.RootElement.GetProperty("snapshot").GetProperty("entries").GetArrayLength());
    }

    [Fact]
    public void ReportNeedsADataSlot()
    {
        Assert.Throws<ArgumentException>(() => new HtmlReport("<html></html>"));
    }
}
