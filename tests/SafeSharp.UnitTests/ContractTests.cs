using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>What <c>safesharp contracts</c> prints, see docs/contracts.md.</summary>
public class ContractTests
{
    [Fact]
    public void Prints_every_kind_of_member_in_source_order()
    {
        const string source = """
            namespace Shop;

            static class Program
            {
                static int Main() => 0;
                static void Fill(ref Item? place, out Item? made) { place = new Item(1); made = new Item(2); }
                static void Drop(Item item) { }
                static int Read(in Item item, int factor) => item.Number * factor;
                static Item? Part(in Item item) => item.Next;
                static ref int Pick(ref int a, scoped ref int b) => ref a;
                static ref readonly int Look(in int a) => ref a;
            }

            enum Color { Red }

            sealed class Fields { public int X; }

            sealed class Item
            {
                private int _seen;
                public Item(int number) { Number = number; }
                public int Number { get; private set; }
                public Item? Next { get; set; }
                public int Twice { get => Number * 2; set => Number = value / 2; }
                public int Seen { get { _seen++; return _seen; } }
                public Item? this[int i] { get { return null; } }
                public int this[char c] { set { Next = null; } }
                public Item Last() { if (Next == null) { return this; } return Next.Last(); }
                public Item Touched() { _seen++; return this; }
                public Item Copy() => new Item(Number);
                public static Item operator +(Item a, Item b) => new Item(a.Number + b.Number);
            }

            struct Counter
            {
                public int X;
                public Counter(int x) { X = x; }
                public void Bump() { X++; }
                public readonly int Value() => X;
            }

            sealed class Shelf
            {
                public Item First = new Item(3);
                public int[] Numbers { get; } = new int[2];
            }
            """;

        Assert.Equal("""
            class Shop.Program

              static int Main()

              static void Fill(ref Shop.Item? place, out Shop.Item? made)
                borrows 'place' exclusively
                hands out 'made'
                can replace or take out: Shop.Item

              static void Drop(Shop.Item item)
                takes 'item'

              static int Read(in Shop.Item item, int factor)
                borrows 'item' shared

              static Shop.Item? Part(in Shop.Item item)
                borrows 'item' shared
                lends its result from 'item': shared

              static ref int Pick(ref int a, scoped ref int b)
                returns an exclusive reference from 'a'

              static ref readonly int Look(in int a)
                returns a shared reference from 'a'

            class Shop.Item

              Item(int number)

              int Number { get; set; }
                is a field

              Shop.Item? Next { get; set; }
                is a field

              int Twice { get; }
                does not change its object

              int Twice { set; }
                changes its object

              int Seen { get; }
                changes its object

              Shop.Item? this[int i] { get; }
                does not change its object
                gives its result away

              int this[char c] { set; }
                changes its object
                can replace or take out: Shop.Item

              Shop.Item Last()
                does not change its object
                lends its result from this: exclusively if the caller changes it, otherwise shared

              Shop.Item Touched()
                changes its object
                lends its result from this: exclusively

              Shop.Item Copy()
                does not change its object
                gives its result away

              static Shop.Item operator +(Shop.Item a, Shop.Item b)
                takes 'a'
                takes 'b'
                gives its result away

            struct Shop.Counter

              Counter(int x)

              void Bump()
                changes its struct

              readonly int Value()
                does not change its struct

            class Shop.Shelf

              int[] Numbers { get; }
                is a field

              Shelf()
                is not in the source: gives the fields their values

            """, Print(source));
    }

    /// <summary>An effect depends on whether a type parameter stands for an object, so generic code has one contract for each.</summary>
    [Fact]
    public void Prints_generic_code_once_for_each_kind_of_type_argument_that_the_program_uses()
    {
        const string source = """
            sealed class Box<T>
            {
                private T _item;
                public Box(T item) { _item = item; }
                public T Item() => _item;
                public void Set(T item) { _item = item; }
            }
            sealed class Numbers<T> where T : unmanaged
            {
                private T _item;
                public T Item() => _item;
            }
            sealed class C { }
            static class Program
            {
                static T Same<T>(T item) => item;
                static void Two<T, U>(T first, U second) { }
                static int Main() { var b = new Box<int>(1); b.Set(2); Two(1, new C()); return b.Item(); }
            }
            """;

        Assert.Equal("""
            class Box<T>

              Box(T item)
                if T is an object:
                  takes 'item'
                if T is a value: nothing

              T Item()
                if T is an object:
                  does not change its object
                  lends its result from this: exclusively if the caller changes it, otherwise shared
                if T is a value:
                  does not change its object

              void Set(T item)
                if T is an object:
                  changes its object
                  takes 'item'
                  can replace or take out: T
                if T is a value:
                  changes its object

            class Numbers<T> where T : unmanaged

              T Item()
                does not change its object

            class Program

              static T Same<T>(T item)
                if T is an object:
                  takes 'item'
                  gives its result away

              static void Two<T, U>(T first, U second)
                if T is an object and U is an object:
                  takes 'first'
                  takes 'second'
                if T is a value and U is an object:
                  takes 'second'

              static int Main()

            """, Print(source));
    }

