using Tracewarden.Core.Model;

namespace Tracewarden.Cli;

public sealed class UsageException : Exception
{
    public UsageException(string message)
        : base(message)
    {
    }

    public UsageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public UsageException()
    {
    }
}

public sealed record CommandOptions(
    IReadOnlyList<string> Files,
    string OutputDirectory,
    IReadOnlySet<EntryCategory> Categories,
    RiskLevel? FailOn)
{
    public const string DefaultOutputDirectory = "tracewarden-output";

    public static CommandOptions Parse(IReadOnlyList<string> arguments, int fileCount, bool scanOptions)
    {
        var files = new List<string>();
        var output = DefaultOutputDirectory;
        IReadOnlySet<EntryCategory> categories = Enum.GetValues<EntryCategory>().ToHashSet();
        RiskLevel? failOn = null;

        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];
            switch (argument)
            {
                case "--output" or "-o":
                    output = ValueAfter(arguments, ref index);
                    break;
                case "--only" when scanOptions:
                    categories = ValueAfter(arguments, ref index)
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Select(name => ParseName<EntryCategory>(name, "area"))
                        .ToHashSet();
                    break;
                case "--fail-on" when scanOptions:
                    failOn = ParseName<RiskLevel>(ValueAfter(arguments, ref index), "level");
                    break;
                default:
                    if (argument.StartsWith('-'))
                    {
                        throw new UsageException($"Unknown option {argument}.");
                    }

                    files.Add(argument);
                    break;
            }
        }

        if (files.Count != fileCount)
        {
            throw new UsageException($"This command needs {fileCount} snapshot file(s), but {files.Count} were given.");
        }

        if (categories.Count == 0)
        {
            throw new UsageException("--only needs at least one area.");
        }

        return new CommandOptions(files, output, categories, failOn);
    }

    private static string ValueAfter(IReadOnlyList<string> arguments, ref int index)
    {
        var option = arguments[index];
        index++;
        return index < arguments.Count && arguments[index].Length > 0 && !arguments[index].StartsWith('-')
            ? arguments[index]
            : throw new UsageException($"{option} needs a value.");
    }

    private static T ParseName<T>(string text, string kind)
        where T : struct, Enum
    {
        var match = Enum.GetNames<T>().FirstOrDefault(name => name.Equals(text, StringComparison.OrdinalIgnoreCase));
        return match is null
            ? throw new UsageException($"Unknown {kind} \"{text}\". Use one of: {string.Join(", ", Enum.GetNames<T>())}.")
            : Enum.Parse<T>(match);
    }
}
