using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Random sequences of operations on the collections of the .NET library. The program writes the state of the collection
/// after each of them. The last operation can fail.
/// </summary>
internal sealed class LibraryProgramGenerator(int seed)
{
    private static readonly string[] ElementTypes = ["int", "byte", "long", "bool", "char", "double", "Color", "Point", "string", "Label"];

    private readonly Random _random = new(seed);
    private readonly StringBuilder _code = new();
    private readonly string _type = ElementTypes[seed % ElementTypes.Length];

    /// <summary>Floating-point numbers cannot be keys.</summary>
    private readonly string _key = ElementTypes[seed % ElementTypes.Length] is var type && type == "double" ? "ulong" : type;

    /// <summary>The number of elements of each variable. The capacity is no more than this and the largest one used.</summary>
    private readonly Dictionary<string, int> _counts = [];
    private int _nextName;

    public string Generate()
    {
        Line("using System;");
        Line("using System.Collections.Generic;");
        Line("enum Color : byte { Red, Green = 7, Blue }");
        Line("struct Point { public short X; public long Y; public bool Z; public Point(int i) { X = (short)i; Y = i * 1000000007L; Z = i % 3 == 0; } }");
        Line("struct Label { public string? Name; public int Number; public Label(int i) { Name = i % 4 == 0 ? null : \"n\" + i / 2; Number = i % 2; } }");
        Line($$"""
            static class Program
            {
                static {{_type}} Make(int i) => {{Make()}};
                static {{_key}} Key(int i) => {{(_key == "ulong" ? "(ulong)i << 40" : Make())}};
                static int Code({{Optional}} v) => {{Code()}};
                static int KeyCode({{_key}} v) => {{(_key == "ulong" ? "(int)(v >> 40)" : Code())}};
                static int Sum(string v) { int sum = v.Length; foreach (char c in v) { sum = sum * 31 + c; } return sum; }
                static void Show(bool b) => Show(b ? 1 : 0);
                static void Show(int i) { Console.Write(' '); Console.Write(i); }
                static void ShowAll({{_type}}[] a) { Console.Write(" array"); foreach (var v in a) { Show(Code(v)); } }
                static void State(in List<{{_type}}> c)
                {
                    Console.Write($" list {c.Count} {c.Capacity}:");
                    foreach (var v in c) { Show(Code(v)); }
                    int sum = 0;
                    for (int i = c.Count - 1; i >= 0; i--) { sum = sum * 31 + Code(c[i]); }
                    Console.WriteLine($" = {sum}");
                }
                static void State(in Stack<{{_type}}> c)
                {
                    Console.Write($" stack {c.Count}:");
                    foreach (var v in c) { Show(Code(v)); }
                    Console.WriteLine();
                }
                static void State(in Queue<{{_type}}> c)
                {
                    Console.Write($" queue {c.Count}:");
                    foreach (var v in c) { Show(Code(v)); }
                    Console.WriteLine();
                }
                static void State(in HashSet<{{_key}}> c)
                {
                    Console.Write($" set {c.Count}:");
                    foreach (var v in c) { Show(KeyCode(v)); }
                    Console.WriteLine();
                }
                static void State(in {{TypeOf("Dictionary")}} c)
                {
                    Console.Write($" dictionary {c.Count}:");
                    foreach (var p in c) { Show(KeyCode(p.Key)); Show(Code(p.Value)); }
                    int sum = 0;
                    foreach (var (k, v) in c) { sum = sum * 31 + KeyCode(k) * 7 + Code(v); }
                    foreach (var k in c.Keys) { sum = sum * 31 + KeyCode(k); }
                    foreach (var v in c.Values) { sum = sum * 31 + Code(v); }
                    Console.WriteLine($" = {sum}");
                }
                static int Main()
                {
            """);
        foreach (string kind in new[] { "List", "Stack", "Queue", "Dictionary", "HashSet" })
        {
            Declare(kind);
            Declare(kind);
        }

        int count = _random.Next(20, 60);
        for (int i = 0; i < count; i++)
        {
            Change(Pick([.. _counts.Keys]));
        }

        if (_random.Next(3) != 0)
        {
            Fail();
        }

        Line("return 0; } }");
        return _code.ToString();
    }