    /// <summary>
    /// The gate of WP-07. The declaration is the same, only the body differs. The method that calls it changes with it,
    /// although nothing in it does.
    /// </summary>
    [Theory]
    [InlineData("return Value;", "return Value++;", "does not change its object", "changes its object")]
    [InlineData("return Value;", "Next = null; return Value;", "does not change its object", "changes its object\n    can replace or take out: Node")]
    public void A_changed_body_changes_the_contract_of_the_method_and_its_callers(string body, string changed, string contract, string changedContract)
    {
        Assert.Equal(Expected(contract), Print(Source(body)));
        Assert.Equal(Expected(changedContract), Print(Source(changed)));

        static string Source(string body) => $$"""
            static class Program { static int Main() => 0; }
            sealed class Node
            {
                public int Value;
                public Node? Next;
                public int Read() { {{body}} }
                public int Call() => Read();
            }
            """;

        static string Expected(string contract) => $"""
            class Program

              static int Main()

            class Node

              int Read()
                {contract}

              int Call()
                {contract}

            """;
    }

    /// <summary>From giving to lending, and how: C# writes all of them in the same way.</summary>
    [Theory]
    [InlineData("return new Node();", "gives its result away")]
    [InlineData("return item.Next;", "lends its result from this, 'chain' or 'item': exclusively if the caller changes it, otherwise shared")]
    [InlineData("return chain.Next;", "lends its result from this, 'chain' or 'item': shared")]
    [InlineData("return Next;", "lends its result from this, 'chain' or 'item': exclusively if the caller changes it, otherwise shared")]
    public void The_body_decides_what_a_method_lends(string body, string contract)
    {
        string text = Print($$"""
            static class Program { static int Main() => 0; }
            sealed class Node
            {
                public Node? Next;
                public Node? Get(in Node chain, ref Node item, scoped in Node other) { {{body}} }
            }
            """);

        Assert.EndsWith($"""
              Node? Get(in Node chain, ref Node item, scoped in Node other)
                does not change its object
                borrows 'chain' shared
                borrows 'item' exclusively
                borrows 'other' shared
                {contract}

            """, text);
    }

    /// <summary>The object that an extension method is called on is borrowed as long as a span or reference that it returns.</summary>
    [Fact]
    public void Extension_methods_return_references_from_their_object()
    {
        string text = Print("""
            static class Program { static int Main() => 0; }
            static class Parts
            {
                public static System.Span<int> Middle(this int[] all) => System.MemoryExtensions.AsSpan(all, 1);
                public static ref int First(this int[] all) => ref all[0];
            }
            """);

        Assert.Equal(2, text.Split("borrows 'all' exclusively").Length - 1);
        Assert.Equal(2, text.Split("returns an exclusive reference from 'all'").Length - 1);
    }

    /// <summary>With calls that grow the types for ever, the compiler assumes the worst, see ReplacedOwners.</summary>
    [Fact]
    public void Says_when_a_method_can_replace_anything()
    {
        string text = Print("""
            static class Program { static int Main() => 0; }
            static class Deep
            {
                static void Grow<T>(ref T? place, int n) { place = default; Box<T>? b = null; if (n > 0) { Grow<Box<T>>(ref b, n - 1); } }
            }
            sealed class Box<T> { public T? Item; }
            """);

        Assert.Contains("      can replace or take out any object\n", text);
    }

    /// <summary>
    /// Known to be more careful than necessary: the list is an object of the method, so its caller cannot see that the list
    /// replaces its array. The contract shows it, and the caller gets SS202 where the call is on the right side of an
    /// assignment into the same object. If the inference learns this, both change.
    /// </summary>
    [Fact]
    public void What_a_method_replaces_includes_its_own_objects()
    {
        const string source = """
            using System.Collections.Generic;
            sealed class Holder
            {
                public int[] Items = new int[3];
                private int _n;
                private int Next() { var list = new List<int>(); list.Add(1); _n++; return list.Count; }
                public void Run() { REST }
            }
            static class Program { static int Main() => 0; }
            """;

        Assert.Contains("  int Next()\n    changes its object\n    can replace or take out: int[]\n", Print(source.Replace("REST", "Next();")));
        Assert.Equal(["SS202"], RoslynFrontend.Compile("p.cs", source.Replace("REST", "Items[0] = Next();")).Diagnostics.Select(d => d.Code));
    }

