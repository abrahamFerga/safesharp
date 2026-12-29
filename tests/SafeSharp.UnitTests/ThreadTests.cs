using System.Text.RegularExpressions;
using SafeSharp.Backend.LLVM;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>ADR-0038: what the verifier demands of the two bodies that only the backend knows, and what programs pay for threads.</summary>
public class ThreadTests
{
    private static readonly MirClass Lock = new(new ClassId(0), "Lock", [new MirField("Content", MirType.Int32)], IsLock: true);
    private static readonly MirClass Work = new(new ClassId(1), "Work", [new MirField("Number", MirType.Int32)]);
    private static readonly MirClass File = new(new ClassId(2), "File", [new MirField("Handle", MirType.Int64)], IsResource: true);
    private static readonly MirClass Door = new(new ClassId(3), "Door", [new MirField("Handle", MirType.Int64)], IsResource: true, CanBeShared: true);
    private static readonly MirClass Thread = new(new ClassId(4), "Thread", [new MirField("Handle", MirType.Int64)], IsResource: true, IsThread: true);

    private static MirType Of(MirClass type) => MirType.Owner(type.Id);

    private static MirType Shared(MirType type) => MirType.Reference(type, isExclusive: false);

    private static MirType Exclusive(MirType type) => MirType.Reference(type, isExclusive: true);

    [Fact]
    public void A_parallel_call_has_a_target_that_shares_everything()
    {
        MirType[] own = [MirType.Int32, Shared(Of(Work)), Shared(MirType.Int32)];
        MirType[] target = [Shared(Of(Work)), MirType.Int32, Shared(MirType.Int32)];
        Check(true, own, target);
        Check(false, [MirType.Int64, own[1], own[2]], target);
        Check(false, [own[0], Exclusive(Of(Work)), own[2]], target);
        Check(false, [own[0], own[1], Exclusive(MirType.Int32)], target);
        Check(false, [own[0], own[1], MirType.Int32], target);
        Check(false, own, [Exclusive(Of(Work)), target[1], target[2]]);
        Check(false, own, [target[0], target[1], Exclusive(MirType.Int32)]);
        Check(false, own, [Shared(Of(Lock)), target[1], target[2]]);
        Check(false, own, [target[0], target[1], Shared(MirType.Int64)]);
        Check(false, own, [target[0], target[1]]);
        Check(false, own, target, MirType.Int32);
        Check(true, [own[0], own[1], Shared(Of(Door))], [target[0], target[1], Shared(Of(Door))]);
        Check(false, [own[0], own[1], Shared(Of(File))], [target[0], target[1], Shared(Of(File))]); // Two threads would use one file.
        Check(false, [own[0], own[1], Shared(MirType.Nullable(Of(File)))], [target[0], target[1], Shared(MirType.Nullable(Of(File)))]);
        Check(false, [own[0], Shared(Of(File)), own[2]], [Shared(Of(File)), target[1], target[2]]);

        static void Check(bool isValid, MirType[] own, MirType[] target, MirType? result = null) =>
            Verify(isValid, new MirParallelCall(new MethodId(1)), own, (target, result ?? MirType.Void));
    }

    [Fact]
    public void A_locked_call_gives_its_target_the_content_of_the_lock()
    {
        MirType[] own = [Shared(Of(Lock)), Exclusive(Of(Work))];
        MirType[] target = [Exclusive(Of(Work)), Exclusive(MirType.Int32)];
        Check(true, own, target);
        Check(true, own, [Shared(Of(Work)), target[1]]); // It does not change its own object.
        Check(false, [Shared(Of(Work)), own[1]], target); // No lock.
        Check(false, [Shared(MirType.Nullable(Of(Lock))), own[1]], target);
        Check(false, [Exclusive(Of(Lock)), own[1]], target);
        Check(false, [own[0], Shared(Of(Work))], target);
        Check(false, own, [target[0], Exclusive(MirType.Int64)]);
        Check(false, own, [target[0], Shared(MirType.Int32)]);
        Check(false, own, [Exclusive(Of(Lock)), target[1]]);
        Check(false, own, [target[0]]);
        Check(false, own, target, MirType.Bool);

        // Who gets a lent object may not put another one in its place.
        var lent = MirType.Reference(Of(Work), isExclusive: true, isLent: true);
        Check(true, [own[0], lent], [lent, target[1]]);
        Check(true, own, [lent, target[1]]);
        Check(true, [own[0], lent], [Shared(Of(Work)), target[1]]);
        Check(false, [own[0], lent], target);

        static void Check(bool isValid, MirType[] own, MirType[] target, MirType? result = null) =>
            Verify(isValid, new MirLockedCall(new MethodId(1)), own, (target, result ?? MirType.Void));
    }

