using System.Globalization;
using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Core.Collectors;

public sealed class ImageHijackCollector(IRegistrySource registry) : IAutostartCollector
{
    public const string Debugger = "Debugger";
    public const string Verifier = "Application Verifier library";
    public const string ExitMonitor = "Silent exit monitor";

    private const EntryCategory Category = EntryCategory.ImageHijack;
    private const int ApplicationVerifierFlag = 0x100;

    private static readonly RegistryPath OptionsRoot =
        new(RegistryRoot.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options");

    private static readonly RegistryPath ExitRoot =
        new(RegistryRoot.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SilentProcessExit");

    public IReadOnlyList<EntryCategory> Categories { get; } = [Category];

    public CollectorResult Collect()
    {
        var result = new CollectorResult();
        var options = registry.ReadOrReport(OptionsRoot, Category, result);
        result.NothingReadable = options is null && result.Gaps.Count > 0;

        foreach (var image in options?.SubKeys ?? [])
        {
            CollectImage(OptionsRoot.Child(image), image, result);
        }

        foreach (var image in registry.ReadOrReport(ExitRoot, Category, result)?.SubKeys ?? [])
        {
            var path = ExitRoot.Child(image);
            Add(path, image, ExitMonitor, registry.ReadOrReport(path, Category, result)?.Text("MonitorProcess"), result);
        }

        return result;
    }

    private void CollectImage(RegistryPath path, string image, CollectorResult result)
    {
        var data = registry.ReadOrReport(path, Category, result);
        if (data is null)
        {
            return;
        }

        AddHijacks(path, image, data, result);
        foreach (var filter in data.SubKeys)
        {
            var filtered = registry.ReadOrReport(path.Child(filter), Category, result);
            if (filtered is not null)
            {
                AddHijacks(path.Child(filter), filtered.Text("FilterFullPath") ?? image, filtered, result);
            }
        }
    }

    private static void AddHijacks(RegistryPath path, string image, RegistryKeyData data, CollectorResult result)
    {
        Add(path, image, Debugger, data.Text("Debugger"), result);
        if ((GlobalFlag(data) & ApplicationVerifierFlag) == 0)
        {
            return;
        }

        foreach (var library in CommandList(data.Text("VerifierDlls")))
        {
            Add(path, image, Verifier, library, result);
        }
    }

    private static void Add(RegistryPath path, string image, string kind, string? command, CollectorResult result)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        result.Entries.Add(new EntryDraft
        {
            Category = Category,
            Name = image,
            IdentityName = kind == Verifier ? $"{image}|{kind}|{command}" : $"{image}|{kind}",
            Location = path.ToString(),
            Command = command,
            Principal = "Whoever starts the program",
            Trigger = kind == ExitMonitor ? $"When {image} exits" : $"When {image} starts",
            IsFileReference = kind == Verifier,
            Details = new Dictionary<string, string> { [DetailNames.HijackKind] = kind },
        });
    }

    private static int GlobalFlag(RegistryKeyData data)
    {
        if (data.Number("GlobalFlag") is { } number)
        {
            return number;
        }

        var text = data.Text("GlobalFlag") ?? string.Empty;
        var digits = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text[2..] : text;
        return int.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
    }

    private static string[] CommandList(string? text) =>
        (text ?? string.Empty).Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
}
