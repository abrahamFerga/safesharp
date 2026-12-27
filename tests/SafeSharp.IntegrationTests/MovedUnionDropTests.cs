using System.Collections.Immutable;
using System.Text.Json;
using System.Text.RegularExpressions;
using SafeSharp.Analysis;
using SafeSharp.Backend.LLVM;
using SafeSharp.IR;
using static SafeSharp.IntegrationTests.MovedStructDropTests;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Native code for unions with objects (ADR-0030, section 8), from MIR written by hand. In MIR, such a union is a struct with a tag and a
/// field for each case. Nothing in MIR connects the two, so the most important question is what a wrong tag can do: it must end in a
/// wrong number or in status 134, never in a double free, a leak or a use after free.
/// </summary>
public class MovedUnionDropTests
{
    private const int LongList = 1_000_000;

    public static TheoryData<OptimizationLevel> Levels => [OptimizationLevel.O0, OptimizationLevel.O3];

    // class Node { int V; Node? Next; }  struct Good { Node? Value; int Count; string? Name; }  struct Bad { int Code; string? Text; }
    // union U(Good, Bad, Node, Pair);  class Pair { int V; U Left; U Right; }
    internal static readonly MirType Text = Maybe(MirType.String);
    internal static readonly MirType Node = Class(0);
    internal static readonly MirType Good = MirType.Struct(new ClassId(1));
    internal static readonly MirType Bad = MirType.Struct(new ClassId(2));
    internal static readonly MirType U = MirType.Struct(new ClassId(3));
    internal static readonly MirType Pair = Class(4);

    internal static readonly ImmutableArray<MirClass> Types = Classes(
        ("Node", false, [MirType.Int32, Maybe(Node)]),
        ("Good", true, [Maybe(Node), MirType.Int32, Text]),
        ("Bad", true, [MirType.Int32, Text]),
        ("U", true, [MirType.Int32, Good, Bad, Maybe(Node), Maybe(Pair)]),
        ("Pair", false, [MirType.Int32, U, U]));

    /// <summary>The objects in what <see cref="MakeUnion"/> creates for each case.</summary>
    private static readonly int[] ObjectsOf = [0, 2, 1, 1, 3];

    private static MirOperand NewNode(Body b, int number) => Move(b.Wrap(b.Construct(Node, Number(number), new MirOperand.ConstNull(Maybe(Node)))));

    /// <summary>A union with one case. Its number is 5, 6, 7 or 8.</summary>
    private static LocalId MakeUnion(Body b, int filled, int tag)
    {
        MirOperand good = new MirOperand.ConstZero(Good), bad = new MirOperand.ConstZero(Bad), node = new MirOperand.ConstNull(Maybe(Node)), pair = new MirOperand.ConstNull(Maybe(Pair));
        switch (filled)
        {
            case 1:
                good = Move(b.Construct(Good, NewNode(b, 1), Number(5), b.String()));
                break;
            case 2:
                bad = Move(b.Construct(Bad, Number(6), b.String()));
                break;
            case 3:
                node = NewNode(b, 7);
                break;
            case 4:
                var left = MakeUnion(b, 3, 3);
                var right = MakeUnion(b, 2, 2);
                pair = Move(b.Wrap(b.Construct(Pair, Number(8), Move(left), Move(right))));
                break;
        }

        return b.Construct(U, Number(tag), good, bad, node, pair);
    }

    private static void AddNumber(Body b, int number) =>
        b.Assign(LocalId.Return, new MirRvalue.Binary(MirBinaryOperator.Add, new MirOperand.Copy(new Place(LocalId.Return)), Number(number)));

