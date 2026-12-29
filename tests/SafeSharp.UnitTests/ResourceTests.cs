using System.Collections.Immutable;
using SafeSharp.Analysis;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Hand-built MIR for ADR-0036: nothing but closing frees a resource, exactly once, and nothing uses it afterwards.</summary>
public class ResourceTests
{
    private static readonly MirClass File = new(new ClassId(0), "File", [new MirField("Handle", MirType.Int64)], IsResource: true);
    private static readonly MirType Resource = MirType.Owner(new ClassId(0));
    private static readonly MirType Maybe = MirType.Nullable(Resource);
    private static readonly MirType Bytes = MirType.Array(MirType.Byte);
    private static readonly MirType Shared = MirType.Reference(Resource, isExclusive: false);
    private static readonly MirType Exclusive = MirType.Reference(Resource, isExclusive: true);

    /// <summary>Every resource is opened on a line of its own, because the analysis reports each one once.</summary>
    private static int _line;

    private static Place At(int local) => new(new LocalId(local));

    private static MirOperand Move(int local) => new MirOperand.Move(new LocalId(local));

    private static MirStatement Assign(int local, MirRvalue value) => new MirStatement.Assign(At(local), value, new SourceSpan("a.cs", ++_line, 1, _line, 2));

    private static MirStatement Open(int local) => new MirStatement.Assign(At(local), new MirRvalue.Construct(new ClassId(0), [new MirOperand.ConstInteger(MirType.Int64, 1)]), new SourceSpan("a.cs", ++_line, 1, _line, 2));

    private static MirStatement Close(int local) => new MirStatement.Close(new LocalId(local));

    private static MirStatement Drop(int local) => new MirStatement.Drop(new LocalId(local));

    private static MirStatement End(int local) => new MirStatement.StorageDead(new LocalId(local));

    private static MirStatement Array(int local) => Assign(local, new MirRvalue.AllocateArray(MirType.Byte, MirOperand.ConstInt32(4)));

    private static MirStatement Borrow(int local, int of, bool isExclusive) => Assign(local, new MirRvalue.Borrow(At(of), isExclusive));

    [Fact]
    public void Closing_consumes_the_resource()
    {
        Check(null, [Resource], Open(1), Close(1));
        Check(null, [Resource], Open(1), Close(1), Open(1), Close(1));
        Check(null, [Resource, Maybe], Open(1), Assign(2, new MirRvalue.Wrap(new LocalId(1))), Close(2));
        Check(null, [Maybe], Assign(1, new MirRvalue.Use(new MirOperand.ConstNull(Maybe))), Close(1));
        Check("close of _1, which is not live", [Resource], Open(1), Close(1), Close(1));
        Check("close of _1, which is not live", [Resource], Close(1));
        Check("close of _1, which is not live", [Resource, Resource], Open(1), Assign(2, new MirRvalue.Use(Move(1))), Close(2), Close(1));
        Check("_1, which is not live", [Resource], Open(1), Close(1), Assign(0, new MirRvalue.Convert(new MirOperand.Copy(At(1).Field(new FieldId(0))), MirType.Int32)));
        Check("close of _1 during a loan of _1", [Resource, Shared], Open(1), Borrow(2, 1, false), Close(1), End(2));
        Check("_1", [Resource], Open(1)); // Still live when the method returns.
    }

    [Fact]
    public void Nothing_else_frees_it()
    {
        Check("not a resource", [Resource], Open(1), Drop(1));
        Check("not a resource", [Resource, Maybe], Open(1), Assign(2, new MirRvalue.Wrap(new LocalId(1))), Drop(2));
        Check("without closing it", [Resource, Exclusive, Resource], Open(1), Borrow(2, 1, true), Open(3), new MirStatement.Replace(At(2).Referent(), Move(3), new SourceSpan("a.cs", ++_line, 1, _line, 2)), End(2), Close(1));
        Check("a resource", [Bytes], Array(1), Close(1));
        Check("a resource", [MirType.Int32], Assign(1, new MirRvalue.Use(MirOperand.ConstInt32(1))), Close(1));
        Check("a resource", [Resource, Shared], Open(1), Borrow(2, 1, false), Close(2), Close(1));
    }

