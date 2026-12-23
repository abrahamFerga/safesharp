using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;
using DiagnosticSeverity = SafeSharp.IR.DiagnosticSeverity;

namespace SafeSharp.UnitTests;

/// <summary>
/// Generic code whose type parameters have no constraint, so that they can stand for a value or for an object, see
/// ADR-0021, through the frontend and all analyses.
/// </summary>
public class OwnerTypeArgumentTests
{
    private const string Prelude = """
        using System.Collections.Generic;
        sealed class Item { public int Value; public Item(int value) { Value = value; } }
        sealed class Cell<T> { public T Value; public Cell(T value) { Value = value; } }
        sealed class Slot<T> {
        private T? _value; public int Count;
        public Slot(T value) { _value = value; }
        public T? Look() => _value;
        public void Clear() { _value = default; }
        public void Put(T value) { _value = value; Count++; }
        public T? Take() { T? taken = _value; _value = default; return taken; }
        }
        static class Program {
        static void Drop<T>(T value) { }

        """;

    private const string Links = """
        sealed class Link<T> { public T? Value; public Link<T?>? Maybe; public Link<T> Self() => this; }
        """;

    private static FrontendResult Compile(string body, string members = "", string types = "") =>
        RoslynFrontend.Compile("p.cs", $"{Prelude}{members}\nstatic int Main() {{ {body} }}\n}}\n{types}");

