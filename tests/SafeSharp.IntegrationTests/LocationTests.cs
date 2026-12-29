using System.Text.RegularExpressions;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>ADR-0046: a failure names the line of the program, and nothing of the computer that built it.</summary>
public class LocationTests
{
    /// <summary>Statements that fail in the marked line, and the reason.</summary>
    public static TheoryData<string, string> Failures => new()
    {
        { "int[] a = { 1 };\nint i = 1;\nConsole.WriteLine(\n    a[i]); // here", "index out of range" },
        { "int[] a = { 1 };\nint i = -1;\na[i] = 5; // here", "index out of range" },
        { "var a = new Box?[1];\nint i = 1;\na[i] = new Box(); // here", "index out of range" },
        { "string s = \"ab\";\nint i = 2;\nchar c = s[i]; // here", "index out of range" },
        { "int zero = 0;\nint x = 5\n    / zero; // before", "division by zero" },
        { "int zero = 0;\nzero %= zero; // here", "division by zero" },
        { "int min = int.MinValue;\nint less = -1;\nmin /= less; // here", "arithmetic overflow" },
        { "int max = int.MaxValue;\nmax = checked(max + 1); // here", "arithmetic overflow" },
        { "long big = 1L << 40;\nint x = checked((int)big); // here", "arithmetic overflow" },
        { "byte b = 255;\nchecked\n{\n    b++; // here\n}", "arithmetic overflow" },
        { "int n = -1;\nvar a = new int[n]; // here", "negative array length" },
        { "int n = -1;\nstring s = new string('c', n); // here", "argument out of range" },
        { "string s = \"abc\";\nint n = 4;\ns = s.Substring(n); // here", "argument out of range" },
        { "char[] c = { 'a' };\nint n = 2;\nstring s = new string(c, 0, n); // here", "argument out of range" },
        { "Box? box = null;\nint x = 1;\nx = box!.Value; // here", "null reference" },
        { "Box? box = null;\nbox!.Value = 1; // here", "null reference" },
        { "string? s = null;\nforeach (char c in s!) { } // here", "null reference" },
        { "var list = new List<int> { 1 };\nint x = list[1]; // here", "argument out of range" },
        { "var list = new List<string> { \"a\" };\nlist.RemoveRange(0, 2); // here", "invalid argument" },
        { "var stack = new Stack<int>();\nstack.Push(1);\nstack.Pop();\nstack.Pop(); // here", "empty collection" },
        { "var map = new Dictionary<string, int>();\nint x = map[\"a\"]; // here", "key not found" },
        { "var builder = new StringBuilder(\"ab\");\nbuilder.Insert(3, \"c\"); // here", "argument out of range" },
        { "int x = Math.Abs(int.MinValue + Zero()); // here", "arithmetic overflow" },
        { "int x = Math.Clamp(1, 3 + Zero(), 2); // here", "invalid argument" },
        { "Option<int> none = new None();\nint x = none.Unwrap(); // here", "option has no value" },
        { "throw // here\n    new InvalidOperationException(\"bad\");", "System.InvalidOperationException: bad" },
        { "string? s = null;\nstring t = s\n    ?? throw new ArgumentException(\"none\"); // here", "System.ArgumentException: none" },
        { "double d = 1;\nd = double.Parse(\"1x\"); // here", "invalid format" },
        { "float f = 1;\nf = float.Parse(\"\"); // here", "invalid format" },
        { "int i = 1;\ni = int.Parse(\"x\"); // here", "invalid format" },
        { "byte b = 1;\nb = byte.Parse(\"256\"); // here", "arithmetic overflow" },
        { "string s = \"a,b\";\nstring[] parts = s.Split(',', Zero() - 1); // here", "argument out of range" },
        { "string s = \"a,b\";\ns = s.Split(',')[2]; // here", "index out of range" },
        { "string s = \"abc\";\ns = s.Insert(4, \"x\"); // here", "argument out of range" },
        { "string s = \"abc\";\ns = s.Remove(1, 3); // here", "argument out of range" },
        { "string s = \"abc\";\ns = $\"{s}{int.Parse(s),5:D3}\"; // here", "invalid format" },
        { "int[] a = { 1, 2 };\nvar b = new int[1];\nArray.Copy(a, b, 2); // here", "invalid argument" },
        { "int[]? a = Zero() == 0 ? null : new int[1];\nArray.Sort(a!); // here", "null reference" },
        { "int[] a = { 1, 2 };\nArray.Fill(a, int.Parse(\"\")); // here", "invalid format" },
        { "int seven = 7;\nthrow new InvalidOperationException($\"{seven,4:D2}|{\"a b\".Split(' ')[1]}\"); // here", "System.InvalidOperationException:   07|b" },
        { "int? n = int.MaxValue;\nn = checked(n + 1); // here", "arithmetic overflow" },
        { "int? n = int.MinValue;\nn = checked(-n); // here", "arithmetic overflow" },
        { "byte? n = 255;\nchecked\n{\n    n++; // here\n}", "arithmetic overflow" },
        { "byte? n = 255;\nchecked\n{\n    n += 1; // here\n}", "arithmetic overflow" },
        { "long? big = 1L << 40;\nint? n = checked((int?)big); // here", "arithmetic overflow" },
        { "long? big = 1L << 40;\nint n = checked((int)big); // here", "arithmetic overflow" },
        { "(long, int) wide = (1L << 40, 1);\n(int, int) pair = checked(((int, int))wide); // here", "arithmetic overflow" },
        { "int? zero = 0;\nint? n = 5 / zero; // here", "division by zero" },
        { "(int, int)[] a = { (1, 2) };\nint n = 0;\nn = a[Zero() + 1].CompareTo((1, 2)); // here", "index out of range" },
        { "int z = Zero();\nvar ((a, b), c) = ((1, 2), 1 / z); // here", "division by zero" },
        { "int? n = 5;\nn %= Zero(); // here", "division by zero" },
        { "int? n = Zero() == 0 ? null : 1;\nint x = n!.Value; // here", "option has no value" },
        { "int? n = Zero() == 0 ? null : 1;\nint x = (int)n!; // here", "option has no value" },
        { "int? n = Zero() == 0 ? null : 1;\nint x = n\n    ?? throw new ArgumentException(\"none\"); // here", "System.ArgumentException: none" },
        { "string? s = null;\n(string, int) pair = (s ?? throw new ArgumentException(\"none\"), 1); // here", "System.ArgumentException: none" },
        { "int[] a = { 1 };\nint i = 1;\n(a[0], a[i]) = (2, 3); // here", "index out of range" },
        { "int[] a = { 1 };\nint i = 1;\n(a[0], a[i]) = (a[i], a[0]); // here", "index out of range" },
        { "var a = new Box?[1];\nint i = 1;\n(a[i], int n) = (new Box(), 2); // here", "index out of range" },
        { "var a = new Box?[1];\nint i = 1;\n(a[0], a[i]) = (a[i], a[0]); // here", "index out of range" },
        { "var list = new List<Box> { new Box() };\n(list[0], list[1]) = (list[1], list[0]); // here", "argument out of range" },
        { "var list = new List<int> { 1 };\n(list[1], int n) = (2, 3); // here", "argument out of range" },
        { "Box? box = null;\n(box!.Value, int n) = (1, 2); // here", "null reference" },
        { "var a = new int?[1];\nint i = 1;\nif (a[i] == null) { } // here", "index out of range" },
        { "var a = new int?[1];\nint i = 1;\nif (a[i] is null) { } // here", "index out of range" },
        { "var a = new int?[1];\nint i = 1;\nif (a[i] is { } x && x > 1) { } // here", "index out of range" },
        { "var a = new int?[1];\nint i = 1;\nif (a[i] is > 5) { } // here", "index out of range" },
        { "var a = new int?[1];\nint i = 1;\na[i] ??= 5; // here", "index out of range" },
        { "var a = new (int, string?)[1];\nint i = 1;\nif (a[i] == (1, \"a\")) { } // here", "index out of range" },
        { "var a = new (int, string?)[1];\nint i = 1;\nvar (x, y) = a[i]; // here", "index out of range" },
        { "(int x, int y) = (1, \"a\"[Zero() + 1]); // here", "index out of range" },
        { "INumbers numbers = new Numbers();\nint i = numbers.At(1);\ni = numbers.At(2);", "index out of range" },
        { "INumbers numbers = new Numbers();\nthrow new InvalidOperationException($\"{numbers.At(1)} {0.5:F2}\"); // here", "System.InvalidOperationException: 7 0.50" },
        { "var ranks = new List<Rank?> { new Rank(), new Rank() };\nranks.Sort();", "null reference" },
        { "var ranks = new Rank?[] { new Rank(), new Rank() };\nArray.Sort(ranks);", "null reference" },
        { "var ranks = new List<Rank> { new Rank(), new Rank() };\nint at = ranks.BinarySearch(new Rank());", "null reference" },
        { "var ranks = new List<Rank> { new Rank() };\nbool has = ranks.Contains(new Rank());", "index out of range" },
        { "var queue = new PriorityQueue<int, int>();\nint x = queue.Dequeue(); // here", "empty collection" },
        { "var queue = new PriorityQueue<int, int>();\nqueue.Enqueue(1, 2);\nqueue.Dequeue();\nint x = queue.Peek(); // here", "empty collection" },
        { "var map = new SortedDictionary<string, int>();\nint x = map[\"a\"]; // here", "key not found" },
        { "var map = new SortedDictionary<int, int>();\nmap.Add(1, 2);\nmap.Add(1, 3); // here", "invalid argument" },
        { "List<int>? list = Zero() == 0 ? null : new List<int>();\nlist!.Sort(); // here", "null reference" },
        { "using var guard = new Guard();\nint x = 1;", "System.InvalidOperationException: disposed" },
        { "using (var guard = new Guard())\n{\n    throw new InvalidOperationException(\"first\"); // here\n}", "System.InvalidOperationException: first" },
        { "int[] a = { 1, 2 };\nSpan<int> s = a;\nint x = s.Slice(1)[1]; // here", "index out of range" },
        { "int[] a = { 1, 2 };\nSpan<int> s = a;\ns[2 + Zero()] = 1; // here", "index out of range" },
        { "int[] a = { 1, 2 };\nSpan<int> s = a;\ns = s\n    .Slice(1)\n    .Slice(2); // before all", "argument out of range" },
        { "int[] a = { 1, 2 };\nint n = a.AsSpan(1, 2).Length; // here", "argument out of range" },
        { "string s = \"abc\";\nstring t = s.AsSpan(2 + Zero(), 2).ToString(); // here", "argument out of range" },
        { "int[] a = { 1, 2 };\nvar s = new ReadOnlySpan<int>(a, 3, 0); // here", "argument out of range" },
        { "int[] a = { 1, 2 };\nSpans.Split(a, 3, out var x, out var y); // here", "argument out of range" },
        { "int[] a = { 1, 2 };\nSpan<int> s = a;\ns.CopyTo(s.Slice(1).ToArray()); // here", "invalid argument" },
        { "int[] a = { 1, 2 };\nforeach (ref int x in a.AsSpan(3)) // here\n{\n    x = 1;\n}", "argument out of range" },
        { "ReadOnlySpan<Rank2> ranks = new Rank2[1];\nint at = ranks.IndexOf(new Rank2());", "division by zero" },
        { "var work = new Work();\nstring s = \"a\";\nThreads.Run(-1, in work, in s); // here", "argument out of range" },
        { "int port = Zero();\nusing var c = Connection.Open(\"127.0.0.1\", port, 1000, out _); // here", "argument out of range" },
        { "int timeout = Zero();\nusing var c = Connection.Open(\"127.0.0.1\", 1, timeout, out _); // here", "argument out of range" },
        { "int port = 65536;\nusing var l = Listener.Open(\"127.0.0.1\", port, 1000, out _); // here", "argument out of range" },
        { "int timeout = Zero();\nusing var l = Listener.Open(0, timeout, out _); // here", "argument out of range" },
        { "var b = new byte[2];\nusing var l = Listener.Open(0, 1000, out _);\nif (l == null) { return; }\nusing var c = Connection.Open(\"127.0.0.1\", l.Port, 1000, out _);\nif (c == null) { return; }\nc.Write(in b, 1, 2, out _); // here", "argument out of range" },
    };

