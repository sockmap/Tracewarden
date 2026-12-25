using System.Security;
using Microsoft.Win32;
using Tracewarden.Core.Sources;

namespace Tracewarden.Windows;

public sealed class WindowsRegistrySource : IRegistrySource
{
    public ReadOutcome<RegistryKeyData> Read(RegistryPath path)
    {
        var hive = path.Root == RegistryRoot.LocalMachine ? RegistryHive.LocalMachine : RegistryHive.Users;
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = path.SubPath.Length == 0 ? null : root.OpenSubKey(path.SubPath, writable: false);
            if (path.SubPath.Length > 0 && key is null)
            {
                return ReadOutcome.Missing<RegistryKeyData>();
            }

            return ReadOutcome.Found(ReadKey(key ?? root));
        }
        catch (Exception exception) when (exception is SecurityException or UnauthorizedAccessException)
        {
            return ReadOutcome.Denied<RegistryKeyData>("Access to the registry key is denied.");
        }
        catch (IOException exception)
        {
            return ReadOutcome.Failed<RegistryKeyData>(exception.Message);
        }
    }

    private static RegistryKeyData ReadKey(RegistryKey key)
    {
        var values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in key.GetValueNames())
        {
            if (key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is { } value)
            {
                values[name] = value;
            }
        }

        return new RegistryKeyData(values, key.GetSubKeyNames());
    }
}
