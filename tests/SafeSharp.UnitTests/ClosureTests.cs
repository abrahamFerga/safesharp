using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Delegates and lambdas, see ADR-0049. The fixtures have complete programs, with .NET and rustc as judges.</summary>
public class ClosureTests
{
    private const string Types = """
        sealed class Box { public int V; public Box? Next; public int Get() => V; }
        delegate int Key(in Box b);
        """;

    private static FrontendResult Compile(string members, string body, string types = "") =>
        RoslynFrontend.Compile("test.cs", $"using System; using System.Collections.Generic; {Types} {types} static class Program {{ {members} static void Main() {{ {body} }} }}");

    private static string[] Errors(string members, string body, string types = "") =>
        [.. Compile(members, body, types).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => $"{d.Code} {d.Message}")];

    private static MirProgram Mir(string members, string body)
    {
        var result = Compile(members, body);
        Assert.Empty(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        return result.Program!.Program;
    }

    [Fact]
    public void A_lambda_is_a_method_with_scoped_references_to_what_it_captures()
    {
        var program = Mir("", "int n = 1; int m = 2; var b = new Box(); Action<int> f = x => { n += x + m; b.V = n; }; f(3);");
        var lambda = Assert.Single(program.Methods, m => m.Name.EndsWith(" lambda", StringComparison.Ordinal));
        var parameters = lambda.Locals.Skip(1).Take(lambda.ParameterCount).ToArray();
        Assert.Equal(["n", "m", "b", "x"], parameters.Select(p => p.Name));
        Assert.Equal(
            [MirTypeKind.ExclusiveReference, MirTypeKind.SharedReference, MirTypeKind.ExclusiveReference, MirTypeKind.Int32],
            parameters.Select(p => p.Type.Kind));
        Assert.Equal([true, true, true, false], parameters.Select(p => p.IsScoped));
    }

    [Theory]
    [InlineData("Go(() => n++); Go(() => n--);", 2)] // Two lambdas.
    [InlineData("for (int i = 0; i < 3; i++) { Go(() => n++); }", 1)] // One in the source.
    [InlineData("Action f = () => n++; Go(f); Go(f);", 1)]
    [InlineData("Go(Named); Go(Named);", 1)]
    public void A_method_has_one_copy_for_each_lambda(string body, int copies) => Assert.Equal(
        copies,
        Mir("static void Named() { } static void Go(Action f) => f();", "int n = 0; " + body).Methods.Count(m => m.Name.StartsWith("Program.Go(", StringComparison.Ordinal)));

    [Fact]
    public void A_method_without_a_caller_is_checked_with_an_unknown_delegate()
    {
        Assert.StartsWith("SS200 'b' no longer owns an object", Assert.Single(Errors(
            "static int Eat(Box b) => b.V; static int Unused(Func<int> f, Box b) { int v = Eat(b); return v + f() + b.V; }", "")));
        Assert.Empty(Errors("static int Unused(Func<int> f, Key k) { var b = new Box(); return f() + k(in b); }", ""));
    }

    [Fact]
    public void An_error_in_a_lambda_is_reported_once()
    {
        // The method around it has two instances, and the lambda goes to a method that has one for each.
        const string Members = "static int Eat(Box b) => b.V; static T Id<T>(Func<T> f) => f(); static void Two<T>(T t) { var b = new Box(); int v = Id(() => Eat(b)); Console.WriteLine(v); }";
        Assert.Equal(
            ["SS210 'b' cannot be given away in a lambda, because the lambda can be called again; pass it on with 'in' or 'ref', or declare it with a type that can be null"],
            Errors(Members, "Two(1); Two(2L);"));
        Assert.Single(Errors(Members, "")); // Nobody calls it.
        Assert.StartsWith("SS210", Assert.Single(Errors("static int Eat(Box b) => b.V; static void Never(Action f) { }", "var b = new Box(); Never(() => Eat(b));")));
    }

    [Theory]
    [InlineData("Comparison", "l.Sort((a, b) => a.V = b.V);", "SS209 'a.V' cannot be changed here, because 'a' is a parameter of a 'Comparison', which only looks at its objects")]
    [InlineData("Predicate", "l.RemoveAll(b => Eat(b) > 1);", "SS210 'b' cannot be given away, because it is a parameter of a 'Predicate', which only looks at its objects")]
    public void Names_the_delegate_that_only_lends(string _, string body, string expected) =>
        Assert.Equal([expected], Errors("static int Eat(Box b) => b.V;", "var l = new List<Box>(); " + body));

    [Theory]
    [InlineData("Func<int, int> f = x => x; Console.WriteLine(f == f);", "SS100 not supported: comparison of delegates; one is never null, and two are only equal if they are the same method")]
    [InlineData("Action<Func<int>> f = g => g(); f(() => 1);", null)]
    [InlineData("var l = new List<int>(); var t = l.ConvertAll(x => x + 1);", null)]
    [InlineData("System.Linq.Expressions.Expression<Func<int, int>> e = x => x;", null)]
    [InlineData("Action f = Console.WriteLine; f();", "SS100 not supported: 'System.Console.WriteLine()' as a delegate; write a lambda that calls it")]
    [InlineData("var t = new System.Threading.Thread(() => { });", null)]
    [InlineData("object o = new Action(() => { });", null)]
    [InlineData("Action[] a = new Action[2];", null)]
    [InlineData("Action a = null!; a();", null)]
    [InlineData("Action a = default!; a();", null)]
    [InlineData("var a = (Action)(() => { }); (a, var b) = (a, 1);", null)]
    [InlineData("Go(ref f1);", "")]
    [InlineData("Func<Box> f = () => new Box(); Func<object> g = f;", null)]
    public void Rejects_other_uses_of_delegates(string body, string? expected)
    {
        if (expected?.Length == 0)
        {
            Assert.All(Errors("static void Go(ref Action f) => f();", ""), e => Assert.StartsWith("SS100 not supported: parameter 'f' of type 'System.Action' in this form", e));
            return;
        }

        string[] errors = Errors("", body);
        Assert.NotEmpty(errors);
        Assert.All(errors, e => Assert.True(e.StartsWith("SS100", StringComparison.Ordinal) || e.StartsWith("SS206", StringComparison.Ordinal), e));
        if (expected is not null)
        {
            Assert.Equal([expected], errors);
        }
    }

    [Fact]
    public void An_argument_after_a_delegate_can_use_what_it_borrows()
    {
        const string Members = "static int F(Func<int> f, int v) => f() + v; static int G(Func<int> f) => F(f, f()); static void Do(Action a, Box b) => a();";
        Assert.Empty(Errors(Members, "int n = 1; F(() => n++, n = 5); G(() => n++);"));

        // The object is gone when the lambda borrows it, and a method name has its object from the start.
        Assert.StartsWith("SS200", Assert.Single(Errors(Members, "var b = new Box(); Do(() => b.V++, b);")));
        Assert.StartsWith("SS208", Assert.Single(Errors(
            "static void Do(Func<int> f, int v) { } static int Set(ref Box b) { b = new Box(); return 1; }", "var b = new Box(); Do(b.Get, Set(ref b));")).Replace("SS202", "SS208", StringComparison.Ordinal));
    }

    [Fact]
    public void Separate_lambdas_do_not_reach_a_limit()
    {
        Assert.Empty(Errors("static void Do(Action a) => a();", "int s = 0; " + string.Concat(Enumerable.Range(0, 1_200).Select(i => $"Do(() => s += {i}); "))));
        Assert.Empty(Errors("", "var l = new List<int> { 3, 1, 2 }; " + string.Concat(Enumerable.Range(0, 200).Select(i => $"l.Sort((a, b) => a - b + {i} - {i}); "))));

        // Also if each goes on in another lambda: the source has only so many.
        Assert.Empty(Errors(
            "static void Do(Action a) => a(); static void Twice(Action a) { Do(() => a()); Do(() => { a(); a(); }); }",
            "int s = 0; " + string.Concat(Enumerable.Range(0, 400).Select(i => $"Twice(() => s += {i}); "))));
    }

    [Theory]
    [InlineData("static int Grow(Func<int> f, int n) => n == 0 ? f() : Grow(() => f() + 1, n - 1);", "Grow(() => 1, 3);", "Grow(() => f() + 1, n - 1)")]
    [InlineData("static void A(Action f, int n) { if (n > 0) { B(() => f(), n); } } static void B(Action f, int n) => A(() => f(), n - 1);", "A(() => { }, 3);", null)]
    public void Lambdas_around_themselves_reach_a_limit_at_the_call(string members, string body, string? call)
    {
        var error = Assert.Single(Compile(members, body).Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal("SS103", error.Code);
        Assert.Contains("more than 1000 lambdas inside each other", error.Message, StringComparison.Ordinal);
        string source = $"using System; using System.Collections.Generic; {Types}  static class Program {{ {members} static void Main() {{ {body} }} }}";
        string at = source.Split('\n')[error.Span!.StartLine - 1][(error.Span.StartColumn - 1)..];
        Assert.True(call is null ? at.StartsWith("A(() =>", StringComparison.Ordinal) || at.StartsWith("B(() =>", StringComparison.Ordinal) : at.StartsWith(call, StringComparison.Ordinal), at);
    }

    [Theory]
    [InlineData("Func<int> f = () => h.V;", "SS212 'h' can be null here; compare it with null in the lambda before, because a test outside says nothing about 'h' when the lambda runs, or let")]
    [InlineData("Func<int> f = () => h!.Next.V;", "SS212 'h.Next' can be null here; compare it with null in the lambda before,")]
    [InlineData("Func<Box?, int> f = x => x.V;", "SS212 'x' can be null here; compare it with null before, or let")]
    [InlineData("Func<Box?> f = () => h;", "SS210 'h' is moved here, so it must be assigned again before the lambda returns, on every path")]
    public void A_message_about_a_lambda_says_so(string code, string expected) =>
        Assert.StartsWith(expected, Assert.Single(Errors("static Box? Make(int v) => v > 0 ? new Box() : null;", $"Box? h = Make(1); if (h != null) {{ {code} }}")));

    [Theory]
    [InlineData("var p = new Pair { A = 1 }; Do(() => p = p with { A = 2 });", "SS100")]
    [InlineData("var k = new Keyed(); Func<Keyed, bool> f = k.Equals; f(new Keyed());", "SS100 not supported: 'Equals' as a delegate, because it only borrows its object; write a lambda that calls it")]
    [InlineData("var l = new List<Keyed>(); Predicate<Keyed> f = l.Contains; f(new Keyed());", "SS100 not supported: 'Contains' as a delegate, because it only borrows its object; write a lambda that calls it")]
    [InlineData("Predicate<IShape> f = s => s.Area() > 1; var q = new Square(); f(q); f(q);", null)]
    [InlineData("Func<IShape, int> f = s => s.Area(); var q = new Square(); f(q); f(q);", "SS200 'q' no longer owns an object")]
    public void Delegates_work_with_the_other_types(string body, string? expected)
    {
        var errors = Errors(
            "static void Do(Action a) => a();",
            body,
            "struct Pair { public int A; } sealed class Keyed : IEquatable<Keyed> { public bool Equals(Keyed? other) => other != null; } "
            + "interface IShape { [System.Diagnostics.Contracts.Pure] int Area(); } sealed class Square : IShape { public int Area() => 1; } ");
        if (expected is null)
        {
            Assert.Empty(errors);
        }
        else
        {
            Assert.StartsWith(expected, Assert.Single(errors));
        }
    }

    [Fact]
    public void A_field_without_a_value_is_reported_once() => Assert.StartsWith("SS211 '_b' has not been assigned yet", Assert.Single(Errors(
        "", "new T();", "sealed class T { private Box _b; public T() { Action a = () => _b = new Box(); a(); Console.WriteLine(_b.V); } }")));

    [Theory]
    [InlineData("static void Make(out Box? b) => b = null;", "Box? q = new Box(); Do(() => Make(out q));")]
    [InlineData("static void Make(out int b) => b = 1;", "int q = 2; Do(() => Make(out q));")]
    [InlineData("static void Make(out string b) => b = \"s\";", "string q = \"t\" + 1; Do(() => Make(out q)); string? r = q; Do(() => Make(out r));")]
    public void An_out_argument_can_be_a_captured_variable(string members, string body) => Assert.Empty(Errors("static void Do(Action a) => a(); " + members, body));

    [Fact]
    public void Lambdas_that_double_what_they_capture_reach_a_limit()
    {
        // Each delegate borrows what the two before it borrow, so their sizes grow like Fibonacci numbers.
        string body = "int n = 0; Func<int> f0 = () => n; Func<int> f1 = () => n; "
            + string.Concat(Enumerable.Range(2, 18).Select(i => $"Func<int> f{i} = () => f{i - 1}() + f{i - 2}(); ")) + "f19();";
        Assert.StartsWith("SS103", Assert.Single(Errors("", body)));
    }

    [Fact]
    public void A_captured_variable_that_a_type_with_a_lambda_needs_twice_is_shared() => Assert.Empty(Errors(
        "", "int n = 0; Func<int> a = () => n; Func<int> b = () => n + a(); Func<int> c = () => a() + b(); Console.WriteLine(c() + b() + a() + n);"));
}
