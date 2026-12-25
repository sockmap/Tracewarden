using Tracewarden.Core.Collectors;
using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;
using Tracewarden.Fixtures;

namespace Tracewarden.Tests;

public sealed class CollectorTests
{
    private readonly FixtureMachine _machine = new();

    private AutostartEntry Single(EntryCategory category, string name) =>
        Assert.Single(_machine.Scan().Entries, entry => entry.Category == category && entry.Name == name);

    [Theory]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Run")]
    [InlineData(@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run")]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\RunOnce")]
    [InlineData(@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce")]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run")]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\RunOnceEx\0001")]
    public void ReadsEveryRunKeyForMachineAndUser(string key)
    {
        _machine.Registry
            .Set($@"HKLM\{key}", "FromMachine", @"C:\Windows\explorer.exe")
            .Set($@"{FixtureMachine.UserRoot}\{key}", "FromUser", @"C:\Windows\explorer.exe");

        Assert.Equal("Any user who signs in", Single(EntryCategory.RunKey, "FromMachine").Principal);
        Assert.Equal("robin", Single(EntryCategory.RunKey, "FromUser").Principal);
    }

    [Theory]
    [InlineData((byte)0x02, EntryState.Enabled)]
    [InlineData((byte)0x03, EntryState.Disabled)]
    [InlineData((byte)0x06, EntryState.Enabled)]
    [InlineData((byte)0x07, EntryState.Disabled)]
    public void ReadsTheStartupSwitchFromTaskManager(byte flag, EntryState expected)
    {
        _machine.Registry
            .Set(FixtureMachine.UserRun, "App", @"C:\App\app.exe")
            .Set($@"{FixtureMachine.UserRoot}\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", "App", new byte[] { flag, 0, 0 });

        Assert.Equal(expected, Single(EntryCategory.RunKey, "App").State);
    }

    [Fact]
    public void SkipsRunValuesThatAreNotText()
    {
        _machine.Registry.Set(FixtureMachine.UserRun, "Binary", new byte[] { 1, 2 }).Set(FixtureMachine.UserRun, "Empty", " ");

        Assert.DoesNotContain(_machine.Scan().Entries, entry => entry.Category == EntryCategory.RunKey);
    }

    [Fact]
    public void ReportsHivesOfOtherUsers()
    {
        _machine.Registry
            .Deny(@"HKU\S-1-5-19")
            .Set($@"{FixtureMachine.ProfileList}\{FixtureMachine.OtherSid}", "ProfileImagePath", FixtureMachine.OtherProfile);

        var gaps = _machine.Scan().Gaps;

        Assert.Contains(gaps, gap => gap is { Category: EntryCategory.RunKey, Reason: GapReason.AccessDenied, Location: @"HKU\S-1-5-19" });
        Assert.Contains(gaps, gap => gap.Category == EntryCategory.RunKey && gap.Reason == GapReason.NotLoaded && gap.Location.EndsWith(FixtureMachine.OtherSid, StringComparison.Ordinal));
    }

    [Fact]
    public void ReadsStartupFoldersOfEveryProfile()
    {
        _machine.Registry.Set($@"{FixtureMachine.ProfileList}\{FixtureMachine.OtherSid}", "ProfileImagePath", FixtureMachine.OtherProfile);
        _machine.Files
            .Add($@"{FixtureMachine.UserStartup}\mine.cmd", "mine")
            .Add($@"{FixtureMachine.UserStartup}\desktop.ini", "ini")
            .Add($@"{FixtureMachine.CommonStartup}\shared.exe", "shared")
            .Add($@"{FixtureMachine.OtherProfile}\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup\theirs.exe", "theirs");

        var names = _machine.Scan().Entries.Where(entry => entry.Category == EntryCategory.StartupFolder).Select(entry => entry.Name);

        Assert.Equal(["mine.cmd", "shared.exe", "theirs.exe"], names.Order());
    }

    [Fact]
    public void FollowsRedirectedStartupFolders()
    {
        _machine.Registry.Set(
            $@"{FixtureMachine.UserRoot}\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders",
            "Startup",
            @"%USERPROFILE%\Elsewhere");
        _machine.Files.Add($@"{FixtureMachine.UserProfile}\Elsewhere\moved.exe", "moved");

        Assert.Equal($@"{FixtureMachine.UserProfile}\Elsewhere", Single(EntryCategory.StartupFolder, "moved.exe").Location);
    }

