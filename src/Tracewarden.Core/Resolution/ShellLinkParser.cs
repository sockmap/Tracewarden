using System.Buffers.Binary;
using System.Text;

namespace Tracewarden.Core.Resolution;

public sealed record ShellLink(string? Target, string? Arguments, string? WorkingDirectory);

public static class ShellLinkParser
{
    public const int MaximumLength = 1024 * 1024;

    private const int HeaderLength = 0x4C;
    private const int LinkFlagsOffset = 0x14;
    private const uint EnvironmentBlockSignature = 0xA0000001;
    private const int EnvironmentUnicodeOffset = 8 + 260;
    private const int EnvironmentUnicodeLength = 520;

    private static readonly Guid ShellLinkClass = new("00021401-0000-0000-C000-000000000046");
    private static readonly Encoding AnsiEncoding = CodePagesEncodingProvider.Instance.GetEncoding(0) ?? Encoding.Latin1;

    [Flags]
    private enum LinkFlags : uint
    {
        HasTargetIdList = 0x01,
        HasLinkInfo = 0x02,
        HasName = 0x04,
        HasRelativePath = 0x08,
        HasWorkingDirectory = 0x10,
        HasArguments = 0x20,
        HasIconLocation = 0x40,
        IsUnicode = 0x80,
    }

    public static bool TryParse(ReadOnlySpan<byte> data, out ShellLink link)
    {
        link = new ShellLink(null, null, null);
        if (!HasValidHeader(data))
        {
            return false;
        }

        try
        {
            link = Parse(data);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    private static bool HasValidHeader(ReadOnlySpan<byte> data) =>
        data.Length >= HeaderLength
        && BinaryPrimitives.ReadUInt32LittleEndian(data) == HeaderLength
        && new Guid(data.Slice(4, 16)) == ShellLinkClass;

    private static ShellLink Parse(ReadOnlySpan<byte> data)
    {
        var flags = (LinkFlags)BinaryPrimitives.ReadUInt32LittleEndian(data[LinkFlagsOffset..]);
        var offset = HeaderLength;

        if (flags.HasFlag(LinkFlags.HasTargetIdList))
        {
            offset += 2 + BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
        }

        string? target = null;
        if (flags.HasFlag(LinkFlags.HasLinkInfo))
        {
            var length = ReadLength(data, offset);
            target = ReadLinkInfo(data.Slice(offset, length));
            offset += length;
        }

        var unicode = flags.HasFlag(LinkFlags.IsUnicode);
        SkipString(data, flags, LinkFlags.HasName, unicode, ref offset);
        SkipString(data, flags, LinkFlags.HasRelativePath, unicode, ref offset);
        var workingDirectory = SkipString(data, flags, LinkFlags.HasWorkingDirectory, unicode, ref offset);
        var arguments = SkipString(data, flags, LinkFlags.HasArguments, unicode, ref offset);
        SkipString(data, flags, LinkFlags.HasIconLocation, unicode, ref offset);

        return new ShellLink(ReadEnvironmentTarget(data[offset..]) ?? target, arguments, workingDirectory);
    }

    private static string? SkipString(ReadOnlySpan<byte> data, LinkFlags flags, LinkFlags field, bool unicode, ref int offset)
    {
        if (!flags.HasFlag(field))
        {
            return null;
        }

        var characters = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
        var length = unicode ? characters * 2 : characters;
        var bytes = data.Slice(offset + 2, length);
        offset += 2 + length;
        return (unicode ? Encoding.Unicode : AnsiEncoding).GetString(bytes);
    }

    private static string? ReadLinkInfo(ReadOnlySpan<byte> info)
    {
        const int minimumHeader = 0x1C;
        if (info.Length < minimumHeader)
        {
            return null;
        }

        var headerLength = ReadLength(info, 4);
        var infoFlags = BinaryPrimitives.ReadUInt32LittleEndian(info[8..]);
        var hasUnicode = headerLength >= 0x24;
        var suffix = hasUnicode
            ? ReadUnicode(info, ReadLength(info, 0x20))
            : ReadAnsi(info, ReadLength(info, 0x18));

        if ((infoFlags & 1) != 0)
        {
            var basePath = hasUnicode
                ? ReadUnicode(info, ReadLength(info, 0x1C))
                : ReadAnsi(info, ReadLength(info, 0x10));
            return NullWhenEmpty(basePath + suffix);
        }

        if ((infoFlags & 2) != 0)
        {
            var network = info[ReadLength(info, 0x14)..];
            var share = ReadAnsi(network, ReadLength(network, 8));
            return NullWhenEmpty($@"{share.TrimEnd('\\')}\{suffix}");
        }

        return null;
    }

    private static string? ReadEnvironmentTarget(ReadOnlySpan<byte> extra)
    {
        while (extra.Length >= 8)
        {
            var length = ReadLength(extra, 0);
            if (length < 8 || length > extra.Length)
            {
                return null;
            }

            var isEnvironment = BinaryPrimitives.ReadUInt32LittleEndian(extra[4..]) == EnvironmentBlockSignature;
            if (isEnvironment && length >= EnvironmentUnicodeOffset + EnvironmentUnicodeLength)
            {
                return NullWhenEmpty(ReadUnicode(extra.Slice(EnvironmentUnicodeOffset, EnvironmentUnicodeLength), 0));
            }

            extra = extra[length..];
        }

        return null;
    }

    private static int ReadLength(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadInt32LittleEndian(data.Slice(offset, 4));

    private static string ReadAnsi(ReadOnlySpan<byte> data, int offset)
    {
        var text = data[offset..];
        var end = text.IndexOf((byte)0);
        return AnsiEncoding.GetString(end < 0 ? text : text[..end]);
    }

    private static string ReadUnicode(ReadOnlySpan<byte> data, int offset)
    {
        var text = Encoding.Unicode.GetString(data[offset..]);
        var end = text.IndexOf('\0', StringComparison.Ordinal);
        return end < 0 ? text : text[..end];
    }

    private static string? NullWhenEmpty(string text) => string.IsNullOrWhiteSpace(text) ? null : text;
}
