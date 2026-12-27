using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>What messages advise must be possible in C# and must help, and what they claim must be true.</summary>
public class DiagnosticTextTests
{
    private const string List = """
        sealed class Node { public int V; public Node? Next; public Node? Back { get; set; } }
        struct Ends { public Node? First; }
        sealed class L {
        private Node? _head; private Ends _ends; public Node? Head { get; set; } public Ends Both { get; set; }
        static int Eat(Node? n) => 0;
        public int F() { BODY }
        }
        static class Program { static int Main() => new L().F(); }
        """;

    private const string Moved = "is moved here, so it must be assigned again before the method returns, on every path";

    private const string Instead = Moved + "; to only read the object, let the variable refer to it: ";

    [Theory]
    [InlineData("int s = 0; var n = _head; while (n != null) { s += n.V; n = n.Next; } return s;",
        $"'this._head' {Instead}'ref readonly Node? n = ref _head;', and later 'n = ref n.Next;'")]
    [InlineData("var n = this._head; return n == null ? 0 : n.V;", $"'this._head' {Instead}'ref readonly Node? n = ref this._head;'")]
    [InlineData("var n = _head!.Next; return n == null ? 0 : n.V;", $"'this._head.Next' {Instead}'ref readonly Node? n = ref _head!.Next;'")]
    [InlineData("var n = Head!.Next; return n == null ? 0 : n.V;", $"'this.Head.Next' {Instead}'ref readonly Node? n = ref Head!.Next;'")]
    [InlineData("var n = _ends.First; return n == null ? 0 : n.V;", $"'this._ends.First' {Instead}'ref readonly Node? n = ref _ends.First;'")]
    // C# has no reference to a property, and one that walks can only move on to a part of what it refers to.
    [InlineData("var n = Head; return n == null ? 0 : n.V;", $"'this.Head' {Moved}")]
    [InlineData("var n = _head; while (n != null) { n = n.Back; } return 0;", $"'this._head' {Moved}")]
    [InlineData("var n = _head; n = new Node(); return n.V;", $"'this._head' {Moved}")]
    [InlineData("return Eat(_head);", $"'this._head' {Moved}")]
    public void Suggests_a_reference_for_a_field_that_is_only_read(string body, string expected) =>
        Assert.Equal([$"SS210 {expected}"], Errors(List.Replace("BODY", body, StringComparison.Ordinal)));

    [Theory]
    [InlineData("int s = 0; ref readonly Node? n = ref _head; while (n != null) { s += n.V; n = ref n.Next; } return s;")]
    [InlineData("ref readonly Node? n = ref this._head; return n == null ? 0 : n.V;")]
    [InlineData("ref readonly Node? n = ref _head!.Next; return n == null ? 0 : n.V;")]
    [InlineData("ref readonly Node? n = ref Head!.Next; return n == null ? 0 : n.V;")]
    [InlineData("ref readonly Node? n = ref _ends.First; return n == null ? 0 : n.V;")]
    public void The_suggested_reference_is_accepted(string body) =>
        Assert.Empty(Errors(List.Replace("BODY", body, StringComparison.Ordinal)));

    [Theory]
    [InlineData("Field", "borrow it, or declare the place as nullable")]
    [InlineData("Get", "or make it a field, which can be borrowed")]
    [InlineData("Set", "make it a field, which can be borrowed, or declare the property as nullable")]
    public void Suggests_no_reference_to_a_property(string member, string advice) => Assert.Equal(
        [$"SS210 'o.{member}' cannot be moved, because the place that owns the object would be left without one; use it in place without a variable, {advice}"],
        Errors($$"""
            sealed class Part { public int V = 1; }
            sealed class O { public Part Field = new Part(); public Part Get { get; } = new Part(); public Part Set { get; set; } = new Part(); }
            static class Program { static int F(in O o) { var x = o.{{member}}; return x.V; } static int Main() { var o = new O(); return F(in o); } }
            """));

