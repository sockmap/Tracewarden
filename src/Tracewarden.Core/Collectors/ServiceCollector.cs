using System.Text.RegularExpressions;
using Tracewarden.Core.Model;
using Tracewarden.Core.Resolution;
using Tracewarden.Core.Sources;

namespace Tracewarden.Core.Collectors;

public sealed partial class ServiceCollector(MachineContext machine, IRegistrySource registry) : IAutostartCollector
{
    private const int DriverTypes = 0x01 | 0x02 | 0x04 | 0x08;
    private const int ServiceTypes = 0x10 | 0x20;
    private const int UserServiceInstance = 0x80;

    private static readonly RegistryPath Root = new(RegistryRoot.LocalMachine, @"SYSTEM\CurrentControlSet\Services");

    public IReadOnlyList<EntryCategory> Categories { get; } = [EntryCategory.Service, EntryCategory.Driver];

    public CollectorResult Collect()
    {
        var result = new CollectorResult();
        var root = ReadServiceOrDriverKey(Root, result);
        if (root is null)
        {
            result.NothingReadable = true;
            return result;
        }

        var keys = root.SubKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var name in root.SubKeys)
        {
            var data = ReadServiceOrDriverKey(Root.Child(name), result);
            if (data?.Number("Type") is { } type)
            {
                AddService(new ServiceKey(name, type, data), keys, result);
            }
        }

        return result;
    }

    private RegistryKeyData? ReadServiceOrDriverKey(RegistryPath path, CollectorResult result)
    {
        var known = result.Gaps.Count;
        var data = registry.ReadOrReport(path, EntryCategory.Service, result);
        result.Gaps.AddRange(result.Gaps.Skip(known).Select(gap => gap with { Category = EntryCategory.Driver }).ToList());
        return data;
    }

    private void AddService(ServiceKey service, HashSet<string> keys, CollectorResult result)
    {
        if ((service.Type & DriverTypes) != 0)
        {
            result.Entries.Add(CreateDriver(service));
            return;
        }

        var command = service.Data.Text("ImagePath");
        if ((service.Type & ServiceTypes) == 0 || string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        var template = TemplateName(service, keys);
        if (template is not null && MatchesTemplate(command, template))
        {
            return;
        }

        result.Entries.Add(CreateService(service, command, template, result));
        AddFailureCommand(service, result);
    }

    private bool MatchesTemplate(string command, string template)
    {
        var original = registry.Read(Root.Child(template)).Value?.Text("ImagePath");
        return command.Equals(original, StringComparison.OrdinalIgnoreCase);
    }

    private static string? TemplateName(ServiceKey service, HashSet<string> keys)
    {
        if ((service.Type & UserServiceInstance) == 0)
        {
            return null;
        }

        var match = InstancePattern().Match(service.Name);
        return match.Success && keys.Contains(match.Groups[1].Value) ? match.Groups[1].Value : null;
    }

    private EntryDraft CreateDriver(ServiceKey service)
    {
        var configured = service.Data.Text("ImagePath");
        var command = string.IsNullOrWhiteSpace(configured)
            ? $@"{machine.SystemDirectory}\drivers\{service.Name}.sys"
            : configured;
        return CreateBase(service, EntryCategory.Driver, command) with
        {
            Principal = "Windows kernel",
            RunsPrivileged = true,
            IsFileReference = true,
        };
    }

    private EntryDraft CreateService(ServiceKey service, string command, string? template, CollectorResult result)
    {
        var account = service.Data.Text("ObjectName");
        var principal = string.IsNullOrWhiteSpace(account) ? DefaultAccount(service.Type) : account;
        var draft = CreateBase(service, EntryCategory.Service, command) with
        {
            Principal = principal,
            RunsPrivileged = principal.Equals("LocalSystem", StringComparison.OrdinalIgnoreCase),
        };
        if (!SharedHostPattern().IsMatch(command))
        {
            return draft;
        }

        var library = ServiceLibrary(service, template, result);
        return library is not null
            ? draft with { PayloadPath = library }
            : draft with
            {
                Details = new Dictionary<string, string>(draft.Details)
                {
                    [DetailNames.ServiceLibrary] = "Not identified. Only the shared host svchost.exe was checked.",
                },
            };
    }

    private static string DefaultAccount(int type) => (type & 0x40) != 0 ? "Signed-in user" : "LocalSystem";

    private string? ServiceLibrary(ServiceKey service, string? template, CollectorResult result)
    {
        var own = registry.ReadOrReport(Root.Child(service.Name).Child("Parameters"), EntryCategory.Service, result)?.Text("ServiceDll")
            ?? service.Data.Text("ServiceDll");
        return own is null && template is not null
            ? registry.Read(Root.Child(template).Child("Parameters")).Value?.Text("ServiceDll")
            : own;
    }

    private static void AddFailureCommand(ServiceKey service, CollectorResult result)
    {
        var command = service.Data.Text("FailureCommand");
        if (string.IsNullOrWhiteSpace(command) || command.Equals("customScript.cmd", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        result.Entries.Add(CreateBase(service, EntryCategory.Service, command) with
        {
            Name = $"{service.Name} (failure command)",
            Principal = "LocalSystem",
            RunsPrivileged = true,
            Trigger = "When the service fails",
        });
    }

    private static EntryDraft CreateBase(ServiceKey service, EntryCategory category, string command)
    {
        var start = service.Data.Number("Start");
        var details = new Dictionary<string, string> { [DetailNames.ServiceType] = $"0x{service.Type:X}" };
        var displayName = service.Data.Text("DisplayName");
        if (!string.IsNullOrWhiteSpace(displayName) && !displayName.StartsWith('@'))
        {
            details["Display name"] = displayName;
        }

        return new EntryDraft
        {
            Category = category,
            Name = service.Name,
            Location = Root.Child(service.Name).ToString(),
            Command = command,
            Principal = "LocalSystem",
            Trigger = DescribeStart(start, service.Data.Number("DelayedAutostart") == 1),
            State = start switch
            {
                4 => EntryState.Disabled,
                null => EntryState.Unknown,
                _ => EntryState.Enabled,
            },
            Details = details,
        };
    }

    private static string DescribeStart(int? start, bool delayed) => start switch
    {
        0 => "Boot loader",
        1 => "Kernel start",
        2 => delayed ? "Automatic (delayed)" : "Automatic",
        3 => "Manual or triggered",
        4 => "Never (disabled)",
        _ => "Unknown start type",
    };

    private sealed record ServiceKey(string Name, int Type, RegistryKeyData Data);

    [GeneratedRegex(@"(?:^|[\\/""])svchost(?:\.exe)?(?:$|[\s""])", RegexOptions.IgnoreCase)]
    private static partial Regex SharedHostPattern();

    [GeneratedRegex("^(.+)_[0-9a-f]+$", RegexOptions.IgnoreCase)]
    private static partial Regex InstancePattern();
}
