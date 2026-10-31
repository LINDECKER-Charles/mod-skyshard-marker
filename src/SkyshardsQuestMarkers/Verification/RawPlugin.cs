using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace SkyshardsQuestMarkers.Verification;

/// <summary>Subrecord as stored in the plugin; compared byte for byte.</summary>
internal sealed class RawSubrecord(string type, byte[] data)
{
    public string Type { get; } = type;

    public ReadOnlyMemory<byte> Data { get; } = data;

    public bool SameAs(RawSubrecord other) => Type == other.Type && Data.Span.SequenceEqual(other.Data.Span);

    public ushort UInt16 => BinaryPrimitives.ReadUInt16LittleEndian(Data.Span);

    public uint UInt32 => BinaryPrimitives.ReadUInt32LittleEndian(Data.Span);

    public int Int32 => BinaryPrimitives.ReadInt32LittleEndian(Data.Span);

    public float Single => BinaryPrimitives.ReadSingleLittleEndian(Data.Span);

    /// <summary>Null-terminated string; Latin-1 decodes the ASCII names and file names it is used for.</summary>
    public string ZString
    {
        get
        {
            var span = Data.Span;
            var end = span.IndexOf((byte)0);
            return Encoding.Latin1.GetString(end < 0 ? span : span[..end]);
        }
    }

    public override string ToString()
    {
        const int Preview = 16;
        var hex = Convert.ToHexString(Data.Span[..Math.Min(Data.Length, Preview)]);
        return $"{Type} [{Data.Length}] {hex}{(Data.Length > Preview ? "…" : string.Empty)}";
    }
}

/// <param name="HeaderTail">Record header bytes after the FormID: version control info, form version, unknown.</param>
/// <param name="Group">Label of the top-level group holding the record; empty for the TES4 header.</param>
internal sealed class RawRecord(string type, uint flags, uint formId, byte[] headerTail, IReadOnlyList<RawSubrecord> subrecords, string group)
{
    public const uint CompressedFlag = 0x0004_0000;

    public string Type { get; } = type;

    public uint Flags { get; } = flags;

    public uint FormId { get; } = formId;

    public ReadOnlyMemory<byte> HeaderTail { get; } = headerTail;

    public IReadOnlyList<RawSubrecord> Subrecords { get; } = subrecords;

    public string Group { get; } = group;

    /// <summary>Index of the owning plugin in the master list; equal to the master count for the plugin's own records.</summary>
    public int MasterIndex => (int)(FormId >> 24);

    public string? EditorId => First("EDID")?.ZString;

    public RawSubrecord? First(string type) => Subrecords.FirstOrDefault(s => s.Type == type);
}

/// <summary>
/// Minimal reader of the TES4 plugin format, independent of Mutagen: header, groups, records (zlib-compressed ones
/// included) and subrecords (XXXX extended sizes included). Used to check the generated plugin byte for byte.
/// </summary>
internal sealed class RawPlugin
{
    public const uint MasterFlag = 0x1;
    public const uint LocalizedFlag = 0x80;
    public const uint LightFlag = 0x200;

    private const int HeaderSize = 24;
    private const int SubrecordHeaderSize = 6;
    private const int HedrSize = 12;

    private RawPlugin(RawRecord header, RawSubrecord hedr, IReadOnlyList<RawRecord> records, IReadOnlyList<string> groups, int groupCount)
    {
        Header = header;
        Version = hedr.Single;
        RecordCount = BinaryPrimitives.ReadUInt32LittleEndian(hedr.Data.Span[4..]);
        NextObjectId = BinaryPrimitives.ReadUInt32LittleEndian(hedr.Data.Span[8..]);
        Masters = header.Subrecords.Where(s => s.Type == "MAST").Select(s => s.ZString).ToList();
        Records = records;
        Groups = groups;
        GroupCount = groupCount;
    }

    public RawRecord Header { get; }

    public uint Flags => Header.Flags;

    public float Version { get; }

    /// <summary>HEDR record count: records and groups.</summary>
    public uint RecordCount { get; }

    public uint NextObjectId { get; }

    public IReadOnlyList<string> Masters { get; }

    public IReadOnlyList<RawRecord> Records { get; }

    /// <summary>Labels of the top-level groups, in file order.</summary>
    public IReadOnlyList<string> Groups { get; }

    /// <summary>Number of groups at every nesting level.</summary>
    public int GroupCount { get; }

    public static RawPlugin Read(string path) => Parse(File.ReadAllBytes(path));

    /// <exception cref="InvalidDataException">The bytes are not a well-formed plugin.</exception>
    public static RawPlugin Parse(byte[] bytes)
    {
        try
        {
            return ParseCore(bytes);
        }
        catch (Exception ex) when (ex is OverflowException or EndOfStreamException)
        {
            throw new InvalidDataException($"Plugin corrompu : {ex.Message}", ex);
        }
    }

