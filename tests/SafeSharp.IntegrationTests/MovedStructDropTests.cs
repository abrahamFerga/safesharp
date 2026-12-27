using System.Collections.Immutable;
using System.Reflection;
using System.Text.RegularExpressions;
using SafeSharp.Backend.LLVM;
using SafeSharp.IR;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Native code for structs with objects (ADR-0030, section 7), from MIR written by hand. The tests of the frontend cannot reach
/// every form of it: a random program here knows each object that must be live, and the checked heap finds the others.
/// </summary>
public class MovedStructDropTests
{
    private const int LongList = 1_000_000;

    private static readonly MirType Text = MirType.Nullable(MirType.String);

    public static TheoryData<OptimizationLevel> Levels => [OptimizationLevel.O0, OptimizationLevel.O3];

    // class Leaf { int V; }  struct Inner { string? Name; Leaf? Leaf; }  class Box { Outer Content; Leaf? Own; }
    // struct Outer { int N; bool B; Inner Inner; int[]? Numbers; Leaf?[]? Leaves; string? Text; }
    private static readonly MirType Leaf = Class(0);
    private static readonly MirType Inner = MirType.Struct(new ClassId(1));
    private static readonly MirType Outer = MirType.Struct(new ClassId(2));
    private static readonly MirType Box = Class(3);

    private static readonly ImmutableArray<MirClass> Shapes = Classes(
        ("Leaf", false, [MirType.Int32]),
        ("Inner", true, [Text, Maybe(Leaf)]),
        ("Outer", true, [MirType.Int32, MirType.Bool, Inner, Maybe(MirType.Int32Array), Maybe(MirType.Array(Maybe(Leaf))), Text]),
        ("Box", false, [Outer, Maybe(Leaf)]));

    /// <summary>The objects in the value that <see cref="MakeOuter"/> creates: two strings, three leaves and two arrays.</summary>
    private const int InOuter = 7;

    private static LocalId MakeOuter(Body b)
    {
        var inner = b.Construct(Inner, b.String(), b.NewLeaf());
        var numbers = b.Set(MirType.Int32Array, new MirRvalue.AllocateArray(MirType.Int32, Number(3)));
        var leaves = b.Set(MirType.Array(Maybe(Leaf)), new MirRvalue.NewArray(Maybe(Leaf), [b.NewLeaf(), new MirOperand.ConstNull(Maybe(Leaf)), b.NewLeaf()]));
        return b.Construct(Outer, Number(5), new MirOperand.ConstBool(true), Move(inner), Move(b.Wrap(numbers)), Move(b.Wrap(leaves)), b.String());
    }

    /// <summary>A method takes its parameter and returns it.</summary>
    internal static MirMethod Pass(int id, MirType type)
    {
        var b = new Body($"Pass{id}({type})", type, type);
        b.Assign(LocalId.Return, Use(Move(new LocalId(1))));
        return b.Method(id);
    }

