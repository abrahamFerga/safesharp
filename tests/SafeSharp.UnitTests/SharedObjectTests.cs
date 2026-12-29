using SafeSharp.Backend.LLVM;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>ADR-0054: what the verifier demands of objects with several owners, on MIR by hand, and what programs with threads change.</summary>
public class SharedObjectTests
{
    private static readonly MirClass Item = new(new ClassId(0), "Item", [new MirField("Number", MirType.Int32), new MirField("Next", MirType.Nullable(MirType.Int32Array))]);
    private static readonly MirClass Share = new(new ClassId(1), "Share", [new MirField("Value", Item.Type)], IsShared: true);
    private static readonly MirClass Other = new(new ClassId(2), "Other", [new MirField("Value", MirType.Int32)], IsShared: true);
    private static readonly MirType[] Types =
    [
        Item.Type, Share.Type, Share.Type, MirType.Bool, MirType.Int32, MirType.Nullable(Share.Type), Other.Type,
        MirType.Reference(MirType.Int32, isExclusive: true), MirType.Reference(MirType.Int32, isExclusive: false), MirType.Nullable(MirType.Int32Array),
    ];

    private static readonly Place Number = At(2, 0, 0);
    private static readonly MirStatement Zero = Assign(0, new MirRvalue.Use(MirOperand.ConstInt32(0)));
    private static readonly MirStatement[] Start =
    [
        Assign(1, new MirRvalue.Construct(Item.Id, [MirOperand.ConstInt32(1), new MirOperand.ConstNull(MirType.Nullable(MirType.Int32Array))])),
        Assign(2, new MirRvalue.Construct(Share.Id, [Move(1)])),
    ];

    [Fact]
    public void Each_share_is_given_up_once()
    {
        var share = new MirRvalue.Share(At(2));
        Check(null, Drop(2));
        Check(null, Assign(3, share), Drop(2), Drop(3));
        Check(null, Assign(3, share), Drop(3), Drop(2));
        Check(null, Assign(3, new MirRvalue.Use(Move(2))), Drop(3));
        Check("share of _2, which is not live", Assign(6, new MirRvalue.Wrap(new LocalId(2))), Assign(3, share), Drop(3), Drop(6));
        Check("returns without ending [_2]");
        Check("returns without ending [_3]", Assign(3, share), Drop(2));
        Check("drop of _2, which is not live", Drop(2), Drop(2));
        Check("copies _2 of type Shared(1)", Assign(3, new MirRvalue.Use(new MirOperand.Copy(At(2)))), Drop(2), Drop(3));
        Check("drop of _1, which is not live", Drop(1), Drop(2)); // The object moved into its first share.
    }

    [Fact]
    public void Nothing_behind_a_share_changes()
    {
        Check(null, Assign(5, new MirRvalue.Use(new MirOperand.Copy(Number))), Drop(2));
        Check(null, Assign(9, new MirRvalue.Borrow(Number, IsExclusive: false)), new MirStatement.StorageDead(new LocalId(9)), Drop(2));
        Check("which is read-only", new MirStatement.Assign(Number, new MirRvalue.Use(MirOperand.ConstInt32(2))), Drop(2));
        Check("cannot be borrowed", Assign(8, new MirRvalue.Borrow(Number, IsExclusive: true)), new MirStatement.StorageDead(new LocalId(8)), Drop(2));
        Check("takes _2.0.1", Assign(10, new MirRvalue.Take(At(2, 0, 1))), Drop(10), Drop(2));
        Check("drop of _2", Assign(9, new MirRvalue.Borrow(Number, IsExclusive: false)), Drop(2), new MirStatement.StorageDead(new LocalId(9)));
    }

    [Fact]
    public void Only_shares_of_the_same_class_are_compared()
    {
        var number = new MirRvalue.Construct(Other.Id, [MirOperand.ConstInt32(1)]);
        Check(null, Compare(MirBinaryOperator.Equal, 2, 2), Drop(2));
        Check(null, Assign(6, new MirRvalue.Wrap(new LocalId(2))), Compare(MirBinaryOperator.NotEqual, 6, 6), Drop(6));
        Check("operands", Assign(7, number), Compare(MirBinaryOperator.Equal, 2, 7), Drop(2), Drop(7));
        Check("LessThan of", Compare(MirBinaryOperator.LessThan, 2, 2), Drop(2));
        Check("moves the share _2 into an operation that only reads it", Assign(4, new MirRvalue.Binary(MirBinaryOperator.Equal, Move(2), new MirOperand.Copy(At(2)))));

        static MirStatement Compare(MirBinaryOperator kind, int left, int right) =>
            Assign(4, new MirRvalue.Binary(kind, new MirOperand.Copy(At(left)), new MirOperand.Copy(At(right))));
    }

