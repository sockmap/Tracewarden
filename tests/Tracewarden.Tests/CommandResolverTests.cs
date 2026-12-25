using System.Text;
using Tracewarden.Core.Resolution;
using Tracewarden.Fixtures;

namespace Tracewarden.Tests;

public sealed class CommandResolverTests
{
    private readonly FixtureMachine _machine = new();

    private CommandResolver Resolver => new(_machine.Context, _machine.Files);

    [Theory]
    [InlineData("\"C:\\Program Files\\App\\app.exe\" --tray", "--tray")]
    [InlineData("C:\\Program Files\\App\\app.exe --tray", "--tray")]
    [InlineData("C:\\Program Files\\App\\app --tray", "--tray")]
    [InlineData("%ProgramFiles%\\App\\app.exe", "")]
    [InlineData("\\??\\C:\\Program Files\\App\\app.exe", "")]
    [InlineData("\\\\?\\C:\\Program Files\\App\\app.exe", "")]
    [InlineData("\\Program Files\\App\\app.exe", "")]
    [InlineData("C:/Program Files/App/../App/app.exe", "")]
    [InlineData("\"C:\\Program Files\\App\\app.exe", "")]
    public void FindsProgramInDifferentSpellings(string command, string arguments)
    {
        _machine.Files.Add(@"C:\Program Files\App\app.exe", "app");

        var resolved = Resolver.Resolve(command);

        Assert.Equal(ResolutionKind.File, resolved.Kind);
        Assert.Equal(@"C:\Program Files\App\app.exe", resolved.Target);
        Assert.Equal(arguments, resolved.Arguments);
    }

    [Fact]
    public void PrefersTheShorterPathThatWindowsWouldStart()
    {
        _machine.Files.Add(@"C:\Program Files\App\app.exe", "app").Add(@"C:\Program.exe", "planted");

        var resolved = Resolver.Resolve(@"C:\Program Files\App\app.exe");

        Assert.Equal(@"C:\Program.exe", resolved.Target);
    }

    [Theory]
    [InlineData(@"System32\drivers\disk.sys")]
    [InlineData(@"\SystemRoot\System32\drivers\disk.sys")]
    [InlineData(@"%SystemRoot%\System32\drivers\disk.sys")]
    public void ResolvesDriverPaths(string command)
    {
        _machine.Files.AddWindows(@"C:\Windows\System32\drivers\disk.sys");

        Assert.Equal(@"C:\Windows\System32\drivers\disk.sys", Resolver.Resolve(command).Target, ignoreCase: true);
    }

    [Theory]
    [InlineData(@"rundll32.exe C:\Tools\lib.dll,Start")]
    [InlineData(@"rundll32.exe /d C:\Tools\lib.dll,Start")]
    [InlineData("rundll32.exe \"C:\\Tools\\lib.dll\",Start 1")]
    [InlineData(@"C:\Windows\System32\regsvr32.exe /s C:\Tools\lib.dll")]
    [InlineData(@"cmd.exe /c rundll32 C:\Tools\lib.dll,Start")]
    [InlineData("cmd /d /c \"\"C:\\Tools\\lib.dll\" one\"")]
    [InlineData(@"conhost.exe --headless rundll32.exe C:\Tools\lib.dll,Start")]
    public void LooksBehindHostPrograms(string command)
    {
        _machine.Files.Add(@"C:\Tools\lib.dll", "lib");

        var resolved = Resolver.Resolve(command);

        Assert.Equal(@"C:\Tools\lib.dll", resolved.Target);
        Assert.NotNull(resolved.HostProgram);
    }

    [Theory]
    [InlineData("powershell.exe -ExecutionPolicy Bypass -File \"C:\\My Scripts\\job.ps1\" -Fast")]
    [InlineData("powershell -nop -w hidden \"C:\\My Scripts\\job.ps1\"")]
    [InlineData("wscript.exe //B \"C:\\My Scripts\\job.ps1\"")]
    public void FindsScriptFiles(string command)
    {
        _machine.Files.Add(@"C:\My Scripts\job.ps1", "job");

        Assert.Equal(@"C:\My Scripts\job.ps1", Resolver.Resolve(command).Target);
    }

    [Fact]
    public void DecodesEncodedPowerShell()
    {
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes("Get-Date"));

        var resolved = Resolver.Resolve($"powershell.exe -nop -enc {encoded}");

