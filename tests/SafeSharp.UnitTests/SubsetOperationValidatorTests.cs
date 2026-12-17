using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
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
    [InlineData("int x = 'a'; return x;", "conversion from 'char' to 'int'")]
    [InlineData("int x = 1; return (int)x;", "conversion from 'int' to 'int'")]
    [InlineData("object o = 1; return 0;", "local 'o' of type 'object'")]
    [InlineData("long x = 1; return 0;", "local 'x' of type 'long'")]
    [InlineData("int? x = 1; return 0;", "local 'x' of type 'int?'")]
    [InlineData("const int x = 1; return x;", "local 'x' of type 'int' in this form")]
    [InlineData("int x = 1; ref int y = ref x; ref int z = ref y; return z;", "borrowing through another reference")]
    [InlineData("int x = 1; ref int y = ref x; return ByIn(in y);", "borrowing through another reference")]
    [InlineData("int x = 1; ref readonly int y = ref x; return ByIn(in (y));", "borrowing through another reference")]
    [InlineData("ref int y = ref Plain2(); return y;", "borrowing anything other than a local, parameter, field or element")]
    [InlineData("int x = 1; ref int y = ref x; y = ref x; return y;", "assignment to anything other than a local, parameter, field or element")]
    [InlineData("long x = 1; ref long y = ref x; return 0;", "local 'y' of type 'long' in this form")]
    [InlineData("int x = 4; return x / 2;", "binary operator 'Divide'")]
    [InlineData("return 4 % 3;", "binary operator 'Remainder'")]
    [InlineData("int x = 4; return x << 2;", "binary operator 'LeftShift'")]
    [InlineData("bool b = true; b = b & false; return 0;", "binary operator 'And'")]
    [InlineData("int x = 4; return checked(x + 1);", "binary operator 'Add'")]
    [InlineData("int x = 4; return checked(-x);", "unary operator 'Minus'")]
    [InlineData("int x = 4; return +x;", "unary operator 'Plus'")]
    [InlineData("int x = 4; return ~x;", "unary operator 'BitwiseNegation'")]
    [InlineData("bool b = true; return b ? 1 : 0;", "conditional expressions")]
    [InlineData("int x = 4; x += 1; return x;", "operation 'ExpressionStatement'")]
    [InlineData("int x = 4; x++; return x;", "operation 'ExpressionStatement'")]
    [InlineData("int x = 4; do { x = 0; } while (x > 0); return x;", "this loop form")]
    [InlineData("while (true) { break; } return 0;", "operation 'Branch'")]
    [InlineData("_ = Plain(1, 2); return 0;", "assignment to anything other than a local, parameter, field or element")]
    [InlineData("return System.Math.Abs(-1);", "this form of call to 'System.Math.Abs(int)'")]
    [InlineData("return Plain(y: 1, x: 2);", "this form of call to 'Program.Plain(int, int)'")]
    [InlineData("return Plain('a', 2);", "implicit, converted or expanded arguments|conversion from 'char' to 'int'")]
    [InlineData("return Optional();", "implicit, converted or expanded arguments")]
    [InlineData("return ByIn(1);", "an argument for an 'in' parameter without 'in'")]
    [InlineData("return ByIn((1));", "an argument for an 'in' parameter without 'in'")]
    [InlineData("int x = 1; return ByIn(x);", "an argument for an 'in' parameter without 'in'")]
    [InlineData("int x = 1; return ByIn(ref x);", "a 'ref' argument for an 'in' parameter")]
    [InlineData("return ByOut(out int x) + x;", "parameter 'x' of type 'int' in this form")]
    [InlineData("return Generic<int>(1);", "this form of call to 'Program.Generic<int>(int)'")]
    [InlineData("return int.MaxValue;", "field 'int.MaxValue'")]
    [InlineData("int F() { return 1; } return F();", "operation 'LocalFunction'")]
    [InlineData("return 1; object o = 1;", "local 'o' of type 'object'")]
    public void Rejects_operations(string body, string expectedReasons)
    {
        string[] messages = Validate(body);

        Assert.Contains(messages, m => expectedReasons.Split('|').Any(r => m.Contains(r, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("static int F(nint x) { return 0; }", "parameter 'x' of type 'nint'")]
    [InlineData("static int F(dynamic x) { return 0; }", "parameter 'x' of type 'dynamic'")]
    [InlineData("static int F(ref long x) { return 0; }", "parameter 'x' of type 'long' in this form")]
    [InlineData("static int F(in Box x) { return 0; }", "parameter 'x' of type 'Box' in this form")]
    [InlineData("static int F(out int x) { x = 1; return 0; }", "parameter 'x' of type 'int' in this form")]
    [InlineData("static int F(ref readonly int x) { return 0; }", "parameter 'x' of type 'int' in this form")]
    [InlineData("static int F(params int[] x) { return 0; }", "parameter 'x' of type 'params int[]'|parameter 'x' of type 'int[]'")]
    [InlineData("static int F(int x = 1) { return 0; }", "parameter 'x' of type 'int' in this form")]
    [InlineData("static nuint F() { while (true) { } }", "return type 'nuint'")]
    [InlineData("static ref int F() { while (true) { } }", "this form of method 'F'")]
    [InlineData("static int F(__arglist) { return 0; }", "this form of method 'F'")]
    [InlineData("static int F<T>() { return 0; }", "this form of method 'F'")]
    [InlineData("static async void F() { }", "this form of method 'F'")]
    [InlineData("int F() { return 0; }", "this form of method 'F'")]
    public void Rejects_signatures(string member, string expectedReasons)
    {
        string[] messages = Validate("return 0;", member);

        Assert.Contains(messages, m => expectedReasons.Split('|').Any(r => m.Contains(r, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("Box a = null!; return 0;", "type '?'|conversion|operation 'Literal'")]
    [InlineData("Box a = new Box { Value = 1 }; return 0;", "this form of creating 'Box'")]
    [InlineData("Box a = new Box(), b = new Box(); if (a == b) return 1; return 0;", "binary operator 'Equals'")]
    [InlineData("Box a = new Box(), b = new Box(); Pass(a = b); return 0;", "use of an owner assignment as a value")]
    [InlineData("Box a, b; a = b = new Box(); return 0;", "use of an owner assignment as a value")]
    [InlineData("object a = new Box(); return 0;", "local 'a' of type 'object'")]
    [InlineData("var a = new object(); return 0;", "local 'a' of type 'object?'")]
    [InlineData("var a = new System.Random(); return 0;", "local 'a' of type 'System.Random?'")]
    [InlineData("var a = new System.Threading.Lock(); return 0;", "local 'a' of type 'System.Threading.Lock?'")]
    [InlineData("var a = new Open(); return 0;", "local 'a' of type 'Open?'")]
    [InlineData("var a = new Derived(); return 0;", "local 'a' of type 'Derived?'")]
    [InlineData("var a = new Generic<int>(); return 0;", "local 'a' of type 'Generic<int>?'")]
    [InlineData("var a = new WithInterface(); return 0;", "local 'a' of type 'WithInterface?'")]
    [InlineData("var a = new Record(); return 0;", "local 'a' of type 'Record?'")]
    [InlineData("var a = new Nested(); return 0;", "local 'a' of type 'Program.Nested?'")]
    [InlineData("var a = new WithConstructor(1); return 0;", "this form of creating 'WithConstructor'")]
    [InlineData("var a = new Fields(); var b = a.Link; return 0;", "field 'Fields.Link'")]
    [InlineData("var a = new Fields(); return a.ReadOnly;", "field 'Fields.ReadOnly'")]
    [InlineData("var a = new Fields(); return a.Volatile;", "field 'Fields.Volatile'")]
    [InlineData("return Fields.Static;", "field 'Fields.Static'")]
    [InlineData("return Fields.Constant;", "field 'Fields.Constant'")]
    [InlineData("return new Box().Value;", "field access on anything other than a local or parameter")]
    [InlineData("return Pass(new Box()).Value;", "field access on anything other than a local or parameter")]
    [InlineData("ref Box a = ref Shared; return 0;", "local 'a' of type 'Box' in this form")]
    [InlineData("Shared = new Box(); return 0;", "field 'Program.Shared'|assignment of an owner to a field")]
    [InlineData("var a = new Box(); a.Value++; return 0;", "operation 'ExpressionStatement'")]
    [InlineData("var a = new Box(); a.Value += 1; return 0;", "operation 'ExpressionStatement'")]
    [InlineData("var a = new Box(); return a is null ? 1 : 0;", "conditional expressions")]
    public void Rejects_owner_operations(string body, string expectedReasons)
    {
        string[] messages = Validate(body, "static Box Shared = new Box(); static Box Pass(Box b) { return b; } sealed class Nested { }");

        Assert.Contains(messages, m => expectedReasons.Split('|').Any(r => m.Contains(r, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("Open", "this form of class 'Open'")]
    [InlineData("Derived", "this form of class 'Derived'")]
    [InlineData("WithInterface", "this form of class 'WithInterface'")]
    [InlineData("Generic", "this form of class 'Generic'")]
    [InlineData("WithConstructor", "member '.ctor' of class 'WithConstructor'")]
    [InlineData("WithFinalizer", "member 'Finalize' of class 'WithFinalizer'")]
    [InlineData("WithProperty", "field '<Value>k__BackingField' of type 'int' in this form")]
    [InlineData("WithMethod", "member 'G' of class 'WithMethod'")]
    [InlineData("Fields",
        "field 'Constant' of type 'int' in this form", "field 'Link' of type 'Fields?' in this form", "field 'ReadOnly' of type 'int' in this form",
        "field 'Static' of type 'int' in this form", "field 'Volatile' of type 'int' in this form", "field 'Wide' of type 'long' in this form")]
    public void Rejects_classes(string name, params string[] expected)
    {
        string[] messages = [.. ValidateClass(name).Order(StringComparer.Ordinal)];

        Assert.All(expected, e => Assert.Contains($"not supported: {e}", messages));
        if (name == "Fields")
        {
            Assert.Equal(expected.Length, messages.Length);
        }
    }

    [Fact]
    public void Accepts_supported_classes_and_owner_operations()
    {
        Assert.Empty(ValidateClass("Box"));
        Assert.Empty(ValidateClass("Empty"));
        Assert.Empty(Validate(
            "Box a = new Box(); Box b; a.Value = 3; a.Flag = a.Value == 3; b = Pass(a); new Empty(); Pass(b); a = new Box(); return a.Value;",
            "static Box Pass(Box b) { return b; }"));
    }

    [Theory]
    [InlineData(1_024, 1_024, null)]
    [InlineData(1_025, 1, "class 'C' has 1025 fields; the limit is 1024")]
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
    [InlineData("var a = new int[1] { 1 }; return 0;", "this form of creating 'int[]'")]
    [InlineData("int[] a = { 1 }; return 0;", "this form of creating 'int[]'")]
    [InlineData("var a = new[] { 1 }; return 0;", "this form of creating 'int[]'")]
    [InlineData("int[] a = [1]; return 0;", "operation 'CollectionExpression'|conversion")]
    [InlineData("var a = new bool[1]; return 0;", "local 'a' of type 'bool[]?' in this form")]
    [InlineData("var a = new Box[1]; return 0;", "local 'a' of type 'Box[]?' in this form")]
    [InlineData("var a = new int[1][]; return 0;", "local 'a' of type 'int[][]?' in this form")]
    [InlineData("var a = new int[1, 1]; return 0;", "local 'a' of type 'int[*,*]?' in this form")]
    [InlineData("return new int[1, 2].Length;", "property 'System.Array.Length'")]
    [InlineData("var a = new int[1L]; return 0;", "array length of type 'long'")]
    [InlineData("var a = new int['a']; return 0;", "conversion from 'char' to 'int'")]
    [InlineData("var a = new int[1]; return a[0L];", "array index of type 'long'")]
    [InlineData("var a = new int[1]; return a['a'];", "conversion from 'char' to 'int'")]
    [InlineData("var a = new int[1]; return a[^1];", "element|index|operation")]
    [InlineData("return PassArray(new int[1])[0];", "element access on anything other than a local or parameter")]
    [InlineData("return PassArray(new int[1]).Length;", "property 'System.Array.Length'")]
    [InlineData("return SharedArray[0];", "element access on anything other than a local or parameter")]
    [InlineData("SharedArray = new int[1]; return 0;", "assignment of an owner to a field")]
    [InlineData("var a = new int[1]; return a.Rank;", "property 'System.Array.Rank'")]
    [InlineData("return \"text\".Length;", "property 'string.Length'")]
    [InlineData("var a = new int[1]; a[0]++; return 0;", "operation 'ExpressionStatement'")]
    [InlineData("var a = new int[1]; var b = a; if (a == b) return 1; return 0;", "binary operator 'Equals'")]
    [InlineData("int[] a, b; a = b = new int[1]; return 0;", "use of an owner assignment as a value")]
    [InlineData("var a = new int[1]; ref int[] b = ref a; return 0;", "local 'b' of type 'int[]?' in this form|local 'b' of type 'int[]' in this form")]
    [InlineData("var a = new int[1]; foreach (int x in a) { } return 0;", "this loop form|operation")]
    [InlineData("System.Collections.IEnumerable a = new int[1]; return 0;", "local 'a' of type 'System.Collections.IEnumerable'")]
    public void Rejects_array_operations(string body, string expectedReasons)
    {
        string[] messages = Validate(body, "static int[] SharedArray = new int[1]; static int[] PassArray(int[] a) { return a; }");

        Assert.Contains(messages, m => expectedReasons.Split('|').Any(r => m.Contains(r, StringComparison.Ordinal)));
    }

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
            validator.Validate(method, model.GetDeclaredSymbol(method)!, model.GetOperation(method)!));
    }

    private static string[] ValidateClass(string name) =>
        Validate<ClassDeclarationSyntax>("return 0;", "", c => c.Identifier.ValueText == name, (validator, model, type) =>
            validator.Validate(type, model.GetDeclaredSymbol(type)!));

    private static string[] Validate<TSyntax>(
        string body, string member, Func<TSyntax, bool> isUnderTest, Action<SubsetOperationValidator, SemanticModel, TSyntax> validate)
        where TSyntax : SyntaxNode
    {
        string source = $$"""
            sealed class Box { public int Value; public bool Flag; }
            sealed class Empty { }
            class Open { }
            sealed class Derived : Open { }
            interface IFace { }
            sealed class WithInterface : IFace { }
            sealed class Generic<T> { }
            sealed record Record;
            sealed class WithConstructor { public WithConstructor(int x) { } }
            sealed class WithFinalizer { ~WithFinalizer() { } }
            sealed class WithProperty { public int Value { get; set; } }
            sealed class WithMethod { public int G() { return 1; } }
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
                static int Generic<T>(int x) { return x; }
                static int Main() { {{body}} }
            }
            """;
        var tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(RoslynFrontend.SourceLanguageVersion));
        var compilation = CSharpCompilation.Create(
            "Test",
            [tree],
            ReferenceAssemblies.Net100,
            new CSharpCompilationOptions(OutputKind.ConsoleApplication, nullableContextOptions: NullableContextOptions.Enable));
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
        Assert.All(diagnostics, d => Assert.Equal(DiagnosticCodes.UnsupportedFeature, d.Code));
        return [.. diagnostics.Select(d => d.Message)];
    }
}