    private static RawPlugin ParseCore(byte[] bytes)
    {
        var header = ReadRecord(bytes, 0, string.Empty, out var offset);
        if (header.Type != "TES4")
        {
            throw new InvalidDataException($"En-tête TES4 attendu en début de fichier, trouvé {header.Type}.");
        }

        var hedr = header.First("HEDR");
        if (hedr is null || hedr.Data.Length != HedrSize)
        {
            throw new InvalidDataException("Subrecord HEDR absent ou de taille inattendue.");
        }

        var records = new List<RawRecord>();
        var groups = new List<string>();
        var groupCount = 0;
        while (offset < bytes.Length)
        {
            var (label, start, end) = ReadGroupHeader(bytes, offset);
            groups.Add(label);
            groupCount += 1 + ReadGroupContent(bytes, start, end, label, records);
            offset = end;
        }

        return new RawPlugin(header, hedr, records, groups, groupCount);
    }

    private static (string Label, int ContentStart, int End) ReadGroupHeader(byte[] bytes, int offset)
    {
        Require(bytes.Length, offset, HeaderSize);
        if (Tag(bytes, offset) != "GRUP")
        {
            throw new InvalidDataException($"GRUP attendu à l'offset 0x{offset:X}, trouvé {Tag(bytes, offset)}.");
        }

        var size = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4)));
        if (size < HeaderSize)
        {
            throw new InvalidDataException($"GRUP de taille invalide ({size}) à l'offset 0x{offset:X}.");
        }

        Require(bytes.Length, offset, size);
        return (Tag(bytes, offset + 8), offset + HeaderSize, offset + size);
    }

    /// <returns>Number of nested groups read.</returns>
    private static int ReadGroupContent(byte[] bytes, int offset, int end, string topGroup, List<RawRecord> records)
    {
        var nested = 0;
        while (offset < end)
        {
            Require(end, offset, HeaderSize);
            if (Tag(bytes, offset) == "GRUP")
            {
                var (_, start, groupEnd) = ReadGroupHeader(bytes, offset);
                nested += 1 + ReadGroupContent(bytes, start, groupEnd, topGroup, records);
                offset = groupEnd;
            }
            else
            {
                records.Add(ReadRecord(bytes, offset, topGroup, out offset));
            }
        }

        if (offset != end)
        {
            throw new InvalidDataException($"Contenu du GRUP {topGroup} débordant à l'offset 0x{offset:X}.");
        }

        return nested;
    }

    private static RawRecord ReadRecord(byte[] bytes, int offset, string group, out int next)
    {
        Require(bytes.Length, offset, HeaderSize);
        var type = Tag(bytes, offset);
        var dataSize = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4)));
        var flags = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 8));
        var formId = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 12));
        Require(bytes.Length, offset + HeaderSize, dataSize);

        var data = bytes.AsSpan(offset + HeaderSize, dataSize);
        var body = (flags & RawRecord.CompressedFlag) != 0 ? Decompress(data) : data.ToArray();
        next = offset + HeaderSize + dataSize;
        return new RawRecord(type, flags, formId, bytes.AsSpan(offset + 16, 8).ToArray(), ReadSubrecords(body), group);
    }

    private static byte[] Decompress(ReadOnlySpan<byte> data)
    {
        Require(data.Length, 0, 4);
        var output = new byte[checked((int)BinaryPrimitives.ReadUInt32LittleEndian(data))];
        using var zlib = new ZLibStream(new MemoryStream(data[4..].ToArray()), CompressionMode.Decompress);
        zlib.ReadExactly(output);
        return output;
    }

    private static List<RawSubrecord> ReadSubrecords(byte[] body)
    {
        var subrecords = new List<RawSubrecord>();
        var offset = 0;
        int? extendedSize = null;
        while (offset < body.Length)
        {
            Require(body.Length, offset, SubrecordHeaderSize);
            var type = Tag(body, offset);
            int size = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(offset + 4));
            offset += SubrecordHeaderSize;
            Require(body.Length, offset, size);
            if (type == "XXXX")
            {
                extendedSize = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(offset)));
                offset += size;
                continue;
            }

            if (extendedSize is { } extended)
            {
                size = extended;
                extendedSize = null;
                Require(body.Length, offset, size);
            }

            subrecords.Add(new RawSubrecord(type, body.AsSpan(offset, size).ToArray()));
            offset += size;
        }

        return subrecords;
    }

    private static string Tag(byte[] bytes, int offset) => Encoding.Latin1.GetString(bytes, offset, 4);

    private static void Require(int length, int offset, int count)
    {
        if (offset < 0 || count < 0 || offset > length - count)
        {
            throw new InvalidDataException($"Plugin tronqué : {count} octets attendus à l'offset 0x{offset:X} (taille 0x{length:X}).");
        }
    }
}