        Assert.Equal(ResolutionKind.Inline, resolved.Kind);
        Assert.Equal("Get-Date", resolved.DecodedCommand);
    }

    [Fact]
    public void SurvivesInvalidEncodedText()
    {
        var resolved = Resolver.Resolve("powershell.exe -enc not*base64");

        Assert.Equal(ResolutionKind.Inline, resolved.Kind);
        Assert.Null(resolved.DecodedCommand);
    }

    [Theory]
    [InlineData(@"\\server\share\tool.exe /quiet", @"\\server\share\tool.exe")]
    [InlineData("\"\\\\server\\share\\tool.exe\" /quiet", @"\\server\share\tool.exe")]
    [InlineData(@"\\?\UNC\server\share\tool.exe", @"\\server\share\tool.exe")]
    [InlineData(@"rundll32.exe \\server\share\lib.dll,Start", @"\\server\share\lib.dll")]
    [InlineData(@"powershell.exe -File \\server\share\job.ps1", @"\\server\share\job.ps1")]
    [InlineData(@"cmd.exe /c \\server\share\job.cmd", @"\\server\share\job.cmd")]
    public void NeverTouchesNetworkPaths(string command, string target)
    {
        var resolved = Resolver.Resolve(command);

        Assert.Equal(ResolutionKind.NetworkPath, resolved.Kind);
        Assert.Equal(target, resolved.Target);
        Assert.DoesNotContain(_machine.Files.Accessed, path => path.StartsWith(@"\\", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\0")]
    public void EmptyCommandsAreUnresolved(string command)
    {
        Assert.Equal(ResolutionKind.Unresolved, Resolver.Resolve(command).Kind);
    }

    [Theory]
    [InlineData("\"")]
    [InlineData("\"\"")]
    [InlineData("%missing%")]
    [InlineData("C:\\bad|name?.exe")]
    [InlineData("C:")]
    [InlineData("C:\\")]
    [InlineData("rundll32.exe ,")]
    [InlineData("cmd /c \"")]
    [InlineData("cmd /c cmd /c cmd /c cmd /c cmd /c cmd /c nothing")]
    [InlineData("powershell -")]
    [InlineData("powershell -File")]
    public void MalformedCommandsDoNotThrow(string command)
    {
        Assert.NotNull(Resolver.Resolve(command));
    }

    [Fact]
    public void RandomCommandsDoNotThrow()
    {
        string[] parts =
        [
            "\"", " ", ",", "\\", "/", ":", "%", ".", "..", "cmd", "powershell", "rundll32", "mshta", "wscript", "conhost", "python",
            " /c ", " -File ", " -enc ", " -w ", "C:\\", "\\??\\", "\\\\", ".exe", ".ps1", "http://", "|", "\u0001", "\ud800",
        ];
        var random = new Random(11);
        for (var round = 0; round < 50_000; round++)
        {
            var command = string.Concat(Enumerable.Range(0, random.Next(1, 14)).Select(_ => parts[random.Next(parts.Length)]));
            Assert.NotNull(Resolver.Resolve(command, null, "C:\\"));
        }
    }

    [Fact]
    public void LongCommandsAreBounded()
    {
        var resolved = Resolver.Resolve(string.Join(' ', Enumerable.Repeat("part", 5000)));

        Assert.Equal(ResolutionKind.Unresolved, resolved.Kind);
        Assert.True(_machine.Files.Accessed.Count < 2000);
    }

    [Fact]
    public void UsesTheProfileOfTheOwningUser()
    {
        _machine.Files.Add(@"C:\Users\guest\AppData\Roaming\tool.exe", "tool");

        var resolved = Resolver.Resolve(@"%APPDATA%\tool.exe", FixtureMachine.OtherProfile);

        Assert.Equal(@"C:\Users\guest\AppData\Roaming\tool.exe", resolved.Target);
    }

    [Fact]
    public void UsesTheWorkingDirectory()
    {
        _machine.Files.Add(@"C:\Work\tool.exe", "tool");

        Assert.Equal(@"C:\Work\tool.exe", Resolver.Resolve("tool.exe /x", null, @"C:\Work\").Target);
    }

    [Fact]
    public void FallsBackToThe32BitSystemFolder()
    {
        _machine.Files.AddWindows(@"C:\Windows\SysWOW64\old.exe");

        Assert.Equal(@"C:\Windows\SysWOW64\old.exe", Resolver.Resolve(@"C:\Windows\System32\old.exe").Target);
    }
}
