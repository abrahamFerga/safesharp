using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Random sequences of operations on collections of objects, arrays and other collections, see ADR-0021. Each new object has
/// a number of its own, and the program writes the state of the collection after each operation, so an object in a wrong
/// place shows. It then writes <see cref="CheckedHeap.CountMarker"/>, which the checked heap answers with the number of
/// objects that are not freed yet. The generator knows that number, so an object that a collection keeps too long shows,
/// also if something frees it later. The last operation can fail.
/// </summary>
internal sealed class ObjectCollectionGenerator(int seed)
{
    /// <summary>The object of the collection and its array.</summary>
    private const int CollectionSize = 2;

    /// <summary>The dictionary, its table with three arrays, and the values.</summary>
    private const int DictionarySize = 6;

    private const string Declarations = """
        using System;
        using System.Collections.Generic;

        sealed class Item
        {
            public int Id { get; }
            public int Value;
            public Item? Child;
            public Item(int id) { Id = id; Value = id % 10; }
            public void Raise(int by) { Value += by; }
        }

        static class Program
        {
            static Item Make(int id) => new Item(id);
            static Item Parent(int id) { var item = new Item(id); item.Child = new Item(id + 1); return item; }
            static void Show(int i) { Console.Write(' '); Console.Write(i); }
            static void Show(bool b) => Show(b ? 1 : 0);
            static void Show(in Item item)
            {
                Console.Write($" {item.Id}:{item.Value}");
                if (item.Child != null) { Console.Write($"({item.Child.Id}:{item.Child.Value})"); }
            }
            static void ShowMaybe(in Item? item)
            {
                if (item == null) { Console.Write(" null"); } else { Show(in item); }
            }
            static void End() { Console.WriteLine(); Console.Write('\x02'); }
            static void State(in Item? c) { Console.Write(" variable:"); ShowMaybe(in c); End(); }
            static void State(in List<Item> c)
            {
                Console.Write($" list {c.Count} {c.Capacity}:");
                foreach (var v in c) { Show(in v); }
                int sum = 0;
                for (int i = c.Count - 1; i >= 0; i--) { sum = sum * 31 + c[i].Value; }
                Show(sum);
                End();
            }
            static void StateOfNullable(in List<Item?> c)
            {
                Console.Write($" nullable {c.Count} {c.Capacity}:");
                foreach (Item? v in c) { ShowMaybe(in v); }
                End();
            }
            static void State(in Stack<Item> c)
            {
                Console.Write($" stack {c.Count}:");
                foreach (var v in c) { Show(in v); }
                End();
            }
            static void StateOfNullable(in Stack<Item?> c)
            {
                Console.Write($" nullable stack {c.Count}:");
                foreach (Item? v in c) { ShowMaybe(in v); }
                End();
            }
            static void StateOfNullable(in Dictionary<int, Item?> c)
            {
                Console.Write($" nullable dictionary {c.Count}:");
                foreach (int k in c.Keys) { Show(k); }
                foreach (Item? v in c.Values) { ShowMaybe(in v); }
                End();
            }
            static void State(in Queue<Item> c)
            {
                Console.Write($" queue {c.Count}:");
                foreach (var v in c) { Show(in v); }
                End();
            }
            static void State(in Dictionary<int, Item> c)
            {
                Console.Write($" dictionary {c.Count}:");
                foreach (var (k, v) in c) { Show(k); Show(in v); }
                foreach (var v in c.Values) { Show(v.Id); }
                foreach (int k in c.Keys) { Show(c[k].Value); }
                End();
            }
            static void State(in List<List<Item>> c)
            {
                Console.Write($" lists {c.Count} {c.Capacity}:");
                foreach (var row in c)
                {
                    Console.Write($" [{row.Count} {row.Capacity}");
                    foreach (var v in row) { Show(in v); }
                    Console.Write(']');
                }
                End();
            }
            static void State(in Stack<List<Item>> c)
            {
                Console.Write($" stacked {c.Count}:");
                foreach (var row in c)
                {
                    Console.Write($" [{row.Count}");
                    for (int i = 0; i < row.Count; i++) { var v = row[i]; Show(in v); }
                    Console.Write(']');
                }
                End();
            }
            static void State(in Dictionary<int, Queue<Item>> c)
            {
                Console.Write($" queues {c.Count}:");
                foreach (var (k, queue) in c)
                {
                    Console.Write($" [{k}:");
                    foreach (var v in queue) { Show(in v); }
                    Console.Write(']');
                }
                End();
            }
            static void State(in List<Item?[]> c)
            {
                Console.Write($" arrays {c.Count} {c.Capacity}:");
                foreach (var row in c)
                {
                    Console.Write($" [{row.Length}");
                    foreach (Item? v in row) { ShowMaybe(in v); }
                    Console.Write(']');
                }
                End();
            }
            static Item ClearFor(ref List<Item> c, int id) { c.Clear(); return new Item(id); }
            static Item ShrinkFor(ref List<Item> c, int id) { c.RemoveAt(c.Count - 1); return new Item(id); }
            static Item ClearFor(ref Stack<Item> c, int id) { c.Clear(); return new Item(id); }
            static Item Rotate(ref Queue<Item> c) { c.Enqueue(c.Dequeue()); return c.Dequeue(); }
            static Item? Take(ref Item? place) { Item? taken = place; place = null; return taken; }
            static T Same<T>(T value) => value;
            static bool TryTake<T>(ref Stack<T> from, out T? taken) { bool found = from.TryPop(out T? x); taken = x; return found; }

        """;