    private string Make() => _type switch
    {
        "bool" => "i % 3 == 1",
        "double" => "i / 4.0",
        "Color" => "(Color)(i % 10)",
        "Point" or "Label" => $"new {_type}(i)",
        "string" => "i % 9 == 0 ? \"\" : \"text\" + i / 2",
        "int" => "i * 77777777",
        _ => $"({_type})(i * 7)",
    };

    /// <summary>The type of a variable that a method of a collection can leave without an element.</summary>
    private string Optional => _type == "string" ? "string?" : _type;

    private string Code() => _type switch
    {
        "bool" => "v ? 1 : 0",
        "double" => "(int)(v * 4)",
        "Point" => "v.X + (int)v.Y + (v.Z ? 1 : 0)",
        "string" => "Sum(v ?? \"none\")",
        "Label" => "Sum(v.Name ?? \"none\") + v.Number",
        _ => "(int)v",
    };

    private void Declare(string kind)
    {
        string name = $"{char.ToLowerInvariant(kind[0])}{_nextName++}";
        string type = TypeOf(kind);
        int count = 0;
        string value = _random.Next(3) switch
        {
            0 => $"new {type}({_random.Next(12)})",
            1 when kind == "List" => $"new {type} {{ {string.Join(", ", Enumerable.Range(0, count = _random.Next(1, 7)).Select(_ => Value()))} }}",
            1 when kind == "Dictionary" => $"new {type} {{ [{Key()}] = {Value()}, [{Key()}] = {Value()} }}",
            2 when kind == "Dictionary" => $"new {type} {{ {{ {Key()}, {Value()} }} }}",
            1 when kind == "HashSet" => $"new {type} {{ {Key()}, {Key()}, {Key()} }}",
            _ => $"new {type}()",
        };
        Line($"var {name} = {value};");
        _counts.Add(name, count);
        State(name);
    }

    private string TypeOf(string kind) => kind switch
    {
        "Dictionary" => $"Dictionary<{_key}, {_type}>",
        "HashSet" => $"HashSet<{_key}>",
        _ => $"{kind}<{_type}>",
    };

    private void State(string name) => Line($"State(in {name});");

    private string Value() => $"Make({_random.Next(100)})";

    private string Key() => $"Key({_random.Next(30)})";

    private void Change(string name)
    {
        int count = _counts[name];
        switch (name[0])
        {
            case 'l':
                ChangeList(name, count);
                break;
            case 's':
                ChangeEnds(name, count, "Push", "Pop");
                break;
            case 'q':
                ChangeEnds(name, count, "Enqueue", "Dequeue");
                break;
            case 'd':
                ChangeDictionary(name);
                break;
            default:
                ChangeSet(name);
                break;
        }

        State(name);
    }

    private void ChangeList(string name, int count)
    {
        int index = _random.Next(Math.Max(count, 1));
        switch (_random.Next(22))
        {
            case 0 or 1 or 2:
                Line($"{name}.Add({Value()});");
                _counts[name]++;
                break;
            case 3:
                int added = _random.Next(1, 25);
                Line($"for (int i = 0; i < {added}; i++) {{ {name}.Add(Make(i)); }}");
                _counts[name] += added;
                break;
            case 4 or 5:
                Line($"{name}.Insert({_random.Next(count + 1)}, {Value()});");
                _counts[name]++;
                break;
            case 6 when count > 0:
                Line($"{name}.RemoveAt({index});");
                _counts[name]--;
                break;
            case 7:
                int start = _random.Next(count + 1);
                int removed = _random.Next(count - start + 1);
                Line($"{name}.RemoveRange({start}, {removed});");
                _counts[name] -= removed;
                break;
            case 8 when _random.Next(3) == 0:
                Line($"{name}.Clear();");
                _counts[name] = 0;
                break;
            case 9:
                Line($"{name}.Reverse();");
                break;
            case 10 when _type != "string":
                Line($"ShowAll({name}.ToArray());");
                break;
            case 11:
                Line($"Show({name}.EnsureCapacity({_random.Next(30)}));");
                break;
            case 12:
                Line($"{name}.TrimExcess();");
                break;
            case 13:
                Line($"{name}.Capacity = {count + _random.Next(4)};");
                break;
            case 14 when count > 0:
                Line($"{name}[{index}] = {Value()};");
                break;
            case 15 when count > 0:
                Line($"{name}[{index}] = {name}[{_random.Next(count)}];");
                break;
            case 16 when count > 0 && _type is "int" or "long" or "byte" or "double":
                Line($"{name}[{index}] {Pick(["+=", "*=", "-="])} 3; {name}[{_random.Next(count)}]++;");
                break;
            case 17 when _type is not ("double" or "Point" or "string" or "Label"):
                Line($"{name}.Sort();");
                break;
            case 18:
                Line($"Show({name}.IndexOf({Value()})); Show({name}.LastIndexOf({Value()})); Show({name}.Contains({Value()}));");
                break;
            case 19 when count > 0:
                Line($"Show({name}.IndexOf({name}[{index}])); Show({name}.LastIndexOf({name}[{index}]));");
                break;
            case 20 when count > 0:
                Line($"Show({name}.Remove({name}[{index}]));");
                _counts[name]--;
                break;
            default:
                Replace(name, "List");
                break;
        }
    }