    private static CompilerDiagnostic[] Errors(FrontendResult result) =>
        [.. result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)];

    private static string[] MethodsOf(FrontendResult result)
    {
        Assert.Empty(Errors(result));
        return [.. result.Program!.Program.Methods.Select(m => m.Name)];
    }

    [Theory]

    // Moves, whatever the program uses the code with.
    [InlineData("return 0;", "static void F<T>(T x) { Drop(x); Drop(x); }", "SS200")]
    [InlineData("F(1); return 0;", "static void F<T>(T x) { Drop(x); Drop(x); }", "SS200")]
    [InlineData("F(new Item(1)); return 0;", "static void F<T>(T x) { Drop(x); Drop(x); }", "SS200")]
    [InlineData("F<Item?>(null); return 0;", "static void F<T>(T x) { Drop(x); Drop(x); }", "SS200")]
    [InlineData("F(1); F(true); F(new Item(1)); F<Item?>(null); return 0;", "static void F<T>(T x) { Drop(x); Drop(x); }", "SS200")]

    // A comparison with null decides nothing, so neither branch is skipped.
    [InlineData("F(1); return 0;", "static void F<T>(T x) { if (x == null) { Drop(x); Drop(x); } }", "SS200")]
    [InlineData("F(1); return 0;", "static void F<T>(T x) { if (x != null) { Drop(x); Drop(x); } }", "SS200")]
    [InlineData("F(1); return 0;", "static void F<T>(T x) { if (x is null) { } else { Drop(x); Drop(x); } }", "SS200")]
    [InlineData("F(1); return 0;", "static void F<T>(T x) { if (x is not null) { } else { Drop(x); Drop(x); } }", "SS200")]
    [InlineData("F(1); return 0;", "static void F<T>(T x) { while (x == null) { Drop(x); return; } Drop(x); Drop(x); }", "SS200")]
    [InlineData("F(1); return 0;", "static T F<T>(T? x) { if (x == null) { return x; } return x; }", "SS212")]

    // Generic code cannot promise that a T? is an object.
    [InlineData("F(1); return 0;", "static T F<T>(T? x) => x;", "SS212")]
    [InlineData("F(1); return 0;", "static T F<T>(T x) { T y = default; return y; }", "SS212")]
    public void Generic_code_is_checked_once_as_for_an_object(string body, string members, string code)
    {
        var error = Assert.Single(Errors(Compile(body, members)));

        Assert.Equal(code, error.Code);
        Assert.Null(error.Method);
        Assert.DoesNotContain("bug of SafeSharp", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_error_after_a_move_suggests_the_constraint_for_values()
    {
        var error = Assert.Single(Errors(Compile("return 0;", "static void F<TValue>(TValue x) { Drop(x); Drop(x); }")));

        Assert.Contains("where TValue : unmanaged", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Code_with_the_constraint_for_values_still_copies() =>
        Assert.Empty(Errors(Compile("F(1); return 0;", "static void F<T>(T x) where T : unmanaged { Drop(x); Drop(x); }")));

    [Fact]
    public void The_placeholder_is_checked_but_not_part_of_the_program()
    {
        var result = Compile("Drop(1); return 0;", "static void Unused<T>(T x) { Drop(x); }");

        Assert.Equal(["Item..ctor(i32)", "Program.Main()", "Program.Drop<int>(i32)"], MethodsOf(result));
        Assert.Contains(result.OnlyChecked, n => n.StartsWith("Program.Unused<", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Program!.Program.Classes, c => c.Name.Contains('<', StringComparison.Ordinal));
    }

    [Fact]
    public void Instances_differ_in_whether_an_object_can_be_null()
    {
        string[] methods = MethodsOf(Compile("Drop(new Item(1)); Drop<Item>(new Item(2)); Drop<Item?>(null); Drop<Item?>(new Item(3)); return 0;"));

        Assert.Equal(2, methods.Count(m => m.StartsWith("Program.Drop<", StringComparison.Ordinal)));
    }

    [Fact]
    public void Instances_differ_in_whether_an_object_inside_another_type_argument_can_be_null()
    {
        var result = Compile("Drop(new Cell<Cell<Item>>(new Cell<Item>(new Item(1)))); Drop(new Cell<Cell<Item?>>(new Cell<Item?>(null))); return 0;");

        Assert.Equal(2, MethodsOf(result).Count(m => m.StartsWith("Program.Drop<", StringComparison.Ordinal)));
        Assert.Equal(4, result.Program!.Program.Classes.Count(c => c.Name.StartsWith("Cell<", StringComparison.Ordinal)));
    }

    [Fact]
    public void The_question_mark_of_the_instance_itself_makes_no_other_instance()
    {
        var result = Compile("Cell<Item>? a = new Cell<Item>(new Item(1)); Cell<Item> b = new Cell<Item>(new Item(2)); a = null; return b.Value.Value;");

        Assert.Empty(Errors(result));
        Assert.Single(result.Program!.Program.Classes, c => c.Name.StartsWith("Cell<", StringComparison.Ordinal));
    }

    [Fact]
    public void For_a_value_the_question_mark_of_a_type_parameter_means_nothing()
    {
        var result = Compile("F(1); return 0;", "static void F<T>(T x) { Cell<T?> a = new Cell<T?>(x); Cell<T?> b = new Cell<T?>(default); }");

        Assert.Empty(Errors(result));
        Assert.Single(result.Program!.Program.Classes, c => c.Name.StartsWith("Cell<", StringComparison.Ordinal));
    }

    [Theory]

    // Clearing a slot replaces an object only if the slot has one, so an argument can do it for values.
    [InlineData("var s = new Slot<int>(1); s.Put(ClearInt(ref s)); return s.Count;", null)]
    [InlineData("var s = new Slot<Slot<int>>(new Slot<int>(1)); s.Put(Replace(ref s)); return s.Count;", null)]
    [InlineData("var s = new Slot<int>(1); s.Put(New(ref s)); return s.Count;", "SS202")]

    // Reading a value copies it; an object stays lent.
    [InlineData("var s = new Slot<int>(1); int x = s.Look(); s.Clear(); return x;", null)]
    [InlineData("var s = new Slot<int>(1); int x = s.Look(); Drop(s); return x;", null)]
    [InlineData("var s = new Slot<Item>(new Item(1)); var x = s.Look(); s.Clear(); return x == null ? 0 : 1;", "SS202")]
    [InlineData("var s = new Slot<Item>(new Item(1)); var x = s.Look(); int v = x!.Value; s.Clear(); return v;", null)]
    [InlineData("var s = new Slot<Item>(new Item(1)); Drop(s.Look()); return 0;", "SS210")]
    [InlineData("var s = new Slot<Item>(new Item(1)); Drop(s.Take()); return 0;", null)]
    [InlineData("var s = new Slot<Item>(new Item(1)); var a = s.Look(); var b = s.Look(); return a!.Value + b!.Value;", null)]
    [InlineData("var s = new Slot<Item>(new Item(1)); var a = s.Look(); var b = s.Look(); a!.Value = 2; return b!.Value;", "SS202")]

    // The same, through the collections of the library, as before.
    [InlineData("var l = new List<int> { 1 }; int x = l[0]; l.Clear(); return x;", null)]
    [InlineData("var l = new List<int> { 1 }; l.Add(l[0] + ClearList(ref l)); return l.Count;", null)]
    public void Effects_and_lending_depend_on_what_the_type_arguments_are(string body, string? code)
    {
        const string Members = """
            static int ClearInt(ref Slot<int> s) { s.Clear(); return 5; }
            static int New(ref Slot<int> s) { s = new Slot<int>(2); return 5; }
            static Slot<int> Replace(ref Slot<Slot<int>> s) { return new Slot<int>(s.Count); }
            static int ClearList(ref List<int> l) { l.Clear(); return 1; }
            """;

        Assert.Equal(code is null ? [] : [code], Errors(Compile(body, Members)).Select(e => e.Code));
    }

    [Theory]
    [InlineData("Cell<Item?> b = new Cell<Item>(new Item(1)); return 0;")]
    [InlineData("Cell<Item> b = new Cell<Item?>(null); return 0;")]
    [InlineData("Cell<Cell<Item?>> b = new Cell<Cell<Item>>(new Cell<Item>(new Item(1))); return 0;")]
    [InlineData("var a = new Cell<Item>(new Item(1)); Drop<Cell<Item?>>(a); return 0;")]
    [InlineData("var a = new Cell<Item>(new Item(1)); ref Cell<Item?> r = ref a; r.Value = null; return 0;")]
    [InlineData("var a = new Cell<Item>?[1]; a[0] = new Cell<Item?>(null); return 0;")]
    [InlineData("Cell<Item?>?[] a = new Cell<Item>?[1]; return 0;")]
    [InlineData("foreach (Cell<Item?>? c in new Cell<Item>?[1]) { } return 0;")]

    // A variable that moves on: one with a lent object, and a reference.
    [InlineData("var l = new Link<Item>(); Link<Item>? c = l.Self(); if (c != null) { c = c.Maybe; } return 0;")]
    [InlineData("Link<Item>? l = new Link<Item>(); ref Link<Item>? r = ref l; if (r != null) { r = ref r.Maybe; } return 0;")]
    public void The_question_mark_of_a_type_argument_cannot_change(string body) =>
        Assert.Contains(Errors(Compile(body, types: Links)), e => e.Code == DiagnosticCodes.MayBeNull);

    /// <summary>The instances with which code is checked do not use up the limit of the program.</summary>
    [Theory]
    [InlineData(1_100, 0)]
    [InlineData(1_010, 990)]
    public void The_placeholders_do_not_count_for_the_limit(int definitions, int used)
    {
        string members = string.Join('\n', Enumerable.Range(0, definitions).Select(i => $"static void F{i}<T>(T x) {{ }}"));
        string types = string.Join('\n', Enumerable.Range(0, definitions).Select(i => $"sealed class C{i}<T> {{ public T? Value; }}"));
        string body = string.Join(' ', Enumerable.Range(0, used).Select(i => $"F{i}(1);")) + " return 0;";

        Assert.Empty(Errors(Compile(body, members, types)));
    }

    /// <summary>The same mistake can have another code in an instance, which is no news and no bug of the compiler.</summary>
    [Fact]
    public void An_invalid_method_is_not_reported_again_for_its_instances()
    {
        var errors = Errors(Compile("Item? n = null; F<Item?>(in n); int i = 1; F(in i); return 0;", "static void F<T>(in T x) { var y = x; }"));

        Assert.Equal(["SS210"], errors.Select(e => e.Code));
    }

    /// <summary>Only the placeholder of a method that nothing uses needs the version that lends exclusively.</summary>
    [Fact]
    public void A_version_that_only_generic_code_uses_is_checked_as_generic_code()
    {
        const string Types = """
            sealed class Two<T> { Item _x = new Item(1); T _v; public Two(T v) { _v = v; } Item P() => _x;
            public Item Get() { var a = P(); var b = P(); if (a.Value > b.Value) { return a; } return b; } }
            """;

        var error = Assert.Single(Errors(Compile("return 0;", "static void F<T>(Two<T> t) { t.Get().Value = 3; }", Types)));
        Assert.Equal("SS202", error.Code);
        Assert.DoesNotContain("bug of SafeSharp", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Messages_name_the_type_parameter_and_not_the_placeholder()
    {
        var error = Assert.Single(Errors(Compile("return 0;", "static void F<T>(Cell<T> c) { Cell<T?> d = c; }")));

        Assert.Contains("'Cell<T>'", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("any type", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// No program is known that is only invalid in an instance, so this makes one up. The program must be rejected all the
    /// same.
    /// </summary>
    [Fact]
    public void An_error_of_an_instance_alone_still_rejects_the_program()
    {
        var tree = CSharpProgram.Parse(SourceText.From("static class Program { static void F<T>(T x) { } static void Main() { F(1); } }"), "p.cs");
        var compilation = CSharpProgram.Create(tree);
        var sink = new DiagnosticSink("p.cs");
        var valid = SubsetValidation.Run(compilation, tree, sink)!;
        var symbols = new ProgramSymbols(compilation, valid.Types, valid.Bodies);
        var definition = valid.Bodies.Single(b => b.Symbol.Name == "F").Symbol;
        var id = symbols.GetMethod(definition.Construct(compilation.GetSpecialType(SpecialType.System_Int32)));
        MirMethod[] methods = [.. symbols.Methods.Select(m => MethodLowerer.Lower(m.Method, symbols, sink, m.LendsExclusively))];
        var instances = new InstanceDiagnostics(compilation.GetSemanticModel(tree), sink);
        instances.AddRange([new CompilerDiagnostic("SS200", DiagnosticSeverity.Error, "made up", null) { Method = id }]);

        instances.Report(symbols, methods);

        Assert.True(sink.HasErrors);
        Assert.Contains("only in the instance 'Program.F<int>(i32)', which is a bug of SafeSharp", Assert.Single(sink.Diagnostics).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Endless_instances_are_too_complex() =>
        Assert.Contains(
            Errors(Compile("F(1); return 0;", "static void F<T>(T x) { F(new Cell<T>(x)); }")),
            e => e.Code == DiagnosticCodes.ProgramTooComplex);
}