    [Fact]
    public void NeverOpensStartupFoldersOnTheNetwork()
    {
        _machine.Registry.Set(
            $@"{FixtureMachine.UserRoot}\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders",
            "Startup",
            @"\\server\profiles\Startup");

        Assert.Contains(_machine.Scan().Gaps, gap => gap.Reason == GapReason.NetworkPath);
        Assert.DoesNotContain(_machine.Files.Accessed, path => path.StartsWith(@"\\", StringComparison.Ordinal));
    }

    [Fact]
    public void ReportsDamagedShortcuts()
    {
        _machine.Files.Add($@"{FixtureMachine.UserStartup}\broken.lnk", "not a shortcut");

        var snapshot = _machine.Scan();

        Assert.Contains(snapshot.Gaps, gap => gap.Reason == GapReason.Malformed);
        Assert.Contains(snapshot.Entries, entry => entry.Name == "broken.lnk");
    }

    [Fact]
    public void ReportsUnreadableShortcuts()
    {
        _machine.Files.AddUnreadable($@"{FixtureMachine.UserStartup}\locked.lnk", TargetStatus.AccessDenied);

        var snapshot = _machine.Scan();

        Assert.Contains(snapshot.Gaps, gap => gap.Reason == GapReason.AccessDenied && gap.Location.EndsWith("locked.lnk", StringComparison.Ordinal));
        Assert.Equal(TargetStatus.AccessDenied, Assert.Single(snapshot.Entries, entry => entry.Name == "locked.lnk").Target.Status);
    }

    [Fact]
    public void ResolvesSharedServiceLibraries()
    {
        _machine.Files.AddWindows(@"C:\Windows\System32\net.dll");
        _machine.AddService("Net", @"%SystemRoot%\System32\svchost.exe -k netsvcs", 0x20, account: @"NT AUTHORITY\LocalService");
        _machine.Registry.Set($@"{FixtureMachine.Services}\Net\Parameters", "ServiceDll", @"%SystemRoot%\System32\net.dll");

        var entry = Single(EntryCategory.Service, "Net");

        Assert.Equal(@"C:\Windows\System32\net.dll", entry.Target.Path);
        Assert.Equal(@"C:\Windows\System32\svchost.exe", entry.HostProgram);
        Assert.Equal(@"NT AUTHORITY\LocalService", entry.Principal);
    }

    [Fact]
    public void SaysWhenAServiceLibraryIsUnknown()
    {
        _machine.AddService("Closed", @"%SystemRoot%\System32\svchost.exe -k local", 0x20);
        _machine.Registry.Deny($@"{FixtureMachine.Services}\Closed\Parameters");

        var entry = Single(EntryCategory.Service, "Closed");

        Assert.Equal(@"C:\Windows\System32\svchost.exe", entry.Target.Path);
        Assert.StartsWith("Not identified", entry.Details[DetailNames.ServiceLibrary], StringComparison.Ordinal);
    }

    [Fact]
    public void CountsGapsForTheAreaTheyBelongTo()
    {
        _machine.AddService("Closed", @"C:\Windows\System32\svchost.exe -k local", 0x20);
        _machine.Registry.Deny($@"{FixtureMachine.Services}\Closed\Parameters");
        var partial = _machine.Scan().Coverage;
        _machine.Registry.Deny($@"{FixtureMachine.Services}\Secret");
        var unknown = _machine.Scan().Coverage;

        Assert.Equal(CoverageStatus.Partial, partial.Single(item => item.Category == EntryCategory.Service).Status);
        Assert.Equal(CoverageStatus.Complete, partial.Single(item => item.Category == EntryCategory.Driver).Status);
        Assert.Equal(CoverageStatus.Partial, unknown.Single(item => item.Category == EntryCategory.Driver).Status);
    }

    [Fact]
    public void DoesNotMistakeSimilarNamesForTheSharedHost()
    {
        _machine.AddService("Ports", @"C:\Tools\SMSvcHost.exe");

        Assert.DoesNotContain(DetailNames.ServiceLibrary, Single(EntryCategory.Service, "Ports").Details.Keys);
    }

