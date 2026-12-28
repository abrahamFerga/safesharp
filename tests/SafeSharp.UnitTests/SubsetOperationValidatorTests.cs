using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;
using DiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace SafeSharp.UnitTests;

/// <summary>
/// Runs the semantic allowlist without the syntax allowlist in front of it. Through the compiler most of these programs
/// are already rejected by syntax, which would hide a hole in this layer.
/// </summary>
public class SubsetOperationValidatorTests
{
    [Theory]
    [InlineData("object o = 1; return 0;", "local 'o' of type 'object'")]
    [InlineData("int? x = 1; return 0;", "local 'x' of type 'int?'")]
    [InlineData("int x = 1; ref int y = ref x; y = ref x; return y;", "assignment of a reference")]
    [InlineData("int x = 4; return checked(x + 1);", "binary operator 'Add'")]
    [InlineData("int x = 4; return checked(-x);", "unary operator 'Minus'")]
    [InlineData("return System.Math.ILogB(-1);", "this form of call to 'System.Math.ILogB(double)'")]
    [InlineData("return ByIn(1);", "an argument for an 'in' parameter without 'in'")]
    [InlineData("return ByIn((1));", "an argument for an 'in' parameter without 'in'")]
    [InlineData("int x = 1; return ByIn(x);", "an argument for an 'in' parameter without 'in'")]
    [InlineData("int x = 1; return ByIn(ref x);", "a 'ref' argument for an 'in' parameter")]
    [InlineData("int F() { return 1; } return F();", "operation 'LocalFunction'")]
    [InlineData("return 1; object o = 1;", "local 'o' of type 'object'")]
    [InlineData("decimal x = 1; return 0;", "conversion from 'int' to 'decimal'|type 'decimal'|constant")]
    [InlineData("var x = (1, 2); return x.Item1;", "type '(int, int)'|local 'x' of type '(int, int)'")]
    [InlineData("int[]? a = null; int[] b = a ?? a!; return 0;", "'??' for anything but strings")]
    [InlineData("string x = \"a\" + System.DayOfWeek.Monday; return 0;", "a value of type 'System.DayOfWeek' as an operand of '+' for strings")]
    [InlineData("string x = \"a\"; x += System.DayOfWeek.Monday; return 0;", "a value of type 'System.DayOfWeek' as an operand of '+' for strings")]
    [InlineData("string x = \"a\"; x.Normalize(); return 0;", "this form of call to 'string.Normalize()'")]
    [InlineData("string x = 1.5.ToString(\"E3\"); return 0;", "format 'E3' of 'double'; use 'F0' to 'F1074'")]
    [InlineData("System.Console.Write($\"{1:N2}\"); return 0;", "the format 'N2'; an integer can have 'D', 'X', 'x' and 'B', each also with the least number of digits, as in 'D3'")]
    [InlineData("System.Console.Write($\"{System.DayOfWeek.Monday}\"); return 0;", "a value of type 'System.DayOfWeek' in an interpolated string")]
    [InlineData("System.Console.WriteLine(1.5m); return 0;", "this form of call to 'System.Console.WriteLine(decimal)'")]
    [InlineData("return System.Environment.TickCount;", "property 'System.Environment.TickCount'")]
    [InlineData("int x = 4; checked { x++; } return x;", "increment or decrement in this form")]
    [InlineData("int x = 4; checked { x += 2; } return x;", "compound assignment 'Add' in this form")]
    [InlineData("long x = 4; return checked((int)x);", "conversion from 'long' to 'int'")]
    [InlineData("int x = 4; switch (x) { case 4 when x > 1: return 1; default: return 0; }", "operation 'CaseClause'")]
    [InlineData("int x = 4; return x switch { 4 when x > 1 => 2, _ => 3 };", "a condition of an arm")]
    [InlineData("int x = 4; return x is var y ? y : 0;", "this form of pattern")]
    [InlineData("int x = 4; return x is { } y ? y : 0;", "this form of pattern")]
    [InlineData("var x = new int[1]; return x is [1] ? 1 : 0;", "a pattern for a value of type 'int[]'")]
    [InlineData("int x = 4, y = 5; ref int z = ref (x > 1 ? ref x : ref y); return z;", "borrowing anything other than a local, parameter, field, element or a reference that a method returns")]
    [InlineData("foreach (int x in System.Linq.Enumerable.Range(1, 2)) { } return 0;", "type 'System.Collections.Generic.IEnumerable<int>'|foreach over")]
    [InlineData("foreach (long x in new int[1]) { } return 0;", "a foreach variable of type 'long' for elements of type 'int'")]
    [InlineData("foreach (ref int x in new int[1].AsSpan()) { } return 0;", "foreach over|type 'System.Span<int>'")]
    [InlineData("return Managed<int>(1) + Expanded(1, 2);", "implicit, converted or expanded arguments")]
    [InlineData("Show(1); return 0;", "conversion from 'int' to 'object'|parameter 'x' of type 'object'|type 'object'")]
    [InlineData("goto end; end: return 0;", "operation 'Branch'|operation 'Labeled'")]
    [InlineData("int x = 1; { int F() { return 1; } return F(); }", "operation 'LocalFunction'")]
    [InlineData("System.Func<int> f = () => 1; return f();", "local 'f' of type 'System.Func<int>'")]
    public void Rejects_operations(string body, string expectedReasons)
    {
        string[] messages = Validate(body);

        Assert.Contains(messages, m => expectedReasons.Split('|').Any(r => m.Contains(r, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("static int F(nint x) { return 0; }", "parameter 'x' of type 'nint'")]
    [InlineData("static int F(dynamic x) { return 0; }", "parameter 'x' of type 'dynamic'")]
    [InlineData("static int F(ref readonly int x) { return 0; }", "parameter 'x' of type 'int' in this form")]
    [InlineData("static int F(params int[] x) { return 0; }", "parameter 'x' of type 'params int[]'|parameter 'x' of type 'int[]'")]
    [InlineData("static nuint F() { while (true) { } }", "return type 'nuint'")]
    [InlineData("static int F(__arglist) { return 0; }", "this form of method 'F'")]
    [InlineData("static int F<T>() where T : class { return 0; }", "type parameter 'T' with a constraint other than 'unmanaged' and interfaces of the program")]
    [InlineData("static async void F() { }", "this form of method 'F'")]
    public void Rejects_signatures(string member, string expectedReasons)
    {
        string[] messages = Validate("return 0;", member);

        Assert.Contains(messages, m => expectedReasons.Split('|').Any(r => m.Contains(r, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("Box a = new Box(), b = new Box(); if (a == b) return 1; return 0;", "binary operator 'Equals'")]
    [InlineData("Box a = new Box(), b = new Box(); Pass(a = b); return 0;", "use of an owner assignment as a value")]
    [InlineData("Box a, b; a = b = new Box(); return 0;", "use of an owner assignment as a value")]
    [InlineData("var m = new Map(); m[new Box()] += 4; return 0;", "compound assignment, increment or decrement of an indexer with an argument that is an object, an array or a reference")]
    [InlineData("var m = new Map(); m[new Box()]++; return 0;", "compound assignment, increment or decrement of an indexer with an argument that is an object, an array or a reference")]
    [InlineData("var m = new Map(); m[new int[1]] -= 4; return 0;", "compound assignment, increment or decrement of an indexer with an argument that is an object, an array or a reference")]
    [InlineData("var m = new Map(); int i = 1; --m[in i]; return 0;", "compound assignment, increment or decrement of an indexer with an argument that is an object, an array or a reference")]
    [InlineData("object a = new Box(); return 0;", "local 'a' of type 'object'")]
    [InlineData("var a = new object(); return 0;", "local 'a' of type 'object?'")]
    [InlineData("var a = new System.Random(); return 0;", "local 'a' of type 'System.Random?'")]
    [InlineData("var a = new System.Threading.Lock(); return 0;", "local 'a' of type 'System.Threading.Lock?'")]
    [InlineData("var a = new Open(); return 0;", "local 'a' of type 'Open?'")]
    [InlineData("var a = new Derived(); return 0;", "local 'a' of type 'Derived?'")]
    [InlineData("var a = new WithInterface(); return 0;", "local 'a' of type 'WithInterface?'")]
    [InlineData("var a = new Record(); return 0;", "local 'a' of type 'Record?'")]
    [InlineData("var a = new Nested(); return 0;", "local 'a' of type 'Program.Nested?'")]
    [InlineData("return Fields.Static;", "field 'Fields.Static'")]
    [InlineData("ref Box a = ref Shared; return 0;", "field 'Program.Shared'")]
    [InlineData("Shared = new Box(); return 0;", "field 'Program.Shared'|assignment of an owner to a field")]
    [InlineData("var a = new Box(); return a == new Box() ? 1 : 0;", "binary operator 'Equals'")]
    public void Rejects_owner_operations(string body, string expectedReasons)
    {
        string[] messages = Validate(body, "static Box Shared = new Box(); static Box Pass(Box b) { return b; } sealed class Nested { }");

        Assert.Contains(messages, m => expectedReasons.Split('|').Any(r => m.Contains(r, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("Open", "this form of type 'Open'")]
    [InlineData("Derived", "this form of type 'Derived'")]
    [InlineData("WithInterface", "this form of type 'WithInterface'")]
    [InlineData("ClassGeneric", "type parameter 'T' with a constraint other than 'unmanaged' and interfaces of the program")]
    [InlineData("StructGeneric", "type parameter 'T' of a struct without the constraint 'unmanaged', or with one other than interfaces of the program")]
    [InlineData("WithFinalizer", "member 'Finalize' of type 'WithFinalizer'")]
    [InlineData("WithStaticConstructor", "member '.cctor' of type 'WithStaticConstructor'", "field 'Value' of type 'int' in this form")]
    [InlineData("WithEvent", "member 'Happened' of type 'WithEvent'")]
    [InlineData("WithNested", "member 'Inner' of type 'WithNested'")]
    [InlineData("WithRequired", "field 'Value' of type 'int' in this form")]
    [InlineData("ManagedStruct", "this form of type 'ManagedStruct'")]
    [InlineData("RefStruct", "this form of type 'RefStruct'")]
    [InlineData("RecordStruct", "this form of type 'RecordStruct'")]
    [InlineData("Fields", "field 'Static' of type 'int' in this form", "field 'Volatile' of type 'int' in this form")]
    public void Rejects_classes(string name, params string[] expected)
    {
        string[] messages = [.. ValidateClass(name).Order(StringComparer.Ordinal)];

        Assert.All(expected, e => Assert.Contains($"not supported: {e}", messages));
        if (name != "WithEvent")
        {
            Assert.Equal(expected.Length, messages.Length);
        }
    }

    [Fact]
    public void Rejects_owners_in_structs_that_cannot_be_null() => Assert.Equal(
        [
            "a struct can be created without a constructor, and then 'Box' is null; declare it as 'Box?'",
            "a struct can be created without a constructor, and then 'Items' is null; declare it as 'int[]?'",
        ],
        ValidateClass("WithOwner", DiagnosticCodes.MayBeNull).Order(StringComparer.Ordinal));

    [Fact]
    public void Accepts_supported_classes_and_owner_operations()
    {
        Assert.Empty(ValidateClass("Box"));
        Assert.Empty(ValidateClass("Empty"));
        Assert.Empty(ValidateClass("WithMembers"));
        Assert.Empty(ValidateClass("WithText"));
        Assert.Empty(ValidateClass("Point"));
        Assert.Empty(ValidateClass("Pair"));
        Assert.Empty(ValidateClass("AnyGeneric"));
        Assert.Empty(Validate(
            "Box a = new Box(); Box b; a.Value = 3; a.Flag = a.Value == 3; b = Pass(a); new Empty(); Pass(b); a = new Box(); return a.Value;",
            "static Box Pass(Box b) { return b; }"));
    }

    [Theory]
    [InlineData(1_024, 1_024, null)]
    [InlineData(1_025, 1, "type 'C' has 1025 fields; the limit is 1024")]
    [InlineData(1, 1_025, "method 'F' has 1025 parameters; the limit is 1024")]
    public void Rejects_sizes_that_the_runtime_might_not_support(int fields, int parameters, string? expected)
    {
        string source =
            $"sealed class C {{ {string.Concat(Enumerable.Range(0, fields).Select(i => $"public int F{i}; "))} }} "
            + $"static class Program {{ static int F({string.Join(", ", Enumerable.Range(0, parameters).Select(i => $"int p{i}"))}) {{ return 1; }} static int Main() {{ return 0; }} }}";

        var errors = RoslynFrontend.Compile("p.cs", source).Diagnostics.Where(d => d.Severity == SafeSharp.IR.DiagnosticSeverity.Error);

        Assert.Equal(expected is null ? [] : [(DiagnosticCodes.ProgramTooComplex, expected)], errors.Select(d => (d.Code, d.Message)));
    }

    [Theory]
    [InlineData("int[] a = [1]; return 0;", "operation 'CollectionExpression'|conversion")]
    [InlineData("var a = new Box[1]; return 0;", "local 'a' of type 'Box[]?' in this form")]
    [InlineData("var a = new int[1][]; return 0;", "local 'a' of type 'int[][]?' in this form")]
    [InlineData("var a = new int[1, 1]; return 0;", "local 'a' of type 'int[*,*]?' in this form")]
    [InlineData("return new int[1, 2].Length;", "type 'int[*,*]'")]
    [InlineData("var a = new int[1L]; return 0;", "array length of type 'long'")]
    [InlineData("var a = new int[1]; return a[0L];", "array index of type 'long'")]
    [InlineData("var a = new int[1]; return a[^1];", "element|index|operation")]
    [InlineData("return SharedArray[0];", "field 'Program.SharedArray'")]
    [InlineData("SharedArray = new int[1]; return 0;", "field 'Program.SharedArray'")]
    [InlineData("var a = new int[1]; return a.Rank;", "property 'System.Array.Rank'")]
    [InlineData("var a = new int[1]; var b = a; if (a == b) return 1; return 0;", "binary operator 'Equals'")]
    [InlineData("int[] a, b; a = b = new int[1]; return 0;", "use of an owner assignment as a value")]
    [InlineData("System.Collections.IEnumerable a = new int[1]; return 0;", "local 'a' of type 'System.Collections.IEnumerable'")]
    public void Rejects_array_operations(string body, string expectedReasons)
    {
        string[] messages = Validate(body, "static int[] SharedArray = new int[1]; static int[] PassArray(int[] a) { return a; }");

        Assert.Contains(messages, m => expectedReasons.Split('|').Any(r => m.Contains(r, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("var a = new Box(); a.Value++; return 0;")]
    [InlineData("return Pass(new Box()).Value;")]
    [InlineData("return new Box().Value;")]
    [InlineData("return Fields.Constant;")]
    [InlineData("var a = new Fields(); return a.Volatile;")]
    [InlineData("var a = new Fields(); return a.ReadOnly;")]
    [InlineData("var a = new Fields(); var b = a.Link; return 0;")]
    [InlineData("var a = new WithConstructor(1); return 0;")]
    [InlineData("var a = new Generic<int>(); return 0;")]
    [InlineData("Box a = new Box { Value = 1 }; return 0;")]
    [InlineData("var a = new Box(); a.Value += 1; return 0;")]
    [InlineData("var a = new int[1] { 1 }; return 0;")]
    [InlineData("var a = new int[1]; ref int[] b = ref a; return 0;")]
    [InlineData("var a = new int[1]; a[0]++; return 0;")]
    [InlineData("return \"text\".Length;")]
    [InlineData("return PassArray(new int[1]).Length;")]
    [InlineData("return PassArray(new int[1])[0];")]
    [InlineData("var a = new int[1]; return a['a'];")]
    [InlineData("var a = new int['a']; return 0;")]
    [InlineData("var a = new bool[1]; return 0;")]
    [InlineData("var a = new[] { 1 }; return 0;")]
    [InlineData("int[] a = { 1 }; return 0;")]
    [InlineData("var a = new int[1]; foreach (int x in a) { } return 0;")]
    [InlineData("int x = 'a'; return x;")]
    [InlineData("int x = 4; x += 1; return x;")]
    [InlineData("int x = 4; x++; return x;")]
    [InlineData("int x = 4; do { x = 0; } while (x > 0); return x;")]
    [InlineData("while (true) { break; } return 0;")]
    [InlineData("_ = Plain(1, 2); return 0;")]
    [InlineData("return Plain(y: 1, x: 2);")]
    [InlineData("bool b = true; return b ? 1 : 0;")]
    [InlineData("return Plain('a', 2);")]
    [InlineData("return ByOut(out int x) + x;")]
    [InlineData("return Generic<int>(1);")]
    [InlineData("return int.MaxValue;")]
    [InlineData("return Optional();")]
    [InlineData("int x = 4; return ~x;")]
    [InlineData("int x = 1; return (int)x;")]
    [InlineData("long x = 1; return 0;")]
    [InlineData("const int x = 1; return x;")]
    [InlineData("int x = 1; ref int y = ref x; ref int z = ref y; return z;")]
    [InlineData("int x = 1; ref int y = ref x; return ByIn(in y);")]
    [InlineData("int x = 4; return +x;")]
    [InlineData("int x = 1; ref readonly int y = ref x; return ByIn(in (y));")]
    [InlineData("long x = 1; ref long y = ref x; return 0;")]
    [InlineData("int x = 4; return x / 2;")]
    [InlineData("return 4 % 3;")]
    [InlineData("int x = 4; return x << 2;")]
    [InlineData("bool b = true; b = b & false; return 0;")]
    [InlineData("ref int y = ref Plain2(); return y;")]
    public void Accepts_operations(string body) =>
        Assert.Empty(Validate(body, "static int[] PassArray(int[] a) { return a; } static Box Pass(Box b) { return b; }"));

    [Theory]
    [InlineData("static int F(ref long x) { return 0; }")]
    [InlineData("static int F(in Box x) { return 0; }")]
    [InlineData("static int F(out int x) { x = 1; return 0; }")]
    [InlineData("static int F(int x = 1) { return 0; }")]
    [InlineData("int F() { return 0; }")]
    [InlineData("static int F<T>(T x) where T : unmanaged { return 0; }")]
    [InlineData("static int F(scoped ref Box x, in int[] y) { return 0; }")]
    [InlineData("static int F(string x, char y, Color z, Point p) { return 0; }")]

    // ADR-0025.
    [InlineData("static ref int F() { while (true) { } }")]
    [InlineData("static ref readonly Box F(in Box x) => ref x;")]
    public void Accepts_signatures(string member) => Assert.Empty(Validate("return 0;", member));

    [Fact]
    public void Accepts_supported_array_operations() =>
        Assert.Empty(Validate(
            "int n = 3; var a = new int[n + 1]; int[] b; a[n] = a[0] = n; b = F(a, ref n); ref int r = ref (b)[n]; ref readonly int s = ref n; return (b).Length;",
            "static int[] F(int[] p, ref int q) { p[q] = p.Length; q = p[p[0]]; return p; }"));

    [Fact]
    public void Accepts_supported_references() =>
        Assert.Empty(Validate(
            "int x = 1; var b = new Box(); ref int y = ref x; scoped ref readonly bool z = ref b.Flag; return F(ref (b).Value, in (x), (y + 1));",
            "static int F(scoped ref int a, scoped in int b, int c) { a = b; return c; }"));

    [Fact]
    public void Accepts_supported_operations() =>
        Assert.Empty(Validate("int x = 1; bool b = !(x < 2) && x == 1 || b2(x); while (b) { x = -x * 2 + Plain(x, 3); return x; } if (b) return 1; else return 2;",
            "static bool b2(int x) { return x != 0; }"));

    private static string[] Validate(string body, string member = "")
    {
        // Only the methods under test: the helpers are deliberately unsupported themselves.
        return Validate<MethodDeclarationSyntax>(body, member, m => m.Identifier.ValueText is "Main" or "F" or "b2", (validator, model, method) =>
        {
            validator.Validate(model.GetDeclaredSymbol(method)!);
            foreach (var body in model.GetOperation(method)!.ChildOperations)
            {
                validator.Validate(body);
            }
        });
    }

    private static string[] ValidateClass(string name, string code = DiagnosticCodes.UnsupportedFeature) =>
        Validate<TypeDeclarationSyntax>("return 0;", "", c => c.Identifier.ValueText == name, (validator, model, type) =>
        {
            var symbol = model.GetDeclaredSymbol(type)!;
            validator.Validate(type, symbol);
            foreach (var method in symbol.GetMembers().OfType<IMethodSymbol>().Where(m => !m.IsImplicitlyDeclared))
            {
                validator.Validate(method);
            }
        }, code);

    private static string[] Validate<TSyntax>(
        string body, string member, Func<TSyntax, bool> isUnderTest, Action<SubsetOperationValidator, SemanticModel, TSyntax> validate,
        string code = DiagnosticCodes.UnsupportedFeature)
        where TSyntax : SyntaxNode
    {
        string source = $$"""
            using System;
            sealed class Box { public int Value; public bool Flag; }
            sealed class Empty { }
            sealed class Map
            {
                public int this[Box key] { get => 1; set { } }
                public int this[int[] key] { get => 1; set { } }
                public int this[in int key] { get => 1; set { } }
            }
            class Open { }
            sealed class Derived : Open { }
            interface IFace { }
            sealed class WithInterface : System.IComparable<int> { public int CompareTo(int other) => 0; }
            sealed class Generic<T> where T : unmanaged { }
            sealed class AnyGeneric<T> { }
            sealed class ClassGeneric<T> where T : class { }
            struct StructGeneric<T> { }
            sealed record Record;
            sealed class WithConstructor { public WithConstructor(int x) { } }
            sealed class WithFinalizer { ~WithFinalizer() { } }
            sealed class WithProperty { public int Value { get; set; } }
            sealed class WithStaticConstructor { static int Value; static WithStaticConstructor() { Value = 1; } }
            sealed class WithEvent { public event System.Action? Happened { add { } remove { } } }
            sealed class WithNested { sealed class Inner { } }
            sealed class WithRequired { public required int Value; }
            sealed class WithMembers
            {
                public const string Name = "x";
                private readonly int[] _items = new int[2];
                private string _text = "";
                public WithMembers(int x) { }
                public Box Box { get; init; } = new Box();
                public string Text { get; private set; } = "";
                public int Count => _items.Length;
                public int this[int i] { get { return _items[i]; } set { _items[i] = value; _text = ""; } }
                public int G() { return 1; }
                public static bool operator !(WithMembers m) { return false; }
            }
            sealed class WithText { public string Text; public string Other { get; set; } }
            sealed class WithReferenceProperty { int x; public ref int X => ref x; }
            struct Point
            {
                public int X;
                public readonly double Y { get; init; }
                public Point(int x) { X = x; Y = 0; }
                public readonly int G() { return X; }
                public static Point operator +(Point a, Point b) { return a; }
            }
            struct Pair<T> where T : unmanaged { public T First, Second; }
            struct WithOwner { public Box Box; public string? Text; public int[] Items; }
            struct ManagedStruct : System.IDisposable { public void Dispose() { } }
            ref struct RefStruct { }
            record struct RecordStruct;
            enum Color : byte { Red }
            sealed class Fields
            {
                public Fields? Link;
                public readonly int ReadOnly;
                public volatile int Volatile;
                public static int Static;
                public const int Constant = 1;
                public long Wide;
                public int Allowed;
            }
            class Program
            {
                {{member}}
                static int Plain(int x, int y) { return x - y; }
                static int Optional(int x = 1) { return x; }
                static int ByIn(in int x) { return x; }
                static int ByOut(out int x) { x = 1; return x; }
                static ref int Plain2() { while (true) { } }
                static int Generic<T>(int x) where T : unmanaged { return x; }
                static int Managed<T>(int x) where T : struct { return x; }
                static void Show(object x) { }
                static int Expanded(params int[] x) { return 0; }
                static int Main() { {{body}} }
            }
            """;
        var tree = CSharpProgram.Parse(SourceText.From(source), "p.cs");
        var compilation = CSharpProgram.Create(tree);
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);

        var model = compilation.GetSemanticModel(tree);
        var sink = new DiagnosticSink("p.cs");
        var validator = new SubsetOperationValidator(compilation, sink);
        var nodes = tree.GetCompilationUnitRoot().DescendantNodes().OfType<TSyntax>().Where(isUnderTest).ToArray();
        Assert.NotEmpty(nodes);
        foreach (var node in nodes)
        {
            validate(validator, model, node);
        }

        var diagnostics = sink.ToSorted();
        Assert.All(diagnostics, d => Assert.Equal(code, d.Code));
        return [.. diagnostics.Select(d => d.Message)];
    }
}
