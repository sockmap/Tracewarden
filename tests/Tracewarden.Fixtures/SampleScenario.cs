using System.Text;
using Tracewarden.Core.Collectors;
using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Fixtures;

public static class SampleScenario
{
    private const string Trusted = "Larkspur Software Ltd";
    private const string NotesClient = @"C:\Program Files\Larkspur Notes\notes.exe";
    private const string BackupAgent = @"C:\Program Files\Fernhill Backup\agent.exe";
    private const string ComClass = "{0A5C1E70-9B1F-4C8E-8D55-3F1E5B7C2A10}";

    public static DateTimeOffset BaselineTime { get; } = new(2026, 3, 9, 8, 15, 0, TimeSpan.Zero);

    public static DateTimeOffset LaterTime { get; } = new(2026, 3, 16, 8, 20, 0, TimeSpan.Zero);

    public static Snapshot Baseline() => CreateBaseline().Scan(BaselineTime);

    public static Snapshot Later() => ApplyIncident(CreateBaseline()).Scan(LaterTime);

    private static FixtureMachine CreateBaseline()
    {
        var machine = new FixtureMachine();
        AddApplications(machine);
        AddWindowsParts(machine);
        AddGaps(machine);
        return machine;
    }

    private static void AddApplications(FixtureMachine machine)
    {
        const string chat = $@"{FixtureMachine.UserProfile}\AppData\Local\Pebble\pebble.exe";
        const string scanner = @"C:\Program Files\Scanner Tools\bin\scanhelper.exe";
        const string stylus = @"C:\Program Files\Stylus\tray.exe";
        machine.Files
            .Add(NotesClient, "notes 4.1", SignatureStatus.Trusted, Trusted)
            .Add(BackupAgent, "agent 7.0", SignatureStatus.Trusted, "Fernhill Systems GmbH")
            .Add(chat, "pebble 2.8", SignatureStatus.Trusted, "Pebble Chat Inc")
            .Add(scanner, "scanhelper 1.2")
            .Add(stylus, "stylus 3.3", SignatureStatus.Expired, "Stylus Devices")
            .Add($@"{FixtureMachine.UserStartup}\Notes.lnk", ShellLinkBuilder.Local(NotesClient, "--tray"));
        machine.Registry
            .Set(FixtureMachine.UserRun, "Pebble", $"\"{chat}\" --autostart")
            .Set(FixtureMachine.UserRun, "OldSync", @"C:\Program Files\OldSync\sync.exe /start")
            .Set(FixtureMachine.MachineRun, "Stylus Tray", $"\"{stylus}\"");
        machine
            .AddService("FernhillBackup", $"\"{BackupAgent}\" --service")
            .AddService("ScannerHelper", scanner);
        machine.Tasks.Tasks.Add(new RegisteredTask(@"\Larkspur\Update", TaskXml.Exec(NotesClient, "--check-updates", trigger: "CalendarTrigger"), true));
    }

    private static void AddWindowsParts(FixtureMachine machine)
    {
        const string cleanup = @"C:\Windows\System32\cleansvc.dll";
        const string disk = @"C:\Windows\System32\drivers\disk.sys";
        const string maintenance = @"C:\Windows\System32\maint.dll";
        machine.Files.AddWindows(cleanup).AddWindows(disk).AddWindows(maintenance);
        machine
            .AddService("CleanSvc", @"%SystemRoot%\System32\svchost.exe -k netsvcs -p", 0x20)
            .AddService("disk", @"System32\drivers\disk.sys", 0x01, 0, null);
        machine.Registry
            .Set($@"{FixtureMachine.Services}\CleanSvc\Parameters", "ServiceDll", @"%SystemRoot%\System32\cleansvc.dll")
            .Set($@"HKLM\SOFTWARE\Classes\CLSID\{ComClass}\InprocServer32", string.Empty, maintenance);
        machine.Tasks.Tasks.Add(new RegisteredTask(@"\Microsoft\Windows\Maintenance\Tidy", TaskXml.ComHandler(ComClass), true));
        machine.Wmi.AddBound("NTEventLogEventConsumer", "SCM Event Log Consumer", "select * from MSFT_SCMEventLogEvent");
    }

    private static void AddGaps(FixtureMachine machine)
    {
        machine.Registry
            .Deny(FixtureMachine.TaskTree)
            .Deny(@"HKU\S-1-5-19")
            .Set($@"{FixtureMachine.ProfileList}\{FixtureMachine.OtherSid}", "ProfileImagePath", FixtureMachine.OtherProfile);
        machine.Files.DenyFolder($@"{FixtureMachine.OtherProfile}\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup");
    }

    private static FixtureMachine ApplyIncident(FixtureMachine machine)
    {
        const string impostor = $@"{FixtureMachine.UserProfile}\AppData\Local\Temp\svchost.exe";
        const string invoice = $@"{FixtureMachine.UserProfile}\Downloads\invoice.pdf.exe";
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes("Get-Content C:\\ProgramData\\demo.txt | Out-Null"));
        machine.Files
            .Add(impostor, "synthetic sample")
            .Add(invoice, "synthetic invoice sample")
            .Add(BackupAgent, "agent 7.1", SignatureStatus.Trusted, "Fernhill Systems GmbH")
            .Add($@"{FixtureMachine.UserStartup}\Invoice.lnk", ShellLinkBuilder.Local(invoice))
            .Add(NotesClient, "notes 4.1 altered", SignatureStatus.HashMismatch, Trusted);
        machine.Registry
            .Set(FixtureMachine.UserRun, "Windows Host", impostor)
            .Remove(FixtureMachine.UserRun, "OldSync")
            .Set(FixtureMachine.Winlogon, "Shell", $"explorer.exe, {impostor}")
            .Set($@"{FixtureMachine.ImageOptions}\sethc.exe", "Debugger", @"C:\Windows\System32\cmd.exe");
        machine.Tasks.Tasks.Add(new RegisteredTask(
            @"\Telemetry Refresh",
            TaskXml.Exec("powershell.exe", $"-NoProfile -WindowStyle Hidden -EncodedCommand {encoded}", hidden: true),
            true));
        machine.Wmi.AddBound(
            WmiSubscriptionCollector.CommandConsumer,
            "Disk Watch",
            "SELECT * FROM __InstanceModificationEvent WITHIN 60 WHERE TargetInstance ISA 'Win32_PerfFormattedData_PerfOS_System'",
            ("CommandLineTemplate", $"{impostor} --quiet"));
        return machine;
    }
}
