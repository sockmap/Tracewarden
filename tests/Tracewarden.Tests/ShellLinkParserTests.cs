using Tracewarden.Core.Resolution;
using Tracewarden.Fixtures;

namespace Tracewarden.Tests;

public sealed class ShellLinkParserTests
{
    [Fact]
    public void ReadsLocalTargetArgumentsAndFolder()
    {
        var parsed = ShellLinkParser.TryParse(ShellLinkBuilder.Local(@"C:\App\app.exe", "--tray", @"C:\App"), out var link);

        Assert.True(parsed);
        Assert.Equal(new ShellLink(@"C:\App\app.exe", "--tray", @"C:\App"), link);
    }

    [Fact]
    public void PrefersTheEnvironmentTarget()
    {
        Assert.True(ShellLinkParser.TryParse(ShellLinkBuilder.Local(@"C:\App\app.exe", environmentTarget: @"%ProgramFiles%\App\app.exe"), out var link));

        Assert.Equal(@"%ProgramFiles%\App\app.exe", link.Target);
    }

    [Fact]
    public void ReadsNetworkTargets()
    {
        Assert.True(ShellLinkParser.TryParse(ShellLinkBuilder.Network(@"\\server\share", "app.exe"), out var link));

        Assert.Equal(@"\\server\share\app.exe", link.Target);
    }

    [Fact]
    public void ReportsShortcutsWithoutFileTarget()
    {
        Assert.True(ShellLinkParser.TryParse(ShellLinkBuilder.WithoutTarget(), out var link));
        Assert.Null(link.Target);
    }

    [Fact]
    public void RejectsOtherFiles()
    {
        Assert.False(ShellLinkParser.TryParse([], out _));
        Assert.False(ShellLinkParser.TryParse(new byte[200], out _));
    }

    [Fact]
    public void EveryTruncationIsHandled()
    {
        var data = ShellLinkBuilder.Local(@"C:\App\app.exe", "--tray", @"C:\App", @"%ProgramFiles%\App\app.exe");
        for (var length = 0; length < data.Length; length++)
        {
            if (!ShellLinkParser.TryParse(data.AsSpan(0, length), out var link))
            {
                Assert.Null(link.Target);
            }
        }
    }

    [Fact]
    public void RandomDamageIsHandled()
    {
        var original = ShellLinkBuilder.Local(@"C:\App\app.exe", "--tray", @"C:\App", @"%ProgramFiles%\App\app.exe");
        var random = new Random(7);
        for (var round = 0; round < 20_000; round++)
        {
            var data = (byte[])original.Clone();
            for (var change = 0; change < 4; change++)
            {
                data[random.Next(0x14, data.Length)] = (byte)random.Next(256);
            }

            if (!ShellLinkParser.TryParse(data, out var link))
            {
                Assert.Null(link.Target);
            }
        }
    }

    [Fact]
    public void ReadsShortcutsWrittenByWindows()
    {
        var folder = Directory.CreateTempSubdirectory("tracewarden-");
        try
        {
            var target = Path.Combine(Environment.SystemDirectory, "notepad.exe");
            var path = Path.Combine(folder.FullName, "real.lnk");
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!)!;
            dynamic shortcut = shell.CreateShortcut(path);
            shortcut.TargetPath = target;
            shortcut.Arguments = "\"C:\\a file.txt\"";
            shortcut.WorkingDirectory = folder.FullName;
            shortcut.Save();

            Assert.True(ShellLinkParser.TryParse(File.ReadAllBytes(path), out var link));
            Assert.Equal(target, link.Target, ignoreCase: true);
            Assert.Equal("\"C:\\a file.txt\"", link.Arguments);
            Assert.Equal(folder.FullName, link.WorkingDirectory, ignoreCase: true);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
