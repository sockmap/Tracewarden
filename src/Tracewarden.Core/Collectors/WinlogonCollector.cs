using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Core.Collectors;

public sealed class WinlogonCollector(IRegistrySource registry, UserDirectory users) : IAutostartCollector
{
    private const EntryCategory Category = EntryCategory.Winlogon;
    private const string WinlogonKey = @"Software\Microsoft\Windows NT\CurrentVersion\Winlogon";
    private const string PolicyKey = @"Software\Microsoft\Windows\CurrentVersion\Policies\System";

    private static readonly string[] WinlogonValues = ["Shell", "Userinit", "Taskman", "AppSetup", "VmApplet", "GinaDLL"];
    private static readonly string[] PolicyValues = ["Shell"];

    public IReadOnlyList<EntryCategory> Categories { get; } = [Category];

    public CollectorResult Collect()
    {
        var result = new CollectorResult();
        CollectRoot(new RegistryPath(RegistryRoot.LocalMachine, string.Empty), "Any user who signs in", null, result);
        foreach (var hive in users.ReadableHives(Category, result))
        {
            CollectRoot(new RegistryPath(RegistryRoot.Users, hive.Sid), hive.DisplayName, hive.Profile, result);
        }

        return result;
    }

    private void CollectRoot(RegistryPath root, string principal, string? profile, CollectorResult result)
    {
        var winlogon = root.Child(WinlogonKey);
        AddValues(winlogon, WinlogonValues, principal, profile, result);
        AddValues(root.Child(PolicyKey), PolicyValues, principal, profile, result);

        var notify = winlogon.Child("Notify");
        foreach (var package in registry.ReadOrReport(notify, Category, result)?.SubKeys ?? [])
        {
            AddValues(notify.Child(package), ["DllName"], principal, profile, result);
        }
    }

    private void AddValues(RegistryPath path, string[] names, string principal, string? profile, CollectorResult result)
    {
        var data = registry.ReadOrReport(path, Category, result);
        foreach (var name in names)
        {
            var commands = SplitCommands(data?.Text(name) ?? string.Empty);
            for (var index = 0; index < commands.Count; index++)
            {
                result.Entries.Add(new EntryDraft
                {
                    Category = Category,
                    Name = commands.Count == 1 ? name : $"{name} [{index + 1}]",
                    IdentityName = $"{name}|{index + 1}",
                    Location = path.ToString(),
                    Command = commands[index],
                    Principal = principal,
                    Trigger = "At sign-in",
                    Profile = profile,
                    IsFileReference = name == "DllName",
                    Details = new Dictionary<string, string> { [DetailNames.ValueName] = name },
                });
            }
        }
    }

    private static List<string> SplitCommands(string text)
    {
        var commands = new List<string>();
        var start = 0;
        var quoted = false;
        for (var index = 0; index <= text.Length; index++)
        {
            if (index < text.Length && text[index] == '"')
            {
                quoted = !quoted;
            }

            if (index == text.Length || (text[index] == ',' && !quoted))
            {
                var command = text[start..index].Trim();
                if (command.Length > 0)
                {
                    commands.Add(command);
                }

                start = index + 1;
            }
        }

        return commands;
    }
}
