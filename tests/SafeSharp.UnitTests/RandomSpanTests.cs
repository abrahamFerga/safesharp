using System.Globalization;
using System.Text;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>
/// Property test of the rules for spans, see ADR-0050: random methods with spans run on a model that shares nothing with the analysis. It
/// keeps a tree of borrows for each array, as the aliasing models of Rust do. A use of a span ends all others that conflict with it, and the
/// use of one that has ended is an error. No path of an accepted method may have one. Set SAFESHARP_SPAN_SEED and SAFESHARP_SPAN_COUNT for
/// other methods than those of the seeds 0 to 4.
/// </summary>
public class RandomSpanTests
{
    private const int MethodCount = 60;
    private static readonly string[] Exclusive = ["x", "y", "z"];
    private static readonly string[] Shared = ["r", "q"];
    private static readonly string[] Owners = ["a", "b", "p.A", "p.B"];

    private const string Prelude = """
        using System; using SafeSharp;
        sealed class Box { public int[] A = { 1, 2, 3 }; public int[] B = { 4, 5 }; }
        static class Program {
        static Span<int> Rest(Span<int> s) => s.Slice(1);
        static ReadOnlySpan<int> Weak(ReadOnlySpan<int> s) => s;
        static ReadOnlySpan<int> Keep(Span<int> s) => s;
        static ReadOnlySpan<int> Longer(ReadOnlySpan<int> s, ReadOnlySpan<int> t) => s.Length > t.Length ? s : t;
        static Span<int> LongerOf(Span<int> s, Span<int> t) { if (s.Length > t.Length) { return s; } return t; }
        static int Main() => 0;
        """;

    [Fact]
    public void No_path_of_an_accepted_method_uses_a_span_that_has_ended()
    {
        int first = Number("SAFESHARP_SPAN_SEED", 0);
        int accepted = 0;
        int wrong = 0;
        int count = Number("SAFESHARP_SPAN_COUNT", 5);
        for (int seed = first; seed < first + count; seed++)
        {
            var generator = new Generator(new Random(seed));
            var methods = Enumerable.Range(0, MethodCount).Select(_ => generator.Method()).ToArray();
            var source = new StringBuilder(Prelude);
            var starts = new List<int>();
            foreach (var (body, i) in methods.Select((m, i) => (m, i)))
            {
                starts.Add(source.ToString().Count(c => c == '\n') + 2);
                source.Append(CultureInfo.InvariantCulture, $$"""

                    static int F{{i}}(int n) {
                    int[] a = { 1, 2, 3 }; int[] b = { 4, 5, 6 }; Box p = new Box(); Span<int> x = default; Span<int> y = default; Span<int> z = default; ReadOnlySpan<int> r = default; ReadOnlySpan<int> q = default;
                    {{string.Concat(body.Select(s => s.Text))}}
                    return n; }
                    """);
            }

            var errors = RoslynFrontend.Compile("p.cs", $"{source}\n}}").Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            Assert.All(errors, e => Assert.True(e.Code is DiagnosticCodes.MoveWhileBorrowed or DiagnosticCodes.ConflictingBorrow or DiagnosticCodes.EscapingReference or DiagnosticCodes.AccessWhileBorrowed, $"seed {seed}: {e}"));
            var rejected = errors.Select(e => starts.FindLastIndex(s => s <= e.Span!.StartLine)).ToHashSet();
            for (int i = 0; i < methods.Length; i++)
            {
                string? violation = Enumerable.Range(0, 100).Select(path => FindViolation(methods[i], new Random((path * 7919) + i))).FirstOrDefault(v => v is not null);
                if (rejected.Contains(i))
                {
                    wrong += violation is null ? 0 : 1;
                    continue;
                }

                accepted++;
                Assert.True(violation is null, $"seed {seed}, F{i}, {violation}:\n{string.Concat(methods[i].Select(s => s.Text))}");
            }
        }

        // Otherwise the test would say nothing.
        Assert.True(accepted > count * MethodCount / 10, $"{accepted} methods are accepted");
        Assert.True(wrong > count * MethodCount / 10, $"{wrong} rejected methods have a path with a violation");
    }

    private static int Number(string variable, int standard) => int.Parse(Environment.GetEnvironmentVariable(variable) ?? $"{standard}", CultureInfo.InvariantCulture);

    private static string? FindViolation(Statement[] body, Random random)
    {
        try
        {
            new Model(random).Run(body);
        }
        catch (ViolationException violation)
        {
            return violation.Message;
        }
        catch (JumpException)
        {
        }

        return null;
    }

    /// <summary>An expression, and how the model evaluates it. A constant span has no node.</summary>
    private sealed record Expression(string Text, Func<Model, Node?> Run);

    private sealed record Statement(string Text, Action<Model> Run);

    private sealed class ViolationException(string message) : Exception(message);

    /// <summary>For <c>break</c>, <c>continue</c> and <c>return</c>.</summary>
    private sealed class JumpException(string kind) : Exception(kind);

