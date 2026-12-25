using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Tracewarden.Core;
using Tracewarden.Windows;

namespace Tracewarden.Tests;

public sealed class ReadOnlyTests
{
    private static readonly Dictionary<string, string[]> ChangingMembers = new()
    {
        ["RegistryKey"] = ["SetValue", "CreateSubKey", "DeleteValue", "DeleteSubKey", "SetAccessControl"],
        ["Registry"] = ["SetValue"],
        ["File"] = ["Write", "Append", "Delete", "Move", "Copy", "Create", "Set", "Replace", "OpenWrite", "Encrypt", "Decrypt"],
        ["FileInfo"] = ["Delete", "MoveTo", "CopyTo", "Create", "set_", "Replace", "OpenWrite", "AppendText"],
        ["FileSystemInfo"] = ["Delete", "set_", "CreateAsSymbolicLink"],
        ["Directory"] = ["Create", "Delete", "Move", "Set"],
        ["DirectoryInfo"] = ["Create", "Delete", "MoveTo"],
        ["Process"] = ["Start", "Kill"],
        ["ServiceController"] = [""],
        ["ManagementObject"] = ["Put", "Delete", "InvokeMethod", "CopyTo"],
        ["ManagementBaseObject"] = ["SetPropertyValue", "set_"],
    };

    [Fact]
    public void WindowsReadersCallNothingThatChangesTheSystem()
    {
        Assert.Empty(ChangingCalls(typeof(WindowsAudit).Assembly));
    }

    [Fact]
    public void CoreOnlyCreatesItsOutputFolder()
    {
        Assert.Equal(["Directory.CreateDirectory"], ChangingCalls(typeof(Auditor).Assembly));
    }

    private static List<string> ChangingCalls(Assembly assembly)
    {
        using var stream = File.OpenRead(assembly.Location);
        using var image = new PEReader(stream);
        var metadata = image.GetMetadataReader();
        return metadata.MemberReferences
            .Select(metadata.GetMemberReference)
            .Where(member => member.Parent.Kind == HandleKind.TypeReference)
            .Select(member => (
                Type: metadata.GetString(metadata.GetTypeReference((TypeReferenceHandle)member.Parent).Name),
                Member: metadata.GetString(member.Name)))
            .Where(call => ChangingMembers.TryGetValue(call.Type, out var prefixes)
                && prefixes.Any(prefix => call.Member.StartsWith(prefix, StringComparison.Ordinal)))
            .Select(call => $"{call.Type}.{call.Member}")
            .ToList();
    }
}