    private void ChangeEnds(string name, int count, string add, string remove)
    {
        string variable = $"v{_nextName++}";
        switch (_random.Next(13))
        {
            case 11:
                Line($"Show({name}.Contains({Value()}));");
                break;
            case 0 or 1 or 2:
                Line($"{name}.{add}({Value()});");
                _counts[name]++;
                break;
            case 3:
                int added = _random.Next(1, 25);
                Line($"for (int i = 0; i < {added}; i++) {{ {name}.{add}(Make(i)); }}");
                _counts[name] += added;
                break;
            case 4 or 5 when count > 0:
                int removed = _random.Next(1, count + 1);
                Line($"for (int i = 0; i < {removed}; i++) {{ Show(Code({name}.{remove}())); }}");
                _counts[name] -= removed;
                break;
            case 6:
                Line($"Show({name}.Try{remove}(out var {variable}) ? 1 : 0); Show(Code({variable}));");
                _counts[name] = Math.Max(count - 1, 0);
                break;
            case 7:
                Line($"Show({name}.TryPeek(out {Optional} {variable}) ? 1 : 0); Show(Code({variable}));");
                break;
            case 8 when count > 0:
                Line($"Show(Code({name}.Peek()));");
                break;
            case 9 when _random.Next(3) == 0:
                Line($"{name}.Clear();");
                _counts[name] = 0;
                break;
            case 10 when _type != "string":
                Line($"ShowAll({name}.ToArray());");
                break;
            default:
                // Around the end of the array, also if the queue is never empty.
                int rounds = _random.Next(1, 20);
                Line($"for (int i = 0; i < {rounds}; i++) {{ {name}.{add}(Make(i)); Show(Code({name}.{remove}())); }}");
                break;
        }
    }

    private void ChangeDictionary(string name)
    {
        string variable = $"v{_nextName++}";
        int count = _random.Next(1, 25);
        switch (_random.Next(14))
        {
            case 0 or 1:
                Line($"{name}[{Key()}] = {Value()};");
                break;
            case 2 or 3:
                Line($"Show({name}.TryAdd({Key()}, {Value()}));");
                break;
            case 4:
                Line($"for (int i = 0; i < {count}; i++) {{ {name}[Key(i * {_random.Next(1, 40)})] = Make(i); }}");
                break;
            case 5:
                Line($"for (int i = {_random.Next(5)}; i < {count}; i += {_random.Next(1, 4)}) {{ Show({name}.Remove(Key(i))); }}");
                break;
            case 6 or 7:
                Line($"Show({name}.Remove({Key()}));");
                break;
            case 8:
                Line($"Show({name}.Remove({Key()}, out var {variable})); Show(Code({variable}));");
                break;
            case 9:
                Line($"Show({name}.TryGetValue({Key()}, out {Optional} {variable})); Show(Code({variable}));");
                break;
            case 10:
                string key = Key();
                Line($"if ({name}.ContainsKey({key})) {{ Show(Code({name}[{key}])); }} else {{ {name}.Add({key}, {Value()}); }}");
                break;
            case 11 when _random.Next(3) == 0:
                Line($"{name}.Clear();");
                break;
            case 12 when _type is "int" or "long" or "byte" or "double":
                string changed = Key();
                Line($"if ({name}.ContainsKey({changed})) {{ {name}[{changed}] {Pick(["+=", "*=", "-="])} 3; {name}[{changed}]++; }}");
                break;
            default:
                Replace(name, "Dictionary");
                break;
        }
    }