    /// <summary>ADR-0056: exactly one side owns the object, and nobody else has a part of it.</summary>
    [Fact]
    public void A_started_call_gives_its_object_away()
    {
        Check(true, [Of(Work)], [Of(Work)]);
        Check(true, [Of(Lock)], [Of(Lock)]);
        Check(false, [Shared(Of(Work))], [Shared(Of(Work))]);
        Check(false, [Exclusive(Of(Work))], [Exclusive(Of(Work))]);
        Check(false, [Of(Work)], [Shared(Of(Work))]);
        Check(false, [Of(Work)], [Of(Lock)]);
        Check(false, [Of(Work)], []);
        Check(false, [Of(Work), MirType.Int32], [Of(Work), MirType.Int32]);
        Check(false, [MirType.Nullable(Of(Work))], [MirType.Nullable(Of(Work))]);
        Check(false, [MirType.Int32], [MirType.Int32]);
        Check(false, [Of(File)], [Of(File)]);
        Check(false, [Of(Door)], [Of(Door)]); // Nobody would close it.
        Check(false, [Of(Work)], [Of(Work)], result: MirType.Int32);
        Check(false, [Of(Work)], [Of(Work)], own: MirType.Void);
        Check(false, [Of(Work)], [Of(Work)], own: MirType.Int64);
        Check(false, [Of(Work)], [Of(Work)], own: Of(File));
        Check(false, [Of(Work)], [Of(Work)], own: MirType.Nullable(Of(Thread)));

        static void Check(bool isValid, MirType[] given, MirType[] taken, MirType? result = null, MirType? own = null) =>
            Assert.Equal(isValid, MirVerifier.TryVerify(Started(given, taken, result ?? MirType.Void, own ?? Of(Thread)), out _, out _));
    }

    [Fact]
    public void Only_a_resource_can_be_a_thread()
    {
        Check(true, Thread);
        Check(false, Thread with { IsResource = false });
        Check(false, Thread with { Fields = [.. Thread.Fields, new MirField("More", MirType.Int32)] });

        static void Check(bool isValid, MirClass thread) =>
            Assert.Equal(isValid, MirVerifier.TryVerify(new([Lock, Work, File, Door, thread], [Entry(0)], new MethodId(0)), out _, out _));
    }

    /// <summary>The runtime takes the handle for the address of what it knows about the thread, so no number can become one.</summary>
    [Fact]
    public void Only_a_started_call_gives_a_thread_its_handle()
    {
        var valid = Started([Of(Work)], [Of(Work)], MirType.Void, Of(Thread));
        var worker = new Place(new LocalId(1));
        var handle = worker.Referent().Field(new FieldId(0));
        Check(null, Of(File), new MirStatement.Assign(new Place(LocalId.Return), new MirRvalue.Construct(File.Id, [new MirOperand.ConstInteger(MirType.Int64, 16)])));
        Check("creates a Thread without a thread", Of(Thread), new MirStatement.Assign(new Place(LocalId.Return), new MirRvalue.Construct(Thread.Id, [new MirOperand.ConstInteger(MirType.Int64, 16)])));
        Check("M3()", MirType.Int64, new MirStatement.Assign(new Place(LocalId.Return), new MirRvalue.Use(new MirOperand.Copy(handle))));
        Check("M3()", MirType.Void, new MirStatement.Assign(handle, new MirRvalue.Use(new MirOperand.ConstInteger(MirType.Int64, 16))));

        void Check(string? error, MirType result, MirStatement statement)
        {
            var program = valid with { Methods = valid.Methods.Add(Method(3, [Exclusive(Of(Thread))], result, [statement, new MirStatement.StorageDead(new LocalId(1))], new MirTerminator.Return())) };
            bool isValid = MirVerifier.TryVerify(program, out _, out var errors);
            Assert.True(error is null ? isValid : !isValid && errors.All(e => e.Contains(error, StringComparison.Ordinal)), string.Join('\n', errors));
        }
    }

    private static MirProgram Started(MirType[] given, MirType[] taken, MirType result, MirType own)
    {
        var program = Program(new MirStartedCall(new MethodId(1)), given, (taken, result));
        var start = program.Methods[0];
        start = start with { ReturnType = own, Locals = start.Locals.SetItem(0, start.Locals[0] with { Type = own }) };
        return program with { Methods = program.Methods.SetItem(0, start) };
    }

