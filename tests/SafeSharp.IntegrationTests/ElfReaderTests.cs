using System.Text;
using System.Text.RegularExpressions;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>The ELF reader of the gate, compared with readelf of GNU binutils on what SafeSharp builds (ADR-0015).</summary>
public class ElfReaderTests
{
    private const string Readelf = "/usr/bin/readelf";

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Agrees_with_readelf(int optimization)
    {
        HostTarget.RequireLinux("reads the executables that SafeSharp builds for Linux");
        using var directory = new TempDirectory();
        string executable = SafeSharpCli.Build(
            Path.Combine(AppContext.BaseDirectory, "examples", "m1", "Return42.cs"), directory.PathOf("program"), optimization);

        var elf = ElfFile.Read(File.ReadAllBytes(executable));
        var result = ProcessRunner.Run(
            Readelf, ["-W", "-h", "-l", "-d", "--dyn-syms", executable], TimeSpan.FromSeconds(30), directory.Root,
            e => NativeBackend.LinuxEnvironment(e, directory.Root), new UTF8Encoding(false));
        Assert.True(result.Succeeded, result.AllOutput);
        string text = result.StandardOutput;

        Assert.Matches(@"\n  Type:\s+DYN \(Position-Independent Executable file\)\n", text);
        Assert.Equal(ElfFile.SharedObject, elf.Type);
        Assert.Matches(@"\n  Machine:\s+Advanced Micro Devices X86-64\n", text);
        Assert.Equal(ElfFile.X86_64, elf.Machine);
        Assert.Equal(Regex.Match(text, @"\[Requesting program interpreter: (.*)\]").Groups[1].Value, elf.Interpreter);
        Assert.Equal(Values(text, @"\(NEEDED\)\s+Shared library: \[(.*)\]"), elf.Needed);

        Assert.Equal(Values(text, @"^\s*0x[0-9a-f]+ \((RPATH|RUNPATH|TEXTREL)\)"), Tags(elf, ElfFile.RPathTag, ElfFile.RunPathTag, ElfFile.TextRelocationsTag));
        Assert.Equal(
            Regex.Match(text, @"\(FLAGS\)\s+(.*)\n").Groups[1].Value.Split(' ').Contains("BIND_NOW"),
            (elf.Flags(ElfFile.FlagsTag) & ElfFile.BindNowFlag) != 0);
        Assert.Equal(
            Regex.Match(text, @"\(FLAGS_1\)\s+Flags: (.*)\n").Groups[1].Value.Split(' ').Contains("NOW"),
            (elf.Flags(ElfFile.Flags1Tag) & ElfFile.NowFlag1) != 0);

        string stack = Regex.Match(text, @"\n\s+GNU_STACK(?:\s+0x[0-9a-f]+){5}\s+([RWE ]+?)\s+0x").Groups[1].Value;
        Assert.Equal(stack.Contains('E'), (Assert.Single(elf.Segments, s => s.Type == ElfFile.GnuStack).Flags & ElfFile.Executable) != 0);
        Assert.Equal(Values(text, @"^\s+(GNU_RELRO)\s").Count, elf.Segments.Count(s => s.Type == ElfFile.GnuRelro));

        // Names of undefined symbols, without the version that readelf appends.
        Assert.Equal(
            Values(text, @"^\s*\d+: [0-9a-f]+\s+\d+ \w+\s+\w+\s+\w+\s+UND ([^@\s]+)").Order(StringComparer.Ordinal),
            elf.DynamicSymbols.Where(s => s.IsUndefined).Select(s => s.Name).Order(StringComparer.Ordinal));
        Assert.Equal(
            Values(text, @"^\s*\d+: [0-9a-f]+\s+\d+ \w+\s+\w+\s+\w+\s+(?!UND)\S+ ([^@\s]+)").Order(StringComparer.Ordinal),
            elf.DynamicSymbols.Where(s => !s.IsUndefined).Select(s => s.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Rejects_what_it_cannot_read()
    {
        HostTarget.RequireLinux("truncates an executable that SafeSharp builds for Linux");
        using var directory = new TempDirectory();
        string executable = SafeSharpCli.Build(
            Path.Combine(AppContext.BaseDirectory, "examples", "m1", "Return42.cs"), directory.PathOf("program"), 0);
        byte[] image = File.ReadAllBytes(executable);

        Assert.Throws<InvalidDataException>(() => ElfFile.Read(Encoding.ASCII.GetBytes("#!/bin/sh\nexit 42\n")));
        Assert.Throws<InvalidDataException>(() => ElfFile.Read(image[..64]));
        Assert.Throws<InvalidDataException>(() => ElfFile.Read(image[..(image.Length / 2)]));
        byte[] big = [.. image];
        big[5] = 2; // ELFDATA2MSB
        Assert.Throws<InvalidDataException>(() => ElfFile.Read(big));
    }

    private static List<string> Values(string text, string pattern) =>
        [.. Regex.Matches(text, pattern, RegexOptions.Multiline).Select(m => m.Groups[1].Value)];

    private static List<string> Tags(ElfFile elf, params long[] tags)
    {
        var names = new Dictionary<long, string> { [ElfFile.RPathTag] = "RPATH", [ElfFile.RunPathTag] = "RUNPATH", [ElfFile.TextRelocationsTag] = "TEXTREL" };
        return [.. elf.Dynamic.Where(d => tags.Contains(d.Tag)).Select(d => names[d.Tag])];
    }
}
