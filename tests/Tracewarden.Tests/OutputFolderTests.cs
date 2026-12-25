using Tracewarden.Core.Reporting;

namespace Tracewarden.Tests;

public sealed class OutputFolderTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("tracewarden-");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void NeverOverwritesFiles()
    {
        var output = new OutputFolder(Path.Combine(_folder.FullName, "new"), []);

        var first = output.Write("a", "json", "1");
        var second = output.Write("a", "json", "2");

        Assert.NotEqual(first, second);
        Assert.Equal("1", File.ReadAllText(first));
        Assert.Equal("2", File.ReadAllText(second));
    }

    [Theory]
    [InlineData("")]
    [InlineData(@"inner\deeper")]
    [InlineData(@"other\..\inner")]
    public void RefusesProtectedLocations(string child)
    {
        var path = Path.Combine(_folder.FullName, child);

        Assert.Throws<InvalidOperationException>(() => new OutputFolder(path, [_folder.FullName.ToUpperInvariant()]));
    }

    [Fact]
    public void AllowsFoldersWithASimilarName()
    {
        Assert.NotNull(new OutputFolder(_folder.FullName + "-other", [_folder.FullName]));
    }

    [Theory]
    [InlineData(@"..\escape")]
    [InlineData("a/b")]
    [InlineData("a:b")]
    public void RefusesNamesThatLeaveTheFolder(string name)
    {
        Assert.Throws<ArgumentException>(() => new OutputFolder(_folder.FullName, []).Write(name, "json", "x"));
    }
}
