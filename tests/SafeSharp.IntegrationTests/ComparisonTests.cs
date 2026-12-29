using System.Collections.Concurrent;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Collections call the comparisons and hashes of the program in the same order as those of .NET, and end with the same result, see
/// ADR-0052. The numbers are random, and so is whether the comparisons are right, contradict each other or always say the same. No lie
/// makes a native program use freed or foreign memory, or lose an object.
/// </summary>
public class ComparisonTests
{
    /// <summary>How the comparisons of <see cref="Item"/> lie.</summary>
    private const int Modes = 6;

    private const string Item = """
        using System;
        using System.Collections.Generic;

        sealed class Item : IComparable<Item>, IEquatable<Item>
        {
            public int Key;
            public int Id;
            private readonly int _mode;

            public Item(int key, int id, int mode)
            {
                Key = key;
                Id = id;
                _mode = mode;
            }

            public int CompareTo(Item? other)
            {
                if (other == null)
                {
                    Console.Write($"{Id}?- ");
                    return _mode == 2 ? -1 : 1;
                }

                Console.Write($"{Id}?{other.Id} ");
                return _mode switch
                {
                    0 => Key.CompareTo(other.Key),
                    1 => (Key * 31 + other.Key * 17) % 3 - 1,
                    2 => -1,
                    3 => 1,
                    4 => (Id * other.Id) % 2 == 0 ? -1 : 1,
                    _ => 0,
                };
            }

            public bool Equals(Item? other)
            {
                Console.Write($"{Id}=");
                return other != null && (_mode == 1 ? (Key + other.Key) % 3 == 0 : _mode == 2 ? Id % 2 == 0 : Key == other.Key);
            }

            public override int GetHashCode()
            {
                Console.Write($"{Id}# ");
                return _mode switch
                {
                    1 => Id % 3,
                    2 => 0,
                    3 => -Id,
                    _ => Key,
                };
            }
        }

        """;

    private const string Sort = Item + """
        static class Program
        {
            static void Main()
            {
                int random = SEED;
                int mode = MODE;
                for (int count = 0; count < 120; count += count < 20 ? 1 : 25)
                {
                    var items = new List<Item?>();
                    for (int i = 0; i < count; i++)
                    {
                        random = random * 1103515245 + 12345;
                        int key = (random >> 16) & 15;
                        items.Add(count % 3 == 0 && key < 4 ? null : new Item(key, i, mode));
                    }

                    items.Sort();
                    Console.WriteLine();
                    foreach (var item in items)
                    {
                        Console.Write(item == null ? "- " : $"{item.Id} ");
                    }

                    var wanted = new Item(5, 999, mode);
                    Console.WriteLine($"{items.BinarySearch(wanted)} {items.BinarySearch(null)} {items.IndexOf(wanted)} {items.IndexOf(null)} {items.LastIndexOf(wanted)}");
                    Console.WriteLine($"{items.Contains(wanted)} {items.Remove(wanted)} {items.Remove(null)} {items.Count}");
                }
            }
        }
        """;

    private const string Sorted = Item + """
        static class Program
        {
            static void Main()
            {
                int random = SEED;
                int mode = MODE;
                var set = new SortedSet<Item>();
                var map = new SortedDictionary<Item, string>();
                var queue = new PriorityQueue<Item, Item>();
                for (int i = 0; i < 150; i++)
                {
                    random = random * 1103515245 + 12345;
                    int key = ((random >> 16) & 255) % RANGE;
                    int action = (random >> 8) & 7;
                    if (action < 5)
                    {
                        Console.WriteLine(set.Add(new Item(key, i, mode)));
                        map[new Item(key, i, mode)] = $"v{i}";
                        queue.Enqueue(new Item(i, i, mode), new Item(key, i, mode));
                    }
                    else
                    {
                        Console.WriteLine(set.Remove(new Item(key, i, mode)));
                        Console.WriteLine(map.Remove(new Item(key, i, mode)));
                        if (queue.Count > 0)
                        {
                            Console.WriteLine(queue.Dequeue().Id);
                        }
                    }

                    Console.WriteLine($"{set.Contains(new Item(key + 1, i, mode))} {map.ContainsKey(new Item(key + 1, i, mode))}");
                    if (action == 1)
                    {
                        Console.WriteLine(queue.EnqueueDequeue(new Item(key, i + 1000, mode), new Item(key, i, mode)).Id);
                        Console.WriteLine(queue.DequeueEnqueue(new Item(key, i + 2000, mode), new Item(key, i, mode)).Id);
                    }
                }

                foreach (var item in set)
                {
                    Console.Write($"{item.Key}/{item.Id} ");
                }

                foreach (var (item, text) in map)
                {
                    Console.Write($"{item.Id}={text} ");
                }

                while (queue.TryDequeue(out var element, out var priority))
                {
                    Console.Write($"{element.Id},{(priority == null ? -1 : priority.Key)} ");
                    if (queue.Count == 5)
                    {
                        break;
                    }
                }

                Console.WriteLine($"{set.Count} {map.Count} {queue.Count}");
                if (set.Count > 9)
                {
                    set.Clear();
                }
            }
        }
        """;

