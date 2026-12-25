using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Core.Collectors;

public static class RegistryAccess
{
    public static RegistryKeyData? ReadOrReport(
        this IRegistrySource registry,
        RegistryPath path,
        EntryCategory category,
        CollectorResult result)
    {
        var outcome = registry.Read(path);
        if (outcome.Status is ReadStatus.Denied or ReadStatus.Failed)
        {
            var reason = outcome.Status == ReadStatus.Denied ? GapReason.AccessDenied : GapReason.Failed;
            result.Gaps.Add(new ReadGap(category, path.ToString(), reason, outcome.Detail ?? "The registry key could not be read."));
        }

        return outcome.Value;
    }
}