    private static string Program(string body) => $$"""
        using System;
        using System.Collections.Generic;
        using System.Text;
        using SafeSharp;
        sealed class Box { public int Value; }
        interface INumbers { int At(int index); }
        sealed class Numbers : INumbers { public int At(int index) => new Numbers()._items[index]; private int[] _items = { 6, 7 }; } // inside
        sealed class Rank : IComparable<Rank>, IEquatable<Rank> // The methods are in lines with a mark each.
        {
            private Rank? _next;
            public int CompareTo(Rank? other) => _next!.Value(); // compared
            public bool Equals(Rank? other) => _counts[1] == 1; // equal
            private int Value() => _next == null ? 0 : 1;
            private int[] _counts = { 1 };
        }
        struct Rank2 : IEquatable<Rank2> { private int _zero; public bool Equals(Rank2 other) => 1 / _zero == 1; } // same
        sealed class Guard : IDisposable { public void Dispose() { throw new InvalidOperationException("disposed"); } } // disposed
        struct Work : IWork<string> { public void Run(int thread, in string shared) { } }
        static class Program
        {
            static int Zero() => 0;
            static void Main()
            {
        {{body}}
            }
        }
        """.ReplaceLineEndings("\n");

    [Theory]
    [MemberData(nameof(Failures))]
    public void A_failure_names_its_line(string body, string reason)
    {
        using var directory = new TempDirectory();
        string source = Program(body);
        string path = directory.Write("p.cs", source);
        string[] lines = source.Split('\n');
        int line = Array.FindIndex(lines, l => l.Contains("// here", StringComparison.Ordinal)) + 1;
        if (line == 0 && !body.Contains("// before", StringComparison.Ordinal))
        {
            // In the method that the interface, the comparison or the end of the block leads to.
            string mark = body.Contains("Rank2", StringComparison.Ordinal) ? "// same" : body.Contains("Contains(new Rank", StringComparison.Ordinal) ? "// equal" : body.Contains("Rank", StringComparison.Ordinal) ? "// compared" : body.Contains("Guard", StringComparison.Ordinal) ? "// disposed" : "// inside";
            line = Array.FindIndex(lines, l => l.Contains(mark, StringComparison.Ordinal)) + 1;
        }

        if (line == 0)
        {
            // An operation starts where its first operand does, here one or more lines before.
            string mark = body.Contains("// before all", StringComparison.Ordinal) ? "s = s" : "// before";
            line = Array.FindIndex(lines, l => l.EndsWith(mark, StringComparison.Ordinal)) + (mark == "s = s" ? 1 : 0);
        }

        foreach (int level in new[] { 0, 3 })
        {
            var run = NativeProgram.Execute(SafeSharpCli.Build(path, directory.PathOf($"p{level}.exe"), level));
            Assert.Equal((LlvmEmitter.FailureStatus, $"safesharp: p.cs:{line}: {reason}{HostTarget.LineEnd}"), (run.ExitCode, run.StandardError));
        }

        var without = SafeSharpCli.RunInProcess("build", path, "--no-locations", "-o", directory.PathOf("n.exe"));
        Assert.True(without.Succeeded, without.AllOutput);
        Assert.Equal($"safesharp: {reason}{HostTarget.LineEnd}", NativeProgram.Execute(directory.PathOf("n.exe")).StandardError);
    }

