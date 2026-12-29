using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>ADR-0045 and ADR-0046: what MIR and the frontend say about checked arithmetic, 'throw', places and the surroundings.</summary>
public class ProgramAndFailureTests
{
    private static readonly SourceSpan Here = new("p.cs", 3, 5, 3, 9);

    private static MirProgram Program(MirType[] types, params MirStatement[] statements) => new(
        [],
        [
            new MirMethod(
                new MethodId(0),
                "Program.Main()",
                MirType.Int32,
                ParameterCount: 0,
                [
                    new MirLocal(LocalId.Return, MirType.Int32, MirLocalKind.Return, null),
                    .. types.Select((type, i) => new MirLocal(new LocalId(i + 1), type, MirLocalKind.User, $"v{i + 1}")),
                ],
                [new MirBlock([.. statements], new MirTerminator.Fail(MirFailure.Thrown) { Span = Here })]),
        ],
        new MethodId(0));

    private static MirStatement Set(int local, MirRvalue value) => new MirStatement.Assign(new Place(new LocalId(local)), value, Here);

    private static void Check(string? error, MirProgram program)
    {
        bool isValid = MirVerifier.TryVerify(program, out _, out var errors);
        if (error is null)
        {
            Assert.True(isValid, string.Join('\n', errors));
        }
        else
        {
            Assert.Contains(errors, e => e.Contains(error, StringComparison.Ordinal));
        }
    }

    public static TheoryData<string, bool> CheckedTypes => new()
    {
        { "Int32", true }, { "UInt32", true }, { "Int64", true }, { "UInt64", true },
        { "Byte", false }, { "Int16", false }, { "Char", false }, { "Double", false }, { "Single", false }, { "Bool", false },
    };

    private static MirType TypeNamed(string name) => name switch
    {
        "Int32" => MirType.Int32,
        "UInt32" => MirType.UInt32,
        "Int64" => MirType.Int64,
        "UInt64" => MirType.UInt64,
        "Byte" => MirType.Byte,
        "Int16" => MirType.Int16,
        "Char" => MirType.Char,
        "Double" => MirType.Double,
        "Single" => MirType.Single,
        _ => MirType.Bool,
    };

    /// <summary>C# computes with 32 or 64 bits, and only numbers with a sign have a negation of their own type.</summary>
    [Theory]
    [MemberData(nameof(CheckedTypes))]
    public void Checked_operators_are_for_integers(string name, bool isValid)
    {
        var type = TypeNamed(name);
        var start = Set(1, new MirRvalue.Use(MirOperand.DefaultOf(type)));
        var value = new MirOperand.Copy(new Place(new LocalId(1)));
        foreach (var @operator in new[] { MirBinaryOperator.AddChecked, MirBinaryOperator.SubtractChecked, MirBinaryOperator.MultiplyChecked })
        {
            Check(isValid ? null : $"{@operator}", Program([type, type], start, Set(2, new MirRvalue.Binary(@operator, value, value))));
        }

        Check(name is "Int32" or "Int64" ? null : "NegateChecked", Program([type, type], start, Set(2, new MirRvalue.Unary(MirUnaryOperator.NegateChecked, value))));
    }

    [Fact]
    public void Only_conversions_to_integers_are_checked()
    {
        var value = MirOperand.DefaultOf(MirType.Double);
        Check(null, Program([MirType.Byte], Set(1, new MirRvalue.Convert(value, MirType.Byte, IsChecked: true))));
        Check(null, Program([MirType.Single], Set(1, new MirRvalue.Convert(value, MirType.Single))));
        Check("converts Double to Single", Program([MirType.Single], Set(1, new MirRvalue.Convert(value, MirType.Single, IsChecked: true))));
    }

    [Fact]
    public void Functions_of_the_surroundings_have_types()
    {
        var one = MirOperand.ConstInt32(1);
        var wide = MirOperand.DefaultOf(MirType.Int64);
        foreach (var function in new[] { MirSystemFunction.ArgumentCount, MirSystemFunction.TickCount, MirSystemFunction.Timestamp, MirSystemFunction.TimestampFrequency, MirSystemFunction.ProcessorCount })
        {
            Check(null, Program([MirType.Int64], Set(1, new MirRvalue.SystemCall(function, []))));
            Check("a wrong number of arguments", Program([MirType.Int64], Set(1, new MirRvalue.SystemCall(function, [one]))));
        }

        foreach (var function in new[] { MirSystemFunction.ArgumentUnit, MirSystemFunction.VariableUnit, MirSystemFunction.AreUnitsEqual })
        {
            Check(null, Program([MirType.Int64], Set(1, new MirRvalue.SystemCall(function, [one, one]))));
            Check($"argument 2 of {function}", Program([MirType.Int64], Set(1, new MirRvalue.SystemCall(function, [one, wide]))));
        }

        Check(null, Program([MirType.Int64], Set(1, new MirRvalue.SystemCall(MirSystemFunction.Exit, [one]))));
        Check("argument 1 of Exit", Program([MirType.Int64], Set(1, new MirRvalue.SystemCall(MirSystemFunction.Exit, [wide]))));
    }

