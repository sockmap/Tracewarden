using System.Text;

namespace Tracewarden.Fixtures;

public static class ShellLinkBuilder
{
    private const uint HasLinkInfo = 0x02;
    private const uint HasWorkingDirectory = 0x10;
    private const uint HasArguments = 0x20;
    private const uint IsUnicode = 0x80;

    public static byte[] Local(string target, string? arguments = null, string? workingDirectory = null, string? environmentTarget = null)
    {
        return Build(LocalInfo(target), arguments, workingDirectory, environmentTarget);
    }

    public static byte[] Network(string share, string suffix) => Build(NetworkInfo(share, suffix), null, null, null);

    public static byte[] WithoutTarget() => Build(null, null, null, null);

    private static byte[] Build(byte[]? info, string? arguments, string? workingDirectory, string? environmentTarget)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        var flags = IsUnicode
            | (info is null ? 0 : HasLinkInfo)
            | (workingDirectory is null ? 0 : HasWorkingDirectory)
            | (arguments is null ? 0 : HasArguments);
        writer.Write(0x4C);
        writer.Write(new Guid("00021401-0000-0000-C000-000000000046").ToByteArray());
        writer.Write(flags);
        writer.Write(new byte[0x4C - 24]);
        writer.Write(info ?? []);
        WriteText(writer, workingDirectory);
        WriteText(writer, arguments);
        if (environmentTarget is not null)
        {
            writer.Write(0x314);
            writer.Write(0xA0000001);
            writer.Write(new byte[260]);
            var text = new byte[520];
            Encoding.Unicode.GetBytes(environmentTarget, text);
            writer.Write(text);
        }

        writer.Write(0);
        return stream.ToArray();
    }

    private static byte[] LocalInfo(string target)
    {
        const int header = 0x1C;
        var path = Encoding.ASCII.GetBytes(target + '\0');
        return Join(header + path.Length + 1, header, 1, 0, header, 0, header + path.Length, path, new byte[1]);
    }

    private static byte[] NetworkInfo(string share, string suffix)
    {
        const int header = 0x1C;
        var name = Encoding.ASCII.GetBytes(share + '\0');
        var network = Join(0x14 + name.Length, 0, 0x14, 0, 0, name);
        var end = Encoding.ASCII.GetBytes(suffix + '\0');
        return Join(header + network.Length + end.Length, header, 2, 0, 0, header, header + network.Length, network, end);
    }

    private static byte[] Join(params object[] parts)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        foreach (var part in parts)
        {
            if (part is byte[] bytes)
            {
                writer.Write(bytes);
            }
            else
            {
                writer.Write((int)part);
            }
        }

        return stream.ToArray();
    }

    private static void WriteText(BinaryWriter writer, string? text)
    {
        if (text is not null)
        {
            writer.Write((ushort)text.Length);
            writer.Write(Encoding.Unicode.GetBytes(text));
        }
    }
}
