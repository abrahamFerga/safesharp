using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Property test: random well-typed, terminating M1 programs behave identically under .NET, native O0 and native O3.
/// Set SAFESHARP_FUZZ_SEED and SAFESHARP_FUZZ_COUNT to explore other programs; failures report seed and source.
/// </summary>
public class RandomProgramTests
{
    [Fact]
    public void Random_programs_agree_on_every_target()
    {
        int firstSeed = Setting("SAFESHARP_FUZZ_SEED", 1);
        int count = Setting("SAFESHARP_FUZZ_COUNT", 40);
        var failures = new ConcurrentBag<string>();
        var managedResults = new ConcurrentBag<string>();

        Parallel.For(
            firstSeed,
            firstSeed + count,
            new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) },
            seed =>
            {
                string source = new ProgramGenerator(seed).Generate();
                using var directory = new TempDirectory();
                var result = DifferentialResult.Run(directory.Write("Program.cs", source));
                managedResults.Add(result.Managed);
                if (!result.Managed.StartsWith("exit ", StringComparison.Ordinal)
                    || result.NativeO0 != result.Managed
                    || result.NativeO3 != result.Managed)
                {
                    failures.Add($"seed {seed}: {result}\n{source}");
                }
            });

        Assert.True(failures.IsEmpty, string.Join("\n\n", failures.Take(3)));

        // Guards against a generator whose programs all compute the same trivial value.
        Assert.True(count < 10 || managedResults.Distinct().Count() > count / 2, "generated programs are not diverse");
    }

    internal static int Setting(string name, int defaultValue) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? int.Parse(value, CultureInfo.InvariantCulture) : defaultValue;
}

/// <summary>
/// Generates only programs inside the subset. Loops are bounded by counters that generated code never assigns, and
/// calls inside loops target loop-free methods, so every program terminates quickly. Arithmetic always has at least one
/// non-constant operand, because C# rejects overflowing constant expressions.
/// </summary>
internal sealed class ProgramGenerator(int seed)
{
    private const int MaxExpressionDepth = 4;

    private static readonly string[] IntLiterals =
        ["0", "1", "-1", "2", "3", "7", "31", "255", "65536", "46341", "2147483647", "-2147483647", "-2147483648", "0x7F", "1_000"];

    private readonly Random _random = new(seed);
    private readonly StringBuilder _text = new();
    private readonly List<Method> _methods = [];
    private readonly List<Variable> _scope = [];
    private int _nextName;
    private int _loopDepth;
    private bool _leaf;
    private string _returnType = "int";

    private sealed record Method(string Name, string ReturnType, string[] Parameters, bool IsLeaf);

    private sealed record Variable(string Name, string Type, bool Assignable);

    public string Generate()
    {
        _text.Append("static class Program\n{\n");
        int count = _random.Next(3, 7);
        for (int i = 0; i < count; i++)
        {
            GenerateMethod(new Method(
                $"F{i}",
                Pick("int", "int", "bool"),
                [.. Enumerable.Range(0, _random.Next(1, 4)).Select(_ => Pick("int", "int", "bool"))],
                IsLeaf: i < 2));
        }

        _text.Append("    static int Main()\n    {\n        int h = 17;\n");
        _scope.Clear();
        _scope.Add(new Variable("h", "int", Assignable: true));
        foreach (var method in _methods.ToArray())
        {
            for (int i = 0; i < 3; i++)
            {
                string call = $"{method.Name}({string.Join(", ", method.Parameters.Select(Literal))})";
                string statement = method.ReturnType == "int" ? $"h = h * 31 + {call};" : $"if ({call}) h = h * 31 + 1; else h = h * 37;";
                _text.Append($"        {statement}\n");
            }
        }

        _text.Append("        return h;\n    }\n}\n");
        return _text.ToString();
    }

    private void GenerateMethod(Method method)
    {
        _scope.Clear();
        _leaf = method.IsLeaf;
        _returnType = method.ReturnType;
        var parameters = method.Parameters.Select((type, i) => new Variable($"p{i}", type, Assignable: true)).ToArray();
        _scope.AddRange(parameters);
        _text.Append($"    static {method.ReturnType} {method.Name}({string.Join(", ", parameters.Select(p => $"{p.Type} {p.Name}"))})\n    {{\n");
        Declare("int", 2, Literal("int")); // Literals, because a variable of each type may not be in scope yet.
        Declare("bool", 2, Literal("bool"));
        Statements(2, _random.Next(3, 8));
        _text.Append($"        return {Expression(_returnType, 0)};\n    }}\n");
        _methods.Add(method);
    }

    private void Declare(string type, int indent, string initializer)
    {
        string name = $"v{_nextName++}";
        Line(indent, $"{(_random.Next(3) == 0 ? "var" : type)} {name} = {initializer};");
        _scope.Add(new Variable(name, type, Assignable: true));
    }