    [Fact]
    public void Names_of_files_fit_into_a_message()
    {
        var program = Program([]);
        Check(null, program with { Files = [new("p.cs", new string('a', MirSourceFile.MaxNameLength))] });
        Check("more than 286 bytes", program with { Files = [new("p.cs", new string('ä', MirSourceFile.MaxNameLength / 2 + 1))] });
    }

    [Fact]
    public void The_text_and_the_file_of_a_program_have_all_of_it()
    {
        var text = new MirOperand.ConstString("a");
        var one = MirOperand.ConstInt32(1);
        var program = Program(
            [MirType.Int32, MirType.Byte],
            Set(1, new MirRvalue.Binary(MirBinaryOperator.AddChecked, one, one)),
            Set(1, new MirRvalue.Unary(MirUnaryOperator.NegateChecked, one)),
            Set(2, new MirRvalue.Convert(one, MirType.Byte, IsChecked: true)),
            Set(2, new MirRvalue.Convert(one, MirType.Byte)),
            new MirStatement.Write(text) { IsError = true },
            new MirStatement.Write(text),
            new MirStatement.WriteLineEnd { IsError = true },
            new MirStatement.WriteLineEnd());
        program = program with { Files = [new("p.cs", "p.cs"), new("/x/q.cs", "x/q.cs")] };
        Check(null, program);

        string printed = MirPrinter.Print(program);
        foreach (string expected in new[] { "AddChecked", "NegateChecked", "convert checked ", "convert ", "write_error ", "write ", "write_error_line_end", "write_line_end", "fail Thrown" })
        {
            Assert.Contains(expected, printed);
        }

        string file = MirFile.Write(program);
        var read = MirFile.Read(file);
        Assert.NotNull(read);
        Assert.Equal(file, MirFile.Write(read));
        Assert.Equal(printed, MirPrinter.Print(read));
        Assert.Equal(program.Files, read.Files);
        Assert.Equal(Here, Assert.IsType<MirTerminator.Fail>(read.Methods[0].Blocks[0].Terminator).Span);

        var library = program with { Methods = [program.Methods[0] with { IsOfLibrary = true }] };
        Check("Program.Main(): entry point must not be a method of the library", library);
        Assert.NotEqual(file, MirFile.Write(library));
        Assert.True(MirFile.Read(MirFile.Write(library))!.Methods[0].IsOfLibrary);
        Assert.False(read.Methods[0].IsOfLibrary);
    }

    /// <summary>The table has what .NET says, and every exception that it names exists.</summary>
    [Fact]
    public void The_messages_of_exceptions_are_those_of_dotnet()
    {
        Assert.Equal(21, ThrownException.StandardMessages.Count);
        foreach (var (name, message) in ThrownException.StandardMessages)
        {
            var type = new[] { typeof(object), typeof(InvalidDataException) }.Select(t => t.Assembly.GetType(name)).First(t => t is not null)!;
            Assert.Equal((name, message), (name, ((Exception)Activator.CreateInstance(type)!).Message));
            Assert.Equal((name, message), (name, ThrownException.StandardMessage(name, hasMessage: false)));
            var given = type.GetConstructors().Where(c => c.GetParameters().Length > 0 && c.GetParameters().Any(p => p.Name == "message") && c.GetParameters().All(p => p.ParameterType == typeof(string))).ToArray();
            Assert.NotEmpty(given);
            Assert.All(given, c => Assert.Equal((name, ThrownException.StandardMessage(name, hasMessage: true)), (name, ((Exception)c.Invoke(new object?[c.GetParameters().Length])).Message)));
        }
    }

