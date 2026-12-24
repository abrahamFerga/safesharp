using System.Text;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>UTF-8 on both sides of a program, with every kind of wrong text, compared with .NET, see ADR-0031.</summary>
public class TextTests
{
    /// <summary>Writes the units of the input one by one, and then their number.</summary>
    private const string Echo = """
        using System;
        static class Program
        {
            static int Main()
            {
                int n = 0;
                int c = Console.Read();
                while (c != -1)
                {
                    Console.Write((char)c);
                    n++;
                    c = Console.Read();
                }
                Console.Write(n);
                return 3;
            }
        }
        """;

    [Fact]
    public void Every_ascii_character_is_read_and_written() => AssertSame(Echo, [.. Enumerable.Range(0, 128).Select(i => (byte)i)]);

    /// <summary>All sequences of two bytes, each followed by a character of its own, and those of one byte at the end of the input.</summary>
    [Fact]
    public void Every_pair_of_bytes_is_read_as_on_dotnet()
    {
        var bytes = new List<byte>();
        for (int first = 0; first < 256; first++)
        {
            for (int second = 0; second < 256; second++)
            {
                bytes.AddRange([(byte)first, (byte)second, (byte)'|']);
            }
        }

        AssertSame(Echo, [.. bytes]);
    }

    [Theory]
    [InlineData("C3")]
    [InlineData("80")]
    [InlineData("E282")]
    [InlineData("F09F98")]
    [InlineData("F09F9880")]
    [InlineData("EFBBBF41")]
    [InlineData("41F48FBFBFF4908080")]
    public void Inputs_can_end_everywhere(string bytes) => AssertSame(Echo, Convert.FromHexString(bytes));

    /// <summary>The bytes where the rules of UTF-8 change, in any order. The runtime reads 4,096 of them at once.</summary>
    [Fact]
    public void Random_bytes_are_read_as_on_dotnet()
    {
        byte[] borders = Convert.FromHexString("00417F808F909FA0BFC0C1C2DFE0E1ECEDEEEFF0F1F3F4F5FF0A0D");
        var random = new Random(1);
        var bytes = new List<byte>();
        for (int i = 0; i < 60_000; i++)
        {
            bytes.Add(borders[random.Next(borders.Length)]);
            if (random.Next(8) == 0)
            {
                bytes.AddRange(Encoding.UTF8.GetBytes(random.Next(3) switch { 0 => "\u00E4", 1 => "\u20AC", _ => "\U0001F600" }));
            }
        }

        AssertSame(Echo, [.. bytes]);
        AssertSame(
            """
            using System;
            static class Program
            {
                static int Main()
                {
                    int lines = 0;
                    for (string? line = Console.ReadLine(); line != null; line = Console.ReadLine())
                    {
                        lines++;
                        Console.WriteLine(line.Length + ":" + line);
                        if (lines % 3 == 0) { Console.Write(Console.Read()); }
                    }
                    return lines % 100;
                }
            }
            """,
            [.. bytes]);
    }

    /// <summary>.NET remembers a high surrogate between two calls. Each step writes in another way.</summary>
    [Fact]
    public void Every_unit_is_written_as_on_dotnet_also_after_every_other_kind()
    {
        AssertSame("""
            using System;
            static class Program
            {
                static int Main()
                {
                    for (int i = 0; i < 65536; i++) { Console.Write((char)i); if (i % 64 == 0) { Console.WriteLine(); } }
                    char[] kinds = { 'a', '\u007F', '\u0080', '\u07FF', '\u0800', '\uD7FF', '\uD800', '\uDBFF', '\uDC00', '\uDFFF', '\uE000', '\uFFFF' };
                    foreach (char a in kinds)
                    {
                        foreach (char b in kinds)
                        {
                            foreach (char c in kinds)
                            {
                                Console.Write(new string(new[] { a, b, c }));
                                Console.Write(a); Console.Write($"{b}{c}|"); Console.Write("");
                                Console.Write(c); Console.Write(b);
                            }
                            Console.Write(a); Console.Write(b); Console.Write(true);
                            Console.Write(a); Console.Write(b); Console.Write(-5);
                            Console.Write(a); Console.Write(b); Console.Write(7u);
                            Console.Write(a); Console.Write(b); Console.WriteLine();
                        }
                    }
                    Console.Write('\uD83D');
                    return 0;
                }
            }
            """, []);
    }

