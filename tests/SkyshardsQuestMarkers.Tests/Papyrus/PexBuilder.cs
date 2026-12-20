using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using SkyshardsQuestMarkers.Papyrus;

namespace SkyshardsQuestMarkers.Tests.Papyrus;

/// <summary>Header fields of a compiled script, those <see cref="PexFile.Normalize"/> blanks.</summary>
/// <param name="DebugModificationTime">Source time of the debug block; <c>null</c> writes no debug block.</param>
internal sealed record PexHeader(ulong CompilationTime, string? SourceFileName, string UserName, string MachineName, ulong? DebugModificationTime)
{
    /// <summary>What the compiler writes on a build machine.</summary>
    public static readonly PexHeader Compiled = new(0x6543_2100, "C:\\Mods\\Source\\Script.psc", "builder", "BUILD-PC", 0x6543_0000);

    /// <summary>What <see cref="PexFile.Normalize"/> leaves; the source name defaults to the script's.</summary>
    public static readonly PexHeader Normalized = new(0, null, string.Empty, string.Empty, 0);
}

/// <summary>
/// Compiled script in the Skyrim PEX layout, reduced to what <see cref="PexFile"/> reads: header, string table,
/// optional debug block, one object with its auto properties and their hidden variables, no state nor function.
/// The game never loads these files.
/// </summary>
internal static class PexBuilder
{
    private const byte AutoPropertyFlags = 0x7;

    public static byte[] Build(PscFile source, PexHeader? header = null) =>
        Build(source.Name, source.Parent ?? string.Empty, source.AutoProperties, header);

    public static byte[] Build(string name, string parent, IReadOnlyList<PapyrusProperty> autoProperties, PexHeader? header = null)
    {
        header ??= PexHeader.Normalized;
        var strings = new List<string>();
        ushort Index(string value)
        {
            var index = strings.IndexOf(value);
            if (index < 0)
            {
                strings.Add(value);
                index = strings.Count - 1;
            }

            return checked((ushort)index);
        }

        var body = new Writer();
        body.UInt16(Index(parent));
        body.UInt16(Index(string.Empty));
        body.UInt32(0);
        body.UInt16(Index(string.Empty));
        body.UInt16(checked((ushort)autoProperties.Count));
        foreach (var property in autoProperties)
        {
            body.UInt16(Index($"::{property.Name}_var"));
            body.UInt16(Index(property.Type));
            body.UInt32(0);
            body.Byte(0);
        }

        body.UInt16(checked((ushort)autoProperties.Count));
        foreach (var property in autoProperties)
        {
            body.UInt16(Index(property.Name));
            body.UInt16(Index(property.Type));
            body.UInt16(Index(string.Empty));
            body.UInt32(property.Hidden ? PexFile.HiddenUserFlag : 0);
            body.Byte(AutoPropertyFlags);
            body.UInt16(Index($"::{property.Name}_var"));
        }

        body.UInt16(0);
        var nameIndex = Index(name);

        var file = new Writer();
        file.UInt32(PexFile.Magic);
        file.Byte(3);
        file.Byte(2);
        file.UInt16(1);
        file.UInt64(header.CompilationTime);
        file.String(header.SourceFileName ?? name + ".psc");
        file.String(header.UserName);
        file.String(header.MachineName);
        file.UInt16(checked((ushort)strings.Count));
        strings.ForEach(file.String);
        file.Byte(header.DebugModificationTime is null ? (byte)0 : (byte)1);
        if (header.DebugModificationTime is { } modificationTime)
        {
            file.UInt64(modificationTime);
            file.UInt16(0);
        }

        file.UInt16(0);
        file.UInt16(1);
        file.UInt16(nameIndex);
        var objectData = body.ToArray();
        file.UInt32(checked((uint)objectData.Length + sizeof(uint)));
        file.Bytes(objectData);
        return file.ToArray();
    }

    private sealed class Writer
    {
        private readonly ArrayBufferWriter<byte> _buffer = new();

        public void Byte(byte value) => Bytes([value]);

        public void UInt16(ushort value)
        {
            BinaryPrimitives.WriteUInt16BigEndian(_buffer.GetSpan(sizeof(ushort)), value);
            _buffer.Advance(sizeof(ushort));
        }

        public void UInt32(uint value)
        {
            BinaryPrimitives.WriteUInt32BigEndian(_buffer.GetSpan(sizeof(uint)), value);
            _buffer.Advance(sizeof(uint));
        }

        public void UInt64(ulong value)
        {
            BinaryPrimitives.WriteUInt64BigEndian(_buffer.GetSpan(sizeof(ulong)), value);
            _buffer.Advance(sizeof(ulong));
        }

        public void String(string value)
        {
            var bytes = Encoding.Latin1.GetBytes(value);
            UInt16(checked((ushort)bytes.Length));
            Bytes(bytes);
        }

        public void Bytes(ReadOnlySpan<byte> bytes) => _buffer.Write(bytes);

        public byte[] ToArray() => _buffer.WrittenSpan.ToArray();
    }
}