    private readonly Random _random = new(seed);
    private readonly StringBuilder _code = new();
    private readonly List<int> _live = [];

    // What each variable has. The first letter of its name says what it is.
    private readonly SortedDictionary<string, List<Thing?>> _things = [];
    private readonly SortedDictionary<string, SortedDictionary<int, Thing?>> _maps = [];
    private readonly SortedDictionary<string, List<List<Thing?>>> _rows = [];
    private readonly SortedDictionary<string, SortedDictionary<int, List<Thing?>>> _queues = [];
    private int _nextId = 10;

    /// <summary>The number of objects and arrays that the program has at each marker that it writes.</summary>
    public IReadOnlyList<int> Live => _live;

    public string Generate()
    {
        _code.Append(Declarations.ReplaceLineEndings("\n"));
        Line("static int Main() {");
        foreach (char kind in "vvllnssqqddggttmmakz")
        {
            Declare(kind);
        }

        int count = _random.Next(25, 70);
        for (int i = 0; i < count; i++)
        {
            string name = Pick([.. Names]);
            Line("{");
            if (_random.Next(6) == 0 && name[0] != 'v')
            {
                ChangeInLoop(name);
            }
            else
            {
                Change(name);
            }

            Line("}");
            State(name);
        }

        if (_random.Next(3) != 0)
        {
            Fail(PickOne("vlnsqdgtmaakz"[_random.Next(13)]));
        }

        Line("return 0; } }");
        return _code.ToString();
    }

    private IEnumerable<string> Names => [.. _things.Keys, .. _maps.Keys, .. _rows.Keys, .. _queues.Keys];

    private int CountLive() =>
        _things.Sum(t => (t.Key[0] == 'v' ? 0 : CollectionSize) + SizeOf(t.Value))
        + _maps.Values.Sum(m => DictionarySize + SizeOf(m.Values))
        + _rows.Sum(r => CollectionSize + r.Value.Sum(row => (r.Key[0] == 'a' ? 1 : CollectionSize) + SizeOf(row)))
        + _queues.Values.Sum(m => DictionarySize + m.Values.Sum(q => CollectionSize + SizeOf(q)));

    private static int SizeOf(IEnumerable<Thing?> things) => things.Sum(t => t is null ? 0 : t.HasChild ? 2 : 1);

