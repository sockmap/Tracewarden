using System.Collections;
using System.Security.Principal;
using Tracewarden.Core;
using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Windows;

public static class WindowsAudit
{
    public static AuditSources CreateSources() => new(
        ReadMachine(),
        new WindowsRegistrySource(),
        new WindowsFileSource(),
        new AuthenticodeSignatureSource(),
        new TaskSchedulerSource(),
        new WmiSubscriptionSource());

    public static IReadOnlyList<string> ProtectedDirectories() =>
        new[]
        {
            Environment.SpecialFolder.Windows,
            Environment.SpecialFolder.Startup,
            Environment.SpecialFolder.CommonStartup,
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.ProgramFilesX86,
        }
            .Select(Environment.GetFolderPath)
            .Where(path => path.Length > 0)
            .ToList();

    private static MachineContext ReadMachine()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        return new MachineContext
        {
            Info = new MachineInfo(
                Environment.MachineName,
                Environment.UserName,
                $"Windows {Environment.OSVersion.Version}",
                elevated),
            UserSid = identity.User?.Value ?? string.Empty,
            UserProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            WindowsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Variables = ReadVariables(),
        };
    }

    private static Dictionary<string, string> ReadVariables()
    {
        var variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (DictionaryEntry variable in Environment.GetEnvironmentVariables())
        {
            variables[(string)variable.Key] = (string?)variable.Value ?? string.Empty;
        }

        return variables;
    }
}