    /// <summary>One error for each stage of the frontend, also the last one.</summary>
    [Theory]
    [InlineData("static class Program { static int Main() => x; }", "CS0103")]
    [InlineData("static class Other { static int Main() => 0; }", "SS101")]
    [InlineData("static class Program { static int Main() { throw null!; } }", "SS100")]
    [InlineData("sealed class C { } static class Program { static int Main() { var a = new C(); var b = a; var c = a; return 0; } }", "SS200")]
    [InlineData("sealed class C { public int X; } static class Program { static int Main() => 0; static int F(in C? c) => c.X; }", "SS212")]
    public void A_rejected_program_has_no_contracts(string source, string code)
    {
        var result = RoslynFrontend.Compile("p.cs", source);

        Assert.Contains(code, result.Diagnostics.Select(d => d.Code));
        Assert.Null(result.Program);
        Assert.Null(result.Contracts);
    }

    /// <summary>
    /// A type of the program can have the name of one of the library, whose members are not all for objects. Those of the
    /// program are.
    /// </summary>
    [Fact]
    public void Only_the_library_has_members_that_no_program_can_use()
    {
        string text = Print("""
            static class Program { static int Main() => 0; }
            sealed class List<T> { public void Sort() { } }
            """);

        Assert.DoesNotContain("no program can use", text);
    }

    public static TheoryData<string> Goldens => [ContractGoldens.Library, .. ContractGoldens.Examples];

    [Theory]
    [MemberData(nameof(Goldens))]
    public void The_contracts_are_the_ones_of_the_golden_file(string name)
    {
        string actual = ContractGoldens.Print(name) ?? throw new InvalidOperationException($"{name} is rejected, so it can have no golden file.");
        ContractGoldens.Check(name, actual);
    }

    /// <summary>
    /// An example that SafeSharp rejects has no contracts. Every other one needs a golden file, and a golden file without its
    /// example is left over.
    /// </summary>
    [Fact]
    public void Every_accepted_example_has_a_golden_file() =>
        Assert.Equal(
            Directory.GetFiles(ContractGoldens.SourceFolder("examples"), "*.cs", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(ContractGoldens.SourceFolder("examples"), f).Replace('\\', '/'))
                .Where(e => ContractGoldens.Print($"examples/{e}") is not null)
                .Select(e => $"examples/{e}")
                .Order(StringComparer.Ordinal),
            ContractGoldens.Examples);

    [Fact]
    public void A_difference_from_a_golden_file_shows_the_member_and_both_lines()
    {
        const string expected = "sealed class A\n\n  int F()\n    does not change its object\n\n  int G()\n    does not change its object\n";
        const string actual = "sealed class A\n\n  int F()\n    does not change its object\n\n  int G()\n    changes its object\n    takes 'x'\n";

        Assert.Equal("""
            sealed class A
              int G()
            -     does not change its object
            +     changes its object
            +     takes 'x'

            """, ContractGoldens.Difference(expected, actual));
    }

    [Fact]
    public void Prints_the_declared_contracts_of_interfaces()
    {
        const string source = """
            using System.Diagnostics.Contracts;

            static class Program
            {
                static int Main() => 0;
                static int Area<T>(in T shape) where T : IShape<int> => shape.Area();
                static void Grow<T>(ref T shape) where T : IShape<int> { shape.Grow(1); }
            }

            interface IShape<T> where T : unmanaged
            {
                [Pure] int Area();
                void Grow(T by);
            }

            sealed class Box<T> : IShape<int>
            {
                private int _side;
                public int Area() => _side;
                public void Grow(int by) { _side += by; }
            }
            """;

        Assert.Equal("""
            class Program

              static int Main()

              static int Area<T>(in T shape) where T : IShape<int>
                if T is an object:
                  borrows 'shape' shared
                  can replace or take out any object

              static void Grow<T>(ref T shape) where T : IShape<int>
                if T is an object:
                  borrows 'shape' exclusively
                  can replace or take out any object

            interface IShape<T> where T : unmanaged

              int Area()
                does not change its object
                can replace or take out any object

              void Grow(T by)
                changes its object
                can replace or take out any object

            class Box<T>

              int Area()
                does not change its object

              void Grow(int by)
                changes its object

            """, Print(source));
    }

    private static string Print(string source)
    {
        var result = RoslynFrontend.Compile("p.cs", source);
        Assert.Empty(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        return result.Contracts!.Print();
    }
}