    private static LocalId Is(Body b, Place union, int tag) =>
        b.Set(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.Equal, new MirOperand.Copy(union.Field(new FieldId(0))), Number(tag)));

    /// <summary>What the frontend writes for the variable of a pattern, before the analyses. Adds the number of the case.</summary>
    private static void Match(Body b, LocalId union, int tag, bool owns)
    {
        var place = At(union, tag);
        if (tag == 2)
        {
            var copy = b.Set(Bad, new MirRvalue.Share(place)); // Has no object.
            b.Add(copy, 0);
            b.End(copy);
        }
        else if (!owns)
        {
            var type = tag == 1 ? Good : tag == 3 ? Node : Pair;
            var lent = b.Set(MirType.Reference(type, isExclusive: false, isLent: tag > 2), new MirRvalue.Borrow(tag > 2 ? place.NonNull(isTrusted: true) : place, IsExclusive: false, IsLent: tag > 2));
            b.Add(new Place(lent).Referent().Field(new FieldId(tag == 1 ? 1 : 0)));
        }
        else
        {
            var whole = b.Set(U, Use(Move(union)));
            var variable = tag == 1
                ? b.Set(Good, new MirRvalue.Take(At(whole, 1)))
                : b.Set(tag == 3 ? Node : Pair, new MirRvalue.Unwrap(b.Set(Maybe(tag == 3 ? Node : Pair), new MirRvalue.Take(At(whole, tag))), IsTrusted: true));
            b.End(whole);
            b.Add(variable, tag == 1 ? 1 : 0);
            b.End(variable);
        }
    }

    /// <summary>Each case with each tag, and each way to read what the tag says.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void A_wrong_tag_gives_a_wrong_number_or_ends_the_program(OptimizationLevel level) =>
        Load.ForEach(
            from filled in Enumerable.Range(0, 5) from tag in Enumerable.Range(0, 6) from owns in new[] { false, true } select (filled, tag, owns),
            t =>
            {
                var (filled, tag, owns) = t;
                var b = new Body("Main()", MirType.Int32);
                var union = MakeUnion(b, filled, tag);
                for (int pattern = 1; pattern <= 4; pattern++)
                {
                    int tested = pattern;
                    b.If(Is(b, new Place(union), tested), () =>
                    {
                        Match(b, union, tested, owns);
                        if (owns && tested != 2)
                        {
                            b.Assign(union, Use(new MirOperand.ConstZero(U)));
                        }
                    });
                }

                b.End(union);
                var program = Elaborate(Program(Types, b));
                if (tag is 3 or 4 && tag != filled)
                {
                    ExpectUnexpectedNull(level, program); // The case is null, although its type in C# has no '?'.
                }
                else
                {
                    Expect(tag == filled && tag > 0 ? 4 + tag : 0, ObjectsOf[filled], level, program);
                }
            });

    /// <summary>
    /// Why an owning variable takes the whole union (rule 12). Here only the case leaves, and the tag stays. Then the pattern matches a second
    /// time, but C# still has the object there. The memory stays right all the same.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Taking_only_the_case_leaves_a_tag_that_lies(OptimizationLevel level)
    {
        // A struct: the second time, its number is 0 instead of 5.
        var b = new Body("Main()", MirType.Int32);
        var union = MakeUnion(b, 1, 1);
        for (int i = 0; i < 2; i++)
        {
            b.If(Is(b, new Place(union), 1), () =>
            {
                AddNumber(b, 20);
                var good = b.Set(Good, new MirRvalue.Take(At(union, 1)));
                b.Add(good, 1);
                b.Drop(good);
            });
        }

        b.Drop(union);
        Expect(20 + 5 + 20, 2, level, Program(Types, b));

        // An object: the second time, the program ends.
        b = new Body("Main()", MirType.Int32);
        union = MakeUnion(b, 3, 3);
        for (int i = 0; i < 2; i++)
        {
            b.If(Is(b, new Place(union), 3), () =>
            {
                var node = b.Set(Node, new MirRvalue.Unwrap(b.Set(Maybe(Node), new MirRvalue.Take(At(union, 3))), IsTrusted: true));
                b.Add(node, 0);
                b.Drop(node);
            });
        }

        b.Drop(union);
        ExpectUnexpectedNull(level, Program(Types, b));

        // The whole union: zero stays in a place that is no local, so no pattern matches again.
        b = new Body("Main()", MirType.Int32);
        var pair = b.Construct(Pair, Number(8), Move(MakeUnion(b, 3, 3)), new MirOperand.ConstZero(U));
        for (int i = 0; i < 2; i++)
        {
            b.If(Is(b, At(pair, 1), 3), () =>
            {
                AddNumber(b, 20);
                var whole = b.Set(U, new MirRvalue.Take(At(pair, 1)));
                var node = b.Set(Node, new MirRvalue.Unwrap(b.Set(Maybe(Node), new MirRvalue.Take(At(whole, 3))), IsTrusted: true));
                b.Drop(whole);
                b.Add(node, 0);
                b.Drop(node);
            });
        }

        b.Drop(pair);
        Expect(20 + 7, 2, level, Program(Types, b));
    }

    /// <summary>A union without recursion, so that it has a function of its own whatever the emitter does with groups of classes.</summary>
    [Fact]
    public void Dropping_a_union_looks_at_every_case_and_not_at_the_tag()
    {
        MirType leaf = Class(0), other = Class(1), data = MirType.Struct(new ClassId(2)), union = MirType.Struct(new ClassId(3));
        var classes = Classes(
            ("Leaf", false, [MirType.Int32]), ("Other", false, [Maybe(leaf)]), ("Data", true, [MirType.Int32, Maybe(leaf)]), ("Union", true, [MirType.Int32, data, MirType.Int32, Maybe(leaf), Maybe(other)]));
        var b = new Body("Main()", MirType.Int32);
        b.Drop(b.Set(union, Use(new MirOperand.ConstZero(union))));

        string drop = Function(Emit(Program(classes, b)), "drop Union");

        Assert.DoesNotContain("%field0", drop);
        Assert.DoesNotContain("%field2", drop);
        Assert.All([1, 3, 4], field => Assert.Contains($"%field{field}", drop, StringComparison.Ordinal));
        Assert.DoesNotContain("i32", drop.Replace("i32 0", "", StringComparison.Ordinal));
        Assert.DoesNotContain("switch", drop);
    }

    /// <summary>
    /// Even if several cases have something at once, which only a bug could do, each object is freed once.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Several_cases_at_once_are_all_freed(OptimizationLevel level)
    {
        for (int tag = 0; tag <= 5; tag++)
        {
            var b = new Body("Main()", MirType.Int32);
            var good = b.Construct(Good, NewNode(b, 1), Number(5), b.String());
            var bad = b.Construct(Bad, Number(6), b.String());
            var pair = b.Construct(Pair, Number(8), Move(MakeUnion(b, 3, 1)), Move(MakeUnion(b, 1, 3)));
            var union = b.Construct(U, Number(tag), Move(good), Move(bad), NewNode(b, 7), Move(b.Wrap(pair)));
            b.Drop(b.Call(1, U, Move(union)));
            Expect(0, 2 + 1 + 1 + 1 + 1 + 2, level, Program(Types, b, Pass(1, U)));
        }
    }

    /// <summary>How a list goes on: in a class case, in a struct case, or in one of several, always with this tag.</summary>
    public static TheoryData<string, int, OptimizationLevel> Lists
    {
        get
        {
            var data = new TheoryData<string, int, OptimizationLevel>();
            foreach (var level in new[] { OptimizationLevel.O0, OptimizationLevel.O3 })
            {
                data.Add("Cell", 1, level);
                data.Add("Cell", 0, level); // The wrong tag.
                data.Add("Held", 2, level);
                data.Add("Left", 3, level);
                data.Add("Right", 3, level);
                data.Add("Right", 1, level);
                data.Add("Mixed", 3, level);
            }

            return data;
        }
    }

    /// <summary>
    /// union L(Cell, Held, Tree);  class Cell { L Next; int V; }  struct Held { int K; Cell? Value; }  class Tree { L Left; int V; L Right; }
    /// </summary>
    private static MirProgram ListProgram(string way, int tag, int length)
    {
        MirType cell = Class(0), held = MirType.Struct(new ClassId(1)), tree = Class(2), union = MirType.Struct(new ClassId(3));
        var classes = Classes(
            ("Cell", false, [union, MirType.Int32]), ("Held", true, [MirType.Int32, Maybe(cell)]), ("Tree", false, [union, MirType.Int32, union]),
            ("L", true, [MirType.Int32, Maybe(cell), held, Maybe(tree)]));
        MirOperand noCell = new MirOperand.ConstNull(Maybe(cell)), noHeld = new MirOperand.ConstZero(held), noTree = new MirOperand.ConstNull(Maybe(tree)), empty = new MirOperand.ConstZero(union);
        var b = new Body("Main()", MirType.Int32);
        var list = b.Set(union, Use(empty));
        LocalId InCell() => b.Construct(union, Number(tag), Move(b.Wrap(b.Construct(cell, Move(list), Number(1)))), noHeld, noTree);
        LocalId InTree(bool isLeft) => b.Construct(union, Number(tag), noCell, noHeld, Move(b.Wrap(isLeft ? b.Construct(tree, Move(list), Number(1), empty) : b.Construct(tree, empty, Number(1), Move(list)))));
        b.Repeat(length, () =>
        {
            switch (way)
            {
                case "Cell":
                    b.Assign(list, Use(Move(InCell())));
                    break;
                case "Held":
                    var inHeld = b.Construct(held, Number(1), Move(b.Wrap(b.Construct(cell, Move(list), Number(1)))));
                    b.Assign(list, Use(Move(b.Construct(union, Number(tag), noCell, Move(inHeld), noTree))));
                    break;
                case "Mixed":
                    b.Assign(list, Use(Move(InTree(isLeft: true))));
                    b.Assign(list, Use(Move(InCell())));
                    b.Assign(list, Use(Move(InTree(isLeft: false))));
                    break;
                default:
                    b.Assign(list, Use(Move(InTree(way == "Left"))));
                    break;
            }
        });
        b.Drop(list);
        return Program(classes, b);
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public void Lists_through_unions_are_freed_exactly_once(string way, int tag, OptimizationLevel level) =>
        Expect(0, way == "Mixed" ? 900 : 300, level, ListProgram(way, tag, 300));

    [Theory]
    [MemberData(nameof(Lists))]
    public void Freeing_a_long_list_through_unions_needs_no_stack(string way, int tag, OptimizationLevel level)
    {
        var result = CheckedHeap.Execute(Emit(ListProgram(way, tag, LongList)), level);

        Assert.Equal((0, ""), (result.ExitCode, result.StandardError));
    }

    /// <summary>
    /// Program 5 of part C of the contract: each round takes the node out of the union, and the union gets the next one. A loop that is over
    /// too early or too late gives another number.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void A_loop_takes_a_chain_out_of_a_union(OptimizationLevel level)
    {
        var b = new Body("Main()", MirType.Int32);
        var chain = b.Set(Maybe(Node), Use(new MirOperand.ConstNull(Maybe(Node))));
        b.Repeat(5, () => b.Assign(chain, new MirRvalue.Wrap(b.Construct(Node, Number(3), Move(chain)))));
        var union = b.Construct(U, Number(3), new MirOperand.ConstZero(Good), new MirOperand.ConstZero(Bad), Move(chain), new MirOperand.ConstNull(Maybe(Pair)));
        b.Repeat(8, () => b.If(Is(b, new Place(union), 3), () =>
        {
            var whole = b.Set(U, Use(Move(union)));
            var node = b.Set(Node, new MirRvalue.Unwrap(b.Set(Maybe(Node), new MirRvalue.Take(At(whole, 3))), IsTrusted: true));
            b.End(whole);
            b.Add(node, 0);
            var next = b.Set(Maybe(Node), new MirRvalue.Take(At(node, 1)));
            b.If(b.Set(MirType.Bool, new MirRvalue.IsNull(new Place(next))),
                () => b.Assign(union, Use(Move(MakeUnion(b, 2, 2)))),
                () => b.Assign(union, new MirRvalue.Construct(U.Class, [Number(3), new MirOperand.ConstZero(Good), new MirOperand.ConstZero(Bad), Move(next), new MirOperand.ConstNull(Maybe(Pair))])));
            b.End(next);
            b.End(node);
        }));
        b.End(union);

        Expect(15, 5 + 1, level, Elaborate(Program(Types, b)));
    }

    public static TheoryData<int> Seeds => [.. Enumerable.Range(0, 16)];

    /// <summary>Random programs with patterns, half of them with some wrong tags.</summary>
    [Theory]
    [MemberData(nameof(Seeds))]
    public void Random_programs_with_unions_free_each_object_exactly_once(int seed)
    {
        for (int i = 0; i < 4; i++)
        {
            var random = new MovedUnionPrograms(new Random((seed * 4) + i), hasWrongTags: i % 2 == 1);
            var program = Elaborate(random.Program);
            foreach (var level in new[] { OptimizationLevel.O0, OptimizationLevel.O3 })
            {
                if (random.HasFailed)
                {
                    ExpectUnexpectedNull(level, program);
                }
                else
                {
                    Expect(random.Status, random.Allocated, level, program);
                }
            }
        }
    }

    [Fact]
    public void Random_programs_with_unions_reach_every_operation()
    {
        var right = Enumerable.Range(0, 32).Select(s => new MovedUnionPrograms(new Random(2 * s), hasWrongTags: false)).ToArray();
        var wrong = Enumerable.Range(0, 32).Select(s => new MovedUnionPrograms(new Random((2 * s) + 1), hasWrongTags: true)).ToArray();

        Assert.DoesNotContain(right, r => r.HasFailed);
        Assert.InRange(wrong.Count(r => r.HasFailed), 5, 27);
        var uses = right.SelectMany(r => r.Uses).CountBy(u => u).ToDictionary();
        Assert.True(uses.Count == 12 && uses.Values.All(c => c > 10), string.Join(", ", uses));
    }

    /// <summary>The place of a move helps the frontend. What a user or a tool sees stays as it was.</summary>
    [Fact]
    public void Diagnostics_show_the_place_of_a_move_only_in_the_message()
    {
        using var directory = new TempDirectory();
        directory.Write("p.cs", """
            sealed class Node { }
            static class Program
            {
                static void Eat(Node node) { }

                static void Main()
                {
                    var node = new Node();
                    Eat(node);
                    Eat(node);
                }
            }
            """);

        var text = SafeSharpCli.RunIn(directory.Root, "check", "p.cs");
        var json = SafeSharpCli.RunIn(directory.Root, "check", "p.cs", "--diagnostics-format", "json");

        const string Message = "'node' no longer owns an object; it was moved at line 9, column 13; to keep it, let the method take it with 'in' or 'ref'";
        Assert.Contains($"p.cs(10,13): error SS200: {Message}", text.StandardError, StringComparison.Ordinal);
        using var document = JsonDocument.Parse(json.StandardOutput);
        var diagnostic = Assert.Single(document.RootElement.GetProperty("diagnostics").EnumerateArray());
        Assert.Equal(["code", "endColumn", "endLine", "file", "message", "severity", "startColumn", "startLine"], diagnostic.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(Message, diagnostic.GetProperty("message").GetString());
    }

    private static void ExpectUnexpectedNull(OptimizationLevel level, MirProgram program)
    {
        var run = CheckedHeap.RunModule(Emit(program), level);

        Assert.Equal(134, run.Process.ExitCode);
        Assert.Contains("unexpected null; this is a bug of SafeSharp", run.Process.StandardError, StringComparison.Ordinal);
    }

    /// <summary>What the compiler does with a lowered program that has no errors.</summary>
    private static MirProgram Elaborate(MirProgram lowered)
    {
        Assert.Empty(MirVerifier.CheckLowered(lowered));
        var program = ReferenceLiveness.Run(lowered);
        var ownership = OwnershipAnalysis.Run(program);
        Assert.Empty(ownership.Diagnostics);
        Assert.Empty(BorrowAnalysis.Run(program));
        Assert.Empty(NullAnalysis.Run(program));
        return ownership.Program!;
    }
}

/// <summary>
/// Random programs with patterns on unions, in MIR as the frontend writes it, before the analyses. Next to the code, this keeps what each
/// union has when the code runs, so it knows what the program reads and how many objects it creates.
/// </summary>
internal sealed class MovedUnionPrograms
{
    private static readonly MirType Node = MovedUnionDropTests.Node;
    private static readonly MirType Good = MovedUnionDropTests.Good;
    private static readonly MirType Bad = MovedUnionDropTests.Bad;
    private static readonly MirType U = MovedUnionDropTests.U;
    private static readonly MirType Pair = MovedUnionDropTests.Pair;

    private readonly Random _random;
    private readonly bool _hasWrongTags;
    private readonly bool _hasWrongUses;
    private readonly Body _main = new("Main()", MirType.Int32);
    private readonly List<(LocalId Local, Parts Value)> _unions = [];

    /// <summary>Whether the code that is written now runs. It does not in the way of a pattern that another case takes, or after a failure.</summary>
    private bool _runs = true;
    private int _sum;

    /// <summary>The fields of an object or struct: numbers, other parts, or null. A string is <see cref="Text"/>.</summary>
    private sealed record Parts(object?[] Fields);

    private static readonly object Text = new();

    /// <param name="hasWrongTags">Whether some unions have the tag of another case, or one that no case has.</param>
    /// <param name="hasWrongUses">Whether some patterns use the union while or after its case is somewhere else, so that the analyses report it.</param>
    public MovedUnionPrograms(Random random, bool hasWrongTags, bool hasWrongUses = false)
    {
        (_random, _hasWrongTags, _hasWrongUses) = (random, hasWrongTags, hasWrongUses);
        for (int step = 0; step < 12; step++)
        {
            Step();
        }

        foreach (var (local, _) in _unions)
        {
            _main.End(local);
        }

        _main.Assign(LocalId.Return, new MirRvalue.Binary(MirBinaryOperator.And, new MirOperand.Copy(new Place(LocalId.Return)), Number(63)));
        Program = Program(MovedUnionDropTests.Types, _main, Pass(1, U), Exchange(2, U));
    }

    public MirProgram Program { get; }

    /// <summary>Whether a class case is null where the tag names it.</summary>
    public bool HasFailed { get; private set; }

    public int Allocated { get; private set; }

    public int Status => _sum & 63;

    public List<string> Uses { get; } = [];

    /// <summary>The same program with names and with a line for every statement, as diagnostics need them.</summary>
    public MirProgram WithSource()
    {
        int line = 0;
        return Program with
        {
            Methods = [.. Program.Methods.Select(m => m with
            {
                Locals = [.. m.Locals.Select(l => l.Kind == MirLocalKind.Temporary ? l with { Kind = MirLocalKind.User, Name = $"v{l.Id.Index}" } : l)],
                Blocks = [.. m.Blocks.Select(b => new MirBlock(
                    [.. b.Statements.Select(s => s switch
                    {
                        MirStatement.Assign assign => assign with { Span = Next() },
                        MirStatement.Replace replace => replace with { Span = Next() },
                        _ => s,
                    })],
                    b.Terminator is MirTerminator.Call call ? call with { Span = Next() } : b.Terminator))],
            })],
        };

        SourceSpan Next() => new("Union.cs", ++line, 1 + (line % 7), line, 20);
    }

    private void Use(string name)
    {
        if (_runs)
        {
            Uses.Add(name);
        }
    }

    private void Run(bool condition, Action write)
    {
        bool before = _runs;
        _runs = before && condition;
        write();
        _runs = before && !HasFailed;
    }

    private void Fail()
    {
        if (_runs)
        {
            (HasFailed, _runs) = (true, false);
        }
    }

    private void Read(Place number, Func<object?> value)
    {
        _main.Add(number);
        if (_runs)
        {
            _sum += (int)value()!;
        }
    }

    private (MirOperand Operand, Parts Value) NewObject(MirType type, params (MirOperand Operand, object? Value)[] fields)
    {
        if (_runs && type.Kind == MirTypeKind.Owner)
        {
            Allocated++;
        }

        var created = _main.Construct(type, [.. fields.Select(f => f.Operand)]);
        return (Move(type.Kind == MirTypeKind.Owner ? _main.Wrap(created) : created), new Parts([.. fields.Select(f => f.Value)]));
    }

    private (MirOperand Operand, object? Value) NewNumber()
    {
        int number = _random.Next(1, 100);
        return (Number(number), number);
    }

    private (MirOperand Operand, object? Value) NewText()
    {
        if (_random.Next(2) == 0)
        {
            return Null(MovedUnionDropTests.Text);
        }

        Allocated += _runs ? 1 : 0;
        return (_main.String(), Text);
    }

    private static (MirOperand Operand, object? Value) Null(MirType type) => (new MirOperand.ConstNull(type), null);

    private (MirOperand Operand, object? Value) NewNode(int depth = 2) =>
        depth == 0 || _random.Next(4) == 0 ? Null(Maybe(Node)) : NewObject(Node, NewNumber(), NewNode(depth - 1));

    private static Parts ZeroGood() => new([null, 0, null]);

    private static Parts ZeroUnion() => new([0, ZeroGood(), new Parts([0, null]), null, null]);

    /// <summary>A union with this case, which has a value. The tag can be wrong if the program may have such.</summary>
    private (MirOperand Operand, Parts Value) NewUnion(int filled, (MirOperand Operand, object? Value) value)
    {
        int tag = _hasWrongTags && _random.Next(5) == 0 ? _random.Next(6) : filled;
        var zero = ZeroUnion();
        return NewObject(
            U,
            (Number(tag), tag),
            filled == 1 ? value : (new MirOperand.ConstZero(Good), zero.Fields[1]),
            filled == 2 ? value : (new MirOperand.ConstZero(Bad), zero.Fields[2]),
            filled == 3 ? value : Null(Maybe(Node)),
            filled == 4 ? value : Null(Maybe(Pair)));
    }

    private (MirOperand Operand, Parts Value) NewUnion(int depth = 2)
    {
        int filled = _random.Next(1, depth == 0 ? 4 : 5);
        return NewUnion(filled, filled switch
        {
            1 => NewObject(Good, NewNode(), NewNumber(), NewText()),
            2 => NewObject(Bad, NewNumber(), NewText()),
            3 => NewObject(Node, NewNumber(), NewNode()),
            _ => NewObject(Pair, NewNumber(), NewUnion(depth - 1), NewUnion(depth - 1)),
        });
    }

    private void Step()
    {
        if (_unions.Count < 2 || _random.Next(8) == 0)
        {
            var (operand, value) = NewUnion();
            _unions.Add((_main.Set(U, new MirRvalue.Use(operand)), value));
            return;
        }

        int position = _random.Next(_unions.Count);
        var (local, union) = _unions[position];
        switch (_random.Next(10))
        {
            case 0:
                Use("end");
                _main.End(local);
                _unions.RemoveAt(position);
                break;
            case 1:
                Use("pass");
                _unions[position] = (_main.Call(1, U, Move(local)), union);
                break;
            case 2:
                Use("exchange");
                var (next, value) = NewUnion();
                _unions[position] = (local, value);
                _unions.Add((_main.Call(2, U, Move(Exclusive(new Place(local))), next), union));
                break;
            case 3 or 4:
                Match(new Place(Exclusive(new Place(local))).Referent(), () => _unions[position].Value, v => _unions[position] = (local, v), canChange: true);
                break;
            default:
                Match(new Place(local), () => _unions[position].Value, v => _unions[position] = (local, v), canChange: true);
                break;
        }
    }

    private LocalId Exclusive(Place place) => _main.Set(MirType.Reference(U, isExclusive: true), new MirRvalue.Borrow(place, IsExclusive: true));

    /// <summary>A pattern with a variable, and what follows where it matches.</summary>
    /// <param name="get">The union in the place. Only called for code that runs.</param>
    /// <param name="canChange">Whether the place is not behind a shared reference.</param>
    private void Match(Place place, Func<Parts> get, Action<Parts> set, bool canChange)
    {
        int tag = _runs && _random.Next(4) > 0 && (int)get().Fields[0]! is > 0 and < 5 and var right ? right : _random.Next(1, 5);
        bool matches = _runs && (int)get().Fields[0]! == tag;
        var condition = _main.Set(
            MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.Equal, new MirOperand.Copy(place.Field(new FieldId(0))), Number(tag)));
        bool owns = canChange && tag != 2 && _random.Next(2) == 0;
        bool isAssignedAfterwards = owns && _random.Next(3) == 0 && place.IsLocal;
        _main.If(
            condition,
            () => Run(matches, () =>
            {
                if (owns)
                {
                    var next = Own(place, tag, get);
                    if (!isAssignedAfterwards && !IsWrong())
                    {
                        Store(place, next, set);
                    }
                }
                else
                {
                    Lend(place, tag, get, canChange);
                }
            }),
            () => Run(!matches, () => Read(place.Field(new FieldId(0)), () => get().Fields[0])));
        if (isAssignedAfterwards)
        {
            Use("assign afterwards");
            Store(place, NewUnion(depth: 1), set);
        }
    }

    private bool IsWrong() => _hasWrongUses && _random.Next(5) == 0;

    private void Store(Place place, (MirOperand Operand, Parts Value) union, Action<Parts> set)
    {
        if (place.IsLocal)
        {
            _main.Assign(place.Root, new MirRvalue.Use(union.Operand));
        }
        else
        {
            _main.Replace(place, union.Operand);
        }

        if (_runs)
        {
            set(union.Value);
        }
    }

    private void Lend(Place place, int tag, Func<Parts> get, bool canChange)
    {
        var part = place.Field(new FieldId(tag));
        if (tag == 2)
        {
            Use("copy a case");
            var copy = _main.Set(Bad, new MirRvalue.Share(part));
            Read(At(copy, 0), () => ((Parts)get().Fields[2]!).Fields[0]);
            _main.End(copy);
            return;
        }

        bool isExclusive = canChange && _random.Next(2) == 0;
        bool isObject = tag > 2;
        if (isObject && _runs && get().Fields[tag] is null)
        {
            Fail();
        }

        var type = tag == 1 ? Good : tag == 3 ? Node : Pair;
        var lent = _main.Set(
            MirType.Reference(type, isExclusive, isLent: isObject), new MirRvalue.Borrow(isObject ? part.NonNull(isTrusted: true) : part, isExclusive, IsLent: isObject));
        var value = new Place(lent).Referent();
        Parts Value() => (Parts)get().Fields[tag]!;
        int number = tag == 1 ? 1 : 0;
        if (IsWrong())
        {
            // Something happens to the union while its case is still lent.
            switch (_random.Next(3))
            {
                case 0 when canChange:
                    Store(place, NewUnion(depth: 0), _ => { });
                    break;
                case 1 when canChange && !place.IsLocal:
                    _main.End(_main.Set(U, new MirRvalue.Take(place)));
                    break;
                default:
                    Exclusive(place);
                    break;
            }
        }

        Read(place.Field(new FieldId(0)), () => get().Fields[0]); // The tag is not lent.
        if (tag == 4)
        {
            Use("nested pattern");
            int field = _random.Next(1, 3);
            Match(value.Field(new FieldId(field)), () => (Parts)Value().Fields[field]!, v => Value().Fields[field] = v, isExclusive);
        }
        else if (isExclusive)
        {
            Use(tag == 1 ? "change a struct" : "change an object");
            var changed = NewNumber();
            _main.Assign(value.Field(new FieldId(number)), new MirRvalue.Use(changed.Operand));
            int position = tag == 1 ? 0 : 1;
            var node = NewNode();
            _main.Replace(value.Field(new FieldId(position)), node.Operand);
            if (_runs)
            {
                Value().Fields[number] = changed.Value;
                Value().Fields[position] = node.Value;
            }
        }
        else
        {
            Use("look");
        }

        Read(value.Field(new FieldId(number)), () => Value().Fields[number]);
    }

    /// <summary>Takes the union and then its case, and makes a new union, mostly from a part of it.</summary>
    private (MirOperand Operand, Parts Value) Own(Place place, int tag, Func<Parts> get)
    {
        var union = _runs ? get() : null;
        var whole = _main.Set(U, place.IsLocal ? new MirRvalue.Use(Move(place.Root)) : new MirRvalue.Take(place));
        if (IsWrong())
        {
            _main.Add(place.Field(new FieldId(0)));
        }

        if (tag == 1)
        {
            Use("own a struct");
            var good = _main.Set(Good, new MirRvalue.Take(At(whole, 1)));
            _main.End(whole);
            Read(At(good, 1), () => ((Parts)union!.Fields[1]!).Fields[1]);
            var node = _main.Set(Maybe(Node), new MirRvalue.Take(At(good, 0)));
            object? value = (union?.Fields[1] as Parts)?.Fields[0];
            _main.End(good);
            return NewUnion(1, NewObject(Good, (Move(node), value), NewNumber(), NewText()));
        }

        Use(tag == 3 ? "own an object" : "own a pair");
        var type = tag == 3 ? Node : Pair;
        var maybe = _main.Set(Maybe(type), new MirRvalue.Take(At(whole, tag)));
        var owned = union?.Fields[tag] as Parts;
        if (owned is null)
        {
            Fail();
        }

        var taken = _main.Set(type, new MirRvalue.Unwrap(maybe, IsTrusted: true));
        _main.End(whole);
        Read(At(taken, 0), () => owned!.Fields[0]);
        if (tag == 4)
        {
            // One half of the pair is the new union, and the rest is dropped.
            int field = _random.Next(1, 3);
            var half = _main.Set(U, new MirRvalue.Take(At(taken, field)));
            _main.End(taken);
            return (Move(half), owned?.Fields[field] as Parts ?? ZeroUnion());
        }

        var wrapped = _main.Wrap(taken);
        return _random.Next(2) == 0 ? NewUnion(3, (Move(wrapped), owned)) : NewUnion(1, NewObject(Good, (Move(wrapped), owned), NewNumber(), NewText()));
    }
}