    /// <summary>The buffer of the runtime has 4,096 bytes, and a character has 1 to 4, so a character can be at its end in every way.</summary>
    [Fact]
    public void Long_texts_are_written_whole()
    {
        AssertSame("""
            using System;
            static class Program
            {
                static int Main()
                {
                    string[] units = { "a", "\u00E4", "\u20AC", "\U0001F600", "\uD83D", "\uD83Da" };
                    foreach (string unit in units)
                    {
                        string text = "";
                        for (int i = 0; i < 1100; i++) { text += unit; }
                        while (text.Length < 4200) { text += text; }
                        for (int start = 0; start < 8; start++)
                        {
                            Console.WriteLine("abcdefgh".Substring(0, start) + text);
                            for (int length = 4080; length < 4100; length++) { Console.WriteLine($"{"abcdefgh".Substring(0, start)}{text.Substring(0, length / unit.Length)}{length}{true}"); }
                        }
                    }
                    return 0;
                }
            }
            """, []);
    }

    /// <summary>
    /// The runtime converts a string in chunks of 256 bytes. Strings shorter than one chunk, of exactly one, one byte
    /// longer, of two, and of several with a rest, all of ASCII, are written as .NET writes them. No fixture writes 256
    /// characters at once.
    /// </summary>
    [Theory]
    [InlineData(255)]
    [InlineData(256)]
    [InlineData(257)]
    [InlineData(512)]
    [InlineData(700)]
    public void Long_strings_are_written_whole(int length)
    {
        using var directory = new TempDirectory();
        string text = string.Concat(Enumerable.Range(0, length).Select(i => (char)('a' + i % 26)));
        string source = directory.Write("p.cs", $$"""static class Program { static int Main() { System.Console.Write("{{text}}"); return 3; } }""");

        var result = DifferentialResult.Run(source);

        Assert.Equal($"exit 3, output '{text}'", result.Managed);
        Assert.Equal(new DifferentialResult(result.Managed, result.Managed, result.Managed), result);
    }

    /// <summary>The runtime reads 4,096 bytes at once.</summary>
    [Theory]
    [InlineData(4094)]
    [InlineData(4095)]
    [InlineData(4096)]
    public void Lines_can_end_at_the_border_of_the_buffer(int length)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", """
            using System;
            static class Program
            {
                static int Main()
                {
                    string first = Console.ReadLine() ?? "";
                    string second = Console.ReadLine() ?? "";
                    Console.Write(first.Length + " " + second + Console.Read() + " " + (Console.ReadLine() ?? "none"));
                    return 0;
                }
            }
            """);

        foreach (string end in new[] { "\n", "\r", "\r\n" })
        {
            var result = DifferentialResult.Run(source, new string('a', length) + end + "b" + end + end);
            Assert.StartsWith($"exit 0, output '{length} b{(end == "\n" ? 10 : 13)} ", result.Managed);
            Assert.Equal(new DifferentialResult(result.Managed, result.Managed, result.Managed), result);
        }
    }

    private static void AssertSame(string source, byte[] input)
    {
        using var directory = new TempDirectory();
        string path = directory.Write("p.cs", source);
        string assembly = directory.PathOf("p.dll");
        var compilation = ManagedOracle.Compile(path, assembly);
        Assert.True(compilation.Succeeded, compilation.AllOutput);
        var managed = ManagedOracle.ExecuteInHost(assembly, input);
        Assert.NotEqual("", managed.StandardOutput);
        foreach (int level in new[] { 0, 3 })
        {
            string executable = SafeSharpCli.Build(path, directory.PathOf($"p{level}.exe"), level);
            var native = NativeProgram.RequireFinished(executable, NativeProgram.Run(executable, [], NativeProgram.TimeLimit, input: input));
            Assert.Equal((managed.ExitCode, managed.StandardError), (native.ExitCode, native.StandardError));
            Assert.True(managed.StandardOutput == native.StandardOutput, $"The output differs at O{level}.");
        }
    }
}