    /// <summary>The folder that all files have in common is left out, and the separator is the same on every system.</summary>
    [Fact]
    public void The_path_is_relative_to_the_folder_of_the_program()
    {
        using var directory = new TempDirectory();
        Directory.CreateDirectory(directory.PathOf("app/deep"));
        directory.Write("app/Program.cs", "static class Program { static int Main() => Other.At(3) + 1; }");
        directory.Write("app/deep/Öther.cs", "static class Other\n{\n\n    public static int At(int i) { var a = new int[2]; return a[i]; }\n}");

        foreach (string[] sources in new[] { new[] { "app" }, ["app/deep", "app/Program.cs"], ["app/deep/../Program.cs", "./app/deep/Öther.cs"] })
        {
            var build = SafeSharpCli.RunIn(directory.Root, ["build", .. sources, "-o", "p.exe"]);
            Assert.True(build.Succeeded, build.AllOutput);
            Assert.Equal($"safesharp: deep/Öther.cs:4: index out of range{HostTarget.LineEnd}", NativeProgram.Execute(directory.PathOf("p.exe")).StandardError);
        }
    }

    /// <summary>The same source in another folder is the same module, so no path of the computer is in it.</summary>
    [Fact]
    public void The_module_does_not_depend_on_the_folder()
    {
        string[] modules = [.. Enumerable.Range(0, 2).Select(_ =>
        {
            using var directory = new TempDirectory();
            string path = directory.Write("p.cs", Program("int[] a = { 1 };\nConsole.WriteLine(a[Zero() + 1]);"));
            var result = SafeSharpCli.RunInProcess("emit-llvm", path, "-o", directory.PathOf("p.ll"));
            Assert.True(result.Succeeded, result.AllOutput);
            string module = File.ReadAllText(directory.PathOf("p.ll"));
            Assert.DoesNotContain(directory.Root, module);
            return Regex.Replace(module, "^source_filename.*$", "", RegexOptions.Multiline);
        })];
        Assert.Contains("p.cs:24", modules[0]);
        Assert.Equal(modules[0], modules[1]);
    }

