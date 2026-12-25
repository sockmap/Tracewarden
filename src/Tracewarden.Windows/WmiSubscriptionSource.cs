using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Windows;

public sealed class WmiSubscriptionSource : IWmiSubscriptionSource
{
    private static readonly string[] Namespaces = [@"root\subscription", @"root\default"];

    public WmiListing ReadSubscriptions()
    {
        var gaps = new List<SourceGap>();
        return new WmiListing(
            ReadClass("__EventFilter", gaps),
            ReadClass("__EventConsumer", gaps),
            ReadClass("__FilterToConsumerBinding", gaps),
            gaps);
    }

    private static List<WmiObject> ReadClass(string className, List<SourceGap> gaps)
    {
        var objects = new List<WmiObject>();
        foreach (var name in Namespaces)
        {
            try
            {
                var options = new System.Management.EnumerationOptions { ReturnImmediately = true, Rewindable = false, Timeout = TimeSpan.FromSeconds(30) };
                using var searcher = new ManagementObjectSearcher(new ManagementScope($@"\\.\{name}"), new ObjectQuery($"SELECT * FROM {className}"), options);
                using var results = searcher.Get();
                foreach (var item in results.Cast<ManagementObject>())
                {
                    using (item)
                    {
                        objects.Add(new WmiObject(name, item.Path.ClassName, item.Path.RelativePath, ReadProperties(item)));
                    }
                }
            }
            catch (Exception exception) when (exception is ManagementException or COMException or UnauthorizedAccessException)
            {
                gaps.Add(CreateGap($@"{name}\{className}", exception));
            }
        }

        return objects;
    }

    private static Dictionary<string, string> ReadProperties(ManagementObject item)
    {
        var properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in item.Properties)
        {
            if (property.Value is not null and not Array)
            {
                properties[property.Name] = Convert.ToString(property.Value, CultureInfo.InvariantCulture) ?? string.Empty;
            }
        }

        return properties;
    }

    private static SourceGap CreateGap(string location, Exception exception)
    {
        var denied = exception is UnauthorizedAccessException or ManagementException { ErrorCode: ManagementStatus.AccessDenied };
        return new SourceGap(location, denied ? GapReason.AccessDenied : GapReason.Failed, exception.Message.Trim());
    }
}
