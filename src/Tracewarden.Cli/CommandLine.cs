using System.Globalization;
using Tracewarden.Core;
using Tracewarden.Core.Comparison;
using Tracewarden.Core.Model;
using Tracewarden.Core.Reporting;
using Tracewarden.Core.Rules;
using Tracewarden.Windows;

namespace Tracewarden.Cli;

public sealed class CommandLine(TextWriter output, TextWriter error, TimeProvider clock)
{
    public const int Success = 0;
    public const int UsageError = 2;
    public const int Failure = 3;
    public const int ThresholdReached = 10;

    private const string Usage = """
        Tracewarden - know what starts before you do.

        Usage:
          tracewarden scan [--output DIR] [--only AREAS] [--fail-on LEVEL]
          tracewarden diff BEFORE.json AFTER.json [--output DIR]
          tracewarden report SNAPSHOT.json [--output DIR]
          tracewarden rules
          tracewarden --version

        Options:
          -o, --output DIR   Folder for snapshots and reports (default: tracewarden-output)
          --only AREAS       Comma-separated: RunKey, StartupFolder, Service, Driver,
                             ScheduledTask, Winlogon, ImageHijack, WmiSubscription
          --fail-on LEVEL    Exit with code 10 when an enabled entry reaches the level:
                             Notice, Review, High or Critical

        Exit codes: 0 done, 2 wrong usage, 3 failed, 10 --fail-on level reached
        """;

    private readonly SummaryPrinter _printer = new(output);

    public int Run(IReadOnlyList<string> arguments)
    {
        try
        {
            return Dispatch(arguments);
        }
        catch (UsageException exception)
        {
            error.WriteLine(exception.Message);
            error.WriteLine("Run \"tracewarden --help\" to see the commands.");
            return UsageError;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException
            or SnapshotFormatException or ArgumentException or NotSupportedException)
        {
            error.WriteLine(exception.Message);
            return Failure;
        }
    }

    private int Dispatch(IReadOnlyList<string> arguments)
    {
        var rest = arguments.Skip(1).ToList();
        switch (arguments.Count == 0 ? "--help" : arguments[0])
        {
            case "--help" or "-h" or "help":
                output.WriteLine(Usage);
                return Success;
            case "--version" or "version":
                output.WriteLine($"Tracewarden {Auditor.ToolVersion}");
                return Success;
            case "scan":
                return Scan(CommandOptions.Parse(rest, 0, scanOptions: true));
            case "diff":
                return Diff(CommandOptions.Parse(rest, 2, scanOptions: false));
            case "report":
                return Report(CommandOptions.Parse(rest, 1, scanOptions: false));
            case "rules":
                PrintRules();
                return Success;
            default:
                throw new UsageException($"Unknown command \"{arguments[0]}\".");
        }
    }

    private int Scan(CommandOptions options)
    {
        var folder = OpenFolder(options);
        var snapshot = new Auditor(WindowsAudit.CreateSources(), clock).Run(options.Categories);
        var name = $"snapshot-{Stamp()}";
        var json = folder.Write(name, "json", SnapshotSerializer.Serialize(snapshot));
        var html = folder.Write(name, "html", LoadReport().Render(snapshot));

        _printer.Print(snapshot);
        PrintFiles(json, html);
        return options.FailOn is { } level && snapshot.Entries.Any(entry => entry.State != EntryState.Disabled && entry.Level >= level)
            ? ThresholdReached
            : Success;
    }

    private int Diff(CommandOptions options)
    {
        var folder = OpenFolder(options);
        var diff = SnapshotComparer.Compare(LoadSnapshot(options.Files[0]), LoadSnapshot(options.Files[1]));
        var name = $"diff-{Stamp()}";
        var json = folder.Write(name, "json", SnapshotSerializer.Serialize(diff));
        var html = folder.Write(name, "html", LoadReport().Render(diff));

        _printer.Print(diff);
        PrintFiles(json, html);
        return Success;
    }

    private int Report(CommandOptions options)
    {
        var folder = OpenFolder(options);
        var snapshot = LoadSnapshot(options.Files[0]);
        var html = folder.Write($"report-{Stamp()}", "html", LoadReport().Render(snapshot));

        _printer.Print(snapshot);
        PrintFiles(html);
        return Success;
    }

    private void PrintRules()
    {
        foreach (var rule in RuleCatalog.All)
        {
            output.WriteLine($"{rule.Id}  {rule.Points,3}  {rule.Title}");
            output.WriteLine($"            {rule.Rationale}");
        }
    }

    private void PrintFiles(params string[] paths)
    {
        output.WriteLine();
        foreach (var path in paths)
        {
            output.WriteLine($"Saved {path}");
        }
    }

    private static Snapshot LoadSnapshot(string path)
    {
        if (!File.Exists(path))
        {
            throw new UsageException($"The snapshot {path} does not exist.");
        }

        try
        {
            return SnapshotSerializer.Load(path);
        }
        catch (SnapshotFormatException exception)
        {
            throw new SnapshotFormatException($"{path}: {exception.Message}", exception);
        }
    }

    private static OutputFolder OpenFolder(CommandOptions options) =>
        new(options.OutputDirectory, WindowsAudit.ProtectedDirectories());

    private static HtmlReport LoadReport()
    {
        using var stream = typeof(CommandLine).Assembly.GetManifestResourceStream("report.html")
            ?? throw new InvalidOperationException("The report template is not part of this build.");
        using var reader = new StreamReader(stream);
        return new HtmlReport(reader.ReadToEnd());
    }

    private string Stamp() => clock.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
}
