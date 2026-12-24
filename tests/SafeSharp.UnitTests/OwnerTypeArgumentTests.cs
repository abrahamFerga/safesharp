using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Type parameters without a constraint, which can stand for objects, see ADR-0021.</summary>
public class OwnerTypeArgumentTests
{
    private const string Prelude = """
        sealed class Item { public int Value; public Item(int value) { Value = value; } }
        sealed class Box<T> {
            private T _value; private T? _spare;
            public Box(T value) { _value = value; }
            public T Value => _value;
            public T? Spare => _spare;
            public void Set(T value) { _value = value; }
            public void Store(T? value) { _spare = value; }
            public T? Take() { var taken = _spare; _spare = default; return taken; }
            public bool IsEmpty => _spare == null;
        }
        sealed class Shelf<T> {
            private T?[] _slots;
            public Shelf(int size) { _slots = new T?[size]; }
            public T? this[int i] => _slots[i];
            public void Put(int i, T? value) { _slots[i] = value; }
            public T? Take(int i) => Move(ref _slots[i]);
            private static T? Move(ref T? slot) { T? taken = slot; slot = default; return taken; }
            public int Free() { int n = 0; foreach (var s in _slots) { if (s is null) { n++; } } return n; }
        }
        static class Program {
        static T Same<T>(T x) => x;
        static T? Maybe<T>(T x, bool keep) { if (keep) { return x; } return default; }
        static bool IsNull<T>(T x) => x == null;
        static int Main() { return F(new Item(1), 1); }
        static int F(Item a, int i) {

        """;

    private static readonly int FirstLine = Prelude.Split('\n').Length;

    private static FrontendResult Compile(string body, string members = "", string types = "") =>
        RoslynFrontend.Compile("p.cs", $"{Prelude}{body}\n}}\n{members}\n}}\n{types}");

    private static CompilerDiagnostic[] Errors(FrontendResult result) =>
        [.. result.Diagnostics.Where(d => d.Severity == IR.DiagnosticSeverity.Error)];

    [Theory]

    // Objects, objects or null, and values.
    [InlineData("var b = new Box<Item>(a); return b.Value.Value;")]
    [InlineData("var b = new Box<Item?>(null); return b.Value == null ? 1 : 0;")]
    [InlineData("var b = new Box<int>(3); b.Set(b.Value + 1); int x = b.Value; b.Set(9); return x;")]
    [InlineData("var b = new Box<Item>(a); b.Value.Value++; b.Store(new Item(4)); var t = b.Take(); return t == null ? 0 : t.Value;")]
    [InlineData("var b = new Box<Box<Item?>>(new Box<Item?>(a)); var v = b.Value.Value; return v == null ? 0 : v.Value;")]
    [InlineData("var s = new Shelf<Item>(2); s.Put(1, a); s[1]!.Value = 7; var t = s.Take(1); return t == null ? s.Free() : t.Value;")]
    [InlineData("var s = new Shelf<Item?>(2); s.Put(1, null); return s.Free();")]
    [InlineData("var s = new Shelf<long>(2); s.Put(1, 5); long x = s[1]; s.Put(1, 6); return (int)(x + s.Take(1)) + s.Free();")]

    // Generic methods with given and inferred type arguments.
    [InlineData("var b = Same(a); return b.Value;")]
    [InlineData("return Same(Same(5)) + (int)Same(6L);")]
    [InlineData("var m = Maybe(a, i > 0); return m == null ? 0 : m.Value;")]
    [InlineData("return Maybe(3, true) + Maybe(4, false);")]
    [InlineData("return IsNull(a) || IsNull<Item?>(null) && IsNull(3) ? 1 : 0;")]
    [InlineData("Item? m = a; if (m != null) { var b = Same(m); return b.Value; } return 0;")]
    [InlineData("return Same<Item?>(a) == null ? 1 : 0;")]

    // What generic code can do with a value of T.
    [InlineData("return Pick(a, new Item(2), true).Value + Pick(1, 2, false);", "static T Pick<T>(T x, T y, bool first) => first ? x : y;")]
    [InlineData("Item? p = a; Item? q = new Item(2); Swap(ref p, ref q); return p == null ? 0 : p.Value;", "static void Swap<T>(ref T? x, ref T? y) { T? t = x; x = y; y = t; }")]
    [InlineData("return Count(in a) + Count(in i);", "static int Count<T>(in T x) => x == null ? 0 : 1;")]
    [InlineData("var b = Wrap(a); return b.Value.Value;", "static Box<T> Wrap<T>(T x) => new Box<T>(x);")]
    [InlineData("return Two(a, 3) + Two(4, new Item(1));", "static int Two<T, U>(T x, U y) { T p = x; U q = y; return p == null || q == null ? 0 : 1; }")]
    [InlineData("return Mix(a, 3L) + Mix(4, 5);", "static int Mix<T, U>(T x, U y) where U : unmanaged { U p = y; U q = y; return x == null ? 0 : 1; }")]
    [InlineData("T1(a); return 0;", "static void T1<T>(T x) { T? y = x; if (y != null) { T z = y; T1b(z); } } static void T1b<T>(T x) { }")]
    [InlineData("var x = new T2(); return x.Id(a).Value + x.Id(3);", "", "struct T2 { public T Id<T>(T x) => x; }")]
    [InlineData("return Only<int>.Two(3) + Only<Item>.Two(a) + Only<Item?>.Two(null);", "} static class Only<T> { public static int Two(T x) => x == null ? 0 : 2;")]
    [InlineData("return new Tree<int>(1).Count() + new Tree<Item>(a).Count();", "", "sealed class Tree<T> { private T _value; public Tree<T>? Left; public Tree<T>? Right; public Tree(T value) { _value = value; } public T Value => _value; public int Count() => 1 + (Left == null ? 0 : Left.Count()) + (Right == null ? 0 : Right.Count()); }")]
    public void Accepts(string body, string members = "", string types = "")
    {
        Assert.Empty(Errors(Compile(body, members, types)));
    }

    [Theory]

