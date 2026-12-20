using System.Buffers.Binary;
using System.Text;

namespace SkyshardsQuestMarkers.Papyrus;

/// <summary>Auto property of a script: name and declared type (<c>Int[]</c>, <c>Quest</c>, a script name...).</summary>
/// <param name="Hidden">
/// Declared <c>Hidden</c>: script state kept in the save, never set by the plugin (absent from the VMAD).
/// </param>
internal sealed record PapyrusProperty(string Name, string Type, bool Hidden = false)
{
    public bool IsArray => Type.EndsWith("[]", StringComparison.Ordinal);

    public string ElementType => IsArray ? Type[..^2] : Type;

    /// <summary>Papyrus identifiers are case-insensitive.</summary>
    public bool Matches(PapyrusProperty other) =>
        string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase)
        && string.Equals(Type, other.Type, StringComparison.OrdinalIgnoreCase)
        && Hidden == other.Hidden;

    public override string ToString() => Hidden ? $"{Type} {Name} Hidden" : $"{Type} {Name}";
}

/// <summary>The script object of a compiled file: its name, the script it extends and its auto properties.</summary>
internal sealed record PexObject(string Name, string Parent, IReadOnlyList<PapyrusProperty> AutoProperties);

/// <summary>
/// Compiled Papyrus script, Skyrim format (big-endian, version 3.x, game 1), read up to the properties of its
/// object. The header and the debug block carry the build machine (compilation time, user and machine names,
/// source file time): <see cref="Normalize"/> blanks them so that a build is reproducible and publishable.
/// </summary>
internal sealed record PexFile(
    ulong CompilationTime,
    string SourceFileName,
    string UserName,
    string MachineName,
    ulong? DebugModificationTime,
    PexObject Object)
{
    public const uint Magic = 0xFA57C0DE;
    private const byte MajorVersion = 3;
    private const ushort SkyrimGameId = 1;
    private const byte AutoPropertyFlag = 0x4;

    /// <summary>User flag <c>Hidden</c>, index 0 of <c>TESV_Papyrus_Flags.flg</c>.</summary>
    public const uint HiddenUserFlag = 0x1;

    /// <summary>Strings are stored in the compiler's ANSI code page; Latin-1 keeps every byte as is.</summary>
    private static readonly Encoding StringEncoding = Encoding.Latin1;

    public bool IsNormalizedFor(ShippedScript script) =>
        CompilationTime == 0
        && UserName.Length == 0
        && MachineName.Length == 0
        && SourceFileName == script.SourceFileName
        && DebugModificationTime is null or 0;

    public static PexFile Read(string path)
    {
        try
        {
            return Read(File.ReadAllBytes(path));
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException($"{Path.GetFileName(path)} : {ex.Message}", ex);
        }
    }

    public static PexFile Read(byte[] bytes)
    {
        var reader = new Reader(bytes);
        var header = ReadHeader(ref reader);
        var strings = ReadStringTable(ref reader);
        ulong? modificationTime = null;
        if (reader.Byte() != 0)
        {
            modificationTime = reader.UInt64();
            SkipDebugFunctions(ref reader);
        }

        SkipUserFlags(ref reader);
        var objects = reader.UInt16();
        if (objects != 1)
        {
            throw new InvalidDataException($"{objects} objets au lieu d'un");
        }

        return new PexFile(header.CompilationTime, header.Source, header.User, header.Machine, modificationTime, ReadObject(ref reader, strings));
    }

    /// <summary>
    /// Same file with a zero compilation time, empty user and machine names, <paramref name="sourceFileName"/> as
    /// source and a zero source time in the debug block. Nothing else moves: string indexes are table-relative and
    /// object sizes cover the object data only.
    /// </summary>
    public static byte[] Normalize(byte[] bytes, string sourceFileName)
    {
        var reader = new Reader(bytes);
        ReadHeader(ref reader);
        var tableStart = reader.Position;
        ReadStringTable(ref reader);
        var debugFlagPosition = reader.Position;
        var hasDebugInfo = reader.Byte() != 0;

        using var output = new MemoryStream(bytes.Length);
        output.Write(bytes.AsSpan(0, 8));
        Write(output, (ulong)0);
        WriteString(output, sourceFileName);
        WriteString(output, string.Empty);
        WriteString(output, string.Empty);
        output.Write(bytes.AsSpan(tableStart, debugFlagPosition + 1 - tableStart));
        var rest = debugFlagPosition + 1;
        if (hasDebugInfo)
        {
            Write(output, (ulong)0);
            rest += sizeof(ulong);
        }

        output.Write(bytes.AsSpan(rest));
        return output.ToArray();
    }

    private static (ulong CompilationTime, string Source, string User, string Machine) ReadHeader(ref Reader reader)
    {
        if (reader.UInt32() != Magic)
        {
            throw new InvalidDataException("signature PEX absente");
        }

        var major = reader.Byte();
        reader.Byte();
        var game = reader.UInt16();
        if (major != MajorVersion || game != SkyrimGameId)
        {
            throw new InvalidDataException($"PEX v{major}, jeu {game} : seul le format Skyrim (v3, jeu 1) est pris en charge");
        }

        return (reader.UInt64(), reader.String(), reader.String(), reader.String());
    }

    private static string[] ReadStringTable(ref Reader reader)
    {
        var strings = new string[reader.UInt16()];
        for (var i = 0; i < strings.Length; i++)
        {
            strings[i] = reader.String();
        }

        return strings;
    }

    private static void SkipDebugFunctions(ref Reader reader)
    {
        var functions = reader.UInt16();
        for (var i = 0; i < functions; i++)
        {
            reader.Skip((3 * sizeof(ushort)) + sizeof(byte));
            reader.Skip(reader.UInt16() * sizeof(ushort));
        }
    }

    private static void SkipUserFlags(ref Reader reader) => reader.Skip(reader.UInt16() * (sizeof(ushort) + sizeof(byte)));

    private static PexObject ReadObject(ref Reader reader, string[] strings)
    {
        var name = reader.StringRef(strings);
        reader.Skip(sizeof(uint));
        var parent = reader.StringRef(strings);
        reader.Skip(sizeof(ushort) + sizeof(uint) + sizeof(ushort));

        var variables = reader.UInt16();
        for (var i = 0; i < variables; i++)
        {
            reader.Skip((2 * sizeof(ushort)) + sizeof(uint));
            SkipVariableData(ref reader);
        }

        var properties = new PapyrusProperty[reader.UInt16()];
        for (var i = 0; i < properties.Length; i++)
        {
            var propertyName = reader.StringRef(strings);
            var type = reader.StringRef(strings);
            reader.Skip(sizeof(ushort));
            var hidden = (reader.UInt32() & HiddenUserFlag) != 0;
            if ((reader.Byte() & AutoPropertyFlag) == 0)
            {
                // Read/write handlers are compiled functions: out of scope, the shipped scripts only declare auto properties.
                throw new InvalidDataException($"propriété {propertyName} : seules les propriétés Auto sont prises en charge");
            }

            reader.Skip(sizeof(ushort));
            properties[i] = new PapyrusProperty(propertyName, type, hidden);
        }

        return new PexObject(name, parent, properties);
    }

    private static void SkipVariableData(ref Reader reader)
    {
        var type = reader.Byte();
        reader.Skip(type switch
        {
            0 => 0,
            1 or 2 => sizeof(ushort),
            3 => sizeof(int),
            4 => sizeof(float),
            5 => sizeof(byte),
            _ => throw new InvalidDataException($"valeur de variable de type {type} inconnue"),
        });
    }

    private static void Write(Stream output, ulong value)
    {
        Span<byte> buffer = stackalloc byte[sizeof(ulong)];
        BinaryPrimitives.WriteUInt64BigEndian(buffer, value);
        output.Write(buffer);
    }

    private static void WriteString(Stream output, string value)
    {
        var bytes = StringEncoding.GetBytes(value);
        Span<byte> length = stackalloc byte[sizeof(ushort)];
        BinaryPrimitives.WriteUInt16BigEndian(length, checked((ushort)bytes.Length));
        output.Write(length);
        output.Write(bytes);
    }

    private ref struct Reader(byte[] bytes)
    {
        private readonly byte[] _bytes = bytes;

        public int Position { get; private set; }

        public byte Byte() => Take(sizeof(byte))[0];

        public ushort UInt16() => BinaryPrimitives.ReadUInt16BigEndian(Take(sizeof(ushort)));

        public uint UInt32() => BinaryPrimitives.ReadUInt32BigEndian(Take(sizeof(uint)));

        public ulong UInt64() => BinaryPrimitives.ReadUInt64BigEndian(Take(sizeof(ulong)));

        public string String() => StringEncoding.GetString(Take(UInt16()));

        public string StringRef(string[] strings)
        {
            var index = UInt16();
            return index < strings.Length ? strings[index] : throw new InvalidDataException($"index de chaîne {index} hors table ({strings.Length})");
        }

        public void Skip(int count) => Take(count);

        private ReadOnlySpan<byte> Take(int count)
        {
            if (count < 0 || Position + count > _bytes.Length)
            {
                throw new InvalidDataException($"fichier tronqué à l'octet {Position}");
            }

            var span = _bytes.AsSpan(Position, count);
            Position += count;
            return span;
        }
    }
}