    [Theory]
    [InlineData("static int F<T>(in T x) where T : IPriced => x.Price();", "'x' cannot be changed here", "'x'")]
    [InlineData("static int F<T>(in T[] x) where T : unmanaged, IPriced => x[0].Price();", "'x[0]' cannot be changed here", "'x'")]
    [InlineData("static int F<T>(in List<T> x) where T : IPriced { int s = 0; foreach (var i in x) { s += i.Price(); } return s; }", "'x' cannot be changed through the variable of the loop here", "'x'")]
    public void Suggests_Pure_for_a_method_of_an_interface(string method, string what, string reference)
    {
        string source = $$"""
            using System.Collections.Generic;
            using System.Diagnostics.Contracts;
            interface IPriced { PURE int Price(); }
            static class Program { {{method}} static int Main() => 0; }
            """;

        Assert.Equal(
            [$"SS209 {what}, because {reference} is a shared reference, and 'IPriced.Price' can change its object; if it does not, declare it in the interface with '[Pure]' of System.Diagnostics.Contracts, otherwise use 'ref' instead of 'in' or 'ref readonly'"],
            Errors(source.Replace("PURE", "", StringComparison.Ordinal)));
        Assert.Empty(Errors(source.Replace("PURE", "[Pure]", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("Inner? x = null;", "type 'Inner?', because the class 'Inner' is not supported in the form in which it is declared; see the error there", "nested types")]
    [InlineData("Open? x = null;", "type 'Open?', because the class 'Open' is not supported in the form in which it is declared; see the error there", "a class that is neither static nor sealed; write 'sealed class'")]
    [InlineData("Inner[]? x = null;", "type 'Inner[]?', because 'Program.Inner' is not supported as the type of its elements", "nested types")]
    [InlineData("int[,]? x = null;", "type 'int[,]?'; an array can only have one dimension", "nested types")]
    [InlineData("System.Random? x = null;", "type 'System.Random?', because the class 'Random' is not one of the .NET library that SafeSharp supports", "nested types")]
    [InlineData("int? x = null;", "type 'int?'; only a class, a string, an array or a type parameter without a constraint can be nullable", "nested types")]
    public void Says_why_a_type_cannot_be_nullable(string body, string expected, string declaration)
    {
        string[] errors = Errors($$"""
            class Open { }
            static class Program { sealed class Inner { } static int Main() { {{body}} return 0; } }
            """);

        Assert.Contains($"SS100 not supported: {expected}", errors);
        Assert.Contains($"SS100 not supported: {declaration}", errors);
    }

    private const string OfEnum = " for the enum 'E'; enums can be compared and combined with '&', '|' and '^', but not added to or subtracted from, so cast to the number and back: '(E)((byte)value + 1)'";

    [Theory]
    [InlineData("e++;", "increment or decrement in this form")]
    [InlineData("--e;", "increment or decrement in this form")]
    [InlineData("e += 1;", "compound assignment 'Add' in this form")]
    [InlineData("e -= 1;", "compound assignment 'Subtract' in this form")]
    [InlineData("e = e + 1;", "binary operator 'Add' in this form")]
    [InlineData("e = 1 + e;", "binary operator 'Add' in this form")]
    [InlineData("int d = e - E.A;", "binary operator 'Subtract' in this form")]
    public void Says_what_to_do_instead_of_adding_to_an_enum(string body, string expected) =>
        Assert.Equal([$"SS100 not supported: {expected}{OfEnum}"], Errors(Main(body)));

    [Theory]
    [InlineData("e |= E.B; e = e & E.B; bool b = e < E.B; e = (E)((byte)e + 1);")]
    public void The_operations_named_for_enums_are_accepted(string body) => Assert.Empty(Errors(Main(body)));

    private const string Raw = "a raw string literal; write \"...\" with escape sequences, or @\"...\"";

    private const string RawParts = "a raw interpolated string; write $\"...\" with escape sequences, or $@\"...\"";

    private const string Delegates = "; there are no delegates, so write a method or a loop";

    [Theory]
    [InlineData("string s = \"\"\"a \"b\" c\"\"\";", Raw)]
    [InlineData("string s = \"\"\"\n  a\n  \"\"\";", Raw)]
    [InlineData("string s = $\"\"\"a{1}\"\"\";", RawParts, RawParts)]
    [InlineData("string s = $$\"\"\"\n  a{{1}}\n  \"\"\";", RawParts, RawParts)]
    [InlineData("string s = nameof(Main);", "'nameof'; write the name as a string")]
    [InlineData("int v = new Dictionary<int, int>().GetValueOrDefault(1);", "the extension method 'GetValueOrDefault'; use 'TryGetValue'")]
    [InlineData("int v = new List<int>().Count(x => x > 1);", "the LINQ method 'Count'; write a loop")]
    [InlineData("var v = new List<int>().Where(x => x > 1).ToList();", "the LINQ method 'ToList'; write a loop")]
    [InlineData("var v = from x in new List<int>() where x > 1 select x;", "a LINQ query; write a loop")]
    [InlineData("Func<int, int> f = x => x;", "a lambda expression" + Delegates)]
    [InlineData("Func<int> f = () => 1;", "a lambda expression" + Delegates)]
    [InlineData("Func<int> f = delegate { return 1; };", "an anonymous method" + Delegates)]
    public void Names_what_is_not_supported(string body, params string[] expected) =>
        Assert.Equal(expected.Select(e => $"SS100 not supported: {e}"), Errors(Main(body)));

    [Fact]
    public void Names_LINQ_for_a_method_that_is_called_on_its_class() => Assert.Equal(
        ["SS206 'System.Linq.Enumerable.Range(int, int)' is not one of the members of the .NET library that SafeSharp supports; LINQ is not supported, so write a loop"],
        Errors(Main("var v = Enumerable.Range(1, 2);")));

    /// <summary>What uses the type parameter would only repeat the error. Everything else is still checked.</summary>
    [Fact]
    public void Reports_an_unsupported_constraint_once() => Assert.Equal(
        [
            "SS100 not supported: type parameter 'K' with a constraint other than 'unmanaged' and interfaces of the program",
            "SS100 not supported: type parameter 'T' with a constraint other than 'unmanaged' and interfaces of the program",
            "SS100 not supported: an argument for an 'in' parameter without 'in'",
        ],
        Errors("""
            using System.Collections.Generic;
            sealed class Cache<K, V> where K : notnull
            {
                private readonly List<K> _keys = new();
                private readonly List<V> _values = new();
                public void Add(K key, V value) { _keys.Add(key); _values.Add(value); }
                public K Get(int i) => _keys[i];
            }
            static class Program
            {
                static T Same<T>(T x) where T : notnull { T y = x; return y; }
                static int Look(in int x) => x;
                static int Main() { var c = new Cache<string, int>(); c.Add("a", 1); return Same(1) + Look(1); }
            }
            """));

    private static string Main(string body) => $$"""
        using System;
        using System.Collections.Generic;
        using System.Linq;
        enum E : byte { A, B }
        static class Program { static int Main() { var e = E.A; {{body}} return 0; } }
        """;

    private static string[] Errors(string source) =>
        [.. RoslynFrontend.Compile("p.cs", source).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => $"{d.Code} {d.Message}")];
}
