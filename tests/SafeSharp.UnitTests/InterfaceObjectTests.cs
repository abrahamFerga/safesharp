using System.Collections.Immutable;
using SafeSharp.Analysis;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>
/// The verifiers and analyses on objects behind an interface, as specified in ADR-0051. The programs are MIR in the notation of
/// <see cref="MirPrinter"/>, except that <c>_1.as2</c> is the object in <c>_1</c> as one of class 2.
/// </summary>
public class InterfaceObjectTests
{
    private static readonly ImmutableArray<MirClass> Classes = MirText.Classes("""
        class Square { A: i32 }
        class Pair { L: IShape?, R: IShape? }
        class Other { A: i32 }
        interface IShape { Square, Pair }
        interface IOther { Other }
        struct S { V: i32 }
        """);

    private const string Library = """
        fn Main() -> void
          return
        """;

    private static MirProgram Parse(string body) => MirText.Parse(Classes, $"fn F{body}\n{Library}");

    private static string[] Verify(MirProgram program)
    {
        MirVerifier.TryVerify(program, out _, out var errors);
        return [.. errors];
    }

    [Theory]
    [InlineData("(s: Square) -> void\n _2: IShape\n _2 = upcast _1 to IShape\n drop _2\n return")]
    [InlineData("(s: Square?) -> void\n _2: IShape?\n _2 = upcast _1 to IShape\n drop _2\n return")]
    [InlineData("(s: IShape) -> void\n _2: Square\n _2 = downcast _1 to Square\n drop _2\n return")]
    [InlineData("(s: lent in IShape?) -> bool\n _0 = is Pair *_1\n return")]
    [InlineData("(s: lent in IShape) -> i32\n _0 = copy *_1.as0.0\n return")]
    [InlineData("(s: lent ref IShape) -> void\n _2: lent ref Square\n _2 = lend exclusive *_1.as0\n *_2.0 = const 1\n storage_dead _2\n return")]
    [InlineData("(s: lent in Square) -> void\n _2: lent in IShape\n _2 = lend shared *_1 as IShape\n storage_dead _2\n return")]
    public void Accepts(string body) => Assert.Empty(Verify(Parse(body)));

    [Theory]
    [InlineData("(s: Other) -> void\n _2: IShape\n _2 = upcast _1 to IShape\n drop _2\n return", "_1 of type Owner(2) cannot be behind interface 3")]
    [InlineData("(s: Square) -> void\n _2: Other\n _2 = upcast _1 to Other\n drop _2\n return", "_1 of type Owner(0) cannot be behind interface 2")]
    [InlineData("(s: IShape) -> void\n _2: IShape\n _2 = upcast _1 to IShape\n drop _2\n return", "cannot be behind interface 3")]
    [InlineData("(s: IShape) -> void\n _2: Other\n _2 = downcast _1 to Other\n drop _2\n return", "_1 of type Owner(3) cannot be of class 2")]
    [InlineData("(s: IShape?) -> void\n _2: Square\n _2 = downcast _1 to Square\n drop _2\n return", "cannot be of class 0")]
    [InlineData("(s: Square) -> void\n _2: Square\n _2 = downcast _1 to Square\n drop _2\n return", "cannot be of class 0")]
    [InlineData("(s: lent in IShape) -> bool\n _0 = is Other *_1\n return", "looks for class 2 in *_1")]
    [InlineData("(s: lent in Square) -> bool\n _0 = is Square *_1\n return", "looks for class 0 in *_1")]
    [InlineData("(s: lent in IShape) -> i32\n _0 = copy *_1.as2.0\n return", "does not exist")]
    [InlineData("(s: lent in IShape) -> i32\n _0 = copy *_1.0\n return", "does not exist")]
    [InlineData("(s: lent in IShape?) -> i32\n _0 = copy *_1.as0.0\n return", "does not exist")]
    [InlineData("(s: lent in Square) -> i32\n _0 = copy *_1.as0.0\n return", "does not exist")]
    [InlineData("(s: lent in IShape) -> i32\n _0 = copy *_1.as9.0\n return", "does not exist")]
    [InlineData("() -> IShape\n _0 = new IShape()\n return", "creation of an object of the interface IShape")]
    [InlineData("(s: lent in Other) -> void\n _2: lent in IShape\n _2 = lend shared *_1 as IShape\n storage_dead _2\n return", "cannot be borrowed as interface 3")]
    [InlineData("(s: IShape, o: Square) -> void\n replace _1.as0 = move _2\n drop _1\n return", "_1 as 0")] // Only the interface owner is replaced.
    [InlineData("(s: lent ref IShape) -> void\n _2: ref Square\n _2 = borrow exclusive *_1.as0\n storage_dead _2\n return", "cannot be borrowed")]
    public void Rejects(string body, string error) => Assert.Contains(Verify(Parse(body)), e => e.Contains(error, StringComparison.Ordinal));

    [Theory]
    [InlineData("(s: Square) -> void\n _2: IShape\n _2 = upcast _1 to IShape\n drop _2\n drop _1\n return", "_1")] // Two owners.
    [InlineData("(s: Square) -> void\n _2: IShape\n _2 = upcast _1 to IShape\n return", "_2")] // Nothing frees it.
    [InlineData("(s: IShape) -> void\n _2: Square\n _2 = downcast _1 to Square\n drop _1\n drop _2\n return", "_1")]
    [InlineData("(s: IShape) -> void\n _2: Square\n _3: Square\n _2 = downcast _1 to Square\n _3 = downcast _1 to Square\n drop _2\n drop _3\n return", "_1")]
    [InlineData("(s: IShape) -> bool\n drop _1\n _0 = is Square _1\n return", "_1")]
    [InlineData("(s: IShape) -> void\n _2: lent ref Square\n _2 = lend exclusive _1.as0\n drop _1\n *_2.0 = const 1\n storage_dead _2\n return", "_1")]
    public void Rejects_a_wrong_owner(string body, string local) => Assert.Contains(local, Assert.Single(Verify(Parse(body))), StringComparison.Ordinal);