    /// <summary>An array, or a borrow of its parent.</summary>
    /// <param name="Halves">The same object for both halves of a split, and null for all others.</param>
    private sealed record Node(Node? Parent, bool IsExclusive, object? Halves = null)
    {
        public List<Node> Children { get; } = [];

        public bool IsOver { get; set; }

        public bool Equals(Node? other) => ReferenceEquals(this, other);

        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
    }

    private sealed class Model(Random random)
    {
        private readonly Stack<List<Node>> _temporaries = new([[]]);
        private int _steps;

        public Dictionary<string, Node?> Variables { get; } = Owners.ToDictionary(o => o, _ => (Node?)new Node(null, IsExclusive: true));

        public bool Chance(double chance) => random.NextDouble() < chance;

        public void Run(Statement[] block)
        {
            _temporaries.Push([]);
            try
            {
                foreach (var statement in block)
                {
                    if (++_steps > 300)
                    {
                        throw new JumpException("return");
                    }

                    statement.Run(this);
                }
            }
            finally
            {
                _temporaries.Pop().ForEach(Free);
            }
        }

        public void Access(string variable, bool isWrite) => Access(Variables.GetValueOrDefault(variable), isWrite, variable);

        /// <summary>Ends every other borrow of the same elements that conflicts with this access.</summary>
        private static void Access(Node? used, bool isWrite, string what)
        {
            if (used is null)
            {
                return;
            }

            if (used.IsOver)
            {
                throw new ViolationException($"use of {what}");
            }

            End(used, null);
            for (var (node, child) = (used.Parent, used); node is not null; (node, child) = (node.Parent, node))
            {
                End(node, child);
            }

            void End(Node parent, Node? way)
            {
                foreach (var other in parent.Children.Where(c => c != way && (way?.Halves is null || c.Halves != way.Halves)))
                {
                    other.IsOver |= isWrite || other.IsExclusive;
                    End(other, null);
                }
            }
        }

        public Node? Borrow(Node? source, bool isExclusive, string what, object? halves = null)
        {
            if (source is null)
            {
                return null;
            }

            Access(source, isExclusive, what);
            var node = new Node(source, isExclusive, halves);
            source.Children.Add(node);
            return node;
        }

        public Node? BorrowVariable(string variable, bool isExclusive) => Borrow(Variables.GetValueOrDefault(variable), isExclusive, variable);

        public Node? BorrowNew(bool isExclusive)
        {
            var array = new Node(null, IsExclusive: true);
            _temporaries.Peek().Add(array);
            return Borrow(array, isExclusive, "a new array");
        }

        public void Replace(string owner)
        {
            Free(Variables[owner]!);
            Variables[owner] = new Node(null, IsExclusive: true);
        }

        public static void Free(Node node)
        {
            node.IsOver = true;
            node.Children.ForEach(Free);
        }
    }

    private sealed class Generator(Random random)
    {
        private readonly List<string> _owners = [.. Owners];
        private int _names;

        public Statement[] Method() =>
        [
            .. Enumerable.Range(0, random.Next(4, 10)).Select(_ => Next(3)),
            .. Exclusive.Concat(Shared).Where(_ => random.Next(2) == 0).Select(Read),
        ];

        private T Pick<T>(params IReadOnlyList<T> items) => items[random.Next(items.Count)];

        private static Statement Read(string variable) => new($"n += {variable}[0];\n", m => m.Access(variable, isWrite: false));

        private Expression Span(bool isExclusive, bool isSimple = false)
        {
            string variable = Pick(isExclusive ? Exclusive : [.. Exclusive, .. Shared, .. Shared]);
            string owner = Pick(_owners);
            Expression Simple() => Span(isExclusive, isSimple: true);
            switch (random.Next(isSimple ? 7 : 14))
            {
                case 0 or 1:
                    return new(owner, m => m.BorrowVariable(owner, isExclusive));
                case 2:
                    return new($"{variable}.Slice(1)", m => m.BorrowVariable(variable, isExclusive));
                case 3:
                    return new("new int[] { n, n }", m => m.BorrowNew(isExclusive));
                case < 7:
                    return new(variable, m => m.BorrowVariable(variable, isExclusive));
                case 7 or 8:
                    var (first, second) = (Simple(), Simple());
                    return new($"{(isExclusive ? "LongerOf" : "Longer")}({first.Text}, {second.Text})", m =>
                    {
                        // The method uses both, and gives one of them.
                        var (s, t) = (first.Run(m), second.Run(m));
                        m.Borrow(s, isExclusive, "the first argument");
                        m.Borrow(t, isExclusive, "the second argument");
                        return m.Borrow(m.Chance(0.5) ? s : t, isExclusive, "the result");
                    });
                case 9 or 10:
                    var (then, other) = (Pick(_owners), Pick(isExclusive ? Exclusive : Shared));
                    return new($"n % 2 == 0 ? {then}.AsSpan() : {other}", m => m.BorrowVariable(m.Chance(0.5) ? then : other, isExclusive));
                case 11 when !isExclusive:
                    var weak = Span(isExclusive: true, isSimple: true);
                    return new($"Keep({weak.Text})", m => m.Borrow(weak.Run(m), isExclusive: false, "the argument"));
                case 12 when !isExclusive:
                    return new("[1, 2]", _ => null);
                default:
                    var argument = Simple();
                    return new($"{(isExclusive ? "Rest" : "Weak")}({argument.Text})", m => m.Borrow(argument.Run(m), isExclusive, "the argument"));
            }
        }

