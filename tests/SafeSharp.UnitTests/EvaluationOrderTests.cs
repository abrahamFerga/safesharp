using SafeSharp.Frontend.Roslyn;

namespace SafeSharp.UnitTests;

/// <summary>
/// C# loads the objects on the way to a place before it evaluates what follows. A program in which that can replace one
/// of these objects must be rejected, see ADR-0009.
/// </summary>
public class EvaluationOrderTests
{
    private const string Types = """
        struct Part { public int X; public int Set(int x) { X = x; return x; } }

        sealed class Leaf
        {
            public int V;
            public Part Part;
            public int[] Items = new int[2];
            public int P { get => V; set { V = value; } }
            public int this[int i] { get => Items[i]; set { Items[i] = value; } }
            public int Add(int x) { V += x; return V; }
            public int Get(int x) => V + x;
        }

        sealed class Node
        {
            public Leaf Leaf = new Leaf();
            public Leaf Auto { get; set; } = new Leaf();
            public int[] Items = new int[2];
            public int Getter { get { Replace(); return 1; } }
            public int Setter { get => 1; set { Replace(); } }
            public int Replace() { Leaf = new Leaf(); return 1; }
            public int ReplaceAuto() { Auto = new Leaf(); return 1; }
            public int ReplaceItems() { Items = new int[3]; return 1; }
            public int Indirect() => Replace();
            public int Twice() => Indirect();
            public int Initializer() { var leaf = new Leaf { V = Replace() }; return leaf.V; }
            public int Read() => Leaf.V;
            public int Change() { Leaf.V++; return 1; }
        }

        static class Helpers
        {
            public static int Swap(ref Leaf leaf) { leaf = new Leaf(); return 1; }
            public static int Through(ref Node node) => node.Replace();
            public static int ThroughLocal(ref Node node) { ref Leaf leaf = ref node.Leaf; leaf = new Leaf(); return 1; }
            public static int ThroughSetter(ref Node node) { node.Setter = 1; return 1; }
            public static int ThroughReference(ref Node node) => Swap(ref node.Leaf);
        }
        """;

    [Theory]
    [InlineData("n.Leaf.V = n.Replace();")]
    [InlineData("n.Leaf.V = 2 + (x > 0 ? n.Replace() : 3);")]
    [InlineData("n.Leaf.V = x = n.Replace();")]
    [InlineData("n.Leaf.V += n.Replace();")]
    [InlineData("n.Leaf.V <<= n.Replace();")]
    [InlineData("n.Leaf.P = n.Replace();")]
    [InlineData("n.Leaf.P += n.Replace();")]
    [InlineData("n.Leaf.Part.X = n.Replace();")]
    [InlineData("n.Leaf.Part.Set(n.Replace());")]
    [InlineData("n.Leaf.Add(n.Replace());")]
    [InlineData("n.Leaf.Get(n.Replace());")]
    [InlineData("n.Leaf[0] = n.Replace();")]
    [InlineData("n.Leaf[n.Replace()] = 1;")]
    [InlineData("x = n.Leaf[n.Replace()];")]
    [InlineData("n.Leaf.Items[0] = n.Replace();")]
    [InlineData("n.Leaf.Items[n.Replace()] = 1;")]
    [InlineData("x = n.Leaf.Items[n.Replace()];")]
    [InlineData("n.Items[n.ReplaceItems()] = 1;")]
    [InlineData("n.Items[1] = n.ReplaceItems();")]
    [InlineData("n.Items[1] -= n.ReplaceItems();")]
    [InlineData("x = n.Items[n.ReplaceItems()];")]
    [InlineData("n.Auto.V = n.ReplaceAuto();")]
    public void Rejects_every_place_whose_object_can_be_replaced(string statement) => Assert.Equal(["SS202"], Check(statement));

    [Theory]
    [InlineData("n.Indirect()")]
    [InlineData("n.Twice()")]
    [InlineData("n.Getter")]
    [InlineData("(n.Setter = 1)")]
    [InlineData("n.Initializer()")]
    [InlineData("Helpers.Swap(ref n.Leaf)")]
    [InlineData("Helpers.Through(ref n)")]
    [InlineData("Helpers.ThroughLocal(ref n)")]
    [InlineData("Helpers.ThroughSetter(ref n)")]
    [InlineData("Helpers.ThroughReference(ref n)")]
    public void Finds_every_way_to_replace_an_object(string expression) => Assert.Equal(["SS202"], Check($"n.Leaf.V = {expression};"));

    /// <summary>The tests of the integration suite compare such programs with .NET.</summary>
    [Theory]
    [InlineData("n.Leaf.V = n.Read();")]
    [InlineData("n.Leaf.V = n.Change();")]
    [InlineData("n.Leaf.V += n.Leaf.Add(3);")]
    [InlineData("n.Leaf.Add(n.Leaf.V);")]
    [InlineData("n.Leaf.Items[n.Leaf.Get(0)] = n.Change();")]
    [InlineData("n.Leaf.V = other.Replace();")]
    [InlineData("x = n.Replace() + n.Leaf.V;")]
    [InlineData("n.Leaf = new Leaf { V = n.Read() };")]
    public void Accepts_changes_of_the_same_object(string statement) => Assert.Empty(Check(statement));

    private static string[] Check(string statement)
    {
        string source = $$"""
            {{Types}}

            static class Program
            {
                static int Main()
                {
                    int x = 0;
                    var n = new Node();
                    var other = new Node();
                    {{statement}}
                    return x + n.Leaf.V + other.Leaf.V;
                }
            }
            """;
        return [.. RoslynFrontend.Compile("p.cs", source).Diagnostics.Select(d => d.Code).Distinct()];
    }
}