    [Fact]
    public void A_test_of_a_locked_call_changes_nothing()
    {
        MirType[] test = [Shared(Of(Work)), Shared(MirType.Int32)];
        Check(true, test, MirType.Bool);
        Check(false, test, MirType.Void);
        Check(false, [Exclusive(Of(Work)), test[1]], MirType.Bool);
        Check(false, [test[0], Exclusive(MirType.Int32)], MirType.Bool);
        Check(false, [test[0], Shared(MirType.Int64)], MirType.Bool);
        Check(false, [Shared(Of(Lock)), test[1]], MirType.Bool);
        Check(false, [test[0]], MirType.Bool);

        static void Check(bool isValid, MirType[] test, MirType result) => Verify(
            isValid,
            new MirLockedCall(new MethodId(1), new MethodId(2)),
            [Shared(Of(Lock)), Exclusive(Of(Work))],
            ([Exclusive(Of(Work)), Exclusive(MirType.Int32)], MirType.Void),
            (test, result));
    }

    [Fact]
    public void A_trusted_body_has_a_target_with_code()
    {
        MirType[] own = [Shared(Of(Lock)), Exclusive(Of(Work))];
        var valid = Program(new MirLockedCall(new MethodId(1)), own, ([Exclusive(Of(Work)), Exclusive(MirType.Int32)], MirType.Void));
        Assert.True(MirVerifier.TryVerify(valid, out _, out _));
        AssertInvalid(valid, m => m with { Trusted = new MirLockedCall(new MethodId(9)) }, "target is not a method with code");
        AssertInvalid(valid, m => m with { Trusted = new MirLockedCall(new MethodId(0)) }, "target is not a method with code"); // Itself.
        AssertInvalid(valid, m => m with { Trusted = new MirLockedCall(new MethodId(1), new MethodId(9)) }, "target is not a method with code");
        AssertInvalid(valid, m => m with { Blocks = [new MirBlock([], new MirTerminator.Return())] }, "signature does not fit");
        AssertInvalid(valid, m => m with { IsOfLibrary = false }, "only a method of the library can have no code");

        static void AssertInvalid(MirProgram program, Func<MirMethod, MirMethod> change, string error)
        {
            Assert.False(MirVerifier.TryVerify(program with { Methods = program.Methods.SetItem(0, change(program.Methods[0])) }, out _, out var errors));
            Assert.Contains(errors, e => e.Contains(error, StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// Other threads can change the content. Even the only owner of a lock can still change it through a shared reference, so
    /// nothing but the runtime reads or lends it.
    /// </summary>
    [Fact]
    public void The_content_of_a_lock_cannot_be_reached()
    {
        Check(true, Exclusive(Of(Work)));
        Check(false, Exclusive(Of(Lock)));
        Check(false, Shared(Of(Lock)));
        Assert.False(MirVerifier.TryVerify(With(Lock with { Fields = [] }), out _, out _));
        Assert.False(MirVerifier.TryVerify(With(Lock with { Fields = [.. Lock.Fields, .. Work.Fields] }), out _, out _));
        Assert.False(MirVerifier.TryVerify(With(Lock with { IsStruct = true }), out _, out _));

        static void Check(bool isValid, MirType reference)
        {
            var read = new MirStatement.Assign(
                new Place(LocalId.Return),
                new MirRvalue.Use(new MirOperand.Copy(new Place(new LocalId(1)).Referent().Field(new FieldId(0)))));
            var program = With(Lock);
            program = program with { Methods = program.Methods.Add(Method(1, [reference], MirType.Int32, [read, new MirStatement.StorageDead(new LocalId(1))], new MirTerminator.Return())) };
            Assert.Equal(isValid, MirVerifier.TryVerify(program, out _, out _));
        }

        static MirProgram With(MirClass type) => new([type, Work, File, Door], [Entry(0)], new MethodId(0));
    }

    [Theory]
    [InlineData(NativeTarget.WindowsX64)]
    [InlineData(NativeTarget.LinuxX64)]
    public void Only_programs_with_threads_pay_for_them(NativeTarget target)
    {
        const string Rest = """
            struct Set : IChange<string> { public void Change(ref string value) { value = value + "x"; } }
            static class Program
            {
                static void Main()
                {
                    string text = Console.ReadLine() ?? "";
                    var texts = new HashSet<string> { text };
                    var all = new Locked<string>(text);
                    var set = new Set();
                    all.Change(ref set);
                    RUN
                    Console.WriteLine(text);
                }
            }
            """;
        string alone = Emit(Rest.Replace("RUN", ""));
        alone = System.Text.RegularExpressions.Regex.Replace(alone, "(load|store) atomic [^\n]* ptr %address monotonic", ""); // Of the lock, which says whose it is.
        Assert.DoesNotMatch("atomic|cmpxchg|_output_lock|_input_lock|run_threads|is_failing", alone.Replace("cmpxchg ptr @safesharp_seed", "").Replace("load atomic i64, ptr @safesharp_seed", ""));
        Assert.Contains("call void @safesharp_enter_lock", alone);

        string module = Emit("struct Show : IWork<string> { public void Run(int thread, in string shared) { Console.WriteLine(shared); } }\n"
            + Rest.Replace("RUN", "var show = new Show(); Threads.Run(2, in show, in text);"));
        Assert.All(
            [
                "atomicrmw add ptr %address, i64 1 monotonic", "atomicrmw sub ptr %address, i64 1 release", "fence acquire",
                "call void @safesharp_lock_output()", "call void @safesharp_unlock_output()", "call void @safesharp_lock_input()", "call void @safesharp_unlock_input()",
                "atomicrmw xchg ptr @safesharp_is_failing, i32 1", "cmpxchg ptr @safesharp_seed, i64 0, i64 %seed", "call void @safesharp_run_threads(i32 %arg1, ",
            ],
            text => Assert.Contains(text, module));
        Assert.DoesNotContain("use_one_heap", module);
        Assert.DoesNotContain("load i64, ptr %address, align 2", module);
        if (target == NativeTarget.WindowsX64)
        {
            // Each thread needs what is left of its stack to report the overflow (ADR-0010).
            Assert.Matches("define internal i32 @\"thread SafeSharp.Threads.Run<[^\"]*\"\\(ptr %start\\) \\{\nentry:\n  call void @safesharp_keep_stack_for_overflow\\(\\)", module);
        }

        string Emit(string source)
        {
            var result = RoslynFrontend.Compile("p.cs", "using System; using System.Collections.Generic; using SafeSharp;\n" + source);
            Assert.Empty(result.Diagnostics);
            return LlvmEmitter.Emit(result.Program!, "p.cs", target);
        }
    }

    /// <summary>Every lock that a method takes, it gives back on every way out, also in <c>ReadLine</c>.</summary>
    [Fact]
    public void The_library_gives_the_input_back()
    {
        var result = RoslynFrontend.Compile("p.cs", "static class Program { static int Main() { var line = System.Console.ReadLine(); return line == null ? System.Console.Read() : 1; } }");
        string text = MirPrinter.Print(result.Program!.Program);
        string readLine = Regex.Match(text, @"fn System\.Console\.ReadLine.*?(?=\nfn|\z)", RegexOptions.Singleline).Value;

        Assert.Equal(1, Regex.Count(readLine, "LockInput"));
        Assert.Equal(2, Regex.Count(readLine, "UnlockInput"));
        Assert.Equal(1, Regex.Count(text[..text.IndexOf("fn System.Console.ReadLine", StringComparison.Ordinal)], "UnlockInput"));
    }

    private static void Verify(bool isValid, MirTrustedBody trusted, MirType[] own, params (MirType[] Parameters, MirType Result)[] targets)
    {
        bool found = MirVerifier.TryVerify(Program(trusted, own, targets), out _, out var errors);
        Assert.True(found == isValid, string.Join('\n', errors));
        Assert.All(errors, e => Assert.Contains("signature does not fit", e));
    }

    private static MirProgram Program(MirTrustedBody trusted, MirType[] own, params (MirType[] Parameters, MirType Result)[] targets) => new(
        [Lock, Work, File, Door, Thread],
        [
            Method(0, own, MirType.Void, [], new MirTerminator.Fail(MirFailure.InvalidArgument)) with { Trusted = trusted, IsOfLibrary = true },
            .. targets.Select((t, i) => Method(i + 1, t.Parameters, t.Result, [], new MirTerminator.Fail(MirFailure.InvalidArgument))),
            Entry(targets.Length + 1),
        ],
        new MethodId(targets.Length + 1));

    private static MirMethod Entry(int id) => Method(id, [], MirType.Void, [], new MirTerminator.Return());

    private static MirMethod Method(int id, MirType[] parameters, MirType result, MirStatement[] statements, MirTerminator end) => new(
        new MethodId(id),
        $"M{id}()",
        result,
        parameters.Length,
        [new MirLocal(LocalId.Return, result, MirLocalKind.Return, null), .. parameters.Select((p, i) => new MirLocal(new LocalId(i + 1), p, MirLocalKind.Parameter, $"p{i}"))],
        [new MirBlock([.. statements], end)]);
}