    [Fact]
    public void A_name_of_a_file_is_one_line()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // Its names cannot have such characters.
        }

        var program = Compile(("static class Program { static int Main() => Other.At(new int[1]); }", "a/p.cs"), ("static class Other { public static int At(int[] a) => a[1]; }", "a/x\ny/q\r\t\u001b\u0085ä.cs"));
        Assert.Equal(["p.cs", "x?y/q????ä.cs"], program.Files.Select(f => f.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_place_is_the_name_of_the_file_and_the_line()
    {
        Assert.Equal("x/q.cs:3: ", MirSourceFile.Place([new("a.cs", "a.cs"), new("p.cs", "x/q.cs")], Here));
        Assert.Equal("", MirSourceFile.Place([new("a.cs", "a.cs")], Here));
        Assert.Equal("", MirSourceFile.Place([new("p.cs", "p.cs")], null));
    }

    /// <summary>A name that is too long keeps its end, from the start of a folder if one fits.</summary>
    [Fact]
    public void Long_paths_are_cut_to_whole_parts()
    {
        string folder = string.Join('/', Enumerable.Repeat(new string('d', 50), 10));
        var program = Compile(("static class Program { static int Main() => Other.At(new int[1]); }", "a/p.cs"), ("static class Other { public static int At(int[] a) => a[1]; }", $"a/{folder}/q.cs"));
        Assert.Contains(program.Files, f => f.Name == "p.cs");
        string name = Assert.Single(program.Files, f => f.Path.EndsWith("q.cs", StringComparison.Ordinal)).Name;
        Assert.EndsWith("/q.cs", name);
        Assert.StartsWith(new string('d', 50) + "/", name);
        Assert.InRange(name.Length, 200, MirSourceFile.MaxNameLength);
    }

    [Fact]
    public void A_program_without_places_has_no_files()
    {
        SourceFile[] files = [new("p.cs", "static class Program { static int At(int[] a) => a[1]; static int Main() => At(new int[1]); }"u8.ToArray())];
        Assert.Equal("p.cs", Assert.Single(RoslynFrontend.Compile(files).Program!.Program.Files).Name);
        Assert.Empty(RoslynFrontend.Compile(files, hasPlaces: false).Program!.Program.Files);
    }

    private static MirProgram Compile(params (string Text, string Path)[] files)
    {
        var result = RoslynFrontend.Compile([.. files.Select(f => new SourceFile(f.Path, System.Text.Encoding.UTF8.GetBytes(f.Text)))]);
        Assert.Empty(result.Diagnostics);
        return result.Program!.Program;
    }

    [Theory]
    [InlineData("int x = 1; try { x++; } catch { } return x;", "SS100", "'TryStatement'")]
    [InlineData("throw null!;", "SS100", "'throw' with anything but a new exception")]
    [InlineData("var e = new System.Exception(\"a\"); throw e;", "SS", "")]
    [InlineData("throw new System.Exception(\"a\", new System.Exception());", "SS100", "an exception with anything but a message")]
    [InlineData("throw new System.Exception(\"a\") { HelpLink = \"b\" };", "SS100", "an exception with anything but a message")]
    [InlineData("throw new System.ArgumentOutOfRangeException(\"a\", 5, \"b\");", "SS100", "an exception with anything but a message")]
    [InlineData("throw new System.Threading.SynchronizationLockException(\"a\");", "SS100", "an exception of type 'System.Threading.SynchronizationLockException'")]
    [InlineData("const int max = int.MaxValue; return checked(max + 1);", "CS0220", "")]
    [InlineData("return checked((byte)300);", "CS0221", "")]
    [InlineData("var w = System.Console.Error; return 0;", "SS100", "'System.IO.TextWriter")]
    [InlineData("System.Console.Error.Flush(); return 0;", "SS", "")]
    [InlineData("System.Console.Error.Write(1.5m); return 0;", "SS206", "Write(decimal)")]
    [InlineData("string s = System.Console.In.ReadLine()!; return 0;", "SS", "")]
    [InlineData("System.Environment.FailFast(\"a\"); return 0;", "SS206", "FailFast")]
    [InlineData("System.Environment.ExitCode = 1; return 0;", "SS", "ExitCode")]
    [InlineData("var t = System.Diagnostics.Stopwatch.StartNew().Elapsed; return 0;", "SS", "")]
    [InlineData("return System.Environment.GetEnvironmentVariable(\"a\").Length;", "SS212", "")]
    [InlineData("System.Diagnostics.Debug.Assert(Next() == 1.5m); return 0;", "SS100", "")]
    [InlineData("System.Diagnostics.Debug.Fail(\"a\"); return 0;", "SS206", "Fail")]
    public void What_stays_rejected_has_a_reason(string body, string code, string text)
    {
        var result = RoslynFrontend.Compile("p.cs", $"static class Program {{ static int Next() => 1; static int Main() {{ {body} }} }}");
        Assert.Null(result.Program);
        Assert.Contains(result.Diagnostics, d => d.Code.StartsWith(code, StringComparison.Ordinal) && d.Message.Contains(text, StringComparison.Ordinal));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SS900");
    }

    [Theory]
    [InlineData("static int Main(string[] args)", true)]
    [InlineData("static void Main(string[] args)", true)]
    [InlineData("static int Main(string?[] args)", false)]
    [InlineData("static int Main(params string[] args)", false)]
    [InlineData("static int Main(string args)", false)]
    [InlineData("static int Main(string[] args, int x)", false)]
    [InlineData("static long Main(string[] args)", false)]
    public void The_entry_point_can_have_arguments(string head, bool isAccepted)
    {
        string end = head.Contains(" int ", StringComparison.Ordinal) || head.Contains("long", StringComparison.Ordinal) ? "return 1;" : "";
        var result = RoslynFrontend.Compile("p.cs", $"static class Program {{ {head} {{ {end} }} }}");
        Assert.Equal(isAccepted, result.Program is not null);
        Assert.Equal(!isAccepted, result.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error));
    }
}
