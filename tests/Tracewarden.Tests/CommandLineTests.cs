using System.Runtime.CompilerServices;
using Tracewarden.Cli;
using Tracewarden.Core.Reporting;
using Tracewarden.Fixtures;

namespace Tracewarden.Tests;

public sealed class CommandLineTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("tracewarden-");
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public void Dispose()
    {
        _output.Dispose();
        _error.Dispose();
        _folder.Delete(recursive: true);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("scan", "--nope")]
    [InlineData("scan", "extra")]
    [InlineData("scan", "--output")]
    [InlineData("scan", "--output", "--only")]
    [InlineData("scan", "--only", "")]
    [InlineData("scan", "--only", ",")]
    [InlineData("scan", "--only", "RunKey,Nope")]
    [InlineData("scan", "--only", "1")]
    [InlineData("scan", "--fail-on", "Severe")]
    [InlineData("diff", "one.json")]
    [InlineData("diff", "missing-a.json", "missing-b.json")]
    [InlineData("report")]
    [InlineData("report", "missing.json", "--fail-on", "High")]
    public void WrongUsageIsExplained(params string[] arguments)
    {
        Assert.Equal(CommandLine.UsageError, Run(arguments));
        Assert.NotEmpty(_error.ToString());
        Assert.Empty(_output.ToString());
    }

    [Fact]
    public void ShowsHelpVersionAndRules()
    {
        Assert.Equal(CommandLine.Success, Run());
        Assert.Equal(CommandLine.Success, Run("--version"));
        Assert.Equal(CommandLine.Success, Run("rules"));
        Assert.Contains("TW406", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ComparesTheSamples()
    {
        var result = Run("diff", Sample("baseline.json"), Sample("incident.json"), "--output", _folder.FullName);

        Assert.Equal(CommandLine.Success, result);
        Assert.Contains("Added 6, removed 1, changed 3, uncertain 0, unchanged 9", _output.ToString(), StringComparison.Ordinal);
        Assert.Single(_folder.GetFiles("diff-*.json"));
        Assert.Single(_folder.GetFiles("diff-*.html"));
    }

    [Fact]
    public void WritesASelfContainedReport()
    {
        Assert.Equal(CommandLine.Success, Run("report", Sample("incident.json"), "-o", _folder.FullName));

        var html = File.ReadAllText(Assert.Single(_folder.GetFiles("report-*.html")).FullName);
        Assert.Contains("ORCHARD-07", html, StringComparison.Ordinal);
        Assert.Contains("default-src 'none'", html, StringComparison.Ordinal);
        Assert.DoesNotContain("src=\"/", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<link rel=\"stylesheet\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsDamagedSnapshotFiles()
    {
        var path = Path.Combine(_folder.FullName, "bad.json");
        File.WriteAllText(path, "{}");

        Assert.Equal(CommandLine.Failure, Run("report", path, "-o", _folder.FullName));
        Assert.Contains("not a Tracewarden snapshot", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesToWriteIntoWindows()
    {
        var target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp", "tracewarden");

        Assert.Equal(CommandLine.Failure, Run("report", Sample("incident.json"), "-o", target));
        Assert.False(Directory.Exists(target));
    }

    [Fact]
    public void ScansThisMachine()
    {
        var result = Run("scan", "--only", "Winlogon,RunKey", "--output", _folder.FullName);

        Assert.Equal(CommandLine.Success, result);
        var snapshot = SnapshotSerializer.Load(Assert.Single(_folder.GetFiles("snapshot-*.json")).FullName);
        Assert.Contains(snapshot.Entries, entry => entry.Name.StartsWith("Shell", StringComparison.Ordinal));
        Assert.Equal(2, snapshot.Coverage.Count);
    }

    [Fact]
    public void CommittedSamplesMatchTheFixtures()
    {
        Assert.Equal(SnapshotSerializer.Serialize(SampleScenario.Baseline()).ReplaceLineEndings(), File.ReadAllText(Sample("baseline.json")).TrimEnd().ReplaceLineEndings());
        Assert.Equal(SnapshotSerializer.Serialize(SampleScenario.Later()).ReplaceLineEndings(), File.ReadAllText(Sample("incident.json")).TrimEnd().ReplaceLineEndings());
    }

    private int Run(params string[] arguments) => new CommandLine(_output, _error, new FixedClock(DateTimeOffset.UnixEpoch)).Run(arguments);

    private static string Sample(string name, [CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "samples", name));
}