    [Fact]
    public void Rejects_an_exclusive_reference_that_could_store_another_class()
    {
        var program = Parse("(s: ref Square) -> void\n _2: ref IShape\n _2 = borrow exclusive *_1\n storage_dead _2\n return");
        var method = program.Methods[0];
        var assign = (MirStatement.Assign)method.Blocks[0].Statements[0];
        var hidden = assign with { Value = (MirRvalue.Borrow)assign.Value with { Interface = new ClassId(3) } };
        var block = method.Blocks[0] with { Statements = method.Blocks[0].Statements.SetItem(0, hidden) };
        Assert.Contains("cannot be borrowed as interface 3", Assert.Single(Verify(program with { Methods = program.Methods.SetItem(0, method with { Blocks = [block] }) })), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0 0")] // Twice the same class.
    [InlineData("3")] // An interface, here itself.
    [InlineData("5")] // A struct.
    [InlineData("-1")]
    [InlineData("6")]
    public void Rejects_what_cannot_be_behind_an_interface(string implementers)
    {
        var program = Parse("() -> void\n return");
        ImmutableArray<ClassId> ids = [.. implementers.Split(' ').Select(i => new ClassId(int.Parse(i, System.Globalization.CultureInfo.InvariantCulture)))];
        var changed = program with { Classes = Classes.SetItem(3, Classes[3] with { Implementers = ids }) };
        Assert.Contains("IShape: an interface that has fields, or something other than classes behind it", Verify(changed));
    }

    [Fact]
    public void Rejects_an_interface_with_fields()
    {
        var program = Parse("() -> void\n return");
        Assert.NotEmpty(Verify(program with { Classes = Classes.SetItem(4, Classes[4] with { Fields = [new MirField("A", MirType.Int32)] }) }));
        Assert.NotEmpty(Verify(program with { Classes = Classes.SetItem(4, Classes[4] with { IsLock = true }) }));
    }

    [Theory]
    [InlineData("_3 = upcast _1 to IShape\n _4 = move _1", DiagnosticCodes.UseAfterMove)]
    [InlineData("_5 = lend shared _1 as IShape\n _4 = move _1\n _6 = is Square *_5", DiagnosticCodes.MoveWhileBorrowed)]
    [InlineData("_5 = lend shared _2.as0\n _7 = move _2\n _6 = is Square _7\n _8 = copy *_5.0", null)]
    public void Analyzes_moves_and_loans(string statements, string? code)
    {
        // The last case is written with a reference to an interface, so it is only valid MIR if the reference has that type.
        if (code is null)
        {
            Assert.NotEmpty(MirVerifier.CheckLowered(Parse($"(a: Square, b: IShape) -> void\n _3: IShape\n _4: Square\n _5: lent in IShape\n _6: bool\n _7: IShape\n _8: i32\n {statements}\n return")));
            return;
        }

        var program = Parse($"(a: Square, b: IShape) -> void\n _3: IShape\n _4: Square\n _5: lent in IShape\n _6: bool\n {statements}\n return");
        Assert.Empty(MirVerifier.CheckLowered(program));
        program = ReferenceLiveness.Run(program);
        var found = OwnershipAnalysis.Run(program).Diagnostics.Concat(BorrowAnalysis.Run(program));
        Assert.Equal(code, Assert.Single(found).Code);
    }

    [Fact]
    public void A_test_for_a_class_proves_that_there_is_an_object_on_one_way_only()
    {
        const string Method = """
            (s: lent in IShape?) -> i32
              _2: bool
              _2 = is Square *_1
              branch copy _2 ? bb1 : bb2
              {0}
              return
              {1}
              return
            """;
        const string Read = "_0 = copy *_1!.as0.0";
        Assert.Empty(NullAnalysis.Run(Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture, Method, Read, "_0 = const 0"))));
        Assert.Equal(DiagnosticCodes.MayBeNull, Assert.Single(NullAnalysis.Run(Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture, Method, "_0 = const 0", Read)))).Code);
    }

    [Fact]
    public void The_file_keeps_everything()
    {
        var program = Parse("""
            (s: IShape, a: Square, r: lent in Square) -> i32
              _4: bool
              _5: IShape
              _6: Square
              _7: lent in IShape
              _4 = is Square _1
              _0 = copy _1.as0.0
              _5 = upcast _2 to IShape
              _6 = downcast _1 to Square
              _7 = lend shared *_3 as IShape
              storage_dead _7
              drop _5
              drop _6
              return
            """);
        Assert.Empty(Verify(program));
        string file = MirFile.Write(program);
        var read = MirFile.Read(file);
        Assert.NotNull(read);
        Assert.Equal(file, MirFile.Write(read));
        string text = MirPrinter.Print(program);
        Assert.Equal(text, MirPrinter.Print(read));
        Assert.Contains("interface IShape\n  Square\n  Pair\n", text, StringComparison.Ordinal);
        Assert.Contains("(_1 as 0).0", text, StringComparison.Ordinal);
    }
}