    /// <summary>A method stores a new value behind a reference and returns the old one.</summary>
    internal static MirMethod Exchange(int id, MirType type)
    {
        var b = new Body($"Exchange{id}({type})", type, MirType.Reference(type, isExclusive: true), type);
        var place = new Place(new LocalId(1)).Referent();
        b.Assign(LocalId.Return, new MirRvalue.Take(place));
        b.Replace(place, Move(new LocalId(2)));
        b.End(new LocalId(1));
        return b.Method(id);
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void Structs_move_and_release_what_they_own(OptimizationLevel level)
    {
        var b = new Body("Main()", MirType.Int32);
        var whole = MakeOuter(b);
        whole = b.Call(1, Outer, Move(whole));

        // A part leaves a struct in a local, and the rest is dropped.
        var name = b.Set(Text, new MirRvalue.Share(At(whole, 2, 0)));
        var part = b.Set(Maybe(Leaf), new MirRvalue.Take(At(whole, 2, 1)));
        var wholePart = b.Set(Inner, new MirRvalue.Take(At(whole, 2)));
        b.Add(whole, 0);
        b.Drop(whole);
        b.Drop(wholePart);
        b.Drop(name);

        // In a field of an object, and behind a reference.
        var box = b.Construct(Box, new MirOperand.ConstZero(Outer), Move(part));
        b.Replace(At(box, 0), Move(MakeOuter(b)));
        b.Replace(At(box, 0), Move(MakeOuter(b)));
        b.Replace(At(box, 0, 2), Move(b.Construct(Inner, new MirOperand.ConstNull(Text), b.NewLeaf())));
        var reference = b.Set(MirType.Reference(Outer, isExclusive: true), new MirRvalue.Borrow(At(box, 0), IsExclusive: true));
        var old = b.Call(2, Outer, Move(reference), Move(MakeOuter(b)));
        b.Add(old, 0);
        b.Drop(old);
        b.Add(box, 0, 0);
        var taken = b.Set(Outer, new MirRvalue.Take(At(box, 0)));
        b.Add(box, 0, 0); // Zero now.
        b.Drop(box);
        b.Drop(taken);

        b.Drop(b.Set(Outer, Use(new MirOperand.ConstZero(Outer))));

        // Each created value, the box, and the inner struct with one leaf.
        Expect(15, 4 * InOuter + 2, level, Program(Shapes, b, Pass(1, Outer), Exchange(2, Outer)));
    }

    /// <summary>
    /// class Leaf { int V; }  struct Ok { string Value; int N; }  struct Outer { Ok Ok; Leaf? Leaf; }  class Box { Outer Content; }
    /// In C#, the string of <c>Ok&lt;string&gt;</c> of the library is never null. In MIR, every such field can be.
    /// </summary>
    private static readonly ImmutableArray<MirClass> WithShared = Classes(
        ("Leaf", false, [MirType.Int32]),
        ("Ok", true, [Text, MirType.Int32]),
        ("Outer", true, [MirType.Struct(new ClassId(1)), Maybe(Leaf)]),
        ("Box", false, [Outer]));

    private static LocalId MakeWithShared(Body b)
    {
        var text = b.Set(MirType.String, new MirRvalue.Join([new MirPiece.Value(Number(7))]));
        var ok = b.Construct(MirType.Struct(new ClassId(1)), Move(b.Wrap(text)), Number(4));
        return b.Construct(Outer, Move(ok), b.NewLeaf());
    }

    /// <summary>The part is no owner, so a copy of it is a share, which can live longer than the rest.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void A_part_with_only_strings_is_shared(OptimizationLevel level)
    {
        var b = new Body("Main()", MirType.Int32);
        var whole = MakeWithShared(b);
        var shared = b.Set(MirType.Struct(new ClassId(1)), new MirRvalue.Share(At(whole, 0)));
        b.Drop(whole);
        var read = b.Set(MirType.Int32, new MirRvalue.LengthOf(At(shared, 0).NonNull(isAsserted: true)));
        b.Add(read);
        b.Add(shared, 1);
        b.Drop(shared);

        var program = Program(WithShared, b);
        Expect(5, 2, level, program);
        Assert.Equal(["Ok"], Regex.Matches(Emit(program), "define internal void @\"share (\\w+)\"").Select(m => m.Groups[1].Value));
    }

    /// <summary>What <c>Take</c> leaves is zero, also in a string that is never null in C#. It is only dropped, never read.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Zero_in_a_string_that_cannot_be_null_in_csharp_is_dropped(OptimizationLevel level)
    {
        var b = new Body("Main()", MirType.Int32);
        var box = b.Construct(Box, Move(MakeWithShared(b)));
        var first = b.Set(Outer, new MirRvalue.Take(At(box, 0)));
        b.Replace(At(box, 0), Move(MakeWithShared(b))); // Drops the zero in the field.
        var second = b.Set(Outer, new MirRvalue.Take(At(box, 0)));
        b.Add(first, 0, 1);
        b.Add(second, 0, 1);
        b.Drop(box);
        b.Drop(first);
        b.Drop(second);
        b.Drop(b.Set(Outer, Use(new MirOperand.ConstZero(Outer))));

        Expect(8, 5, level, Program(WithShared, b));
    }

    [Fact]
    public void A_moved_struct_has_a_drop_function_and_no_share_function()
    {
        var b = new Body("Main()", MirType.Int32);
        b.Drop(MakeOuter(b));

        string module = Emit(Program(Shapes, b));

        Assert.DoesNotContain("\"share ", module);
        Assert.Equal(["Box", "Inner", "Outer"], Regex.Matches(module, "define internal void @\"drop (\\w+)\"").Select(m => m.Groups[1].Value).Order());
        string drop = Function(module, "drop Outer");
        Assert.Contains("call void @\"drop Inner\"(%\"Inner\" %field2)", drop);
        Assert.DoesNotContain("%field0", drop);
        Assert.DoesNotContain("%field1", drop);
        Assert.Equal(1, Regex.Count(Function(module, "drop Box"), "@\"drop Outer\""));
    }

    /// <summary>The emitter gets only verified MIR. These could otherwise become a second owner, or a drop that needs stack for each object.</summary>
    [Fact]
    public void The_emitter_refuses_what_no_drop_function_covers()
    {
        var b = new Body("Main()", MirType.Int32);
        var value = MakeOuter(b);
        b.Set(Outer, new MirRvalue.Share(new Place(value)));
        Assert.Throws<InvalidOperationException>(() => EmitUnverified(Program(Shapes, b)));

        b = new Body("Main()", MirType.Int32);
        b.Drop(b.Set(MirType.Array(Outer), new MirRvalue.AllocateArray(Outer, Number(2))));
        Assert.Throws<InvalidOperationException>(() => EmitUnverified(Program(Shapes, b)));
    }

    /// <summary>
    /// A list, and what each of its links creates. <c>Grow</c> gets the list so far, which can be null, and returns the next one.
    /// </summary>
    private sealed record Chain(ImmutableArray<MirClass> Classes, MirType Head, int ObjectsPerLink, Func<Body, LocalId, LocalId> Grow);

    private static readonly Dictionary<string, Chain> Chains = CreateChains();

    private static Dictionary<string, Chain> CreateChains()
    {
        MirType first = Class(1), second = Class(2);
        MirType s = MirType.Struct(new ClassId(3)), t = MirType.Struct(new ClassId(4)), u = MirType.Struct(new ClassId(5));
        (string, bool, MirType[]) leaf = ("Leaf", false, [MirType.Int32]), unused = ("Unused", false, []);

        // The value of class 'first' whose field is this struct.
        LocalId Node(Body b, LocalId content) => b.Wrap(b.Construct(first, Move(content), Number(1)));
        MirOperand Null(MirType type) => new MirOperand.ConstNull(Maybe(type));

        return new()
        {
            // class Node { S Next; int V; } struct S { Node? Value; string? Text; Node? Other; }
            ["one struct"] = new(
                Classes(leaf, ("Node", false, [s, MirType.Int32]), unused, ("S", true, [Maybe(first), Text, Maybe(first)])),
                first, 3, (b, list) => Node(b, b.Construct(s, Move(list), b.String(), Move(Node(b, b.Set(s, Use(new MirOperand.ConstZero(s)))))))),

            // The list goes on in the last field, after everything else.
            ["last field"] = new(
                Classes(leaf, ("Node", false, [s, MirType.Int32]), unused, ("S", true, [Maybe(first), Text, Maybe(first)])),
                first, 2, (b, list) => Node(b, b.Construct(s, Null(first), b.String(), Move(list)))),

            // struct S { int K; T Inner; string? Text; } struct T { Leaf? Extra; Node? Value; U Rest; } struct U { string? A; Leaf? B; }
            ["two structs"] = new(
                Classes(leaf, ("Node", false, [s, MirType.Int32]), unused, ("S", true, [MirType.Int32, t, Text]), ("T", true, [Maybe(Leaf), Maybe(first), u]), ("U", true, [Text, Maybe(Leaf)])),
                first, 5, (b, list) => Node(b, b.Construct(
                    s, Number(3), Move(b.Construct(t, b.NewLeaf(), Move(list), Move(b.Construct(u, b.String(), b.NewLeaf())))), b.String()))),

            // class A { S Next; int V; } struct S { B? Value; string? Text; } class B { T Next; Leaf? Leaf; } struct T { Leaf? Leaf; A? Value; }
            ["two classes"] = new(
                Classes(leaf, ("A", false, [s, MirType.Int32]), ("B", false, [t, Maybe(Leaf)]), ("S", true, [Maybe(second), Text]), ("T", true, [Maybe(Leaf), Maybe(first)])),
                first, 5, (b, list) =>
                {
                    var other = b.Construct(second, Move(b.Construct(t, b.NewLeaf(), Move(list))), b.NewLeaf());
                    return Node(b, b.Construct(s, Move(b.Wrap(other)), b.String()));
                }),

            // struct S { Node?[]? Many; Node?[]?[]? Grid; Leaf?[]? Leaves; }, and the list goes on in the array, or in the one of arrays.
            ["array"] = new(
                Classes(leaf, ("Node", false, [s, MirType.Int32]), unused, ("S", true, [Many(first), Many(MirType.Array(Maybe(first))), Many(Leaf)])),
                first, 4, (b, list) => Node(b, b.Construct(
                    s, Move(ArrayOf(b, first, Null(first), Move(list))), new MirOperand.ConstNull(Many(MirType.Array(Maybe(first)))), Move(ArrayOf(b, Leaf, b.NewLeaf()))))),
            ["array of arrays"] = new(
                Classes(leaf, ("Node", false, [s, MirType.Int32]), unused, ("S", true, [Many(first), Many(MirType.Array(Maybe(first))), Many(Leaf)])),
                first, 3, (b, list) => Node(b, b.Construct(
                    s, new MirOperand.ConstNull(Many(first)), Move(ArrayOf(b, MirType.Array(Maybe(first)), Move(ArrayOf(b, first, Move(list), Null(first))))), new MirOperand.ConstNull(Many(Leaf))))),

            // class A { S Next; int V; } struct S { A? Direct; B? Other; } class B { A? Next; }: a class leads back without a struct, too.
            ["with and without a struct"] = new(
                Classes(leaf, ("A", false, [s, MirType.Int32]), ("B", false, [Maybe(first)]), ("S", true, [Maybe(first), Maybe(second)])),
                first, 2, (b, list) => Node(b, b.Construct(s, Null(first), Move(b.Wrap(b.Construct(second, Move(list))))))),
        };
    }

    public static TheoryData<string, OptimizationLevel> ChainsAndLevels
    {
        get
        {
            var data = new TheoryData<string, OptimizationLevel>();
            foreach (string name in Chains.Keys)
            {
                data.Add(name, OptimizationLevel.O0);
                data.Add(name, OptimizationLevel.O3);
            }

            return data;
        }
    }

    /// <summary>Main puts a list into a struct, drops it, and does the same again with a list in an object.</summary>
    private static MirProgram ListProgram(Chain chain, int length)
    {
        var b = new Body("Main()", MirType.Int32);
        for (int round = 0; round < 2; round++)
        {
            var list = b.Set(Maybe(chain.Head), Use(new MirOperand.ConstNull(Maybe(chain.Head))));
            b.Repeat(length, () => b.Assign(list, Use(Move(chain.Grow(b, list)))));
            b.Add(new Place(list).NonNull(isAsserted: true).Field(new FieldId(1)));
            if (round == 0)
            {
                b.Drop(list);
                continue;
            }

            // The struct leaves the first object. Its drop function starts the list, and replacing it does the same.
            var content = new Place(list).NonNull(isAsserted: true).Field(new FieldId(0));
            var type = chain.Classes[chain.Head.Class.Index].Fields[0].Type;
            var taken = b.Set(type, new MirRvalue.Take(content));
            b.Replace(content, Move(taken));
            b.Replace(content, new MirOperand.ConstZero(type));
            b.Drop(list);
        }

        return Program(chain.Classes, b);
    }

    [Theory]
    [MemberData(nameof(ChainsAndLevels))]
    public void Lists_through_structs_are_freed_exactly_once(string name, OptimizationLevel level) =>
        Expect(2, 2 * 300 * Chains[name].ObjectsPerLink, level, ListProgram(Chains[name], 300));

    /// <summary>
    /// The stack has room for about 65 bytes per link. A call for each link needs more in most of these programs, but not in all, so
    /// <see cref="No_drop_function_can_call_itself"/> checks the reason as well.
    /// </summary>
    [Theory]
    [MemberData(nameof(ChainsAndLevels))]
    public void Freeing_a_long_list_through_structs_needs_no_stack(string name, OptimizationLevel level)
    {
        var result = CheckedHeap.Execute(Emit(ListProgram(Chains[name], LongList)), level);

        Assert.Equal((2, ""), (result.ExitCode, result.StandardError));
    }

    [Fact]
    public void The_drop_function_of_a_group_calls_nothing_that_leads_back_to_it()
    {
        string module = Emit(ListProgram(Chains["two structs"], 1));

        Assert.Equal(["pass on S"], Calls("drop Node"));
        Assert.Equal(["pass on T"], Calls("pass on S"));
        Assert.Equal(["drop U"], Calls("pass on T"));

        IEnumerable<string> Calls(string function) => Regex.Matches(Function(module, function), "call void @\"(.*?)\"").Select(m => m.Groups[1].Value);
    }

    /// <summary>class Node { D999 Next; int V; } struct D0 { Node? Value; } struct D1 { D0 Part; } and so on.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void A_list_through_a_thousand_nested_structs_is_freed(OptimizationLevel level)
    {
        const int Depth = 1_000;
        MirType Nested(int depth) => MirType.Struct(new ClassId(depth + 2));
        var chain = new Chain(
            Classes([
                ("Leaf", false, [MirType.Int32]), ("Node", false, [Nested(Depth - 1), MirType.Int32]), ("D0", true, [Maybe(Class(1))]),
                .. Enumerable.Range(1, Depth - 1).Select(i => ($"D{i}", true, new[] { Nested(i - 1) })),
            ]),
            Class(1), 1, (b, list) =>
            {
                for (int i = 0; i < Depth; i++)
                {
                    list = b.Construct(Nested(i), Move(list));
                }

                return b.Wrap(b.Construct(Class(1), Move(list), Number(1)));
            });

        Expect(2, 2 * 300, level, ListProgram(chain, 300));
    }

    /// <summary>
    /// Each struct contains the one before it twice, so the first one is in the last one 2^(structs - 1) times. Every class has the
    /// last one.
    /// </summary>
    [Fact]
    public void The_size_of_the_module_grows_with_the_source_and_not_with_the_values()
    {
        int Size(int structs, int classes) => Emit(new MirProgram(
            Classes([
                ("D0", true, [Maybe(Class(structs)), Maybe(Class(structs))]),
                .. Enumerable.Range(1, structs - 1).Select(i => ($"D{i}", true, Enumerable.Repeat(MirType.Struct(new ClassId(i - 1)), 2).ToArray())),
                .. Enumerable.Range(0, classes).Select(i => ($"C{i}", false, new[] { MirType.Struct(new ClassId(structs - 1)), Maybe(Class(structs + ((i + 1) % classes))) })),
            ]),
            [new Body("Main()", MirType.Int32).Method(0)],
            new MethodId(0))).Length;

        Assert.InRange(Size(20, 10) - Size(16, 10), 1, (Size(16, 10) - Size(12, 10)) * 1.1);
        Assert.InRange(Size(10, 90) - Size(10, 50), 1, (Size(10, 50) - Size(10, 10)) * 1.1);
        Assert.InRange(Size(9, 50), 1, 100_000);
    }

    /// <summary>So the depth of the calls depends on the number of types only.</summary>
    [Fact]
    public void No_drop_function_can_call_itself()
    {
        foreach (var program in Chains.Values.Select(c => ListProgram(c, 1)).Concat(Enumerable.Range(0, 100).Select(s => new RandomMovedStructs(s).Program)))
        {
            var calls = Regex.Matches(Emit(program), "define internal void @\"((?:drop|pass on) .*?)\"\\(.*?\n}\n", RegexOptions.Singleline)
                .ToDictionary(f => f.Groups[1].Value, f => Regex.Matches(f.Value, "call void @\"((?:drop|pass on) .*?)\"").Select(c => c.Groups[1].Value).ToHashSet());
            Assert.True(calls.Count > 1);
            while (calls.Where(c => !c.Value.Overlaps(calls.Keys)).Select(c => c.Key).ToArray() is { Length: > 0 } last)
            {
                Array.ForEach(last, name => calls.Remove(name));
            }

            Assert.Empty(calls);
        }
    }

    public static TheoryData<int> Seeds => [.. Enumerable.Range(0, 16)];

    /// <summary>Random classes and structs that contain each other, and a random program with values of them.</summary>
    [Theory]
    [MemberData(nameof(Seeds))]
    public void Random_programs_free_each_object_exactly_once(int seed)
    {
        for (int i = 0; i < 2; i++)
        {
            var random = new RandomMovedStructs((seed * 2) + i);
            Expect(random.Status, random.Allocated, OptimizationLevel.O0, random.Program);
            Expect(random.Status, random.Allocated, OptimizationLevel.O3, random.Program);
        }
    }

    [Fact]
    public void Random_programs_reach_every_operation()
    {
        var all = Enumerable.Range(0, 32).Select(s => new RandomMovedStructs(s)).ToArray();

        Assert.True(all.Sum(r => r.Allocated) > 2_000);
        Assert.True(all.SelectMany(r => r.Uses).GroupBy(u => u).All(g => g.Count() > 40), string.Join(", ", all.SelectMany(r => r.Uses).CountBy(u => u)));
        Assert.Equal(7, all.SelectMany(r => r.Uses).Distinct().Count());
        Assert.True(all.Count(r => Regex.IsMatch(Emit(r.Program), "call void @\"pass on ")) > 10, "groups with structs");
    }

    internal static void Expect(int status, long objects, OptimizationLevel level, MirProgram program)
    {
        var run = CheckedHeap.RunModule(Emit(program), level);

        Assert.Equal((status, "", objects, objects), (run.Process.ExitCode, run.Process.StandardError, run.Allocated ?? -1, run.Freed ?? -1));
    }

    internal static string Emit(MirProgram program)
    {
        Assert.True(MirVerifier.TryVerify(program, out var verified, out var errors), string.Join('\n', errors));
        return LlvmEmitter.Emit(verified!, "p.cs", HostTarget.Target);
    }

    /// <summary>Without the verifier, which refuses these programs before the emitter does.</summary>
    private static string EmitUnverified(MirProgram program)
    {
        var verified = (VerifiedMirProgram)Activator.CreateInstance(
            typeof(VerifiedMirProgram), BindingFlags.Instance | BindingFlags.NonPublic, null, [program], null)!;
        return LlvmEmitter.Emit(verified, "p.cs", HostTarget.Target);
    }

    internal static string Function(string module, string name) =>
        Assert.Single(Regex.Matches(module, $"define internal void @\"{name}\"\\(.*?\n}}\n", RegexOptions.Singleline)).Value;

    internal static ImmutableArray<MirClass> Classes(params (string Name, bool IsStruct, MirType[] Fields)[] types) =>
        [.. types.Select((t, i) => new MirClass(new ClassId(i), t.Name, [.. t.Fields.Select((f, n) => new MirField($"F{n}", f))], t.IsStruct))];

    internal static MirProgram Program(ImmutableArray<MirClass> classes, Body main, params MirMethod[] methods) => new(classes, [main.Method(0), .. methods], new MethodId(0));

    internal static MirType Class(int id) => MirType.Owner(new ClassId(id));

    internal static MirType Maybe(MirType type) => MirType.Nullable(type);

    /// <summary>An array of these, each of which can be null, or null.</summary>
    private static MirType Many(MirType element) => Maybe(MirType.Array(Maybe(element)));

    private static LocalId ArrayOf(Body b, MirType element, params MirOperand[] elements) =>
        b.Wrap(b.Set(MirType.Array(Maybe(element)), new MirRvalue.NewArray(Maybe(element), [.. elements])));

    internal static MirOperand Move(LocalId local) => new MirOperand.Move(local);

    internal static MirOperand Number(int value) => MirOperand.ConstInt32(value);

    internal static MirRvalue Use(MirOperand operand) => new MirRvalue.Use(operand);

    internal static Place At(LocalId local, params int[] fields) => fields.Aggregate(new Place(local), (p, f) => p.Field(new FieldId(f)));

    /// <summary>Writes the code of a method. The program ends with the sum of all that <see cref="Add(Place)"/> read.</summary>
    internal sealed class Body
    {
        private readonly string _name;
        private readonly int _parameters;
        private readonly List<MirLocal> _locals = [];
        private readonly List<MirBlock> _blocks = [];
        private List<MirStatement> _statements = [];

        public Body(string name, MirType result, params MirType[] parameters)
        {
            _name = name;
            _parameters = parameters.Length;
            _locals.Add(new MirLocal(LocalId.Return, result, MirLocalKind.Return, null));
            _locals.AddRange(parameters.Select((p, i) => new MirLocal(new LocalId(i + 1), p, MirLocalKind.Parameter, $"p{i}")));
            if (result == MirType.Int32)
            {
                Assign(LocalId.Return, Use(Number(0)));
            }
        }

        public MirMethod Method(int id)
        {
            End(new MirTerminator.Return());
            return new MirMethod(new MethodId(id), _name, _locals[0].Type, _parameters, [.. _locals], [.. _blocks]);
        }

        public MirType TypeOf(LocalId local) => _locals[local.Index].Type;

        public LocalId Local(MirType type)
        {
            _locals.Add(new MirLocal(new LocalId(_locals.Count), type, MirLocalKind.Temporary, null));
            return _locals[^1].Id;
        }

        public void Assign(LocalId local, MirRvalue value) => Assign(new Place(local), value);

        public void Assign(Place place, MirRvalue value) => _statements.Add(new MirStatement.Assign(place, value));

        public LocalId Set(MirType type, MirRvalue value)
        {
            var local = Local(type);
            Assign(local, value);
            return local;
        }

        public LocalId Construct(MirType type, params MirOperand[] fields) => Set(type, new MirRvalue.Construct(type.Class, [.. fields]));

        public LocalId Wrap(LocalId owner) => Set(Maybe(TypeOf(owner)), new MirRvalue.Wrap(owner));

        public MirOperand NewLeaf() => Move(Wrap(Construct(Leaf, Number(1))));

        /// <summary>A string that is not a constant, so that somebody must free it.</summary>
        public MirOperand String() =>
            Move(Wrap(Set(MirType.String, new MirRvalue.Join([new MirPiece.Value(Number(7)), new MirPiece.Value(Number(8))]))));

        public void Replace(Place place, MirOperand value) => _statements.Add(new MirStatement.Replace(place, value));

        public void End(LocalId reference) => _statements.Add(new MirStatement.StorageDead(reference));

        public void Drop(LocalId local) => _statements.Add(new MirStatement.Drop(local));

        public void Add(LocalId local, params int[] fields) => Add(At(local, fields));

        public void Add(Place number) => Assign(
            LocalId.Return, new MirRvalue.Binary(MirBinaryOperator.Add, new MirOperand.Copy(new Place(LocalId.Return)), new MirOperand.Copy(number)));

        public LocalId Call(int method, MirType result, params MirOperand[] arguments)
        {
            var local = Local(result);
            End(new MirTerminator.Call(new MethodId(method), [.. arguments], new Place(local), new BlockId(_blocks.Count + 1), null));
            return local;
        }

        public void Repeat(int count, Action body)
        {
            var index = Set(MirType.Int32, Use(Number(0)));
            var more = Local(MirType.Bool);
            var test = new BlockId(_blocks.Count + 1);
            End(new MirTerminator.Goto(test));
            Assign(more, new MirRvalue.Binary(MirBinaryOperator.LessThan, new MirOperand.Copy(new Place(index)), Number(count)));
            End(new MirTerminator.Goto(new BlockId(test.Index + 1)));
            int branch = _blocks.Count;
            End(new MirTerminator.Return()); // The branch, as soon as its targets are known.
            body();
            Assign(index, new MirRvalue.Binary(MirBinaryOperator.Add, new MirOperand.Copy(new Place(index)), Number(1)));
            End(new MirTerminator.Goto(test));
            _blocks[branch] = new MirBlock([], new MirTerminator.CondBranch(new MirOperand.Copy(new Place(more)), new BlockId(branch + 1), new BlockId(_blocks.Count)));
        }

        /// <summary>Two ways, which come together again.</summary>
        public void If(LocalId condition, Action matched, Action? other = null)
        {
            int branch = _blocks.Count;
            End(new MirTerminator.Return()); // The branch, as soon as its targets are known.
            matched();
            int end = _blocks.Count;
            End(new MirTerminator.Return());
            other?.Invoke();
            End(new MirTerminator.Goto(new BlockId(_blocks.Count + 1)));
            _blocks[branch] = _blocks[branch] with
            {
                Terminator = new MirTerminator.CondBranch(new MirOperand.Copy(new Place(condition)), new BlockId(branch + 1), new BlockId(end + 1)),
            };
            _blocks[end] = _blocks[end] with { Terminator = new MirTerminator.Goto(new BlockId(_blocks.Count)) };
        }

        private void End(MirTerminator terminator)
        {
            _blocks.Add(new MirBlock([.. _statements], terminator));
            _statements = [];
        }
    }

    /// <summary>
    /// A program without branches over random types. Next to the code, it keeps what each local has when the code runs, so it only
    /// uses objects that are there, and knows how many the program creates and what it reads.
    /// </summary>
    private sealed class RandomMovedStructs
    {
        private const int StructCount = 3;
        private const int ClassCount = 3;
        private const int MaxAllocated = 1_500;

        private readonly Random _random;
        private readonly ImmutableArray<MirClass> _classes;
        private readonly SharedValues _values;
        private readonly Body _main = new("Main()", MirType.Int32);
        private readonly List<(LocalId Local, Value? Value)> _live = [];
        private int _sum;

        /// <summary>A number, or something with parts: an object, an array or a struct. Null is null, and a string has no parts.</summary>
        private sealed record Value(int Number, Value?[] Parts);

        public RandomMovedStructs(int seed)
        {
            _random = new Random(seed);
            // A struct can contain those before it, and every class. So the first one alone decides that structs are moved.
            var types = new List<(string, bool, MirType[])> { ("Leaf", false, [MirType.Int32]) };
            for (int i = 1; i <= StructCount + ClassCount; i++)
            {
                bool isStruct = i <= StructCount;
                int structs = isStruct ? i - 1 : StructCount;
                MirType[] fields = [MirType.Int32, .. Enumerable.Range(0, _random.Next(1, 4)).Select(_ => Field(structs))];
                types.Add(($"{(isStruct ? "S" : "C")}{i}", isStruct, isStruct ? [.. fields, Maybe(AnyClass())] : fields));
            }

            _classes = Classes([.. types]);
            _values = new SharedValues(_classes);
            for (int step = 0; step < 100; step++)
            {
                Step();
            }

            while (_live.Count > 0)
            {
                DropOne();
            }

            _main.Assign(LocalId.Return, new MirRvalue.Binary(MirBinaryOperator.And, new MirOperand.Copy(new Place(LocalId.Return)), Number(63)));
            Program = Program(
                _classes,
                _main,
                [.. Enumerable.Range(1, StructCount).SelectMany(i => new[] { Pass((2 * i) - 1, Struct(i)), Exchange(2 * i, Struct(i)) })]);
        }

        public MirProgram Program { get; }

        public int Allocated { get; private set; }

        /// <summary>The lowest bits of the sum of what the program reads.</summary>
        public int Status => _sum & 63;

        public List<string> Uses { get; } = [];

        private static MirType Struct(int id) => MirType.Struct(new ClassId(id));

        private MirType AnyClass() => Class(_random.Next(4) == 0 ? 0 : StructCount + 1 + _random.Next(ClassCount));

        private MirType Field(int structs) => _random.Next(8) switch
        {
            0 => Text,
            1 => Many(AnyClass()),
            2 => Many(MirType.Array(Maybe(AnyClass()))),
            < 6 when structs > 0 => Struct(1 + _random.Next(structs)),
            _ => Maybe(AnyClass()),
        };

        /// <summary>Creates a value, and with it at most a few objects.</summary>
        private (MirOperand Operand, Value? Value) Create(MirType type, int depth)
        {
            if (type == MirType.Int32)
            {
                int number = _random.Next(1, 1000);
                return (Number(number), new Value(number, []));
            }

            if (type.Kind == MirTypeKind.Struct)
            {
                if (_random.Next(6) == 0)
                {
                    return (new MirOperand.ConstZero(type), Zero(type));
                }

                var (made, structure) = CreateObject(type, depth);
                return (Move(made), structure);
            }

            if (depth == 0 || _random.Next(5) == 0 || Allocated > MaxAllocated)
            {
                return (new MirOperand.ConstNull(type), null);
            }

            Allocated++;
            if (type == Text)
            {
                return (_main.String(), new Value(0, []));
            }

            var owned = type.Element!;
            if (owned.Kind == MirTypeKind.Owner)
            {
                var (made, created) = CreateObject(owned, depth - 1);
                return (Move(_main.Wrap(made)), created);
            }

            var elements = Enumerable.Range(0, _random.Next(3)).Select(_ => Create(owned.Element!, depth - 1)).ToArray();
            var array = _main.Set(owned, new MirRvalue.NewArray(owned.Element!, [.. elements.Select(e => e.Operand)]));
            return (Move(_main.Wrap(array)), new Value(0, [.. elements.Select(e => e.Value)]));
        }

        private (LocalId Local, Value Value) CreateObject(MirType type, int depth)
        {
            var fields = _classes[type.Class.Index].Fields.Select(f => Create(f.Type, depth)).ToArray();
            return (_main.Construct(type, [.. fields.Select(f => f.Operand)]), new Value(0, [.. fields.Select(f => f.Value)]));
        }

        private Value? Zero(MirType type) => type switch
        {
            { Kind: MirTypeKind.Struct } => new Value(0, [.. _classes[type.Class.Index].Fields.Select(f => Zero(f.Type))]),
            { Kind: MirTypeKind.Nullable } => null,
            _ => new Value(0, []),
        };

        /// <summary>Goes some steps into a random local. The container and position are where the value of the place is.</summary>
        private (Place Place, MirType Type, Value Container, int Position)? AnyPlace()
        {
            if (_live.Count == 0)
            {
                return null;
            }

            var (local, value) = _live[_random.Next(_live.Count)];
            var type = _main.TypeOf(local);
            var place = new Place(local);
            (Place, MirType, Value, int)? found = null;
            while (value is { Parts.Length: > 0 })
            {
                if (type.IsNullable)
                {
                    place = place.NonNull(isAsserted: true);
                    type = type.Element!;
                }

                if (type.Kind == MirTypeKind.Array)
                {
                    break; // Nothing can be taken out of an element.
                }

                int position = _random.Next(value.Parts.Length);
                type = _classes[type.Class.Index].Fields[position].Type;
                place = place.Field(new FieldId(position));
                found = (place, type, value, position);
                if (_random.Next(3) == 0)
                {
                    break;
                }

                value = value.Parts[position]!;
            }

            return found;
        }

        private void Step()
        {
            if (_live.Count < 3 || _random.Next(5) == 0)
            {
                var type = _random.Next(3) == 0 ? Maybe(AnyClass()) : Struct(1 + _random.Next(StructCount));
                var (operand, value) = Create(type, 4);
                _live.Add((_main.Set(type, Use(operand)), value));
                return;
            }

            if (_random.Next(8) == 0)
            {
                DropOne();
                return;
            }

            if (_random.Next(8) == 0)
            {
                // A local moves to another one, for a struct through a method.
                int position = _random.Next(_live.Count);
                var (local, value) = _live[position];
                _live.RemoveAt(position);
                var type = _main.TypeOf(local);
                Uses.Add("move");
                _live.Add((type.Kind == MirTypeKind.Struct ? _main.Call((2 * type.Class.Index) - 1, type, Move(local)) : _main.Set(type, Use(Move(local))), value));
                return;
            }

            if (AnyPlace() is not { } place)
            {
                return;
            }

            if (place.Type == MirType.Int32)
            {
                Uses.Add("read");
                _main.Add(place.Place);
                _sum += place.Container.Parts[place.Position]!.Number;
                return;
            }

            if (place.Type == Text)
            {
                Uses.Add("share");
                _live.Add((_main.Set(Text, new MirRvalue.Share(place.Place)), place.Container.Parts[place.Position]));
                return;
            }

            bool isStruct = place.Type.Kind == MirTypeKind.Struct;
            switch (_random.Next(isStruct ? 5 : 2))
            {
                case 0:
                    Uses.Add("take");
                    var taken = _main.Set(place.Type, new MirRvalue.Take(place.Place));
                    _live.Add((taken, place.Container.Parts[place.Position]));
                    place.Container.Parts[place.Position] = Zero(place.Type);
                    break;

                case 1:
                    Uses.Add("replace");
                    var (operand, value) = Create(place.Type, 3);
                    _main.Replace(place.Place, operand);
                    place.Container.Parts[place.Position] = value;
                    break;

                default:
                    Uses.Add("exchange");
                    var (next, content) = Create(place.Type, 3);
                    var reference = _main.Set(MirType.Reference(place.Type, isExclusive: true), new MirRvalue.Borrow(place.Place, IsExclusive: true));
                    var old = _main.Call(2 * place.Type.Class.Index, place.Type, Move(reference), next);
                    _live.Add((old, place.Container.Parts[place.Position]));
                    place.Container.Parts[place.Position] = content;
                    break;
            }
        }

        private void DropOne()
        {
            int position = _random.Next(_live.Count);
            Uses.Add("drop");
            _main.Drop(_live[position].Local);
            _live.RemoveAt(position);
        }
    }
}