    /// <summary>
    /// No method of a program calls something that can fail without saying where. "ptr null" is only right in the runtime, for
    /// failures of the system, and where only a bug of SafeSharp can fail: an object of a class that is not behind its interface. The methods that
    /// choose the class for a call through an interface ("I as I.M") have no line of their own, and nor does the first function of a started
    /// thread ("thread …"), which nobody in the program calls; the job that it runs has its lines.
    /// </summary>
    [Fact]
    public void Every_operation_of_a_program_that_can_fail_has_its_place()
    {
        string[] sources = [.. new[] { "differential", "failing" }.SelectMany(kind =>
            Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "fixtures", kind), "*.cs", SearchOption.AllDirectories))];
        Assert.True(sources.Length > 400, $"only {sources.Length} programs");
        Load.ForEach(sources, source =>
        {
            var compiled = SafeSharp.Frontend.Roslyn.RoslynFrontend.Compile(source, File.ReadAllText(source));
            if (compiled.Program is null)
            {
                return; // A part of a program of several files.
            }

            string module = LlvmEmitter.Emit(compiled.Program, "p.cs", NativeTarget.LinuxX64);
            foreach (Match method in Regex.Matches(module, @"^define internal [^\n]*@""(?!drop |pass on |thread |(?<face>[^\n]+) as \k<face>\.)[^\n]*\{\n.*?^\}$", RegexOptions.Multiline | RegexOptions.Singleline))
            {
                var missing = Regex.Match(method.Value, @"^.*call (?![^\n]*@(""drop |safesharp_check_class\())[^\n]*, ptr null\)$|^.*call void @safesharp_fail_\w+\(ptr null\)$", RegexOptions.Multiline);
                Assert.True(!missing.Success, $"{source}: {missing.Value} in {method.Value.Split('\n')[0]}");
            }
        });
    }
}