        private Statement Next(int depth)
        {
            string target = Pick(Exclusive);
            string any = Pick([.. Exclusive, .. Exclusive, .. _owners]);
            switch (random.Next(depth == 0 ? 17 : 26))
            {
                case < 5:
                    var value = Span(isExclusive: true);
                    return new($"{target} = {value.Text};\n", m => m.Variables[target] = value.Run(m));
                case < 9:
                    var (shared, read) = (Pick(Shared), Span(isExclusive: false));
                    return new($"{shared} = {read.Text};\n", m => m.Variables[shared] = read.Run(m));
                case < 11:
                    return new($"{any}[0] = n;\n", m => m.Access(any, isWrite: true));
                case < 14:
                    return Read(Pick([.. Exclusive, .. Shared, .. _owners]));
                case 14:
                    string owner = Pick(_owners);
                    return new($"{owner} = new int[3];\n", m => m.Replace(owner));
                case 15:
                    return new("p = new Box();\n", m =>
                    {
                        m.Replace("p.A");
                        m.Replace("p.B");
                    });
                case 16:
                    var (source, first) = (Pick([.. Exclusive, .. _owners]), Pick([.. Exclusive, "_"]));
                    string second = Pick(Exclusive.Append("_").Where(v => v != first || v == "_").ToArray());
                    return new($"Spans.Split({source}, 1, out {first}, out {second});\n", m =>
                    {
                        var whole = m.BorrowVariable(source, isExclusive: true);
                        var halves = new object();
                        var parts = new[] { m.Borrow(whole, isExclusive: true, source, halves), m.Borrow(whole, isExclusive: true, source, halves) };
                        if (parts[0] is { } lower)
                        {
                            lower.IsOver = false; // Making the second half does not end the first one.
                        }

                        (m.Variables[first], m.Variables[second]) = (parts[0], parts[1]);
                    });
                case < 19:
                    var (then, otherwise) = (Block(depth), Block(depth));
                    return new($"if (n % 3 == 0)\n{{\n{TextOf(then)}}}\nelse\n{{\n{TextOf(otherwise)}}}\n", m => m.Run(m.Chance(0.5) ? then : otherwise));
                case < 23:
                    var body = Block(depth, isLoop: true);
                    return new($"while (n % 5 != 0)\n{{\nn++;\n{TextOf(body)}}}\n", m => Loop(m, body));
                case 23:
                    string array = $"c{_names++}";
                    _owners.Add(array);
                    var inner = Block(depth);
                    _owners.Remove(array);
                    return new($"{{\nint[] {array} = {{ n, 1 }};\n{TextOf(inner)}}}\n", m =>
                    {
                        m.Variables[array] = new Node(null, IsExclusive: true);
                        try
                        {
                            m.Run(inner);
                        }
                        finally
                        {
                            Model.Free(m.Variables[array]!);
                        }
                    });
                case 24:
                    string element = $"e{_names++}";
                    var during = Block(depth);
                    return new($"{{\nref int {element} = ref {any}[0];\n{TextOf(during)}{element} = 2;\n}}\n", m =>
                    {
                        m.Variables[element] = m.BorrowVariable(any, isExclusive: true);
                        m.Run(during);
                        m.Access(element, isWrite: true);
                    });
                default:
                    return Jump("return n", 11);
            }
        }

        private static void Loop(Model model, Statement[] body)
        {
            while (model.Chance(0.6))
            {
                try
                {
                    model.Run(body);
                }
                catch (JumpException jump) when (jump.Message == "break")
                {
                    return;
                }
                catch (JumpException jump) when (jump.Message == "continue")
                {
                }
            }
        }

        private static Statement Jump(string kind, int divisor) => new($"if (n % {divisor} == 0) {{ {kind}; }}\n", m =>
        {
            if (m.Chance(0.4))
            {
                throw new JumpException(kind);
            }
        });

        private Statement[] Block(int depth, bool isLoop = false)
        {
            var statements = Enumerable.Range(0, random.Next(1, 4)).Select(_ => Next(depth - 1)).ToList();
            if (isLoop && random.Next(3) == 0)
            {
                statements.Insert(random.Next(statements.Count + 1), random.Next(2) == 0 ? Jump("break", 7) : Jump("continue", 4));
            }

            return [.. statements];
        }

        private static string TextOf(Statement[] block) => string.Concat(block.Select(s => s.Text));
    }
}
