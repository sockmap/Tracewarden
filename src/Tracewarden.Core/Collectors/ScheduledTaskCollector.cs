using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Core.Collectors;

public sealed class ScheduledTaskCollector(MachineContext machine, IRegistrySource registry, IScheduledTaskSource tasks)
    : IAutostartCollector
{
    private const EntryCategory Category = EntryCategory.ScheduledTask;
    private const int MaximumTreeDepth = 32;

    private static readonly RegistryPath TaskTree =
        new(RegistryRoot.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\TaskCache\Tree");

    private static readonly HashSet<string> PrivilegedAccounts = new(StringComparer.OrdinalIgnoreCase)
    {
        "S-1-5-18", "SYSTEM", @"NT AUTHORITY\SYSTEM", "S-1-5-32-544", "Administrators", @"BUILTIN\Administrators",
    };

    public IReadOnlyList<EntryCategory> Categories { get; } = [Category];

    public CollectorResult Collect()
    {
        var result = new CollectorResult();
        var listing = tasks.ReadTasks();
        result.Gaps.AddRange(listing.Gaps.Select(gap => new ReadGap(Category, gap.Location, gap.Reason, gap.Detail)));
        result.NothingReadable = listing.Tasks.Count == 0 && listing.Gaps.Count > 0;

        foreach (var task in listing.Tasks)
        {
            AddTask(task, result);
        }

        ReportUnlistedTasks(listing.Tasks, result);
        return result;
    }

    private void AddTask(RegisteredTask task, CollectorResult result)
    {
        if (!ScheduledTaskParser.TryParse(task.Xml, out var definition, out var error))
        {
            result.Gaps.Add(new ReadGap(Category, task.Path, GapReason.Malformed, error));
            return;
        }

        for (var index = 0; index < definition.Actions.Count; index++)
        {
            var suffix = definition.Actions.Count == 1 ? string.Empty : $" (action {index + 1})";
            result.Entries.Add(CreateEntry(task, definition, definition.Actions[index], suffix, result));
        }
    }

    private EntryDraft CreateEntry(
        RegisteredTask task,
        TaskDefinition definition,
        TaskAction action,
        string suffix,
        CollectorResult result)
    {
        var principal = definition.Principal ?? "Not stated";
        var separator = task.Path.LastIndexOf('\\');
        var details = new Dictionary<string, string>();
        if (definition.Author is not null)
        {
            details["Author"] = definition.Author;
        }

        if (definition.Hidden)
        {
            details[DetailNames.Hidden] = "Yes";
        }

        var draft = new EntryDraft
        {
            Category = Category,
            Name = task.Path[(separator + 1)..] + suffix,
            Location = separator <= 0 ? @"\" : task.Path[..separator],
            Command = $"{action.Command} {action.Arguments}".Trim(),
            LaunchCommand = $"{Quote(action.Command)} {action.Arguments}".Trim(),
            WorkingDirectory = action.WorkingDirectory is null ? null : machine.Expand(action.WorkingDirectory, null).Trim('"'),
            Principal = principal,
            RunsPrivileged = definition.HighestPrivileges || PrivilegedAccounts.Contains(principal),
            Trigger = definition.Triggers.Count == 0 ? "On demand" : string.Join(", ", definition.Triggers),
            State = task.Enabled ? EntryState.Enabled : EntryState.Disabled,
            Details = details,
        };

        return action.ComClassId is null ? draft : ResolveComHandler(draft, action.ComClassId, details, result);
    }

    private EntryDraft ResolveComHandler(EntryDraft draft, string classId, Dictionary<string, string> details, CollectorResult result)
    {
        details[DetailNames.ComClass] = classId;
        var userKey = new RegistryPath(RegistryRoot.Users, $@"{machine.UserSid}\Software\Classes\CLSID\{classId}");
        var machineKey = new RegistryPath(RegistryRoot.LocalMachine, $@"SOFTWARE\Classes\CLSID\{classId}");
        var userServer = ReadComServer(userKey, result);
        var machineServer = ReadComServer(machineKey, result);

        if (userServer is not null && machineServer is not null)
        {
            details[DetailNames.ComOverride] = $"{userServer.Command} replaces {machineServer.Command}";
        }

        var server = userServer ?? machineServer;
        if (server is null)
        {
            return draft with
            {
                Command = $"COM {classId}",
                LaunchCommand = string.Empty,
                UnidentifiedNote = "The COM class names no file in the registry. A service or an app package can provide it.",
            };
        }

        return draft with
        {
            Command = $"COM {classId}: {server.Command}",
            LaunchCommand = server.Command,
            PayloadPath = server.IsLibrary ? server.Command : null,
        };
    }

    private ComServer? ReadComServer(RegistryPath classKey, CollectorResult result)
    {
        var library = registry.ReadOrReport(classKey.Child("InprocServer32"), Category, result)?.Text(string.Empty);
        if (!string.IsNullOrWhiteSpace(library))
        {
            return new ComServer(library, true);
        }

        var program = registry.ReadOrReport(classKey.Child("LocalServer32"), Category, result)?.Text(string.Empty);
        return string.IsNullOrWhiteSpace(program) ? null : new ComServer(program, false);
    }

    private void ReportUnlistedTasks(IReadOnlyList<RegisteredTask> listed, CollectorResult result)
    {
        var root = registry.Read(TaskTree);
        if (root.Status is ReadStatus.Denied or ReadStatus.Failed)
        {
            result.Gaps.Add(new ReadGap(
                Category,
                TaskTree.ToString(),
                root.Status == ReadStatus.Denied ? GapReason.AccessDenied : GapReason.Failed,
                "The task cache could not be read, so tasks that Task Scheduler hides from this account cannot be counted."));
            return;
        }

        var known = listed.Select(task => task.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var path in RegisteredPaths(TaskTree, string.Empty, 0, result).Where(path => !known.Contains(path)))
        {
            result.Gaps.Add(new ReadGap(
                Category,
                path,
                GapReason.NotVerifiable,
                "The task is registered in the task cache, but Task Scheduler does not list it for this account."));
        }
    }

    private IEnumerable<string> RegisteredPaths(RegistryPath key, string path, int depth, CollectorResult result)
    {
        var data = registry.ReadOrReport(key, Category, result);
        if (data is null || depth > MaximumTreeDepth)
        {
            yield break;
        }

        if (path.Length > 0 && data.Text("Id") is not null && data.SubKeys.Count == 0)
        {
            yield return path;
        }

        foreach (var child in data.SubKeys)
        {
            foreach (var nested in RegisteredPaths(key.Child(child), $@"{path}\{child}", depth + 1, result))
            {
                yield return nested;
            }
        }
    }

    private static string Quote(string? command)
    {
        if (string.IsNullOrEmpty(command) || command.StartsWith('"') || !command.Contains(' ', StringComparison.Ordinal))
        {
            return command ?? string.Empty;
        }

        return $"\"{command}\"";
    }

    private sealed record ComServer(string Command, bool IsLibrary);
}