    private static string TypeOf(char kind) => kind switch
    {
        'v' => "Item?",
        'l' => "List<Item>",
        'n' => "List<Item?>",
        's' => "Stack<Item>",
        'q' => "Queue<Item>",
        'd' => "Dictionary<int, Item>",
        'g' => "List<List<Item>>",
        't' => "Stack<List<Item>>",
        'm' => "Dictionary<int, Queue<Item>>",
        'a' => "List<Item?[]>",
        'k' => "Stack<Item?>",
        'z' => "Dictionary<int, Item?>",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private void Declare(char kind)
    {
        string name = $"{kind}{Names.Count()}";
        switch (kind)
        {
            case 'v':
                _things.Add(name, [null]);
                break;
            case 'd' or 'z':
                _maps.Add(name, []);
                break;
            case 'm':
                _queues.Add(name, []);
                break;
            case 'g' or 't' or 'a':
                _rows.Add(name, []);
                break;
            default:
                _things.Add(name, []);
                break;
        }

        string value = kind == 'v' ? "null" : $"new {TypeOf(kind)}({(_random.Next(2) == 0 ? "" : _random.Next(9))})";
        if (kind == 'l' && _random.Next(2) == 0)
        {
            value = $"new List<Item> {{ {New(out var first)}, {New(out var second)} }}";
            _things[name].AddRange([first, second]);
        }
        else if (kind == 'd' && _random.Next(2) == 0)
        {
            value = $"new Dictionary<int, Item> {{ {{ 1, {New(out var first)} }}, {{ 2, {New(out var second)} }} }}";
            _maps[name].Add(1, first);
            _maps[name].Add(2, second);
        }

        Line($"{(kind == 'v' ? "Item?" : "var")} {name} = {value};");
        State(name);
    }

    private void State(string name)
    {
        Line($"State{(name[0] is 'n' or 'k' or 'z' ? "OfNullable" : "")}(in {name});");
        _live.Add(CountLive());
    }

    /// <summary>A new object, sometimes one that has another one.</summary>
    private string New(out Thing thing)
    {
        thing = new Thing { HasChild = _random.Next(4) == 0 };
        _nextId += 2;
        string made = $"{(thing.HasChild ? "Parent" : "Make")}({_nextId})";
        return _random.Next(6) == 0 ? $"Same({made})" : made;
    }

    /// <summary>A new object, or one that leaves another collection.</summary>
    /// <param name="target">The variable that is not available, because the statement uses it.</param>
    private string Value(string target, out Thing thing)
    {
        string[] sources = [.. _things.Where(t => t.Key[0] is 's' or 'q' && t.Key != target && t.Value.Count > 0).Select(t => t.Key)];
        if (_random.Next(6) == 0)
        {
            return ValueOrNew(target, out thing);
        }

        if (sources.Length == 0 || _random.Next(3) != 0)
        {
            return New(out thing);
        }

        string source = Pick(sources);
        thing = Remove(source);
        return $"{source}.{(source[0] == 's' ? "Pop" : "Dequeue")}()";
    }

    /// <summary>An object that may leave another collection, or a new one if there is none.</summary>
    private string ValueOrNew(string target, out Thing thing)
    {
        string source = Pick([.. Names.Where(n => n[0] is 's' or 'q' or 'd' && n != target)]);
        int key = Key();
        string made = New(out thing);
        string found = $"found{_nextId}";
        string call = source[0] switch
        {
            's' => $"{source}.TryPop(out var {found})",
            'q' => $"{source}.TryDequeue(out var {found})",
            _ => $"{source}.Remove({key}, out var {found})",
        };
        if (source[0] == 'd')
        {
            thing = Remove(_maps[source], key) ?? thing;
        }
        else if (_things[source].Count > 0)
        {
            thing = Remove(source);
        }

        return _random.Next(2) == 0 ? $"({call} ? {found} : {made})" : $"(!{call} ? {made} : {found})";
    }

    /// <summary>Takes the next object of a stack or queue.</summary>
    private Thing Remove(string source)
    {
        var things = _things[source];
        int index = source[0] == 's' ? things.Count - 1 : 0;
        var thing = things[index]!;
        things.RemoveAt(index);
        return thing;
    }

    private string Another(char kind, string name) => Names.Single(n => n[0] == kind && n != name);

    private string PickOne(char kind) => Pick([.. Names.Where(n => n[0] == kind)]);

    private void Change(string name)
    {
        switch (name[0])
        {
            case 'v':
                ChangeVariable(name, _things[name]);
                break;
            case 'l':
                ChangeList(name, _things[name]);
                break;
            case 'n':
                ChangeNullable(name, _things[name]);
                break;
            case 's' or 'q':
                ChangeEnds(name, _things[name]);
                break;
            case 'd':
                ChangeMap(name, _maps[name]);
                break;
            case 'g':
                ChangeRows(name, _rows[name]);
                break;
            case 't':
                ChangeStackOfLists(name, _rows[name]);
                break;
            case 'm':
                ChangeQueues(name, _queues[name]);
                break;
            case 'k':
                ChangeNullableStack(name, _things[name]);
                break;
            case 'z':
                ChangeNullableMap(name, _maps[name]);
                break;
            default:
                ChangeArrays(name, _rows[name]);
                break;
        }
    }

    private void ChangeVariable(string name, List<Thing?> held)
    {
        string list = PickOne('l');
        string other = Another('v', name);
        switch (_random.Next(9))
        {
            case 0:
                Line($"{name} = null;");
                held[0] = null;
                break;
            case 1 or 2:
                Line($"{name} = {Value(name, out var made)};");
                held[0] = made;
                break;
            case 3:
                Line($"if ({name} != null) {{ {name}.Raise(4); {name}.Child = null; }}");
                Update(held, false);
                break;
            case 4:
                Line($"if ({name} != null) {{ {list}.Add({name}); {name} = null; }}");
                _things[list].AddRange(held.Where(h => h is not null));
                held[0] = null;
                break;
            case 5:
                Line($"{name} = Take(ref {other});");
                held[0] = _things[other][0];
                _things[other][0] = null;
                break;
            case 6:
                string source = Pick([PickOne('s'), PickOne('q')]);
                Line($"Show({source}.{(source[0] == 's' ? "TryPop" : "TryDequeue")}(out {name}));");
                held[0] = _things[source].Count > 0 ? Remove(source) : null;
                break;
            case 7:
                string map = PickOne('d');
                int key = Key();
                Line($"Show({map}.Remove({key}, out {name}));");
                held[0] = Remove(_maps[map], key);
                break;
            default:
                string nullable = PickOne('n');
                Line($"{nullable}.Add(Take(ref {name}));");
                _things[nullable].Add(held[0]);
                held[0] = null;
                break;
        }
    }

    private void ChangeList(string name, List<Thing?> list)
    {
        int index = _random.Next(Math.Max(list.Count, 1));
        switch (_random.Next(24))
        {
            case 0 or 1 or 2:
                Line($"{name}.Add({Value(name, out var added)});");
                list.Add(added);
                break;
            case 3:
                int count = _random.Next(1, 20);
                Line($"for (int i = 0; i < {count}; i++) {{ {name}.Add(Make({_nextId += 2} + i * 2)); }}");
                _nextId += 2 * count;
                list.AddRange(Enumerable.Range(0, count).Select(_ => new Thing()));
                break;
            case 4 or 5:
                index = _random.Next(list.Count + 1);
                Line($"{name}.Insert({index}, {Value(name, out var inserted)});");
                list.Insert(index, inserted);
                break;
            case 6 or 7 when list.Count > 0:
                Line($"{name}.RemoveAt({index});");
                list.RemoveAt(index);
                break;
            case 8:
                int start = _random.Next(list.Count + 1);
                int removed = _random.Next(list.Count - start + 1);
                Line($"{name}.RemoveRange({start}, {removed});");
                list.RemoveRange(start, removed);
                break;
            case 9 when _random.Next(3) == 0:
                Line($"{name}.Clear();");
                list.Clear();
                break;
            case 10:
                Line($"{name}.Reverse();");
                list.Reverse();
                break;
            case 11:
                Line(_random.Next(2) == 0 ? $"Show({name}.EnsureCapacity({_random.Next(30)}));" : $"{name}.TrimExcess();");
                break;
            case 12:
                Line($"{name}.Capacity = {list.Count + _random.Next(4)};");
                break;
            case 13 or 14 when list.Count > 0:
                Line($"{name}[{index}] = {Value(name, out var assigned)};");
                list[index] = assigned;
                break;
            case 15 when list.Count > 0:
                Line($"{name}[{index}].Value += 5; {name}[{index}].Raise(2); {name}[{index}].Value++;");
                break;
            case 16 when list.Count > 0:
                Line($"{name}[{index}].Child = {New(out var child)}; {name}[{index}].Child!.Child = null;");
                _ = child;
                list[index]!.HasChild = true;
                break;
            case 17 when list.Count > 0:
                Line($"{{ var x = {name}[{index}]; x.Value *= 2; Show(in x); x.Child = null; }}");
                list[index]!.HasChild = false;
                break;
            case 18:
                Line($"{name}.Add(ClearFor(ref {name}, {_nextId += 2}));");
                list.Clear();
                list.Add(new Thing());
                break;
            case 19 when list.Count > 1:
                bool isSet = _random.Next(2) == 0;
                Line($"{name}{(isSet ? "[0] = " : ".Insert(0, ")}ShrinkFor(ref {name}, {_nextId += 2}){(isSet ? "" : ")")};");
                list.RemoveAt(list.Count - 1);
                list.RemoveRange(0, isSet ? 1 : 0);
                list.Insert(0, new Thing());
                break;
            case 20:
                string source = Pick([PickOne('s'), PickOne('q')]);
                Line($"while ({source}.{(source[0] == 's' ? "TryPop" : "TryDequeue")}(out var x)) {{ {name}.Add(x); }}");
                while (_things[source].Count > 0)
                {
                    list.Add(Remove(source));
                }

                break;
            case 21:
                string stack = PickOne('s');
                Line($"{{ Show(TryTake(ref {stack}, out Item? x)); ShowMaybe(in x); if (x != null) {{ {name}.Insert(0, x); }} }}");
                if (_things[stack].Count > 0)
                {
                    list.Insert(0, Remove(stack));
                }

                break;
            default:
                Replace(name, _things);
                break;
        }
    }

    private void ChangeNullable(string name, List<Thing?> list)
    {
        int index = _random.Next(Math.Max(list.Count, 1));
        switch (_random.Next(10))
        {
            case 0 or 1:
                Line($"{name}.Add({Value(name, out var added)});");
                list.Add(added);
                break;
            case 2:
                Line($"{name}.Add(null);");
                list.Add(null);
                break;
            case 3 when list.Count > 0:
                Line($"{name}[{index}] = null;");
                list[index] = null;
                break;
            case 4 when list.Count > 0:
                Line($"{name}[{index}] = {Value(name, out var assigned)};");
                list[index] = assigned;
                break;
            case 5 when list.Count > 0:
                Line($"{name}.RemoveAt({index});");
                list.RemoveAt(index);
                break;
            case 6 when list.Count > 0 && list[index] is not null:
                Line($"{name}[{index}]!.Raise(3); {name}[{index}]!.Child = null;");
                list[index]!.HasChild = false;
                break;
            case 7:
                Line($"{name}.Insert({index}, null); {name}.Reverse();");
                list.Insert(index, null);
                list.Reverse();
                break;
            case 8 when _random.Next(3) == 0:
                Line($"{name}.Clear();");
                list.Clear();
                break;
            default:
                string variable = PickOne('v');
                Line($"{name}.Insert({index}, Take(ref {variable}));");
                list.Insert(index, _things[variable][0]);
                _things[variable][0] = null;
                break;
        }
    }

    private void ChangeEnds(string name, List<Thing?> ends)
    {
        bool isStack = name[0] == 's';
        string add = isStack ? "Push" : "Enqueue";
        string remove = isStack ? "Pop" : "Dequeue";
        switch (_random.Next(14))
        {
            case 0 or 1 or 2:
                Line($"{name}.{add}({Value(name, out var added)});");
                ends.Add(added);
                break;
            case 3:
                int count = _random.Next(1, 20);
                Line($"for (int i = 0; i < {count}; i++) {{ {name}.{add}(Make({_nextId += 2} + i * 2)); }}");
                _nextId += 2 * count;
                ends.AddRange(Enumerable.Range(0, count).Select(_ => new Thing()));
                break;
            case 4 when ends.Count > 0:
                int removed = _random.Next(1, ends.Count + 1);
                Line($"for (int i = 0; i < {removed}; i++) {{ var x = {name}.{remove}(); Show(in x); }}");
                for (int i = 0; i < removed; i++)
                {
                    Remove(name);
                }

                break;
            case 5:
                Line($"{{ Show({name}.Try{remove}(out Item? x)); ShowMaybe(in x); }}");
                if (ends.Count > 0)
                {
                    Remove(name);
                }

                break;
            case 6:
                Line($"Show({name}.Try{remove}(out _));");
                if (ends.Count > 0)
                {
                    Remove(name);
                }

                break;
            case 7 when ends.Count > 0:
                Line($"{name}.Peek().Raise(3); {{ var x = {name}.Peek(); Show(in x); x.Child = null; }}");
                ends[isStack ? ends.Count - 1 : 0]!.HasChild = false;
                break;
            case 8 when _random.Next(3) == 0:
                Line($"{name}.Clear();");
                ends.Clear();
                break;
            case 9 when ends.Count > 0:
                Line($"{name}.{add}({name}.{remove}());");
                ends.Add(Remove(name));
                break;
            case 10 when isStack:
                Line($"{name}.Push(ClearFor(ref {name}, {_nextId += 2}));");
                ends.Clear();
                ends.Add(new Thing());
                break;
            case 10 when ends.Count > 1:
                Line($"{name}.Enqueue(Rotate(ref {name}));");
                ends.Add(Remove(name));
                ends.Add(Remove(name));
                break;
            case 11 when ends.Count > 0:
                Line($"{name}.{remove}();");
                Remove(name);
                break;
            case 12:
                // Around the end of the array, also if the queue is never empty.
                int rounds = _random.Next(1, 12);
                Line($"for (int i = 0; i < {rounds}; i++) {{ {name}.{add}(Make({_nextId += 2} + i * 2)); Show({name}.{remove}().Id); }}");
                _nextId += 2 * rounds;
                for (int i = 0; i < rounds; i++)
                {
                    ends.Add(new Thing());
                    Remove(name);
                }

                break;
            default:
                Replace(name, _things);
                break;
        }
    }

    private void ChangeMap(string name, SortedDictionary<int, Thing?> map)
    {
        int key = Key();
        int count = _random.Next(1, 20);
        int step = _random.Next(1, 4);
        switch (_random.Next(15))
        {
            case 0 or 1 or 2:
                Line($"{name}[{key}] = {Value(name, out var assigned)};");
                map[key] = assigned;
                break;
            case 3 or 4:
                Line($"Show({name}.TryAdd({key}, {Value(name, out var tried)}));");
                map.TryAdd(key, tried);
                break;
            case 5 when !map.ContainsKey(key):
                Line($"{name}.Add({key}, {Value(name, out var added)});");
                map.Add(key, added);
                break;
            case 6:
                Line($"for (int i = 0; i < {count}; i++) {{ {name}[i * {step}] = Make({_nextId += 2} + i * 2); }}");
                _nextId += 2 * count;
                for (int i = 0; i < count; i++)
                {
                    map[i * step] = new Thing();
                }

                break;
            case 7:
                Line($"for (int i = 0; i < {count}; i++) {{ Show({name}.Remove(i * {step})); }}");
                for (int i = 0; i < count; i++)
                {
                    map.Remove(i * step);
                }

                break;
            case 8:
                Line($"Show({name}.Remove({key}));");
                map.Remove(key);
                break;
            case 9:
                string list = PickOne('l');
                Line($"if ({name}.Remove({key}, out var x)) {{ x.Raise(1); {list}.Add(x); }}");
                if (map.Remove(key, out var moved))
                {
                    _things[list].Add(moved);
                }

                break;
            case 10:
                Line($"{{ Show({name}.Remove({key}, out Item? x)); ShowMaybe(in x); }}");
                map.Remove(key);
                break;
            case 11:
                Line($"Show({name}.Remove({key}, out _));");
                map.Remove(key);
                break;
            case 12 when _random.Next(3) == 0:
                Line($"{name}.Clear();");
                map.Clear();
                break;
            case 13 when map.Count > 0:
                key = map.Keys.ElementAt(_random.Next(map.Count));
                Line($"{name}[{key}].Raise({key}); {name}[{key}].Child = null;");
                map[key]!.HasChild = false;
                break;
            default:
                Replace(name, _maps);
                break;
        }
    }

    private void ChangeNullableStack(string name, List<Thing?> stack)
    {
        string variable = PickOne('v');
        var held = _things[variable];
        switch (_random.Next(8))
        {
            case 0 or 1:
                Line($"{name}.Push({Value(name, out var added)});");
                stack.Add(added);
                break;
            case 2:
                Line($"{name}.Push(null);");
                stack.Add(null);
                break;
            case 3 when stack.Count > 0:
                Line($"{variable} = {name}.Pop();");
                held[0] = stack[^1];
                stack.RemoveAt(stack.Count - 1);
                break;
            case 4:
                Line($"Show({name}.TryPop(out {variable}));");
                held[0] = stack.LastOrDefault();
                stack.RemoveRange(Math.Max(stack.Count - 1, 0), Math.Min(stack.Count, 1));
                break;
            case 5 when stack.Count > 0 && stack[^1] is { } top:
                Line($"{name}.Peek()!.Raise(3); {name}.Peek()!.Child = null;");
                top.HasChild = false;
                break;
            case 6 when _random.Next(3) == 0:
                Line($"{name}.Clear();");
                stack.Clear();
                break;
            default:
                Line($"{name}.Push(Take(ref {variable}));");
                stack.Add(held[0]);
                held[0] = null;
                break;
        }
    }

    private void ChangeNullableMap(string name, SortedDictionary<int, Thing?> map)
    {
        int key = _random.Next(6);
        string variable = PickOne('v');
        var held = _things[variable];
        switch (_random.Next(9))
        {
            case 0 or 1:
                Line($"{name}[{key}] = {Value(name, out var assigned)};");
                map[key] = assigned;
                break;
            case 2:
                Line($"{name}[{key}] = null;");
                map[key] = null;
                break;
            case 3:
                Line($"Show({name}.TryAdd({key}, Take(ref {variable})));");
                map.TryAdd(key, held[0]);
                held[0] = null;
                break;
            case 4:
                Line($"Show({name}.Remove({key}, out {variable}));");
                held[0] = Remove(map, key);
                break;
            case 5:
                Line($"Show({name}.Remove({key}));");
                map.Remove(key);
                break;
            case 6 when map.GetValueOrDefault(key) is { } value:
                Line($"{name}[{key}]!.Raise(3); {name}[{key}]!.Child = null;");
                value.HasChild = false;
                break;
            case 7 when _random.Next(3) == 0:
                Line($"{name}.Clear();");
                map.Clear();
                break;
            default:
                Line($"{name}[{key}] = Take(ref {variable});");
                map[key] = held[0];
                held[0] = null;
                break;
        }
    }

    private void ChangeRows(string name, List<List<Thing?>> rows)
    {
        int index = _random.Next(Math.Max(rows.Count, 1));
        var row = rows.ElementAtOrDefault(index) ?? [];
        int place = _random.Next(Math.Max(row.Count, 1));
        switch (_random.Next(17))
        {
            case 0 or 1:
                Line($"{name}.Add({NewRow(out var added)});");
                rows.Add(added);
                break;
            case 2:
                string list = PickOne('l');
                Line($"{name}.Insert({index}, {list}); {list} = new List<Item>();");
                rows.Insert(index, _things[list]);
                _things[list] = [];
                break;
            case 3 or 4 or 5 when rows.Count > 0:
                Line($"{name}[{index}].Add({Value(name, out var item)});");
                row.Add(item);
                break;
            case 6 when row.Count > 0:
                Line($"{name}[{index}].RemoveAt({place});");
                row.RemoveAt(place);
                break;
            case 7 when row.Count > 0:
                Line($"{name}[{index}][{place}] = {Value(name, out var assigned)};");
                row[place] = assigned;
                break;
            case 8 when row.Count > 0:
                Line($"{name}[{index}][{place}].Raise(6); {name}[{index}][{place}].Child = null;");
                row[place]!.HasChild = false;
                break;
            case 9 when rows.Count > 0:
                Line($"{name}[{index}] = {NewRow(out var replaced)};");
                rows[index] = replaced;
                break;
            case 10 when rows.Count > 0:
                Line($"{name}.RemoveAt({index});");
                rows.RemoveAt(index);
                break;
            case 11 when rows.Count > 0:
                Line($"{name}[{index}].Reverse(); {name}.Reverse();");
                row.Reverse();
                rows.Reverse();
                break;
            case 12 when _random.Next(3) == 0:
                Line($"{name}.Clear();");
                rows.Clear();
                break;
            case 13:
                Line($"foreach (var row in {name}) {{ row.Add(Make({_nextId += 2} + row.Count)); }}");
                rows.ForEach(r => r.Add(new Thing()));
                _nextId += 50;
                break;
            case 14:
                Line($"foreach (var row in {name}) {{ if (row.Count > 1) {{ row.RemoveAt(1); }} }}");
                rows.Where(r => r.Count > 1).ToList().ForEach(r => r.RemoveAt(1));
                break;
            case 15 when rows.Count > 0:
                Line($"{{ var row = {name}[{index}]; row.Clear(); Show(row.Count); }}");
                row.Clear();
                break;
            default:
                Replace(name, _rows);
                break;
        }
    }

    private void ChangeStackOfLists(string name, List<List<Thing?>> rows)
    {
        string list = PickOne('l');
        string lists = PickOne('g');
        switch (_random.Next(9))
        {
            case 0 or 1:
                Line($"{name}.Push({NewRow(out var added)});");
                rows.Add(added);
                break;
            case 2:
                Line($"{name}.Push({list}); {list} = new List<Item>();");
                rows.Add(_things[list]);
                _things[list] = [];
                break;
            case 3 when rows.Count > 0:
                Line($"{list} = {name}.Pop();");
                _things[list] = rows[^1];
                rows.RemoveAt(rows.Count - 1);
                break;
            case 4 or 5 when rows.Count > 0:
                Line($"{name}.Peek().Add({Value(name, out var item)});");
                rows[^1].Add(item);
                break;
            case 6:
                Line($"if ({name}.TryPop(out var x)) {{ x.Reverse(); {lists}.Add(x); }}");
                if (rows.Count > 0)
                {
                    rows[^1].Reverse();
                    _rows[lists].Add(rows[^1]);
                    rows.RemoveAt(rows.Count - 1);
                }

                break;
            case 7:
                Line($"Show({name}.TryPop(out _));");
                rows.RemoveRange(Math.Max(rows.Count - 1, 0), Math.Min(rows.Count, 1));
                break;
            default:
                Replace(name, _rows);
                break;
        }
    }

    private void ChangeQueues(string name, SortedDictionary<int, List<Thing?>> queues)
    {
        int key = _random.Next(6);
        var queue = queues.GetValueOrDefault(key) ?? [];
        string other = PickOne('q');
        switch (_random.Next(10))
        {
            case 0 or 1 or 2 or 3:
                Line($"if (!{name}.ContainsKey({key})) {{ {name}.Add({key}, new Queue<Item>()); }}");
                Line($"{name}[{key}].Enqueue({Value(name, out var item)});");
                queue.Add(item);
                queues[key] = queue;
                break;
            case 4 when queue.Count > 0:
                string list = PickOne('l');
                Line($"{list}.Add({name}[{key}].Dequeue());");
                _things[list].Add(queue[0]);
                queue.RemoveAt(0);
                break;
            case 5:
                Line($"if ({name}.Remove({key}, out var x)) {{ {other} = x; }}");
                if (queues.Remove(key))
                {
                    _things[other] = queue;
                }

                break;
            case 6:
                Line($"Show({name}.TryAdd({key}, {other})); {other} = new Queue<Item>(3);");
                queues.TryAdd(key, _things[other]);
                _things[other] = [];
                break;
            case 7:
                Line($"Show({name}.Remove({key}));");
                queues.Remove(key);
                break;
            case 8 when _random.Next(3) == 0:
                Line($"{name}.Clear();");
                queues.Clear();
                break;
            default:
                Replace(name, _queues);
                break;
        }
    }

    private void ChangeArrays(string name, List<List<Thing?>> arrays)
    {
        int index = _random.Next(Math.Max(arrays.Count, 1));
        var array = arrays.ElementAtOrDefault(index) ?? [];
        int place = _random.Next(Math.Max(array.Count, 1));
        switch (_random.Next(9))
        {
            case 1 when arrays.Count > 0:
                Line($"{name}.RemoveAt({index});");
                arrays.RemoveAt(index);
                break;
            case 2 or 3 or 4 when array.Count > 0:
                Line($"{name}[{index}][{place}] = {Value(name, out var assigned)};");
                array[place] = assigned;
                break;
            case 5 when array.Count > 0:
                string variable = PickOne('v');
                Line($"{variable} = Take(ref {name}[{index}][{place}]);");
                _things[variable][0] = array[place];
                array[place] = null;
                break;
            case 6 when array.Count > 0 && array[place] is not null:
                Line($"{name}[{index}][{place}]!.Raise(7); ShowMaybe(in {name}[{index}][{place}]);");
                break;
            case 7 when arrays.Count > 0:
                int length = _random.Next(4);
                Line($"{name}[{index}] = new Item?[{length}];");
                arrays[index] = [.. Enumerable.Repeat<Thing?>(null, length)];
                break;
            case 8 when _random.Next(3) == 0:
                Line($"{name}.Clear();");
                arrays.Clear();
                break;
            default:
                Line($"{name}.Insert({index}, new Item?[] {{ {New(out var first)}, null, {New(out var third)} }});");
                arrays.Insert(index, [first, null, third]);
                break;
        }
    }

    /// <summary>A loop that reads or changes every object of a collection, however deep it is.</summary>
    private void ChangeInLoop(string name)
    {
        var (start, end) = name[0] switch
        {
            'l' or 's' or 'q' => ($"foreach (var x in {name}) {{", "}"),
            'n' or 'k' => ($"foreach (Item? x in {name}) {{ if (x != null) {{", "} }"),
            'z' => ($"foreach (Item? x in {name}.Values) {{ if (x != null) {{", "} }"),
            'd' => (Pick([$"foreach (var (k, x) in {name}) {{", $"foreach (var x in {name}.Values) {{"]), "}"),
            'g' or 't' => ($"foreach (var row in {name}) {{ foreach (var x in row) {{", "} }"),
            'm' => (Pick([$"foreach (var (k, row) in {name}) {{ foreach (var x in row) {{", $"foreach (var row in {name}.Values) {{ foreach (var x in row) {{"]), "} }"),
            _ => ($"foreach (var row in {name}) {{ foreach (Item? x in row) {{ if (x != null) {{", "} } }"),
        };
        IEnumerable<Thing?> things = _things.GetValueOrDefault(name)
            ?? _maps.GetValueOrDefault(name)?.Values.ToList()
            ?? _rows.GetValueOrDefault(name)?.SelectMany(r => r).ToList()
            ?? _queues[name].Values.SelectMany(q => q).ToList();
        switch (_random.Next(5))
        {
            case 0:
                Line($"{start} Show(in x); if (x.Value % 3 == 0) {{ break; }} {end}");
                break;
            case 1:
                Line($"{start} x.Raise(x.Id % 3); {end}");
                break;
            case 2:
                Line($"{start} x.Child = null; {end}");
                Update(things, false);
                break;
            case 3:
                Line($"{start} if (x.Child == null) {{ x.Child = Make(x.Id + 1); }} else {{ x.Child.Raise(5); }} {end}");
                Update(things, true);
                break;
            default:
                Line($"{{ int sum = 0; {start} sum += x.Value; if (x.Child != null) {{ sum += x.Child.Value; }} {end} Show(sum); }}");
                break;
        }
    }

    private static void Update(IEnumerable<Thing?> things, bool hasChild)
    {
        foreach (var thing in things.OfType<Thing>())
        {
            thing.HasChild = hasChild;
        }
    }

    private string NewRow(out List<Thing?> row)
    {
        row = [];
        switch (_random.Next(3))
        {
            case 0:
                return "new List<Item>()";
            case 1:
                string only = New(out var single);
                row.Add(single);
                return $"new List<Item> {{ {only} }}";
            default:
                string values = $"{New(out var first)}, {New(out var second)}";
                row.AddRange([first, second]);
                return $"new List<Item> {{ {values} }}";
        }
    }

    /// <summary>Moves another collection of the same kind into this variable.</summary>
    private void Replace<T>(string name, SortedDictionary<string, T> variables)
        where T : new()
    {
        string other = Another(name[0], name);
        Line($"{name} = {other}; {other} = new {TypeOf(name[0])}();");
        variables[name] = variables[other];
        variables[other] = new T();
        State(other);
    }

    private static Thing? Remove(SortedDictionary<int, Thing?> map, int key)
    {
        map.Remove(key, out var thing);
        return thing;
    }

    private void Fail(string name)
    {
        int count = name[0] == 'a' || name[0] == 'g' || name[0] == 't' ? _rows[name].Count : _things.GetValueOrDefault(name)?.Count ?? 0;
        string made = New(out _);
        string type = TypeOf(name[0]);
        string[] failures = name[0] switch
        {
            'v' => [$"{name} = null; ShowMaybe(in {name}); {name}!.Raise(1);"],
            'l' =>
            [
                $"{name}[{count}].Raise(1);", $"{name}[-1].Child = null;", $"{name}[{count}] = {made};", $"{name}.Insert({count + 1}, {made});", $"{name}.RemoveAt({count});",
                $"{name}.RemoveRange({count}, 1);", $"{name}.Capacity = {count - 1};", $"{name} = new {type}(-1);", $"{name}[{count}] = ClearFor(ref {name}, 1);",
            ],
            'n' => [$"{name}.Add(null); {name}[{count}]!.Raise(1);", $"{name}[{count}] = null;"],
            's' => [$"while (true) {{ var x = {name}.Pop(); Show(in x); }}", $"{name}.Clear(); {name}.Peek().Raise(1);", $"{name} = new {type}(-2);"],
            'q' => [$"while (true) {{ {name}.Dequeue(); }}", $"{name}.Clear(); {name}.Peek().Raise(1);", $"{name}.Clear(); {name}.Enqueue(Rotate(ref {name}));"],
            'd' => [$"{name}.Remove(3); {name}[3].Raise(1);", $"{name}[3] = {made}; {name}.Add(3, {New(out _)});", $"{name} = new {type} {{ {{ 1, {made} }}, {{ 1, {New(out _)} }} }};"],
            'g' => [$"{name}.Add(new List<Item>()); {name}[{count}][0].Raise(1);", $"{name}[{count}].Add({made});"],
            't' => [$"while (true) {{ Show({name}.Pop().Count); }}", $"{name}.Push(new List<Item>()); {name}.Peek()[0] = {made};"],
            'k' => [$"{name}.Push(null); {name}.Peek()!.Raise(1);", $"while (true) {{ Item? x = {name}.Pop(); ShowMaybe(in x); }}"],
            'z' => [$"{name}[3] = null; {name}[3]!.Raise(1);", $"{name}.Remove(3); {name}[3]!.Raise(1);", $"{name}[3] = null; {name}.Add(3, {made});"],
            'm' => [$"{name}.Remove(1); {name}[1].Enqueue({made});", $"{name}[1] = new Queue<Item>(); {name}[1].Dequeue();"],
            _ =>
            [
                $"{name}.Add(new Item?[2]); {name}[{count}][2] = {made};", $"{name}.Add(new Item?[2]); {name}[{count}][0]!.Raise(1);",
                $"{name}[{count}][0] = null;",
            ],
        };
        Line(Pick(failures));
    }

    private int Key() => _random.Next(20);

    private string Pick(string[] choices) => choices[_random.Next(choices.Length)];

    private void Line(string text) => _code.Append(text).Append('\n');

    /// <summary>What matters about an object for the number of objects.</summary>
    private sealed class Thing
    {
        public bool HasChild { get; set; }
    }
}