    /// <summary>.NET sorts these with a comparer, and not as <see cref="Sort"/>. One that contradicts itself can end the program there.</summary>
    private const string SortNullable = """
        using System;
        using System.Collections.Generic;

        readonly struct Item : IComparable<Item>
        {
            public readonly int Key;
            public readonly int Id;

            public Item(int key, int id)
            {
                Key = key;
                Id = id;
            }

            public int CompareTo(Item other)
            {
                Console.Write($"{Id}?{other.Id} ");
                return MODE == 5 ? 0 : Key.CompareTo(other.Key);
            }
        }

        static class Program
        {
            static void Main()
            {
                int random = SEED;
                for (int count = 0; count <= 300; count += count < 40 ? 1 : 20)
                {
                    var items = new List<Item?>();
                    var array = new Item?[count];
                    var numbers = new List<(double?, int)?>();
                    for (int i = 0; i < count; i++)
                    {
                        random = random * 1103515245 + 12345;
                        int key = ((random >> 16) & 255) % RANGE;
                        items.Add(key % 5 == 4 ? null : new Item(key, i));
                        array[count - 1 - i] = items[i];
                        numbers.Add(key % 7 == 6 ? null : (key % 3 == 0 ? null : key % 3 == 1 ? 0.0 : -0.0, key % 2));
                    }

                    items.Sort();
                    Array.Sort(array);
                    numbers.Sort();
                    Console.WriteLine();
                    for (int i = 0; i < count; i++)
                    {
                        Console.Write(items[i] is { } item ? $"{item.Id} " : "- ");
                        Console.Write(array[i] is { } other ? $"{other.Id} " : "- ");
                        Console.Write(numbers[i] is not { } pair ? "-" : pair.Item1 is not { } number ? "n" : 1 / number > 0 ? "0" : "z");
                    }

                    Console.WriteLine();
                }
            }
        }
        """;

    /// <summary>Nothing is removed, because .NET then can ask the keys with the same hash in another order, as ADR-0052 says.</summary>
    private const string Hashed = Item + """
        static class Program
        {
            static void Main()
            {
                int random = SEED;
                int mode = MODE;
                var set = new HashSet<Item>();
                var map = new Dictionary<Item, int>();
                Console.WriteLine(map.ContainsKey(new Item(1, 1, mode)));
                for (int i = 0; i < 90; i++)
                {
                    random = random * 1103515245 + 12345;
                    int key = ((random >> 16) & 255) % RANGE;
                    Console.WriteLine(set.Add(new Item(key, i, mode)));
                    Console.WriteLine(map.TryAdd(new Item(key, i, mode), i));
                    map[new Item(key + 1, i, mode)] = i;
                    Console.WriteLine($"{map.TryGetValue(new Item(key + 2, i, mode), out int value)} {value} {set.Contains(new Item(key + 1, i, mode))}");
                }

                foreach (var item in set)
                {
                    Console.Write($"{item.Id} ");
                }

                foreach (var (item, number) in map)
                {
                    Console.Write($"{item.Id}={number} ");
                }

                map.Clear();
                Console.WriteLine($"{map.Remove(new Item(1, 1, mode))} {set.Remove(new Item(1, 1, mode))} {set.Count}");
            }
        }
        """;

    [Fact]
    public void Collections_compare_in_the_order_of_dotnet_even_if_the_program_lies()
    {
        var failures = new ConcurrentBag<string>();
        Load.ForEach(
            from template in new[] { Sort, SortNullable, Sorted, Hashed }
            from mode in Enumerable.Range(0, Modes)
            where template != SortNullable || mode is 0 or 5
            from seed in Enumerable.Range(1, 2)
            select template.Replace("SEED", $"{(seed * 7919) + mode}", StringComparison.Ordinal)
                .Replace("MODE", $"{mode}", StringComparison.Ordinal)
                .Replace("RANGE", seed == 1 ? "9" : "120", StringComparison.Ordinal),
            source =>
            {
                using var directory = new TempDirectory();
                string path = directory.Write("Program.cs", source);
                string assembly = directory.PathOf("managed.dll");
                var compilation = ManagedOracle.Compile(path, assembly);
                Assert.True(compilation.Succeeded, $"{compilation.AllOutput}\n{source}");
                var managed = ManagedOracle.ExecuteInHost(assembly);
                Assert.Equal((0, ""), (managed.ExitCode, managed.StandardError));
                foreach (var level in new[] { OptimizationLevel.O0, OptimizationLevel.O3 })
                {
                    var native = CheckedHeap.Run(path, level);
                    if ((managed.ExitCode, managed.StandardOutput, "") != (native.Process.ExitCode, native.Process.StandardOutput, native.Process.StandardError))
                    {
                        failures.Add($"{level}: {native.Process.ExitCode} '{native.Process.StandardError}'\n{RandomLibraryTests.Difference(managed.StandardOutput, native.Process.StandardOutput)}\n{source}");
                    }

                    if (native.Allocated != native.Freed)
                    {
                        failures.Add($"{level}: {native.Freed} of {native.Allocated} objects freed\n{source}");
                    }
                }
            });

        Assert.True(failures.IsEmpty, $"{failures.Count} failures\n" + string.Join("\n\n", failures.Take(3)));
    }
}