    // Values of T move, whatever the program uses.
    [InlineData("SS200", "static int G<T>(T x) { T y = x; return x == null ? 1 : 0; }", "where T : unmanaged")]
    [InlineData("SS200", "static T G<T>(T x) { Same(x); return x; }", "where T : unmanaged")]
    [InlineData("SS204", "static T G<T>(T x, bool b) { if (b) { Same(x); } return x; }", "where T : unmanaged")]
    [InlineData("SS200", "static void G<T>(T? x) { T? y = x; T? z = x; }", "where T : unmanaged")]
    [InlineData("SS200", "static int G<T, U>(T x, U y) where U : unmanaged { U a = y; U b = y; T c = x; T d = x; return 0; }", "'T'")]

    // Both branches of a comparison with null are checked, although T itself cannot be null here.
    [InlineData("SS200", "static void G<T>(T x) { if (x == null) { Same(x); Same(x); } }", "no longer owns")]
    [InlineData("SS200", "static void G<T>(T x) { if (x is not null) { Same(x); Same(x); } }", "no longer owns")]

    // Places behind references.
    [InlineData("SS210", "static T G<T>(ref T x) => Same(x);", "cannot be moved")]
    [InlineData("SS210", "static void G<T>(in T x) { T y = x; }", "cannot be moved")]
    [InlineData("SS210", "static void G<T>(ref T? x) { var y = x; }", "must be assigned again")]
    [InlineData("SS209", "static void G<T>(in Box<T> b, T y) { b.Set(y); }", "'b'")]

