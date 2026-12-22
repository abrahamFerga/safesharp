using System.Buffers.Binary;
using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The parts of an ELF64 little-endian file that the Linux gate of ADR-0015 checks: the header, the program headers,
/// the dynamic section and the dynamic symbols. Anything else, or any reference outside the file, is an
/// <see cref="InvalidDataException"/>. Test code only; <see cref="ElfReaderTests"/> compares it with readelf.
/// </summary>
internal sealed record ElfFile(
    ushort Type,
    ushort Machine,
    IReadOnlyList<ElfFile.Segment> Segments,
    string? Interpreter,
    IReadOnlyList<(long Tag, ulong Value)> Dynamic,
    IReadOnlyList<string> Needed,
    IReadOnlyList<ElfFile.Symbol> DynamicSymbols)
{
    public const ushort Relocatable = 1; // ET_REL
    public const ushort SharedObject = 3; // ET_DYN, also a position-independent executable
    public const ushort X86_64 = 62; // EM_X86_64

    public const uint Load = 1; // PT_LOAD
    public const uint DynamicSegment = 2; // PT_DYNAMIC
    public const uint InterpreterSegment = 3; // PT_INTERP
    public const uint GnuStack = 0x6474E551; // PT_GNU_STACK
    public const uint GnuRelro = 0x6474E552; // PT_GNU_RELRO
    public const uint Executable = 1; // PF_X
    public const uint Writable = 2; // PF_W

    public const long NeededTag = 1; // DT_NEEDED
    public const long StringTableTag = 5; // DT_STRTAB
    public const long SymbolTableTag = 6; // DT_SYMTAB
    public const long StringTableSizeTag = 10; // DT_STRSZ
    public const long RPathTag = 15; // DT_RPATH
    public const long TextRelocationsTag = 22; // DT_TEXTREL
    public const long BindNowTag = 24; // DT_BIND_NOW
    public const long RunPathTag = 29; // DT_RUNPATH
    public const long FlagsTag = 30; // DT_FLAGS
    public const long Flags1Tag = 0x6FFFFFFB; // DT_FLAGS_1
    public const ulong TextRelocationsFlag = 0x4; // DF_TEXTREL
    public const ulong BindNowFlag = 0x8; // DF_BIND_NOW
    public const ulong NowFlag1 = 0x1; // DF_1_NOW
    public const ulong PieFlag1 = 0x08000000; // DF_1_PIE

    private const uint DynamicSymbolSection = 11; // SHT_DYNSYM
    private const uint StringSection = 3; // SHT_STRTAB

    public sealed record Segment(uint Type, uint Flags, ulong Offset, ulong VirtualAddress, ulong FileSize);

    public sealed record Symbol(string Name, bool IsUndefined);

    public bool HasTag(long tag) => Dynamic.Any(d => d.Tag == tag);

    public ulong Flags(long tag) => Dynamic.Where(d => d.Tag == tag).Select(d => d.Value).FirstOrDefault();

    public static ElfFile Read(byte[] image)
    {
        var file = new Reader(image);
        if (!file.Bytes(0, 4).SequenceEqual("\u007FELF"u8))
        {
            throw new InvalidDataException("not an ELF file");
        }

        if (file.Bytes(4, 3) is not [2, 1, 1]) // ELFCLASS64, ELFDATA2LSB, EV_CURRENT
        {
            throw new InvalidDataException("not a little-endian ELF64 file");
        }

        ushort type = file.U16(16);
        ushort machine = file.U16(18);
        ulong programHeaders = file.U64(32);
        ulong sectionHeaders = file.U64(40);
        if ((file.U16(56) > 0 && file.U16(54) != 56) || (file.U16(60) > 0 && file.U16(58) != 64))
        {
            throw new InvalidDataException("unexpected size of a program or section header");
        }

        var segments = Enumerable.Range(0, file.U16(56)).Select(i =>
        {
            ulong at = programHeaders + (ulong)i * 56;
            return new Segment(file.U32(at), file.U32(at + 4), file.U64(at + 8), file.U64(at + 16), file.U64(at + 32));
        }).ToArray();

        string? interpreter = segments.SingleOrDefault(s => s.Type == InterpreterSegment) is { } interp
            ? file.String(interp.Offset, interp.FileSize)
            : null;

        var dynamic = new List<(long Tag, ulong Value)>();
        if (segments.SingleOrDefault(s => s.Type == DynamicSegment) is { } table)
        {
            for (ulong at = table.Offset; ; at += 16)
            {
                if (at + 16 > table.Offset + table.FileSize)
                {
                    throw new InvalidDataException("the dynamic section has no end");
                }

                long tag = (long)file.U64(at);
                if (tag == 0)
                {
                    break;
                }

                dynamic.Add((tag, file.U64(at + 8)));
            }
        }

        // The dynamic symbols as the sections describe them, which must be the table that the loader uses.
        var sections = Enumerable.Range(0, file.U16(60)).Select(i =>
        {
            ulong at = sectionHeaders + (ulong)i * 64;
            return (Type: file.U32(at + 4), Address: file.U64(at + 16), Offset: file.U64(at + 24), Size: file.U64(at + 32), Link: file.U32(at + 40), EntrySize: file.U64(at + 56));
        }).ToArray();
        var symbols = new List<Symbol>();
        var needed = new List<string>();
        if (sections.Where(s => s.Type == DynamicSymbolSection).ToArray() is [var symbolTable])
        {
            var strings = symbolTable.Link < sections.Length ? sections[symbolTable.Link] : throw new InvalidDataException("no symbol names");
            if (strings.Type != StringSection || symbolTable.EntrySize != 24)
            {
                throw new InvalidDataException("unexpected dynamic symbol table");
            }

            if (Single(dynamic, SymbolTableTag) != symbolTable.Address || Single(dynamic, StringTableTag) != strings.Address
                || Single(dynamic, StringTableSizeTag) != strings.Size)
            {
                throw new InvalidDataException("the dynamic section and the section headers describe different symbols");
            }

            string Name(ulong offset) =>
                offset < strings.Size ? file.String(strings.Offset + offset, strings.Size - offset) : throw new InvalidDataException("name outside of its table");

            for (ulong i = 1; i < symbolTable.Size / 24; i++) // Symbol 0 is always empty.
            {
                ulong at = symbolTable.Offset + i * 24;
                symbols.Add(new Symbol(Name(file.U32(at)), IsUndefined: file.U16(at + 6) == 0));
            }

            needed.AddRange(dynamic.Where(d => d.Tag == NeededTag).Select(d => Name(d.Value)));
        }
        else if (dynamic.Count > 0)
        {
            throw new InvalidDataException("a dynamic section without exactly one table of dynamic symbols");
        }

        return new ElfFile(type, machine, segments, interpreter, dynamic, needed, symbols);
    }

    private static ulong Single(List<(long Tag, ulong Value)> dynamic, long tag) =>
        dynamic.Where(d => d.Tag == tag).ToArray() is [var entry] ? entry.Value : throw new InvalidDataException($"tag {tag} is not there once");

    private sealed class Reader(byte[] image)
    {
        public ReadOnlySpan<byte> Bytes(ulong offset, ulong length) =>
            offset <= (ulong)image.Length && length <= (ulong)image.Length - offset
                ? image.AsSpan((int)offset, (int)length)
                : throw new InvalidDataException("a reference outside of the file");

        public ushort U16(ulong offset) => BinaryPrimitives.ReadUInt16LittleEndian(Bytes(offset, 2));

        public uint U32(ulong offset) => BinaryPrimitives.ReadUInt32LittleEndian(Bytes(offset, 4));

        public ulong U64(ulong offset) => BinaryPrimitives.ReadUInt64LittleEndian(Bytes(offset, 8));

        /// <summary>A string that ends with a zero byte within <paramref name="limit"/> bytes.</summary>
        public string String(ulong offset, ulong limit)
        {
            var bytes = Bytes(offset, limit);
            int end = bytes.IndexOf((byte)0);
            return end >= 0 ? Encoding.ASCII.GetString(bytes[..end]) : throw new InvalidDataException("a string without an end");
        }
    }
}
