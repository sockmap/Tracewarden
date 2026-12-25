using Tracewarden.Core.Model;
using Tracewarden.Core.Resolution;
using Tracewarden.Core.Sources;

namespace Tracewarden.Core.Collectors;

public sealed class StartupFolderCollector(
    MachineContext machine,
    IRegistrySource registry,
    IFileSource files,
    UserDirectory users) : IAutostartCollector
{
    private const string ShellFolders = @"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders";
    private const string DefaultUserFolder = @"AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup";
    private const string DefaultCommonFolder = @"%ProgramData%\Microsoft\Windows\Start Menu\Programs\Startup";

    public IReadOnlyList<EntryCategory> Categories { get; } = [EntryCategory.StartupFolder];

    public CollectorResult Collect()
    {
        var result = new CollectorResult();
        CollectCommonFolder(result);

        var hives = users.ReadableHives(EntryCategory.StartupFolder, new CollectorResult());
        foreach (var hive in hives.Where(hive => hive.Profile is not null && UserDirectory.IsInteractive(hive.Sid)))
        {
            CollectUserFolder(hive, result);
        }

        foreach (var profile in users.Profiles(EntryCategory.StartupFolder, result).Where(profile => UserDirectory.IsInteractive(profile.Sid)))
        {
            if (!hives.Any(hive => hive.Sid.Equals(profile.Sid, StringComparison.OrdinalIgnoreCase)))
            {
                CollectFolder(new Folder($@"{profile.Path}\{DefaultUserFolder}", users.Describe(profile.Sid), profile.Path, null), result);
            }
        }

        return result;
    }

    private void CollectCommonFolder(CollectorResult result)
    {
        var root = new RegistryPath(RegistryRoot.LocalMachine, string.Empty);
        var configured = registry.ReadOrReport(root.Child(ShellFolders), EntryCategory.StartupFolder, result)?.Text("Common Startup");
        var path = machine.Expand(string.IsNullOrWhiteSpace(configured) ? DefaultCommonFolder : configured, null);
        CollectFolder(new Folder(path, "Any user who signs in", null, root), result);
    }

    private void CollectUserFolder(UserHive hive, CollectorResult result)
    {
        var root = new RegistryPath(RegistryRoot.Users, hive.Sid);
        var configured = registry.ReadOrReport(root.Child(ShellFolders), EntryCategory.StartupFolder, result)?.Text("Startup");
        var path = string.IsNullOrWhiteSpace(configured)
            ? $@"{hive.Profile}\{DefaultUserFolder}"
            : machine.Expand(configured, hive.Profile);
        CollectFolder(new Folder(path, hive.DisplayName, hive.Profile, root), result);
    }

    private void CollectFolder(Folder folder, CollectorResult result)
    {
        if (PathRules.IsNetworkPath(folder.Path))
        {
            result.Gaps.Add(new ReadGap(
                EntryCategory.StartupFolder,
                folder.Path,
                GapReason.NetworkPath,
                "Network folders are never opened, because doing so would send credentials to the remote host."));
            return;
        }

        var listing = files.ListFiles(folder.Path);
        if (listing.Status is ReadStatus.Denied or ReadStatus.Failed)
        {
            var reason = listing.Status == ReadStatus.Denied ? GapReason.AccessDenied : GapReason.Failed;
            result.Gaps.Add(new ReadGap(EntryCategory.StartupFolder, folder.Path, reason, listing.Detail ?? "The folder could not be listed."));
        }

        var candidates = (listing.Value ?? []).Where(file => !IsFolderMetadata(file)).ToList();
        if (candidates.Count == 0)
        {
            return;
        }

        var approvals = folder.ApprovalRoot is null
            ? null
            : StartupApproval.Read(registry, folder.ApprovalRoot, "StartupFolder", EntryCategory.StartupFolder, result);
        foreach (var file in candidates)
        {
            result.Entries.Add(CreateEntry(file, folder, approvals, result));
        }
    }

    private EntryDraft CreateEntry(string file, Folder folder, RegistryKeyData? approvals, CollectorResult result)
    {
        var name = PathRules.FileName(file);
        var draft = new EntryDraft
        {
            Category = EntryCategory.StartupFolder,
            Name = name,
            Location = folder.Path,
            Command = file,
            PayloadPath = file,
            Principal = folder.Principal,
            Trigger = "At sign-in",
            State = StartupApproval.StateOf(approvals, name),
            Profile = folder.Profile,
        };

        return name.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? ResolveShortcut(draft, file, result) : draft;
    }

    private EntryDraft ResolveShortcut(EntryDraft draft, string file, CollectorResult result)
    {
        var content = files.ReadBytes(file, ShellLinkParser.MaximumLength);
        if (content.Value is null)
        {
            var reason = content.Status == ReadStatus.Denied ? GapReason.AccessDenied : GapReason.Failed;
            result.Gaps.Add(new ReadGap(EntryCategory.StartupFolder, file, reason, content.Detail ?? "The shortcut could not be read."));
            return draft;
        }

        if (!ShellLinkParser.TryParse(content.Value, out var link))
        {
            result.Gaps.Add(new ReadGap(EntryCategory.StartupFolder, file, GapReason.Malformed, "The shortcut file is damaged or is not a shortcut."));
            return draft;
        }

        if (link.Target is null)
        {
            result.Gaps.Add(new ReadGap(
                EntryCategory.StartupFolder,
                file,
                GapReason.NotVerifiable,
                "The shortcut points to a shell item, not to a file path, so its program is not identified."));
            return draft;
        }

        var command = $"\"{link.Target}\" {link.Arguments}".Trim();
        return draft with
        {
            Command = command,
            PayloadPath = null,
            WorkingDirectory = link.WorkingDirectory is null ? null : machine.Expand(link.WorkingDirectory, draft.Profile),
            Details = new Dictionary<string, string> { ["Shortcut"] = file },
        };
    }

    private static bool IsFolderMetadata(string file) =>
        PathRules.FileName(file).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase);

    private sealed record Folder(string Path, string Principal, string? Profile, RegistryPath? ApprovalRoot);
}