    private void ChangeSet(string name)
    {
        int count = _random.Next(1, 25);
        switch (_random.Next(10))
        {
            case 0 or 1 or 2:
                Line($"Show({name}.Add({Key()}));");
                break;
            case 3:
                Line($"for (int i = 0; i < {count}; i++) {{ Show({name}.Add(Key(i * {_random.Next(1, 40)}))); }}");
                break;
            case 4:
                Line($"for (int i = {_random.Next(5)}; i < {count}; i += {_random.Next(1, 4)}) {{ {name}.Remove(Key(i)); }}");
                break;
            case 5 or 6:
                Line($"Show({name}.Remove({Key()}));");
                break;
            case 7:
                Line($"Show({name}.Contains({Key()}));");
                break;
            case 8 when _random.Next(3) == 0:
                Line($"{name}.Clear();");
                break;
            default:
                Replace(name, "HashSet");
                break;
        }
    }

    /// <summary>Moves another collection of the same kind into this variable.</summary>
    private void Replace(string name, string kind)
    {
        string other = Pick([.. _counts.Keys.Where(k => k[0] == name[0] && k != name)]);
        Line($"{name} = {other}; {other} = new {TypeOf(kind)}();");
        _counts[name] = _counts[other];
        _counts[other] = 0;
        State(other);
    }

    private void Fail()
    {
        string name = Pick([.. _counts.Keys]);
        int count = _counts[name];
        int outside = _random.Next(2) == 0 ? -1 - _random.Next(3) : count + 1 + _random.Next(3);
        string type = $"<{_type}>";
        string[] failures = name[0] switch
        {
            'l' =>
            [
                $"Show(Code({name}[{outside}]));", $"Show(Code({name}[{count}]));", $"{name}[{outside}] = {Value()};", $"{name}[{count}] = {Value()};",
                $"{name}.Insert({outside}, {Value()});", $"{name}.RemoveAt({outside});", $"{name}.RemoveAt({count});", $"{name}.RemoveRange({outside}, 0);",
                $"{name}.RemoveRange(0, {outside});", $"{name}.RemoveRange({count}, 1);", $"{name}.RemoveRange(-1, {count + 5});",
                $"{name}.Capacity = {count - 1};", $"{name}.EnsureCapacity(-1);", $"{name} = new List{type}(-1);",
                $"{name}[{count}] = {name}[{outside}];", $"{name}.Insert({count + 1}, {name}[{outside}]);",
            ],
            's' =>
            [
                $"{name}.Clear(); Show(Code({name}.Pop()));", $"{name}.Clear(); Show(Code({name}.Peek()));", $"{name} = new Stack{type}(-2);",
                $"while (true) {{ Show(Code({name}.Pop())); }}",
            ],
            'd' =>
            [
                $"{name}.Clear(); Show(Code({name}[{Key()}]));", $"{name}[Key(3)] = {Value()}; {name}.Remove(Key(3)); Show(Code({name}[Key(3)]));",
                $"{name}[Key(3)] = {Value()}; {name}.Add(Key(3), {Value()});", $"{name} = new {TypeOf("Dictionary")}(-2);",
                $"{name} = new {TypeOf("Dictionary")} {{ {{ Key(3), {Value()} }}, {{ Key(3), {Value()} }} }};",
            ],
            'h' => [$"{name} = new {TypeOf("HashSet")}(-2);"],
            _ =>
            [
                $"{name}.Clear(); Show(Code({name}.Dequeue()));", $"{name}.Clear(); Show(Code({name}.Peek()));", $"{name} = new Queue{type}(-2);",
                $"while (true) {{ Show(Code({name}.Dequeue())); }}",
            ],
        };
        Line(Pick(failures));
    }

    private string Pick(string[] choices) => choices[_random.Next(choices.Length)];

    private void Line(string text) => _code.Append(text).Append('\n');
}
