using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Core.Collectors;

public sealed class RunKeyCollector(IRegistrySource registry, UserDirectory users) : IAutostartCollector
{
    private const string Native = @"Software\Microsoft\Windows\CurrentVersion";
    private const string Wow = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion";

    private static readonly KeyDefinition[] Keys =
    [
        new($@"{Native}\Run", "At sign-in", "Run"),
        new($@"{Wow}\Run", "At sign-in (32-bit key)", "Run32"),
        new($@"{Native}\RunOnce", "Once, at next sign-in", null),
        new($@"{Wow}\RunOnce", "Once, at next sign-in (32-bit key)", null),
        new($@"{Native}\Policies\Explorer\Run", "At sign-in (policy)", null),
    ];

    private static readonly string[] RunOnceExKeys = [$@"{Native}\RunOnceEx", $@"{Wow}\RunOnceEx"];

    public IReadOnlyList<EntryCategory> Categories { get; } = [EntryCategory.RunKey];

    public CollectorResult Collect()
    {
        var result = new CollectorResult();
        CollectRoot(new Scope(new RegistryPath(RegistryRoot.LocalMachine, string.Empty), "Any user who signs in", null), result);
        foreach (var hive in users.ReadableHives(EntryCategory.RunKey, result))
        {
            CollectRoot(new Scope(new RegistryPath(RegistryRoot.Users, hive.Sid), hive.DisplayName, hive.Profile), result);
        }

        return result;
    }

    private void CollectRoot(Scope scope, CollectorResult result)
    {
        foreach (var key in Keys)
        {
            var path = scope.Root.Child(key.Path);
            var data = registry.ReadOrReport(path, EntryCategory.RunKey, result);
            if (data is null || data.Values.Count == 0)
            {
                continue;
            }

            var approvals = key.ApprovalList is null
                ? null
                : StartupApproval.Read(registry, scope.Root, key.ApprovalList, EntryCategory.RunKey, result);
            AddValues(scope, path, data, key.Trigger, approvals, result);
        }

        foreach (var key in RunOnceExKeys)
        {
            var path = scope.Root.Child(key);
            foreach (var section in registry.ReadOrReport(path, EntryCategory.RunKey, result)?.SubKeys ?? [])
            {
                var data = registry.ReadOrReport(path.Child(section), EntryCategory.RunKey, result);
                if (data is not null)
                {
                    AddValues(scope, path.Child(section), data, "Once, at next sign-in", null, result);
                }
            }
        }
    }

    private static void AddValues(
        Scope scope,
        RegistryPath path,
        RegistryKeyData data,
        string trigger,
        RegistryKeyData? approvals,
        CollectorResult result)
    {
        foreach (var name in data.Values.Keys)
        {
            var command = data.Text(name);
            if (string.IsNullOrWhiteSpace(command))
            {
                continue;
            }

            result.Entries.Add(new EntryDraft
            {
                Category = EntryCategory.RunKey,
                Name = name.Length == 0 ? "(default)" : name,
                Location = path.ToString(),
                Command = command,
                Principal = scope.Principal,
                Trigger = trigger,
                State = StartupApproval.StateOf(approvals, name),
                Profile = scope.Profile,
            });
        }
    }

    private sealed record KeyDefinition(string Path, string Trigger, string? ApprovalList);

    private sealed record Scope(RegistryPath Root, string Principal, string? Profile);
}
