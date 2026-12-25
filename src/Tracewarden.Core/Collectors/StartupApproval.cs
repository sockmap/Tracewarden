using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Core.Collectors;

public static class StartupApproval
{
    private const string BasePath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";

    public static RegistryKeyData? Read(
        IRegistrySource registry,
        RegistryPath root,
        string list,
        EntryCategory category,
        CollectorResult result)
    {
        return registry.ReadOrReport(Join(root, $@"{BasePath}\{list}"), category, result);
    }

    public static EntryState StateOf(RegistryKeyData? approvals, string name)
    {
        var flags = approvals?.Bytes(name);
        return flags is { Length: > 0 } && (flags[0] & 1) == 1 ? EntryState.Disabled : EntryState.Enabled;
    }

    public static RegistryPath Join(RegistryPath root, string path) => root.Child(path);
}