    private void Statements(int indent, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Statement(indent);
        }
    }

    private void Block(int indent, int count, string? last = null)
    {
        int scope = _scope.Count;
        Line(indent, "{");
        Statements(indent + 1, count);
        if (last is not null)
        {
            Line(indent + 1, last);
        }

        Line(indent, "}");
        _scope.RemoveRange(scope, _scope.Count - scope);
    }

    private void Statement(int indent)
    {
        bool canNest = indent < 5;
        switch (_random.Next(10))
        {
            case 0:
                string declared = Pick("int", "bool");
                Declare(declared, indent, Expression(declared, 1));
                break;

            case 1 or 2 when canNest:
                Line(indent, $"if ({Expression("bool", 1)})");
                Block(indent, _random.Next(1, 4), last: _random.Next(6) == 0 ? $"return {Expression(_returnType, 2)};" : null);
                if (_random.Next(2) == 0)
                {
                    Line(indent, "else");
                    Block(indent, _random.Next(1, 3));
                }

                break;

            case 3 or 4 when canNest && !_leaf && _loopDepth < 2:
                string counter = $"i{_nextName++}";
                Line(indent, $"int {counter} = 0;");
                _scope.Add(new Variable(counter, "int", Assignable: false));
                _loopDepth++; // The condition also runs once per iteration.
                string bound = $"{counter} < {_random.Next(1, 8)}";
                Line(indent, $"while ({(_random.Next(2) == 0 ? bound : $"{bound} && {Expression("bool", 2)}")})");
                Block(indent, _random.Next(1, 4), last: $"{counter} = {counter} + 1;");
                _loopDepth--;
                break;

            default:
                string type = Pick("int", "int", "bool");
                Line(indent, $"{AssignableVariable(type)} = {Expression(type, 0)};");
                break;
        }
    }

    private string Expression(string type, int depth) => type == "int" ? IntExpression(depth, allowConstant: true) : BoolExpression(depth);

    /// <summary>Compound expressions are parenthesized, which also avoids the generic-call ambiguity of <c>F(a &lt; b, c &gt; (d))</c>.</summary>
    private string IntExpression(int depth, bool allowConstant)
    {
        if (depth >= MaxExpressionDepth)
        {
            return allowConstant && _random.Next(2) == 0 ? Literal("int") : ReadableVariable("int");
        }

        switch (_random.Next(9))
        {
            case 0 when allowConstant:
                return Literal("int");
            case 1 or 2:
                return ReadableVariable("int");
            case 3:
                return $"(-{IntExpression(depth + 1, allowConstant: false)})";
            case 4:
                return $"({AssignableVariable("int")} = {IntExpression(depth + 1, allowConstant: true)})";
            case 5 when Call("int", depth) is { } call:
                return call;
            default:
                bool constantLeft = _random.Next(2) == 0;
                string left = IntExpression(depth + 1, constantLeft);
                string right = IntExpression(depth + 1, !constantLeft);
                return $"({left} {Pick("+", "-", "*")} {right})";
        }
    }

    private string BoolExpression(int depth)
    {
        if (depth >= MaxExpressionDepth)
        {
            return ReadableVariable("bool");
        }

        switch (_random.Next(10))
        {
            case 0:
                return Literal("bool");
            case 1:
                return ReadableVariable("bool");
            case 2:
                return $"(!{BoolExpression(depth + 1)})";
            case 3:
                return $"({AssignableVariable("bool")} = {BoolExpression(depth + 1)})";
            case 4:
                return $"({BoolExpression(depth + 1)} {Pick("==", "!=")} {BoolExpression(depth + 1)})";
            case 5 or 6:
                return $"({BoolExpression(depth + 1)} {Pick("&&", "||")} {BoolExpression(depth + 1)})";
            case 7 when Call("bool", depth) is { } call:
                return call;
            default:
                string left = IntExpression(depth + 1, allowConstant: true);
                return $"({left} {Pick("<", "<=", ">", ">=", "==", "!=")} {IntExpression(depth + 1, allowConstant: true)})";
        }
    }

    private string? Call(string returnType, int depth)
    {
        var candidates = _methods.Where(m => m.ReturnType == returnType && (_loopDepth == 0 || m.IsLeaf)).ToArray();
        if (_leaf || candidates.Length == 0)
        {
            return null;
        }

        var method = candidates[_random.Next(candidates.Length)];
        return $"{method.Name}({string.Join(", ", method.Parameters.Select(p => Expression(p, depth + 1)))})";
    }

    private string ReadableVariable(string type) => PickVariable(_scope.Where(v => v.Type == type));

    private string AssignableVariable(string type) => PickVariable(_scope.Where(v => v.Type == type && v.Assignable));

    private string PickVariable(IEnumerable<Variable> variables)
    {
        var candidates = variables.ToArray();
        return candidates[_random.Next(candidates.Length)].Name;
    }

    private string Literal(string type) => type == "int" ? Pick(IntLiterals) : Pick("true", "false");

    private string Pick(params string[] choices) => choices[_random.Next(choices.Length)];

    private void Line(int indent, string line) => _text.Append(' ', indent * 4).Append(line).Append('\n');
}