    [Fact]
    public void SaysWhenAComClassHasNoFile()
    {
        _machine.Tasks.Tasks.Add(new RegisteredTask(@"\Packaged", TaskXml.ComHandler("{1}"), true));

        var target = Single(EntryCategory.ScheduledTask, "Packaged").Target;

        Assert.Equal(TargetStatus.Unresolved, target.Status);
        Assert.Contains("COM class", target.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void SeparatesDriversAndUsesTheDefaultPath()
    {
        _machine.Files.AddWindows(@"C:\Windows\System32\drivers\disk.sys");
        _machine.Registry.Set($@"{FixtureMachine.Services}\disk", "Type", 1).Set($@"{FixtureMachine.Services}\disk", "Start", 0);

        var entry = Single(EntryCategory.Driver, "disk");

        Assert.Equal(TargetStatus.Present, entry.Target.Status);
        Assert.Equal("Boot loader", entry.Trigger);
    }

    [Fact]
    public void MergesUserServiceInstancesOnlyWhenTheyMatch()
    {
        _machine
            .AddService("Clip", @"C:\Windows\explorer.exe", 0x50)
            .AddService("Clip_1a2b", @"C:\Windows\explorer.exe", 0xD0)
            .AddService("Clip_9f9f", @"C:\Other\clip.exe", 0xD0);

        var names = _machine.Scan().Entries.Where(entry => entry.Category == EntryCategory.Service).Select(entry => entry.Name);

        Assert.Equal(["Clip", "Clip_9f9f"], names.Order());
    }

    [Fact]
    public void ListsFailureCommandsAndDisabledServices()
    {
        _machine.AddService("Agent", @"C:\Agent\agent.exe", start: 4);
        _machine.Registry.Set($@"{FixtureMachine.Services}\Agent", "FailureCommand", @"C:\Agent\recover.cmd");

        Assert.Equal(EntryState.Disabled, Single(EntryCategory.Service, "Agent").State);
        Assert.Equal(@"C:\Agent\recover.cmd", Single(EntryCategory.Service, "Agent (failure command)").Command);
    }

    [Fact]
    public void MarksServicesUnavailableWhenTheRootIsDenied()
    {
        _machine.Registry.Deny(FixtureMachine.Services);

        var coverage = _machine.Scan().Coverage;

        Assert.Equal(CoverageStatus.Unavailable, coverage.Single(item => item.Category == EntryCategory.Service).Status);
        Assert.Equal(CoverageStatus.Unavailable, coverage.Single(item => item.Category == EntryCategory.Driver).Status);
    }

    [Fact]
    public void ReadsTaskActions()
    {
        _machine.Files.Add(@"C:\My App\app.exe", "app");
        _machine.Tasks.Tasks.Add(new RegisteredTask(@"\Vendor\Update", TaskXml.Exec(@"C:\My App\app.exe", "/q", hidden: true), false));

        var entry = Single(EntryCategory.ScheduledTask, "Update");

        Assert.Equal(@"\Vendor", entry.Location);
        Assert.Equal(@"C:\My App\app.exe", entry.Target.Path);
        Assert.Equal("At sign-in", entry.Trigger);
        Assert.Equal(EntryState.Disabled, entry.State);
        Assert.Equal("Yes", entry.Details[DetailNames.Hidden]);
    }

    [Fact]
    public void DetectsPerUserComOverrides()
    {
        const string id = "{11111111-2222-3333-4444-555555555555}";
        _machine.Files.AddWindows(@"C:\Windows\System32\real.dll").Add(@"C:\Users\robin\fake.dll", "fake");
        _machine.Registry
            .Set($@"HKLM\SOFTWARE\Classes\CLSID\{id}\InprocServer32", string.Empty, @"C:\Windows\System32\real.dll")
            .Set($@"{FixtureMachine.UserRoot}\Software\Classes\CLSID\{id}\InprocServer32", string.Empty, @"C:\Users\robin\fake.dll");
        _machine.Tasks.Tasks.Add(new RegisteredTask(@"\Tidy", TaskXml.ComHandler(id), true));

        var entry = Single(EntryCategory.ScheduledTask, "Tidy");

        Assert.Equal(@"C:\Users\robin\fake.dll", entry.Target.Path);
        Assert.Contains(entry.Findings, finding => finding.RuleId == "TW407");
    }

    [Theory]
    [InlineData("")]
    [InlineData("<Task>")]
    [InlineData("<Other/>")]
    [InlineData("<!DOCTYPE Task [<!ENTITY a \"b\">]><Task>&a;</Task>")]
    public void ReportsMalformedTasks(string xml)
    {
        _machine.Tasks.Tasks.Add(new RegisteredTask(@"\Broken", xml, true));

        Assert.Contains(_machine.Scan().Gaps, gap => gap is { Location: @"\Broken", Reason: GapReason.Malformed });
    }

    [Fact]
    public void ReportsTasksThatTheServiceDoesNotList()
    {
        _machine.Tasks.Tasks.Add(new RegisteredTask(@"\Seen", TaskXml.Exec("cmd.exe"), true));
        _machine.Registry
            .Set($@"{FixtureMachine.TaskTree}\Seen", "Id", "{1}")
            .Set($@"{FixtureMachine.TaskTree}\Vendor\Unseen", "Id", "{2}");

        var gap = Assert.Single(_machine.Scan().Gaps, gap => gap.Category == EntryCategory.ScheduledTask);

        Assert.Equal(@"\Vendor\Unseen", gap.Location);
    }

    [Fact]
    public void KeepsWinlogonIdentityWhenAProgramIsAppended()
    {
        var before = Single(EntryCategory.Winlogon, "Shell");
        _machine.Registry.Set(FixtureMachine.Winlogon, "Shell", "explorer.exe, \"C:\\a, b\\x.exe\"");

        Assert.Equal(before.Id, Single(EntryCategory.Winlogon, "Shell [1]").Id);
        Assert.Equal("\"C:\\a, b\\x.exe\"", Single(EntryCategory.Winlogon, "Shell [2]").Command);
    }

    [Fact]
    public void ReadsImageHijacks()
    {
        _machine.Registry
            .Set($@"{FixtureMachine.ImageOptions}\a.exe", "Debugger", @"C:\Tools\dbg.exe")
            .Set($@"{FixtureMachine.ImageOptions}\b.exe", "VerifierDlls", "check.dll other.dll")
            .Set($@"{FixtureMachine.ImageOptions}\b.exe", "GlobalFlag", 0x100)
            .Set($@"{FixtureMachine.ImageOptions}\c.exe", "VerifierDlls", "ignored.dll")
            .Set($@"{FixtureMachine.ImageOptions}\d.exe\Filter0", "Debugger", @"C:\Tools\dbg.exe")
            .Set($@"{FixtureMachine.ImageOptions}\d.exe\Filter0", "FilterFullPath", @"C:\Apps\d.exe")
            .Set($@"{FixtureMachine.ExitMonitors}\e.exe", "MonitorProcess", @"C:\Tools\mon.exe")
            .Deny($@"{FixtureMachine.ImageOptions}\locked.exe");

        var snapshot = _machine.Scan();
        var names = snapshot.Entries.Where(entry => entry.Category == EntryCategory.ImageHijack).Select(entry => entry.Name);

        Assert.Equal(["a.exe", "b.exe", "b.exe", @"C:\Apps\d.exe", "e.exe"], names.Order(StringComparer.OrdinalIgnoreCase));
        Assert.Contains(snapshot.Gaps, gap => gap.Location.EndsWith("locked.exe", StringComparison.Ordinal));
    }

    [Fact]
    public void JoinsWmiConsumersWithTheirFilters()
    {
        _machine.Wmi
            .AddBound(WmiSubscriptionCollector.CommandConsumer, "Bound", "SELECT 1", ("ExecutablePath", @"C:\Windows\System32\cmd.exe"), ("CommandLineTemplate", "cmd /c exit"))
            .AddConsumer(WmiSubscriptionCollector.ScriptConsumer, "Loose", ("ScriptText", "x = \"http://example.test/a\""));

        var bound = Single(EntryCategory.WmiSubscription, "Bound");
        var loose = Single(EntryCategory.WmiSubscription, "Loose");

        Assert.Equal("SELECT 1", bound.Details[DetailNames.Query]);
        Assert.Equal(EntryState.Enabled, bound.State);
        Assert.Equal("\"C:\\Windows\\System32\\cmd.exe\" /c exit", bound.Command);
        Assert.Equal(EntryState.Disabled, loose.State);
        Assert.Contains(loose.Findings, finding => finding.RuleId == "TW303");
    }

    [Fact]
    public void ReportsWmiFailures()
    {
        _machine.Wmi.Gaps.Add(new SourceGap(@"root\subscription", GapReason.AccessDenied, "Access denied"));

        Assert.Equal(CoverageStatus.Unavailable, _machine.Scan().Coverage.Single(item => item.Category == EntryCategory.WmiSubscription).Status);
    }
}
