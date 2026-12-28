using System.Globalization;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>ADR-0046: what a program writes for an exception is what .NET writes, also if only the running program knows the texts.</summary>
public class ThrownTextTests
{
    /// <summary>Exceptions that use the strings <c>a</c> and <c>b</c>, which can be null or empty.</summary>
    private static readonly string[] Exceptions =
    [
        "Exception()", "Exception(null)", "Exception(\"\")", "Exception(\"text\")", "Exception(a)", "Exception(b!)", "Exception(Same(a))", "Exception($\"{a}\")", "Exception(a + b)",
        "Exception($\"{a}{b}\")", "Exception($\"{a}: {1}\")", "Exception($\"{a,3}\")", "Exception(a ?? \"none\")", "Exception(a ?? \"\")", "Exception(1 + a)", "Exception(a == null ? b : a)",
        "InvalidOperationException()", "InvalidOperationException(a)", "NotImplementedException(null)", "KeyNotFoundException()", "UnreachableException(a)",
        "IOException()", "IOException(null)", "IOException(a)", "EndOfStreamException(a)",
        "ArgumentException()", "ArgumentException(a)", "ArgumentException(a, b)", "ArgumentException(null, b)", "ArgumentException(\"\", b)", "ArgumentException(\"text\", b)", "ArgumentException(a, \"name\")",
        "ArgumentException(paramName: Same(a), message: Same(b))", "ArgumentException(\"\", \"name\")", "ArgumentException(null, \"\")", "ArgumentException($\"{a}\", $\"{b}\")", "ArgumentException($\"-{a}\", $\"{b}-\")",
        "ArgumentNullException()", "ArgumentNullException(a)", "ArgumentNullException(\"\")", "ArgumentNullException(\"name\")", "ArgumentNullException(a, b)", "ArgumentNullException(\"a\", b)", "ArgumentNullException(null, \"\")",
        "ArgumentOutOfRangeException()", "ArgumentOutOfRangeException(a)", "ArgumentOutOfRangeException(a, b)", "ArgumentOutOfRangeException(\"name\", \"\")", "ArgumentOutOfRangeException(\"name\", a + \"!\")",
    ];

    private static readonly string?[] Values = [null, "", "x", "a longer text"];

    private static string Program(string main) => $$"""
        using System;
        using System.Collections.Generic;
        using System.Diagnostics;
        using System.IO;
        static class Program
        {
            static string? Same(string? text) { Console.Write(text ?? "null"); return text; }
            static string? Text(int number) => number switch { {{string.Join(", ", Values.Select((v, i) => $"{i} => {(v is null ? "null" : $"\"{v}\"")}"))}}, _ => "other" };
            static void Run(int number, string? a, string? b)
            {
                switch (number)
                {
        {{string.Join('\n', Exceptions.Select((e, i) => $"            case {i}: throw new {e};"))}}
                }
            }
        {{main}}
        }
        """;

    [Fact]
    public void Texts_that_are_null_or_empty_are_written_as_on_dotnet()
    {
        using var directory = new TempDirectory();
        int count = Exceptions.Length * Values.Length * Values.Length;
        string managed = directory.Write("managed.cs", Program($$"""
                static void Main()
                {
                    for (int i = 0; i < {{count}}; i++)
                    {
                        try { Run(i / 16, Text(i / 4 % 4), Text(i % 4)); }
                        catch (Exception e) { string text = e.ToString(); Console.Write("|" + text.Substring(0, text.IndexOf("\n   at ")).TrimEnd('\r')); } // As for one that nothing catches.
                        Console.Write('\n');
                    }
                }
            """));
        var compilation = ManagedOracle.Compile(managed, directory.PathOf("managed.dll"));
        Assert.True(compilation.Succeeded, compilation.AllOutput);
        string[] expected = ManagedOracle.Execute(directory.PathOf("managed.dll")).StandardOutput.Split('\n')[..^1];
        Assert.Equal(count, expected.Length);

        string native = directory.Write("native.cs", Program("""
                static int Number(string text) { int number = 0; foreach (char c in text) { number = number * 10 + (c - '0'); } return number; }
                static void Main(string[] args) { int i = Number(args[0]); Run(i / 16, Text(i / 4 % 4), Text(i % 4)); }
            """));
        foreach (int level in new[] { 0, 3 })
        {
            string program = SafeSharpCli.Build(native, directory.PathOf($"native{level}.exe"), level);
            Load.ForEach(Enumerable.Range(0, count), i =>
            {
                var run = ProcessRunner.Run(program, [i.ToString(CultureInfo.InvariantCulture)], NativeProgram.TimeLimit);
                Assert.Equal(LlvmEmitter.FailureStatus, run.ExitCode);
                string[] parts = expected[i].Split('|');
                string name = $"O{level}, {Exceptions[i / 16]}, {i / 4 % 4}, {i % 4}: ";
                Assert.Equal(name + parts[0], name + run.StandardOutput);
                Assert.Equal($"{name}safesharp: {parts[1]}{HostTarget.LineEnd}", name + FailurePlace.Remove(run.StandardError));
            });
        }
    }

    /// <summary>The same text as when nothing catches the exception.</summary>
    [Theory]
    [InlineData("new InvalidOperationException()")]
    [InlineData("new ArgumentException(\"\", Console.ReadLine() ?? \"name\")")]
    [InlineData("new Exception(\"\")")]
    [InlineData("new Exception(Console.ReadLine())")]
    public void An_exception_that_nothing_catches_has_this_text(string exception)
    {
        using var directory = new TempDirectory();
        string path = directory.Write("p.cs", $"using System; static class Program {{ static void Main() {{ throw {exception}; }} }}");
        var compilation = ManagedOracle.Compile(path, directory.PathOf("p.dll"));
        Assert.True(compilation.Succeeded, compilation.AllOutput);
        string expected = ManagedOracle.Execute(directory.PathOf("p.dll")).StandardError.ReplaceLineEndings("\n").Split("\n   at ")[0].Replace("Unhandled exception. ", "", StringComparison.Ordinal).Trim('\n');
        var run = NativeProgram.Execute(SafeSharpCli.Build(path, directory.PathOf("p.exe"), 0));
        Assert.Equal($"safesharp: {expected}{HostTarget.LineEnd}", FailurePlace.Remove(run.StandardError));
    }

    [Fact]
    public void A_line_break_in_the_name_of_a_file_does_not_break_the_message()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no such names.");
        using var directory = new TempDirectory();
        string path = directory.Write("a\nb.cs", "static class Program { static int Main() { int zero = 0; return 1 / zero; } }");
        Assert.Equal($"safesharp: a?b.cs:1: division by zero{HostTarget.LineEnd}", NativeProgram.Execute(SafeSharpCli.Build(path, directory.PathOf("p.exe"), 0)).StandardError);
    }
}