    [Fact]
    public void A_shared_class_has_only_its_content_and_no_other_owner()
    {
        const string Rule = "a shared class without exactly one field, its content";
        CheckClass(Rule, Share with { Fields = [] });
        CheckClass(Rule, Share with { Fields = [new MirField("A", MirType.Int32), new MirField("B", MirType.Int32)] });
        CheckClass(Rule, Share with { IsLock = true });
        CheckClass(Rule, Share with { IsStruct = true });
        CheckClass("has invalid type", Item with { Fields = [new MirField("A", MirType.Owner(Share.Id))] });
        CheckClass("has invalid type", Item with { Fields = [new MirField("A", MirType.Shared(Item.Id))] });

        static void CheckClass(string error, MirClass changed)
        {
            MirClass[] classes = [Item, Share, Other];
            classes[changed.Id.Index] = changed;
            Assert.False(Verify(classes, [Zero], out var errors));
            Assert.Contains(errors, e => e.Contains(error, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData(NativeTarget.WindowsX64)]
    [InlineData(NativeTarget.LinuxX64)]
    public void Only_programs_with_threads_count_atomically(NativeTarget target)
    {
        const string Source = """
            using SafeSharp;
            struct Work : IWork<Shared<int>> { public void Run(int thread, in Shared<int> shared) { var other = shared; } }
            static class Program
            {
                static int Main()
                {
                    var shared = new Shared<int>(3);
                    var other = shared;
                    RUN
                    return other == shared ? other.Value : 0;
                }
            }
            """;
        string alone = Emit(Source.Replace("RUN", ""));
        string module = Emit(Source.Replace("RUN", "var work = new Work(); Threads.Run(2, in work, in shared);"));

        Assert.Contains("@safesharp_share_object(", alone);
        Assert.DoesNotContain("atomicrmw", alone);
        Assert.Contains("%before = atomicrmw sub ptr %address, i64 1 release", module[module.IndexOf("define internal ptr @safesharp_release_object", StringComparison.Ordinal)..]);

        string Emit(string source)
        {
            var result = RoslynFrontend.Compile("p.cs", source);
            Assert.Empty(result.Diagnostics);
            return LlvmEmitter.Emit(result.Program!, "p.cs", target);
        }
    }

    /// <summary>
    /// Which structs have shares does not depend on the order in which they are declared or used: a struct in a field of another one may
    /// not be complete yet when that one is. The verifier would find a copy that counts nothing.
    /// </summary>
    [Fact]
    public void Finds_structs_with_shares_in_every_order()
    {
        string[] types = ["struct A { public Shared<Node>? To; }", "struct B { public A Inner; public A Other; }", "sealed class Node { public B Back; public B[]? All; }", "struct C { public B Inner; public int N; }"];
        string[] uses = ["A a = default; var a2 = a;", "B b = default; var b2 = b;", "Node? n = null; var n2 = n;", "C c = default; var c2 = c;"];
        foreach (var order in Permutations(4))
        {
            foreach (var used in Permutations(4))
            {
                string source = "using SafeSharp; " + string.Concat(order.Select(i => types[i])) + $"static class Program {{ static int Main() {{ {string.Concat(used.Select(i => uses[i]))} return 0; }} }}";
                var result = RoslynFrontend.Compile("p.cs", source);
                Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
                var shares = new SharedValues(result.Program!.Program.Classes);
                Assert.Equal(["A", "B", "C"], result.Program.Program.Classes.Where(c => c.IsStruct && shares.IsShared(MirType.Struct(c.Id))).Select(c => c.Name).Order());
            }
        }

        static IEnumerable<int[]> Permutations(int count) => count == 0 ? [[]]
            : Permutations(count - 1).SelectMany(p => Enumerable.Range(0, count).Select(i => (int[])[.. p[..i], count - 1, .. p[i..]]));
    }

    private static Place At(int local, params int[] fields) => new(new LocalId(local), [.. fields.Select(f => (MirProjection)new MirProjection.Field(new FieldId(f)))]);

    private static MirOperand Move(int local) => new MirOperand.Move(new LocalId(local));

    private static MirStatement Assign(int local, MirRvalue value) => new MirStatement.Assign(At(local), value);

    private static MirStatement Drop(int local) => new MirStatement.Drop(new LocalId(local));

    private static void Check(string? error, params MirStatement[] statements)
    {
        bool isValid = Verify([Item, Share, Other], [.. Start, .. statements, Zero], out var errors);
        string all = string.Join('\n', errors);
        Assert.True(error is null ? isValid : !isValid && all.Contains(error, StringComparison.Ordinal), $"expected '{error}' but found\n{all}");
    }

    private static bool Verify(MirClass[] classes, MirStatement[] statements, out IReadOnlyList<string> errors)
    {
        var main = new MirMethod(
            new MethodId(0),
            "Program.Main()",
            MirType.Int32,
            ParameterCount: 0,
            [
                new MirLocal(LocalId.Return, MirType.Int32, MirLocalKind.Return, null),
                .. Types.Select((type, i) => new MirLocal(new LocalId(i + 1), type, MirLocalKind.User, $"v{i + 1}")),
            ],
            [new MirBlock([.. statements], new MirTerminator.Return())]);
        bool isValid = MirVerifier.TryVerify(new MirProgram([.. classes], [main], new MethodId(0)), out _, out var found);
        errors = [.. found];
        return isValid;
    }
}
