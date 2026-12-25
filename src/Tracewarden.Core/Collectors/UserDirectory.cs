using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Core.Collectors;

public sealed record UserHive(string Sid, string? Profile, string DisplayName);

public sealed record ProfileFolder(string Sid, string Path);

public sealed class UserDirectory(MachineContext machine, IRegistrySource registry)
{
    private static readonly RegistryPath ProfileList =
        new(RegistryRoot.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList");

    private static readonly Dictionary<string, string> WellKnownAccounts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["S-1-5-18"] = "SYSTEM",
        ["S-1-5-19"] = "LOCAL SERVICE",
        ["S-1-5-20"] = "NETWORK SERVICE",
    };

    public static bool IsInteractive(string sid) =>
        sid.StartsWith("S-1-5-21-", StringComparison.OrdinalIgnoreCase) || sid.StartsWith("S-1-12-1-", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<UserHive> ReadableHives(EntryCategory category, CollectorResult result)
    {
        var profiles = Profiles(category, result);
        var loaded = LoadedSids(category, result);
        var hives = new List<UserHive>();

        foreach (var sid in loaded)
        {
            var path = new RegistryPath(RegistryRoot.Users, sid);
            if (registry.ReadOrReport(path, category, result) is not null)
            {
                hives.Add(new UserHive(sid, ProfileFor(sid, profiles), Describe(sid)));
            }
        }

        foreach (var profile in profiles.Where(profile => !loaded.Contains(profile.Sid, StringComparer.OrdinalIgnoreCase)))
        {
            result.Gaps.Add(new ReadGap(
                category,
                $@"HKU\{profile.Sid}",
                GapReason.NotLoaded,
                $"The registry hive of {profile.Path} is not loaded because that user is not signed in."));
        }

        return hives;
    }

    public IReadOnlyList<ProfileFolder> Profiles(EntryCategory category, CollectorResult result)
    {
        var root = registry.ReadOrReport(ProfileList, category, result);
        var profiles = new List<ProfileFolder>();
        foreach (var sid in root?.SubKeys ?? [])
        {
            var folder = registry.ReadOrReport(ProfileList.Child(sid), category, result)?.Text("ProfileImagePath");
            if (!string.IsNullOrWhiteSpace(folder))
            {
                profiles.Add(new ProfileFolder(sid, machine.Expand(folder, null)));
            }
        }

        return profiles;
    }

    public string Describe(string sid)
    {
        if (sid.Equals(machine.UserSid, StringComparison.OrdinalIgnoreCase))
        {
            return machine.Info.User;
        }

        return WellKnownAccounts.TryGetValue(sid, out var name) ? name : sid;
    }

    private List<string> LoadedSids(EntryCategory category, CollectorResult result)
    {
        var root = registry.ReadOrReport(new RegistryPath(RegistryRoot.Users, string.Empty), category, result);
        return (root?.SubKeys ?? [])
            .Where(name => name.StartsWith("S-1-", StringComparison.OrdinalIgnoreCase))
            .Where(name => !name.EndsWith("_Classes", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private string? ProfileFor(string sid, IReadOnlyList<ProfileFolder> profiles)
    {
        return sid.Equals(machine.UserSid, StringComparison.OrdinalIgnoreCase)
            ? machine.UserProfile
            : profiles.FirstOrDefault(profile => profile.Sid.Equals(sid, StringComparison.OrdinalIgnoreCase))?.Path;
    }
}