    [Fact]
    public void It_is_not_a_part_of_anything()
    {
        Check("field Part is a resource", [], [File, new MirClass(new ClassId(1), "Log", [new MirField("Part", Maybe)])]);
        Check("field Part is a resource", [], [File, new MirClass(new ClassId(1), "Log", [new MirField("Part", Resource)])]);
        Check("Part", [], [File, new MirClass(new ClassId(1), "Log", [new MirField("Part", Maybe)], IsStruct: true)]);
        Check("Part", [], [File, new MirClass(new ClassId(1), "Log", [new MirField("Part", MirType.Array(Maybe))])]);
        Check("Other", [], [File, File with { Id = new ClassId(1), Name = "Other", Fields = [new MirField("Handle", MirType.Int64), new MirField("Next", Maybe)] }]);
        Check("invalid type", [MirType.Array(Maybe)], [File]);
        Check("a resource without a handle", [], [File with { Fields = [] }]);
        Check("a resource without a handle", [], [File with { Fields = [new MirField("Handle", MirType.Int32)] }]);
        Check("a resource without a handle", [], [File with { IsStruct = true }]);
    }

    /// <summary>ADR-0058: a class of the program, whose own method does what closing a handle does.</summary>
    [Fact]
    public void A_disposable_class_needs_no_handle_but_has_the_same_rules()
    {
        var guard = new MirClass(new ClassId(0), "Guard", [], IsResource: true, IsDisposable: true);
        Check(null, [Resource], [guard], Open(1, []), Close(1));
        Check("not a resource", [Resource], [guard], Open(1, []), Drop(1));
        Check("close of _1, which is not live", [Resource], [guard], Open(1, []), Close(1), Close(1));
        Check("_1", [Resource], [guard], Open(1, []));
        Check("field Part is a resource", [], [guard, new MirClass(new ClassId(1), "Log", [new MirField("Part", Maybe)])]);
        Check("disposable without being an ordinary resource", [], [guard with { IsResource = false }]);
        Check("disposable without being an ordinary resource", [], [guard with { IsStruct = true }]);
        Check("disposable without being an ordinary resource", [], [guard with { CanBeShared = true }]);
        Check("disposable without being an ordinary resource", [], [guard with { IsThread = true, Fields = [new MirField("_handle", MirType.Int64)] }]);

        static MirStatement Open(int local, ImmutableArray<MirOperand> values) =>
            new MirStatement.Assign(At(local), new MirRvalue.Construct(new ClassId(0), values), new SourceSpan("a.cs", ++_line, 1, _line, 2));
    }

    [Fact]
    public void The_operations_of_the_system_have_types_and_access()
    {
        var wide = new MirOperand.ConstInteger(MirType.Int64, 1);
        var one = MirOperand.ConstInt32(1);
        var path = new MirRvalue.OpenFile(At(1), IsNew: false);
        MirRvalue.Transfer read = new(wide, At(1), one, one, IsWrite: false);
        Check(null, [Bytes, MirType.Int64], Array(1), Assign(2, path), Drop(1));
        Check("path of a file", [MirType.Array(MirType.Char), MirType.Int64], Assign(1, new MirRvalue.AllocateArray(MirType.Char, one)), Assign(2, path), Drop(1));
        Check("_1, which is not live", [Bytes, MirType.Int64], Assign(2, path));
        Check(null, [Bytes], Array(1), Assign(0, read), Drop(1));
        Check(null, [Bytes], Array(1), Assign(0, read with { IsWrite = true }), Drop(1));
        Check("_1, which is not live", [Bytes], Assign(0, read));
        Check("_1, which is not live", [Bytes], Assign(0, read with { IsWrite = true }));
        Check("handle", [Bytes], Array(1), Assign(0, read with { Handle = one }), Drop(1));
        Check("start", [Bytes], Array(1), Assign(0, read with { Start = wide }), Drop(1));
        Check("number of bytes", [Bytes], Array(1), Assign(0, read with { Count = wide }), Drop(1));
        Check("buffer", [MirType.Array(MirType.SByte)], Assign(1, new MirRvalue.AllocateArray(MirType.SByte, one)), Assign(0, read), Drop(1));

        Check(null, [MirType.Int64], Assign(1, new MirRvalue.SystemCall(MirSystemFunction.Accept, [wide, one])));
        Check("argument 1 of Accept", [MirType.Int64], Assign(1, new MirRvalue.SystemCall(MirSystemFunction.Accept, [one, one])));
        Check("argument 2 of Listen", [MirType.Int64], Assign(1, new MirRvalue.SystemCall(MirSystemFunction.Listen, [one, wide, one])));
        Check(null, [MirType.Int64], Assign(1, new MirRvalue.SystemCall(MirSystemFunction.Listen, [one, one, one])));
        Check("a wrong number of arguments", [MirType.Int64], Assign(1, new MirRvalue.SystemCall(MirSystemFunction.Listen, [one, one])));
        Check(null, [MirType.Int64], Assign(1, new MirRvalue.SystemCall(MirSystemFunction.Connect, [one, one, one])));
        Check("argument 1 of Connect", [MirType.Int64], Assign(1, new MirRvalue.SystemCall(MirSystemFunction.Connect, [wide, one, one])));
        Check("argument 3 of Connect", [MirType.Int64], Assign(1, new MirRvalue.SystemCall(MirSystemFunction.Connect, [one, one, wide])));
        Check("a wrong number of arguments", [MirType.Int64], Assign(1, new MirRvalue.SystemCall(MirSystemFunction.Connect, [one, one])));
        Check(null, [MirType.Int64], Assign(1, new MirRvalue.SystemCall(MirSystemFunction.FinishWriting, [wide])));
        Check("argument 1 of FinishWriting", [MirType.Int64], Assign(1, new MirRvalue.SystemCall(MirSystemFunction.FinishWriting, [one])));
        Check("a wrong number of arguments", [MirType.Int64], Assign(1, new MirRvalue.SystemCall(MirSystemFunction.LocalPort, [wide, wide])));
        Check("unknown system function", [MirType.Int64], Assign(1, new MirRvalue.SystemCall((MirSystemFunction)99, [wide])));
        Check("assignment", [MirType.Int32], Assign(1, new MirRvalue.SystemCall(MirSystemFunction.LocalPort, [wide])));

        var shared = MirType.Reference(Bytes, isExclusive: false);
        var exclusive = MirType.Reference(Bytes, isExclusive: true);
        Check(null, [Bytes, shared], Array(1), Borrow(2, 1, false), Assign(0, read with { IsWrite = true }), End(2), Drop(1));
        Check("write to _1 during a loan of _1", [Bytes, shared], Array(1), Borrow(2, 1, false), Assign(0, read), End(2), Drop(1));
        Check("read of _1 during an exclusive loan of _1", [Bytes, exclusive], Array(1), Borrow(2, 1, true), Assign(0, read with { IsWrite = true }), End(2), Drop(1));
        Check("which cannot be changed", [Bytes, shared], Array(1), Borrow(2, 1, false), Assign(0, read with { Buffer = At(2).Referent() }), End(2), Drop(1));
        Check(null, [Bytes, exclusive], Array(1), Borrow(2, 1, true), Assign(0, read with { Buffer = At(2).Referent() }), End(2), Drop(1));
    }

