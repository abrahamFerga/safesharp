using System.Text.RegularExpressions;
using SafeSharp.Analysis;
using SafeSharp.Backend.LLVM;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>The terminator that ends a program for a reason that only the library knows.</summary>
public class MirFailureTests
{
    private static readonly MirType Box = MirType.Owner(new ClassId(0));

    public static TheoryData<MirFailure> Failures => [.. Enum.GetValues<MirFailure>()];

    /// <summary>The program ends there, so the method needs neither a result nor drops.</summary>
    [Theory]
    [MemberData(nameof(Failures))]
    public void A_method_can_end_with_a_failure(MirFailure reason)
    {
        var program = Program(reason, new MirStatement.Assign(new Place(new LocalId(1)), new MirRvalue.Construct(new ClassId(0), [MirOperand.ConstInt32(1)])));

        var result = OwnershipAnalysis.Run(program);
        Assert.Empty(result.Diagnostics);
        Assert.Equal(MirPrinter.Print(program), MirPrinter.Print(result.Program!));
        Assert.Contains($"fail {reason}", MirPrinter.Print(program), StringComparison.Ordinal);

        string name = Regex.Replace(reason.ToString(), "(?<!^)([A-Z])", "_$1").ToLowerInvariant();
        foreach (var target in Enum.GetValues<NativeTarget>())
        {
            string module = LlvmEmitter.Emit(Verify(result.Program!), "p.cs", target);
            Assert.Matches($@"\n(\w+):\n(  .*\n)*  call void @safesharp_fail_{name}\(ptr null\)\n  br label %\1\n", module);
            string message = reason switch
            {
                MirFailure.NoResultValue => "result has no value",
                MirFailure.NoResultError => "result has no error",
                MirFailure.NoOptionValue => "option has no value",
                _ => name.Replace('_', ' '),
            };
            Assert.Equal(reason != MirFailure.Thrown, module.Contains($"safesharp: {message}\\0A", StringComparison.Ordinal)); // 'throw' has written its text before.
            Assert.DoesNotContain("unreachable", module, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Rejects_unknown_reasons()
    {
        Assert.False(MirVerifier.TryVerify(Program((MirFailure)99), out _, out var errors));
        Assert.Contains(errors, e => e.Contains("unknown failure 99", StringComparison.Ordinal));
    }

    private static VerifiedMirProgram Verify(MirProgram program)
    {
        Assert.True(MirVerifier.TryVerify(program, out var verified, out var errors), string.Join('\n', errors));
        return verified!;
    }

    private static MirProgram Program(MirFailure reason, params MirStatement[] statements) => new(
        [new MirClass(new ClassId(0), "Box", [new MirField("Value", MirType.Int32)])],
        [
            new MirMethod(
                new MethodId(0),
                "Program.Main()",
                MirType.Int32,
                ParameterCount: 0,
                [new MirLocal(LocalId.Return, MirType.Int32, MirLocalKind.Return, null), new MirLocal(new LocalId(1), Box, MirLocalKind.User, "box")],
                [new MirBlock([.. statements], new MirTerminator.Fail(reason))]),
        ],
        new MethodId(0));
}
