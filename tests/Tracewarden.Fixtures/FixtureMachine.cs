using Tracewarden.Core;
using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Fixtures;

public sealed class FixtureMachine
{
    public const string UserSid = "S-1-5-21-1000-2000-3000-1001";
    public const string OtherSid = "S-1-5-21-1000-2000-3000-1002";
    public const string UserProfile = @"C:\Users\robin";
    public const string OtherProfile = @"C:\Users\guest";
    public const string UserRoot = $@"HKU\{UserSid}";
    public const string UserRun = $@"{UserRoot}\Software\Microsoft\Windows\CurrentVersion\Run";
    public const string MachineRun = @"HKLM\Software\Microsoft\Windows\CurrentVersion\Run";
    public const string Services = @"HKLM\SYSTEM\CurrentControlSet\Services";
    public const string Winlogon = @"HKLM\Software\Microsoft\Windows NT\CurrentVersion\Winlogon";
    public const string ImageOptions = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options";
    public const string ExitMonitors = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SilentProcessExit";
    public const string ProfileList = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList";
    public const string TaskTree = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\TaskCache\Tree";
    public const string UserStartup = $@"{UserProfile}\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup";
    public const string CommonStartup = @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Startup";

    private static readonly string[] WindowsFiles =
    [
        @"C:\Windows\explorer.exe",
        @"C:\Windows\System32\userinit.exe",
        @"C:\Windows\System32\svchost.exe",
        @"C:\Windows\System32\cmd.exe",
        @"C:\Windows\System32\rundll32.exe",
        @"C:\Windows\System32\regsvr32.exe",
        @"C:\Windows\System32\mshta.exe",
        @"C:\Windows\System32\wscript.exe",
        @"C:\Windows\System32\conhost.exe",
        @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe",
    ];

    public FixtureMachine()
    {
        foreach (var file in WindowsFiles)
        {
            Files.AddWindows(file);
        }

        Registry
            .AddKey(UserRoot)
            .Set($@"{ProfileList}\{UserSid}", "ProfileImagePath", UserProfile)
            .Set(Winlogon, "Shell", "explorer.exe")
            .Set(Winlogon, "Userinit", @"C:\Windows\system32\userinit.exe,");
    }

    public InMemoryRegistry Registry { get; } = new();

    public InMemoryFiles Files { get; } = new();

    public InMemoryTasks Tasks { get; } = new();

    public InMemoryWmi Wmi { get; } = new();

    public MachineContext Context { get; set; } = new()
    {
        Info = new MachineInfo("ORCHARD-07", "robin", "Windows 10.0.26100.0", false),
        UserSid = UserSid,
        UserProfile = UserProfile,
        WindowsDirectory = @"C:\Windows",
        Variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["SystemRoot"] = @"C:\Windows",
            ["windir"] = @"C:\Windows",
            ["ProgramFiles"] = @"C:\Program Files",
            ["ProgramData"] = @"C:\ProgramData",
            ["USERPROFILE"] = UserProfile,
            ["APPDATA"] = $@"{UserProfile}\AppData\Roaming",
            ["LOCALAPPDATA"] = $@"{UserProfile}\AppData\Local",
            ["TEMP"] = $@"{UserProfile}\AppData\Local\Temp",
            ["PATH"] = @"C:\Windows\System32;C:\Windows;C:\Windows\System32\WindowsPowerShell\v1.0;\\files\tools",
        },
    };

    public AuditSources Sources => new(Context, Registry, Files, Files, Tasks, Wmi);

    public Snapshot Scan(DateTimeOffset? time = null) => new Auditor(Sources, new FixedClock(time ?? DateTimeOffset.UnixEpoch)).Run();

    public FixtureMachine AddService(string name, string command, int type = 0x10, int start = 2, string? account = "LocalSystem")
    {
        var key = $@"{Services}\{name}";
        Registry.Set(key, "ImagePath", command).Set(key, "Type", type).Set(key, "Start", start);
        if (account is not null)
        {
            Registry.Set(key, "ObjectName", account);
        }

        return this;
    }
}

public sealed class FixedClock(DateTimeOffset time) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => time;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