    /// <summary>The analysis reports each point where it would have to free a resource, instead of doing so.</summary>
    [Fact]
    public void The_analysis_never_frees_one()
    {
        Assert.Equal([], Codes([Resource], Open(1), Close(1)));
        Assert.Equal([DiagnosticCodes.OpenResource], Codes([Resource], Open(1), End(1)));
        Assert.Equal([DiagnosticCodes.OpenResource], Codes([Resource], Open(1), Open(1), Close(1)));
        Assert.Equal([DiagnosticCodes.UseAfterMove], Codes([Resource, Resource], Open(1), Assign(2, new MirRvalue.Use(Move(1))), Close(2), Close(1)));
        Assert.Equal(
            [DiagnosticCodes.OpenResource],
            Codes([Resource, Exclusive, Resource], Open(1), Borrow(2, 1, true), Open(3), new MirStatement.Replace(At(2).Referent(), Move(3), new SourceSpan("a.cs", ++_line, 1, _line, 2)), End(2), Close(1)));
    }

    private static string[] Codes(MirType[] types, params MirStatement[] statements) =>
        [.. OwnershipAnalysis.Run(Program([File], types, statements)).Diagnostics.Select(d => d.Code)];

    private static void Check(string? error, MirType[] types, params MirStatement[] statements) => Check(error, types, [File], statements);

    private static void Check(string? error, MirType[] types, MirClass[] classes, params MirStatement[] statements)
    {
        bool isValid = MirVerifier.TryVerify(Program(classes, types, statements), out _, out var errors);
        Assert.True(
            error is null ? isValid : !isValid && errors.Any(e => e.Contains(error, StringComparison.Ordinal)),
            $"expected '{error}' but found\n{string.Join('\n', errors)}");
    }

    private static MirProgram Program(MirClass[] classes, MirType[] types, MirStatement[] statements) => new(
        [.. classes],
        [
            new MirMethod(
                new MethodId(0),
                "Program.Main()",
                MirType.Int32,
                ParameterCount: 0,
                [
                    new MirLocal(LocalId.Return, MirType.Int32, MirLocalKind.Return, null),
                    .. types.Select((type, i) => new MirLocal(new LocalId(i + 1), type, MirLocalKind.User, $"v{i + 1}")),
                ],
                [new MirBlock([Assign(0, new MirRvalue.Use(MirOperand.ConstInt32(0))), .. statements], new MirTerminator.Return())]),
        ],
        new MethodId(0));
}
