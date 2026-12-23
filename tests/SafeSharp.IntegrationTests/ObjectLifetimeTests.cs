using System.Text;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Each member that removes or replaces an object of a collection frees it at once, see ADR-0021. The checked heap counts the
/// objects before and after the member, so an object that the collection keeps too long shows here, and not only at the end.
/// </summary>
public class ObjectLifetimeTests
{
    /// <summary>
    /// The change of the number of live objects by one operation. An <c>Item</c> is one object, and so is an array. A
    /// list is two, itself and the array for its elements, also when it is empty.
    /// </summary>
    private static readonly (int Change, string Operation)[] Operations =
    [
        // Lists.
        (-1, "list[0] = new Item(8); var x = new Item(7); Mark(); list[1] = x;"),
        (0, "list[2] = new Item(9);"),
        (-1, "list.RemoveAt(0);"),
        (-1, "list.RemoveAt(list.Count - 1);"),
        (-2, "list.RemoveRange(1, 2);"),
        (-2, "list.RemoveRange(2, 2);"), // No other item moves to their places.
        (0, "list.RemoveRange(1, 0);"),
        (-4, "list.Clear();"),
        (0, "list.Reverse();"),
        (1, "list.Capacity = 9; Mark(); list.Insert(1, new Item(5));"),
        (0, "list.Capacity = 20;"),
        (-1, "list.RemoveAt(3); list.TrimExcess();"),
        (-4, "list = new List<Item>();"),
        (-3, "maybe.Clear();"),
        (0, "maybe.RemoveAt(1);"), // It is null.
        (-1, "maybe[0] = null;"),

        // Stacks and queues. The queue continues at the start of its array.
        (-1, "stack.Pop();"),
        (-1, "Use(stack.Pop());"),
        (0, "var x = stack.Pop();"),
        (-1, "stack.TryPop(out _);"),
        (-1, "if (stack.TryPop(out var x)) { Use(x); }"),
        (-3, "stack.Clear();"),
        (-1, "queue.Dequeue();"),
        (-1, "queue.TryDequeue(out _);"),
        (-4, "queue.Clear();"),
        (-3, "queue.Dequeue(); Mark(); queue.Clear();"), // Its objects are at the end and at the start of the array.
        (-4, "while (queue.TryDequeue(out var x)) { }"),

        // Dictionaries.
        (0, "map[1] = new Item(9);"),
        (-1, "map.Remove(1);"),
        (0, "map.Remove(7);"),
        (-1, "map.Remove(1, out _);"),
        (0, "map.Remove(1, out var x);"),
        (-1, "if (map.Remove(1, out var x)) { Use(x); }"),
        (0, "map.TryAdd(1, new Item(9));"), // The argument is freed.
        (1, "map.TryAdd(7, new Item(9));"),
        (-3, "map.Clear();"),
        (-2, "map.Remove(1); Mark(); map.Clear();"), // The last value is behind an empty place.

        // Collections and arrays as elements. Each inner list has two items.
        (-4, "rows.RemoveAt(0);"),
        (-8, "rows.Clear();"),
        (-2, "rows[0].Clear();"),
        (-2, "rows[0] = new List<Item>();"),
        (-1, "arrays.RemoveAt(0);"),
        (-3, "jagged[0] = null;"),

        // Variables for 'out' lose the object that they had.
        (-2, "Item? x = new Item(1); Mark(); map.Remove(1, out x); x = null;"),
        (-1, "Item? x = new Item(1); Mark(); map.Remove(7, out x);"),
    ];

    [Theory]
    [InlineData(OptimizationLevel.O0)]
    [InlineData(OptimizationLevel.O3)]
    public void Members_free_what_they_remove(OptimizationLevel level)
    {
        var source = new StringBuilder("""
            using System;
            using System.Collections.Generic;
            sealed class Item { public int Id; public Item(int id) { Id = id; } }
            static class Program
            {
            static void Mark() { Console.Write('\x02'); }
            static void Use(Item item) { }

            """);

        // The first mark is before the operation, unless the operation sets its own.
        for (int i = 0; i < Operations.Length; i++)
        {
            string text = Operations[i].Operation;
            source.Append($$"""
                static void Test{{i}}()
                {
                    var list = new List<Item> { new Item(1), new Item(2), new Item(3), new Item(4) };
                    var maybe = new List<Item?> { new Item(1), null, new Item(3), new Item(4) };
                    var stack = new Stack<Item>(); stack.Push(new Item(1)); stack.Push(new Item(2)); stack.Push(new Item(3));
                    var queue = new Queue<Item>(4);
                    for (int i = 0; i < 6; i++) { if (i > 3) { queue.Dequeue(); } queue.Enqueue(new Item(i)); }
                    var map = new Dictionary<int, Item> { [1] = new Item(1), [2] = new Item(2), [3] = new Item(3) };
                    var rows = new List<List<Item>> { new List<Item> { new Item(1), new Item(2) }, new List<Item> { new Item(3), new Item(4) } };
                    var arrays = new List<int[]> { new int[2], new int[3] };
                    var jagged = new Item?[]?[2];
                    jagged[0] = new Item?[] { new Item(1), null, new Item(3) };
                    {{(text.Contains("Mark();", StringComparison.Ordinal) ? "" : "Mark();")}} {{text}} Mark();
                    list.Add(new Item(5));
                }

                """);
        }

        source.Append($"static int Main() {{ {string.Concat(Enumerable.Range(0, Operations.Length).Select(i => $"Test{i}(); "))} return 0; }}\n}}\n");
        using var directory = new TempDirectory();
        string path = directory.Write("Program.cs", source.ToString());
        var check = SafeSharpCli.RunInProcess("check", path);
        Assert.True(check.Succeeded, check.AllOutput);

        var run = CheckedHeap.RunCounting(CheckedHeap.EmitModule(path), level);

        Assert.Equal((0, ""), (run.Process.ExitCode, run.Process.StandardError));
        Assert.Equal(run.Allocated, run.Freed);
        Assert.Equal(Operations.Length * 2, run.Live.Count);
        var wrong = Operations.Select((o, i) => (o.Change, Actual: run.Live[(2 * i) + 1] - run.Live[2 * i], o.Operation)).Where(o => o.Change != o.Actual);
        Assert.True(!wrong.Any(), string.Join('\n', wrong.Select(o => $"{o.Actual} instead of {o.Change}: {o.Operation}")));
    }
}