    // null and default.
    [InlineData("SS212", "static T G<T>() => default!;", "the default value of 'T' can be null, which only 'T?' includes")]
    [InlineData("SS212", "static void G<T>() { T x = default!; }", "the default value of 'T'")]
    [InlineData("SS212", "static T G<T>(T? x) => x!;", "compare it with null before")]
    [InlineData("SS212", "static void G<T>(int n) { var x = new T[n]; }", "'T?[]'")]
    [InlineData("SS212", "static void G<T>(T[] x) { }", "'T?[]'")]
    [InlineData("SS212", "static void G<T>(T x) { var y = new[] { x }; }", "'T?[]'")]
    public void Rejects_generic_code(string code, string members, string message)
    {
        var error = Errors(Compile("return a.Value;", members))[0];

        Assert.Equal(code, error.Code);
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("only found in", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("static void G<T>(T x) { T y = x; T z = x; }", "G(1);")]
    [InlineData("static void G<T>(T x) { T y = x; T z = x; }", "G(1); G(2L); G(a);")]
    [InlineData("static void G<T>(T x) { T y = x; T z = x; }", "G<Item?>(null); G(a);")]
    [InlineData("static T G<T>(T? x) => x!;", "G<Item?>(null); G<Item>(null); G(3);")]
    [InlineData("static void G<T>(in T x) { var y = x; }", "Item? n = null; G<Item?>(in n); G(in i);")] // Another code for Item?.
    public void Reports_an_error_in_generic_code_once(string member, string use)
    {
        var unused = Assert.Single(Errors(Compile("return a.Value;", member)));
        var used = Assert.Single(Errors(Compile($"{use} return 0;", member)));

        Assert.Equal(unused with { Span = null }, used with { Span = null });
        Assert.Equal(unused.Span, used.Span);
    }

    /// <summary>
    /// What an argument replaces is not what the statement has loaded, unless a type parameter stands for the right type. So
    /// the generic code is rejected, whatever it is used with.
    /// </summary>
    [Theory]
    [InlineData("", "Box<T>", "new Box<T>(v)", "Box<int>", "new Box<int>(1)", "_held.Set(Drop() == 4 ? v : w);")]
    [InlineData("", "Shelf<T>", "new Shelf<T>(2)", "Box<Shelf<char>>", "new Box<Shelf<char>>(new Shelf<char>(2))", "_held.Put(Drop(), v);")]
    [InlineData("", "T?[]", "new T?[9]", "int[]", "new int[9]", "_held[Drop()] = v;")]
    [InlineData("", "int[]", "new int[9]", "T?[]", "new T?[9]", "_held[Drop()] = 1;")]
    [InlineData("", "Box<int>", "new Box<int>(1)", "Box<T>", "new Box<T>(v)", "_held.Set(Drop());")]
    [InlineData("where T : unmanaged", "Box<char>", "new Box<char>('a')", "Box<T>", "new Box<T>(v)", "_held.Set(Drop() == 4 ? 'b' : 'c');")]
    [InlineData("where T : unmanaged", "Box<T>", "new Box<T>(v)", "Box<Box<char>>", "new Box<Box<char>>(new Box<char>('a'))", "_held.Set(Drop() == 4 ? v : w);")]
    public void Generic_code_is_rejected_for_what_a_type_parameter_can_stand_for(string constraint, string held, string newHeld, string dropped, string newDropped, string use)
    {
        string types = HolderOf(constraint, held, newHeld, dropped, newDropped, use);

        var unused = Errors(Compile("return 0;", types: types));
        var used = Errors(Compile(UsesOfHolder, types: types));

        Assert.Equal(DiagnosticCodes.ConflictingBorrow, Assert.Single(unused).Code);
        Assert.Equal(unused[0] with { Span = null }, Assert.Single(used) with { Span = null });
    }

    [Theory]
    [InlineData("", "Box<T>", "new Box<T>(v)", "Shelf<int>", "new Shelf<int>(9)", "_held.Set(Drop() == 4 ? v : w);")]
    [InlineData("", "Shelf<T>", "new Shelf<T>(2)", "Box<int>", "new Box<int>(9)", "_held.Put(Drop() - 3, v);")]
    [InlineData("where T : unmanaged", "Box<char>", "new Box<char>('a')", "Box<long>", "new Box<long>(1)", "_held.Set(Drop() == 4 ? 'b' : 'c');")]
    [InlineData("where T : unmanaged", "Box<Item>", "new Box<Item>(new Item(1))", "Box<T>", "new Box<T>(v)", "_held.Set(new Item(Drop()));")]
    public void Generic_code_is_accepted_if_the_types_always_differ(string constraint, string held, string newHeld, string dropped, string newDropped, string use) =>
        Assert.Empty(Errors(Compile(UsesOfHolder, types: HolderOf(constraint, held, newHeld, dropped, newDropped, use))));

    private const string UsesOfHolder = "var c = new C<int>(1); c.F(2, 3); var d = new C<char>('a'); d.F('b', 'c'); return 0;";

    private static string HolderOf(string constraint, string held, string newHeld, string dropped, string newDropped, string use) => $$"""
        sealed class C<T> {{constraint}} { private {{held}} _held; private {{dropped}}? _dropped;
        public C(T v) { _held = {{newHeld}}; _dropped = null; } public void Fill(T v) { _dropped = {{newDropped}}; }
        private int Drop() { _dropped = null; return 4; }
        public void F(T v, T w) { {{use}} } }
        """;

    /// <summary>The program can use the type parameter with any value. Types that the source names are only themselves.</summary>
    [Theory]
    [InlineData("T", "Pair<int>", true)]
    [InlineData("T", "Color", true)]
    [InlineData("T", "System.Collections.Generic.KeyValuePair<int, bool>", true)]
    [InlineData("Pair<T>", "Pair<char>", true)]
    [InlineData("Pair<T>", "Pair<Pair<char>>", true)]
    [InlineData("Pair<T>", "Color", false)]
    [InlineData("Pair<T>", "System.Collections.Generic.KeyValuePair<int, bool>", false)]
    [InlineData("char", "Color", false)]
    [InlineData("int", "char", false)]
    [InlineData("Pair<int>", "Pair<char>", false)]
    [InlineData("Pair<T>", "Pair<int>", true)]
    public void A_value_parameter_can_stand_for_every_value(string first, string second, bool canBeSame)
    {
        foreach (var (held, dropped) in new[] { (first, second), (second, first) })
        {
            var errors = Errors(Compile("return 0;", types: $$"""
                struct Pair<T> where T : unmanaged { public T A; public T B; }
                enum Color { Red }
                sealed class C<T> where T : unmanaged { private Box<{{held}}> _held; private Box<{{dropped}}>? _dropped;
                public C({{held}} v, {{dropped}} w) { _held = new Box<{{held}}>(v); _dropped = new Box<{{dropped}}>(w); }
                private int Drop() { _dropped = null; return 4; }
                public void F({{held}} v, {{held}} w) { _held.Set(Drop() == 4 ? v : w); } }
                """));

            Assert.Equal(canBeSame ? [DiagnosticCodes.ConflictingBorrow] : [], errors.Select(e => e.Code));
        }
    }

    /// <summary>The code is not checked on its own then, and the message must not say that only one instance has the error.</summary>
    [Theory]
    [InlineData("static void Grow<T>(T x, int n) { if (n > 0) { Grow(new Box<T>(x), n - 1); } }")]
    [InlineData("static void Grow<T>(T x, int n) where T : unmanaged { if (n > 0) { Two<T> y = default; Grow(y, n - 1); } }")]
    public void Too_many_or_too_large_instances_do_not_change_what_another_error_says(string grow)
    {
        var errors = Errors(Compile(
            "Bad(a); Grow(1, 2); return 0;",
            $"{grow} static T Bad<T>(T x) => default;",
            "struct Two<T> where T : unmanaged { public T A; public T B; }"));

        Assert.Contains(errors, e => e.Code == DiagnosticCodes.ProgramTooComplex);
        Assert.Contains(errors, e => e.Code == DiagnosticCodes.MayBeNull);
        Assert.All(errors, e => Assert.DoesNotContain("only found in", e.Message, StringComparison.Ordinal));
    }

    /// <summary>Not where it is used, which would hide the reason.</summary>
    [Theory]
    [InlineData("struct P<T> { public int A; public static P<T> Make() { P<T> p = default; return p; } }", "type parameter 'T' of a struct without exactly the constraint 'unmanaged'")]
    [InlineData("sealed class P<T> where T : notnull { public static P<T> Make() => new P<T>(); }", "type parameter 'T' with a constraint other than 'unmanaged'")]
    [InlineData("static class P { static Box<Box<T>>? Make<T>(T x) where T : notnull => null; }", "type parameter 'T' with a constraint other than 'unmanaged'")]
    [InlineData("static class P { static int Make<T>(T x) where T : notnull => new System.Collections.Generic.List<T>().Count; }", "type parameter 'T' with a constraint other than 'unmanaged'")]
    public void A_type_parameter_is_rejected_where_it_is_declared(string type, string message)
    {
        var errors = Errors(Compile("return 0;", types: type));

        Assert.Contains(errors, e => e.Message == $"not supported: {message}");
        Assert.DoesNotContain(errors, e => e.Message.Contains("type argument", StringComparison.Ordinal));
    }

    [Theory]

    // C# only warns when the '?' of a type argument changes.
    [InlineData("Box<Item?> b = new Box<Item>(a); return 0;")]
    [InlineData("Box<Item> b = new Box<Item?>(null); return 0;")]
    [InlineData("var b = new Box<Item>(a); Box<Item?> c; c = b; return 0;")]
    [InlineData("var b = new Box<Item?>(a); return G(b);", "static int G(Box<Item> b) => b.Value.Value;")]
    [InlineData("var b = new Box<Item>(a); return G(ref b);", "static int G(ref Box<Item?> b) { b.Set(null); return 0; }")]
    [InlineData("var b = new Box<Item?>(a); return G(in b);", "static int G(in Box<Item> b) => b.Value.Value;")]
    [InlineData("var b = new Box<Item>(a); ref Box<Item?> r = ref b; r.Set(null); return 0;")]
    [InlineData("return G(a).Value == null ? 1 : 0;", "static Box<Item?> G(Item a) => new Box<Item>(a);")]
    [InlineData("var b = i > 0 ? new Box<Item>(a) : new Box<Item?>(null); return 0;")]
    [InlineData("var b = new Box<Box<Item>>(new Box<Item?>(null)); return 0;")]
    [InlineData("var b = new Box<Item>?[1]; Box<Item?>?[] c = b; return 0;")]
    [InlineData("var b = new Box<Item>?[1]; foreach (Box<Item?>? c in b) { } return 0;")]
    [InlineData("return 0;", "static void G<T>(Box<T> x) { Box<T?> y = x; }")]
    [InlineData("return 0;", "static ref Box<Item?> G(ref Box<Item> x) => ref x;")]
    public void Rejects_a_type_argument_that_changes_whether_it_can_be_null(string body, string members = "")
    {
        var error = Assert.Single(Errors(Compile(body, members)));

        Assert.Equal(DiagnosticCodes.MayBeNull, error.Code);
        Assert.Contains("the '?' of a type argument cannot change", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Item? m = null; var b = Same<Item>(m!); return b.Value;")]
    [InlineData("Item? m = i > 1 ? a : null; if (i > 1) { var b = Same(m!); return b.Value; } return 0;")]
    public void Needs_a_proof_for_an_argument_that_the_official_compiler_takes_for_an_object(string body)
    {
        var error = Assert.Single(Errors(Compile(body)));

        Assert.Equal((DiagnosticCodes.MayBeNull, FirstLine), (error.Code, error.Span!.StartLine));
    }

    [Theory]
    [InlineData("return new Box<string>(\"a\").Value == \"a\" ? 1 : 0;", "", "type argument 'string'")]
    [InlineData("return Same(\"a\") == \"a\" ? 1 : 0;", "", "type argument 'string'")]
    [InlineData("return Same(new Box<Box<string>?>(null)).IsEmpty ? 1 : 0;", "", "type argument 'string'")]
    [InlineData("return Tree<string>.Two();", "} sealed class Tree<T> { public static int Two() { T? x = default; return 2; }", "type argument 'string'")]
    [InlineData("return Only<string>.Two();", "} static class Only<T> { public static int Two() { T? x = default; return 2; }", "type argument 'string'")]
    [InlineData("var b = new Box<object[]>(new object[1]); return 0;", "", "type 'object'")]
    [InlineData("var b = new Box<int[,]>(new int[1, 1]); return 0;", "", "type argument 'int[*,*]'")]
    [InlineData("var b = new Box<System.Collections.Generic.List<string>?>(null); return 0;", "", "List<string>")]
    [InlineData("return 0;", "static void G<T>(T x) { x.ToString(); }", "'object.ToString()' is not one of the members")]
    [InlineData("return 0;", "static bool G<T>(T x, T y) => Equals(x, y);", "object.Equals")]
    [InlineData("return 0;", "static bool G<T>(T x) => x is Item;", "'is' with a type for anything but a union")]
    [InlineData("return 0;", "static object? G<T>(T x) => x;", "type 'object'")]
    [InlineData("return 0;", "static void G<T>(out T x) { x = default!; }", "an 'out' parameter of type 'T'; an object needs a type with '?' there")]
    [InlineData("return 0;", "static void G<T>(T x) { var l = new System.Collections.Generic.HashSet<T>(); }", "HashSet<T>")]
    public void Rejects_what_is_not_in_the_subset(string body, string members, string message)
    {
        var errors = Errors(Compile(body, members));

        Assert.Contains(errors, e => e.Message.Contains(message, StringComparison.Ordinal));
        Assert.All(errors, e => Assert.Contains(e.Code, new[] { DiagnosticCodes.UnsupportedFeature, DiagnosticCodes.UnverifiedCall }));
    }

    /// <summary>
    /// The first message has a type parameter for values, for which the compiler has a type of its own. The program can have one
    /// with the same name.
    /// </summary>
    [Theory]
    [InlineData("static void G<T, U>(Two<T, U> x) where U : unmanaged { Two<T?, U> y = x; }", "'Two<T, unmanaged>'")]
    [InlineData("static void G<T>(Two<T, AnyValue> x) { Two<T?, AnyValue> y = x; }", "'Two<T, SafeSharp.Library.AnyValue>'")]
    [InlineData("static void G<T>(Two<T, Other.AnyValue> x) { Two<T?, Other.AnyValue> y = x; }", "'Two<T, Other.AnyValue>'")]
    public void A_message_names_types_as_the_program_does(string member, string expected)
    {
        var result = RoslynFrontend.Compile("p.cs", $$"""
            using SafeSharp.Library;
            static class Program { static int Main() => 0; {{member}} }
            sealed class Two<T, U> where U : unmanaged { }
            namespace SafeSharp.Library { enum AnyValue { A } }
            namespace Other { enum AnyValue { A } }
            """);

        Assert.Contains(expected, Assert.Single(Errors(result)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Tells_instances_apart_by_whether_their_type_arguments_can_be_null()
    {
        var result = Compile("""
            var x = new Box<Item>(a); var y = new Box<Item?>(null); Box<Item>? z = null;
            var p = new Box<Box<Item>>(x); var q = new Box<Box<Item?>>(y);
            Same<Item?>(null); Same(new Item(1)); Same(1);
            return z == null && p.IsEmpty && q.IsEmpty ? 1 : 0;
            """);

        Assert.Empty(Errors(result));
        var program = result.Program!.Program;
        Assert.Equal(
            ["Box<Box<Item>>", "Box<Box<Item?>>", "Box<Item>", "Box<Item?>"],
            program.Classes.Select(c => c.Name).Where(n => n.StartsWith("Box<", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        Assert.Equal(
            ["Program.Same<Item>(Own<Item>)", "Program.Same<Item?>(Own<Item>?)", "Program.Same<int>(i32)"],
            program.Methods.Select(m => m.Name).Where(n => n.StartsWith("Program.Same<", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_native_program_has_only_what_it_uses()
    {
        var result = Compile("return Same(1);", "static void Unused<T>(T x) { var b = new Box<Box<T>>(new Box<T>(x)); T y = b.Value.Take()!; }");

        // The method above has an error of its own: Take can return null.
        Assert.Equal(DiagnosticCodes.MayBeNull, Assert.Single(Errors(result)).Code);

        var valid = Compile("return Same(1);", "static void Unused<T>(T x) { var b = new Box<Box<T>>(new Box<T>(x)); b.Value.Store(default); }").Program!.Program;
        Assert.DoesNotContain(valid.Classes, c => c.TypeParameter is not null || c.Name.StartsWith("Box<", StringComparison.Ordinal));
        Assert.DoesNotContain(valid.Methods, m => m.Name.Contains("Unused", StringComparison.Ordinal) || m.Name.Contains("Box<", StringComparison.Ordinal));
    }

    [Fact]
    public void Checked_instances_do_not_count_as_instances()
    {
        // A use of itself with ever larger types only grows if something calls it.
        const string Growing = "static int Grow<T>(T x, int n) => n == 0 ? 0 : Grow(new Box<T>(x), n - 1);";
        Assert.Empty(Errors(Compile("return 0;", Growing)));
        Assert.Equal(DiagnosticCodes.ProgramTooComplex, Assert.Single(Errors(Compile("return Grow(a, 2);", Growing))).Code);
        Assert.Equal(DiagnosticCodes.ProgramTooComplex, Assert.Single(Errors(Compile("return Grow(1, 2);", Growing))).Code);
    }

    /// <summary>
    /// Every generic method is checked with type parameters of its own, so all of them together need many more types than the
    /// program uses.
    /// </summary>
    [Theory]
    [InlineData(1_100, 0)]
    [InlineData(1_010, 990)]
    public void Generic_code_that_is_only_checked_does_not_use_up_the_limit(int definitions, int used)
    {
        string members = string.Join('\n', Enumerable.Range(0, definitions).Select(i => $"static void F{i}<T>(T x) {{ C{i}<T>? c = null; Box<T>? b = null; }}"));
        string types = string.Join('\n', Enumerable.Range(0, definitions).Select(i => $"sealed class C{i}<T> {{ public T? Value; }}"));
        string body = string.Join(' ', Enumerable.Range(0, used / 3).Select(i => $"F{i}(1);")) + " return 0;";

        Assert.Empty(Errors(Compile(body, members, types)));
    }

    /// <summary>The position is that of the generic code, because the program does not need so many.</summary>
    [Theory]
    [InlineData("static void G<T>() { Endless<T>? e = null; }", "sealed class Endless<T> { public Endless<Box<T>>? Next; }")]
    [InlineData("static void G<T>() where T : unmanaged { Endless<T>? e = null; }", "sealed class Endless<T> { public Endless<Box<T>>? Next; }")]
    public void Generic_code_that_needs_endless_types_is_too_complex_itself(string member, string type)
    {
        var error = Assert.Single(Errors(Compile("return 0;", member, type)));

        Assert.Equal(DiagnosticCodes.ProgramTooComplex, error.Code);
        Assert.Contains("the generic code of 'Program.G<T>()'", error.Message, StringComparison.Ordinal);
        Assert.Equal(FirstLine + 2, error.Span!.StartLine);
    }

    /// <summary>
    /// The first two go on to use a field of the type that exceeds the limit. Then the types double at each step. The last one
    /// has arrays of arrays.
    /// </summary>
    [Theory]
    [InlineData("Grow(1, 2);", "struct One<T> where T : unmanaged { public T A; }", "where T : unmanaged { if (n > 0) { One<One<T>> c = default; c.A.A = x; Grow(c, n - 1); } }")]
    [InlineData("Grow(a, 2);", "sealed class Duo<T> { public Item I = new Item(1); }", "{ if (n > 0) { var b = new Duo<Duo<T>>(); b.I.Value = 3; Grow(b, n - 1); } }")]
    [InlineData("var h = new Holder();", "sealed class Endless<T> { public Endless<Box<T>>? Next; } sealed class Holder { public Endless<int>? E; }")]
    [InlineData("Grow(1, 2);", "struct Two<T, U> where T : unmanaged where U : unmanaged { public T A; public U B; }", "where T : unmanaged { if (n > 0) { Two<T, T> c = default; Grow(c, n - 1); } }")]
    [InlineData("Grow(a, 2);", "sealed class Pair<T, U> { }", "{ if (n > 0) { Grow(new Pair<T, T>(), n - 1); } }")]
    [InlineData("var c = new Chain0<int>();", "sealed class Pair<T, U> { }", "{ }", 27)]
    [InlineData("Grow(1, 2);", "", "{ if (n > 0) { var b = new T?[2]; b[0] = x; Grow<T?[]>(b, n - 1); } }")]
    [InlineData("var c = new Cell(); Use(ref c);", "sealed class Pair<T, U> { } sealed class Cell { public int N; public void Put(int n) { N = n; } }", "{ } static void Use(ref Cell c) { c.Put(Drop()); } static int Drop() { Chain0<int>? d = null; return Clear(ref d); } static int Clear(ref Chain0<int>? d) { d = null; return 4; }", 14)]
    public void Too_many_or_too_large_types_are_too_complex(string use, string types, string grow = "{ }", int chain = 0)
    {
        string links = string.Join('\n', Enumerable.Range(0, chain).Select(i => $"sealed class Chain{i}<T> {{ public T? V; public Chain{i + 1}<Pair<T, T>>? N; }}"));

        var error = Assert.Single(Errors(Compile($"{use} return 0;", $"static void Grow<T>(T x, int n) {grow}", $"{types}\n{links}\nsealed class Chain{chain}<T> {{ }}")));

        Assert.Equal(DiagnosticCodes.ProgramTooComplex, error.Code);
    }

    /// <summary>Each level doubles the type: it consists of 510 types, and then of 1,022.</summary>
    [Theory]
    [InlineData(8, new string[0])]
    [InlineData(9, new[] { "SS103 the program uses a type that consists of more than 1000 types" })]
    public void Type_arguments_consist_of_at_most_1000_types(int levels, string[] expected)
    {
        string doubled = Enumerable.Range(0, levels).Aggregate("int", (type, _) => $"Pair<{type}, {type}>");

        var errors = Errors(Compile($"{doubled}? p = null; return 0;", types: "sealed class Pair<T, U> { }"));

        Assert.Equal(expected, errors.Select(e => $"{e.Code} {e.Message}"));
    }

    /// <summary>
    /// Whether a call can replace an object is asked before the fields of its type are known to be too large or too many. Looking
    /// at all of them can take all memory. Nothing below contains a cell, so "yes" means that the question was given up.
    /// </summary>
    [Theory]
    [InlineData(8, false)]
    [InlineData(9, true)]
    public void A_type_with_a_field_of_a_too_large_type_can_contain_anything(int links, bool expected)
    {
        var (compilation, symbols, _) = Prepare($$"""
            sealed class Cell { }
            sealed class Pair<T, U> { }
            {{string.Join('\n', Enumerable.Range(0, links).Select(i => $"sealed class Chain{i}<T> {{ public Chain{i + 1}<Pair<T, T>>? N; }}"))}}
            sealed class Chain{{links}}<T> { }
            static class Program { static void Main() { } }
            """);
        var chain = compilation.GetTypeByMetadataName("Chain0`1")!.Construct(compilation.GetSpecialType(SpecialType.System_Int32));

        Assert.Equal(expected, symbols.CanContain(chain, symbols.ToMirType(compilation.GetTypeByMetadataName("Cell")!)));
    }

    /// <summary>
    /// A struct with two fields of the struct inside it has twice as many values for each level, and looking at all of them took
    /// seconds for 20 levels. The memory shows it at any speed: here it would be 256 times as much. No type has arguments, so no
    /// limit for them ends it early.
    /// </summary>
    [Fact]
    public void Comparing_nested_structs_looks_at_each_type_once()
    {
        AllocatedFor(levels: 2); // Everything that is only allocated once.

        Assert.InRange((double)AllocatedFor(levels: 16) / AllocatedFor(levels: 8), 1, 8);

        static long AllocatedFor(int levels)
        {
            string structs = string.Join('\n', Enumerable.Range(0, levels).Select(i => $"struct Two{i} {{ public Two{i + 1} A; public Two{i + 1} B; }}"));
            var type = Prepare($"{structs} struct Two{levels} {{ }} static class Program {{ static void Main() {{ }} }}").Compilation.GetTypeByMetadataName("Two0");
            long before = GC.GetAllocatedBytesForCurrentThread();

            Assert.True(SubsetTypes.CanBeKey(type) && SubsetTypes.CanBeCompared(type));

            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
    }

    /// <summary>
    /// The first struct has types that double at each step, the second one 4,096 different ones. The first is no key either,
    /// because of its last field, but SS103 says more about it.
    /// </summary>
    [Theory]
    [InlineData("struct Link{0}<T> where T : unmanaged {{ public Link{1}<Two<T, T>> A; }}", "double")]
    [InlineData("struct Link{0}<T> where T : unmanaged {{ public Link{1}<Two<T, int>> A; public Link{1}<Two<int, T>> B; }}", "int")]
    public void Keys_that_consist_of_too_many_or_too_large_types_are_too_complex(string link, string last)
    {
        const int Links = 12;
        string links = string.Join('\n', Enumerable.Range(0, Links).Select(i => string.Format(null, link, i, i + 1)));

        var error = Assert.Single(Errors(Compile(
            "System.Collections.Generic.HashSet<Link0<int>>? s = null; return 0;",
            types: $"struct Two<T, U> where T : unmanaged where U : unmanaged {{ public byte V; }}\n{links}\nstruct Link{Links}<T> where T : unmanaged {{ public {last} V; }}")));

        Assert.Equal(DiagnosticCodes.ProgramTooComplex, error.Code);
    }

    /// <summary>
    /// Nothing uses the generic code, so the native program does not need the key, and the limits for the program do not find it.
    /// The number of its first field is no key.
    /// </summary>
    [Theory]
    [InlineData("sealed class Unused<T> { public System.Collections.Generic.HashSet<Key<char>>? S; }")]
    [InlineData("sealed class Unused<T> { public System.Collections.Generic.Dictionary<Key<T>, int>? S; }", "where T : unmanaged")]
    [InlineData("static class Unused { static void F<T>(T x) { var s = new System.Collections.Generic.HashSet<Key<char>>(); } }")]
    public void Too_complex_keys_are_an_error_in_generic_code_that_nothing_uses(string unused, string constraint = "")
    {
        const int Links = 11;
        string links = string.Join('\n', Enumerable.Range(0, Links).Select(i => $"struct Link{i}<T> where T : unmanaged {{ public Link{i + 1}<Two<T, int>> A; public Link{i + 1}<Two<int, T>> B; }}"));

        var error = Assert.Single(Errors(Compile("return 0;", types: $$"""
            struct Two<T, U> where T : unmanaged where U : unmanaged { public byte V; }
            {{links}}
            struct Link{{Links}}<T> where T : unmanaged { public int V; }
            struct Key<T> where T : unmanaged { public double V; public Link0<T> A; }
            {{unused.Replace("Unused<T>", $"Unused<T> {constraint}", StringComparison.Ordinal)}}
            """)));

        Assert.Equal(DiagnosticCodes.ProgramTooComplex, error.Code);
        Assert.Contains("the keys of '", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// SS103 does not reject these keys. Only combinations of type arguments are limited, not structs, and the type arguments in the
    /// second key consist of exactly 1,000 types.
    /// </summary>
    [Fact]
    public void A_key_with_a_floating_point_number_deep_inside_is_no_key()
    {
        string links = string.Join('\n', Enumerable.Range(0, 1_010).Select(i => $"struct Link{i} {{ public Link{i + 1} F; }}"));
        string hundredAndTen = Ten(Enumerable.Repeat(Ten(Enumerable.Repeat("int", 10)), 10));
        string parameters = "ABCDEFGHIJ";

        AssertIsNoKey("Link0", $"{links} struct Link1010 {{ public double V; }}");
        AssertIsNoKey("Key", $$"""
            struct Key { public {{Ten([.. Enumerable.Repeat(hundredAndTen, 9), "int"])}} F; }
            struct {{Ten(parameters.Select(p => $"{p}"))}} {{string.Concat(parameters.Select(p => $"where {p} : unmanaged "))}} { public double V; }
            """);

        static string Ten(IEnumerable<string> arguments) => $"Ten<{string.Join(", ", arguments)}>";

        static void AssertIsNoKey(string key, string types)
        {
            var error = Assert.Single(Errors(Compile($"System.Collections.Generic.HashSet<{key}>? s = null; return 0;", types: types)));

            Assert.Equal(DiagnosticCodes.UnsupportedFeature, error.Code);
            Assert.Contains("the keys must be integers", error.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>Comparing two values of the struct would need an instruction for each of its 4,096 fields, and twice as many for each further level.</summary>
    [Fact]
    public void Nothing_that_uses_a_struct_with_too_many_fields_is_lowered()
    {
        string list = $"System.Collections.Generic.List<{string.Concat(Enumerable.Repeat("Two<", 12))}int{new string('>', 12)}>";
        var (_, symbols, sink) = Prepare($"struct Two<T> where T : unmanaged {{ public T A; public T B; }} static class Program {{ static bool F({list} l) => l.Contains(l[0]); }}");

        var methods = RoslynFrontend.LowerMethods(symbols, sink);

        Assert.NotEmpty(symbols.LargeTypes);
        Assert.DoesNotContain(methods, m => m.Name.Contains(".Contains(", StringComparison.Ordinal));
    }

    private static (Compilation Compilation, ProgramSymbols Symbols, DiagnosticSink Sink) Prepare(string types)
    {
        var tree = CSharpProgram.Parse(SourceText.From(types), "p.cs");
        var compilation = CSharpProgram.Create(tree);
        var sink = new DiagnosticSink("p.cs");
        var valid = SubsetValidation.Run(compilation, [tree], sink)!;
        return (compilation, new ProgramSymbols(compilation, valid.Types, valid.Bodies), sink);
    }

    /// <summary>
    /// A method that calls itself with <c>T?[]</c> is only too complex after 1,000 levels of arrays. To look at everything inside
    /// a type again for each of its levels took 40 seconds. The memory that lowering allocates shows it at any speed: it doubles
    /// with the depth, and would be four times as much.
    /// </summary>
    [Fact]
    public void Lowering_looks_at_each_level_of_a_type_once()
    {
        AllocatedFor(depth: 10); // Everything that is only allocated once.

        double growth = (double)AllocatedFor(depth: 800) / AllocatedFor(depth: 400);

        Assert.InRange(growth, 1.5, 2.5);

        static long AllocatedFor(int depth)
        {
            var tree = CSharpProgram.Parse(SourceText.From("static class Program { static void F<T>(T x) { } static void Main() { } }"), "p.cs");
            var compilation = CSharpProgram.Create(tree);
            var sink = new DiagnosticSink("p.cs");
            var valid = SubsetValidation.Run(compilation, [tree], sink)!;
            var symbols = new ProgramSymbols(compilation, valid.Types, valid.Bodies);
            symbols.GetMethod(ProgramSymbols.Construct(valid.Bodies.Single(b => b.Symbol.Name == "F").Symbol, [ArrayOfArrays(compilation, depth)]));
            long before = GC.GetAllocatedBytesForCurrentThread();

            RoslynFrontend.LowerMethods(symbols, sink);

            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
    }

    /// <summary>The official compiler compares a type with everything inside it, so the types inside need no comparison of their own.</summary>
    [Fact]
    public void Comparing_instances_looks_at_each_level_of_a_type_once()
    {
        var compilation = CSharpProgram.Create();
        var type = (IArrayTypeSymbol)ArrayOfArrays(compilation, depth: 50);
        var comparisons = new StrongBox<int>();

        Assert.True(InstanceComparer.Instance.Equals(CountingSymbol.Of(type, comparisons), ArrayOfArrays(compilation, depth: 50)));

        Assert.Equal(1, comparisons.Value);
    }

    /// <summary>An array type that counts how often it, or an array inside it, is compared.</summary>
    private class CountingSymbol : DispatchProxy
    {
        private IArrayTypeSymbol? _symbol;
        private StrongBox<int>? _comparisons;

        public static IArrayTypeSymbol Of(IArrayTypeSymbol symbol, StrongBox<int> comparisons)
        {
            var created = Create<IArrayTypeSymbol, CountingSymbol>();
            ((CountingSymbol)(object)created)._symbol = symbol;
            ((CountingSymbol)(object)created)._comparisons = comparisons;
            return created;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            _comparisons!.Value += targetMethod!.Name == nameof(ISymbol.Equals) ? 1 : 0;
            object? result = targetMethod.Invoke(_symbol, args);
            return result is IArrayTypeSymbol inside ? Of(inside, _comparisons) : result;
        }
    }

    /// <summary><c>int[]?[]?[]</c> and so on.</summary>
    private static ITypeSymbol ArrayOfArrays(Compilation compilation, int depth) =>
        Enumerable.Range(0, depth).Aggregate(
            (ITypeSymbol)compilation.GetSpecialType(SpecialType.System_Int32),
            (element, i) => compilation.CreateArrayTypeSymbol(element, elementNullableAnnotation: i == 0 ? NullableAnnotation.None : NullableAnnotation.Annotated));

    /// <summary>The method that exceeds the limit is not lowered to its end, but what was found in it before is still an error.</summary>
    [Fact]
    public void An_error_before_a_limit_in_the_same_method_is_kept()
    {
        var errors = Errors(Compile("Item x = null; Endless<int>? e = null; return 0;", "", "sealed class Endless<T> { public Endless<Box<T>>? Next; }"));

        Assert.Equal([DiagnosticCodes.ProgramTooComplex, DiagnosticCodes.MayBeNull], errors.Select(e => e.Code).Order());
    }

    /// <summary>What a method replaces gets ten times as large with each call of itself. Nothing calls it from outside.</summary>
    [Fact]
    public void A_replaced_type_that_grows_fast_is_any_type()
    {
        string tens = $"Ten<{string.Join(", ", Enumerable.Repeat("T", 10))}>";
        string larger = $"Ten<{string.Join(", ", Enumerable.Repeat(tens, 10))}>";

        Assert.Empty(Errors(Compile(
            "return 0;",
            $"static void Grow<T>(ref {tens}? x, int n) {{ x = null; if (n > 0) {{ {larger}? y = null; Grow<{tens}>(ref y, n - 1); }} }}",
            "sealed class Ten<A, B, C, D, E, F, G, H, I, J> { }")));
    }

    /// <summary>
    /// No program is known that is only invalid in an instance, so this makes up such an error. The program must be rejected
    /// all the same.
    /// </summary>
    [Fact]
    public void An_error_that_only_an_instance_has_rejects_the_program()
    {
        var tree = CSharpProgram.Parse(SourceText.From("static class Program { static void F<T>(T x) { } static void Main() { F(1); } }"), "p.cs");
        var compilation = CSharpProgram.Create(tree);
        var sink = new DiagnosticSink("p.cs");
        var valid = SubsetValidation.Run(compilation, [tree], sink)!;
        var symbols = new ProgramSymbols(compilation, valid.Types, valid.Bodies);
        var definition = valid.Bodies.Single(b => b.Symbol.Name == "F").Symbol;
        var instance = symbols.GetMethod(definition.Construct(compilation.GetSpecialType(SpecialType.System_Int32)));

        RoslynFrontend.Report([new CompilerDiagnostic("SS200", IR.DiagnosticSeverity.Error, "made up", null) { Method = instance }], symbols, sink);

        Assert.True(sink.HasErrors);
        Assert.Equal("made up; only found in 'Program.F<int>(int)'", Assert.Single(sink.ToSorted()).Message);
    }

    /// <summary>C# passes <c>default</c>, which has no constant for a type parameter or a struct.</summary>
    [Theory]
    [InlineData("return Optional<Item>(1) + Optional<int>(1) + Outer(a) + Outer(1);", "static int Optional<T>(int n, T? x = default) => x == null ? n : n + 10; static int Outer<T>(T y) => Optional<T>(1);")]
    [InlineData("return Outer(1);", "static int Optional<T>(int n, T x = default) where T : unmanaged => n; static int Outer<T>(T y) where T : unmanaged => Optional<T>(1);")]
    [InlineData("return Optional(1);", "static int Optional(int n, One x = default) => n + x.A;", "struct One { public int A; }")]
    public void An_optional_parameter_can_have_the_default_of_its_type(string body, string members, string types = "") =>
        Assert.Empty(Errors(Compile(body, members, types)));

    /// <summary>The default is null here, where an object is needed.</summary>
    [Theory]
    [InlineData("return F();", "static int F(Item x = default!) => x.Value;")]
    [InlineData("return F<Item>();", "static int F<T>(T x = default!) => 1;")]
    [InlineData("return F<Item>();", "static int F<T>(Box<T> x = default!) => 1;")]
    [InlineData("return G<int>();", "static T F<T>(T x = default!) => x; static T G<T>() => F<T>();")]
    [InlineData("return new Holder<Item>().Value.Value;", "", "sealed class Holder<T> { public T Value; public Holder(T value = default!) { Value = value; } }")]
    public void The_default_of_an_optional_parameter_is_no_object(string body, string members, string types = "") =>
        Assert.Equal(DiagnosticCodes.MayBeNull, Assert.Single(Errors(Compile(body, members, types))).Code);

    [Fact]
    public void A_conditional_expression_without_a_type_of_its_own_is_named_in_the_message()
    {
        var error = Assert.Single(Errors(Compile("return 0;", "static T? G<T>(bool b) { T? x = b ? default : default; return x; }")));

        Assert.Equal("not supported: a conditional expression that gets its type 'T?' from where it is used; give the type in one of its values", error.Message);
        Assert.Empty(Errors(Compile("return 0;", "static T? G<T>(bool b) { T? x = b ? default(T?) : default; return x; }")));
    }

    [Fact]
    public void The_type_of_a_new_out_variable_is_named_first()
    {
        var error = Assert.Single(Errors(Compile(
            "var s = new System.Collections.Generic.Stack<Box<Item?>>(); if (s.TryPop(out Box<Item>? x)) { return 1; } return 0;")));

        Assert.StartsWith("'Box<Item>? x' is a 'Box<Item>', but this needs a 'Box<Item?>'", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// For values, everything is as it was with 'unmanaged': reading borrows nothing, and clearing a slot replaces no owner
    /// that the statement has loaded.
    /// </summary>
    [Theory]
    [InlineData("int")]
    [InlineData("Item")]
    public void Effects_depend_on_whether_a_type_argument_is_an_object(string type)
    {
        const string Members = """
            static int Empty<T>(ref Box<T> b) { b.Store(default); return 1; }
            static int Add(Box<int> b, int x) => b.Value + x;
            static int Add(in Box<Item> b, int x) => b.Value.Value + x;
            """;
        string value = type == "int" ? "1" : "a";
        string pass = type == "int" ? "b" : "in b";
        var held = Errors(Compile($"var c = new Box<Box<{type}>>(new Box<{type}>({value})); var b = new Box<{type}>({(type == "int" ? "2" : "new Item(2)")}); c.Value.Set({(type == "int" ? "Empty(ref b)" : "new Item(Empty(ref b))")}); return Add({pass}, 1);", Members));
        Assert.Empty(held);

        // The element is a copy, or a part of the box that is lent.
        var lent = Errors(Compile($"var b = new Box<{type}>({value}); var x = b.Value; b.Set({(type == "int" ? "5" : "new Item(5)")}); return x{(type == "int" ? "" : ".Value")};"));
        if (type == "int")
        {
            Assert.Empty(lent);
        }
        else
        {
            Assert.Equal(DiagnosticCodes.ConflictingBorrow, Assert.Single(lent).Code);
        }
    }

    [Fact]
    public void An_exclusive_version_of_generic_code_is_checked_if_something_uses_it()
    {
        // Changing the object makes the variable exclusive, and then it conflicts with the other one.
        const string Members = "static T First<T>(ref Box<T> b) { var x = b.Value; var y = b.Value; if (y == null) { return y; } return x; }";
        Assert.Empty(Errors(Compile("var b = new Box<Item>(a); return First(ref b).Value;", Members)));

        var used = Errors(Compile("var b = new Box<Item>(a); First(ref b).Value++; return 0;", Members));
        var onlyInGenericCode = Errors(Compile("return 0;", $"{Members} static void G<T>(ref Box<Box<T>> b, T x) {{ First(ref b).Set(x); }}"));
        Assert.Equal(DiagnosticCodes.ConflictingBorrow, Assert.Single(used).Code);
        Assert.Equal(DiagnosticCodes.ConflictingBorrow, Assert.Single(onlyInGenericCode).Code);
        Assert.DoesNotContain("only found in", used[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_verified_program_has_no_type_parameters()
    {
        var program = Compile("return 0;").Program!.Program;

        Assert.False(MirVerifier.TryVerify(
            program with { Classes = [.. program.Classes, new MirClass(new ClassId(program.Classes.Length), "T of F", [], TypeParameter: "T")] },
            out _,
            out var errors));
        Assert.Equal(["T of F: type parameter in a program that is not generic"], errors);
    }
}
