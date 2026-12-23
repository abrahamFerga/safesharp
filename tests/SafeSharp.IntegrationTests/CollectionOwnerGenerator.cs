using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Renders the same random program in both languages, line by line, with collections of objects (ADR-0021):
/// <c>List&lt;Item&gt;</c> and <c>Stack&lt;Item&gt;</c> are <c>Vec&lt;Box&lt;Item&gt;&gt;</c> in Rust, <c>Queue&lt;Item&gt;</c>
/// is a <c>VecDeque</c>, <c>Dictionary&lt;int, Item&gt;</c> a <c>BTreeMap</c>, and there are lists of lists. Functions own them
/// or get them by <c>ref</c> or <c>in</c>. They lend elements to variables, loop over them, move objects in and out, and
/// replace, change and move whole collections, also through generic methods and in an argument of the collection's own call.
/// <para>
/// Each program has at most one mistake, chosen before it starts: a change of a collection while an element of it is lent or
/// in its own loop, a change through <c>in</c>, a lent element that is given away, or the use of something after a move. Like
/// <see cref="LentObjectGenerator"/>, a variable that Rust borrows with <c>&amp;mut</c> is changed right away, so that
/// SafeSharp infers the same kind of loan. The generator knows how many elements there are, so accepted programs do not
/// fail.
/// </para>
/// </summary>
internal sealed class CollectionOwnerGenerator(int seed)
{
    private static readonly Mistake[] Plans =
    [
        Mistake.None, Mistake.None, Mistake.None, Mistake.None, Mistake.None,
        Mistake.Loaned, Mistake.Loaned, Mistake.Loaned, Mistake.Loaned,
        Mistake.Shared, Mistake.Shared, Mistake.GivenAway, Mistake.GivenAway,
        Mistake.Moved, Mistake.Moved, Mistake.Moved,
    ];

    private readonly Random _random = new(seed);
    private readonly StringBuilder _csharp = new();
    private readonly StringBuilder _rust = new();
    private readonly List<int> _functionStarts = [];
    private readonly List<Holder> _holders = [];
    private readonly List<Lent> _lent = [];
    private readonly List<Owned> _owned = [];
    private Mistake _plan;
    private bool _isMade;
    private int _line = 1;
    private int _nextName;

    private enum Mistake
    {
        None,
        Loaned,
        Shared,
        GivenAway,
        Moved,
    }

    private enum Access
    {
        Owned,
        Exclusive,
        Shared,
    }

    private enum Kind
    {
        List,
        Stack,
        Queue,
        Map,
        Rows,
    }

    /// <summary>A variable or parameter with a collection. The keys of a map are its indices, or later <c>Used</c> ones.</summary>
    private sealed class Holder(string name, Kind kind, Access access, List<int> elements)
    {
        public string Name { get; } = name;

        public Kind Kind { get; } = kind;

        public Access Access { get; } = access;

        /// <summary>For a map its keys, for a list of lists the lengths of the inner ones, and otherwise one number for each element.</summary>
        public List<int> Elements { get; set; } = elements;

        public bool IsMoved { get; set; }

        public bool CanChange => !IsMoved && Access != Access.Shared;

        public string Shared => Access == Access.Owned ? $"&{Name}" : Name;

        public string Exclusive => Access == Access.Owned ? $"&mut {Name}" : Name;
    }

    /// <param name="isRow">Whether the variable has a list in a list of lists, and not an object.</param>
    private sealed class Lent(string name, Holder root, bool isExclusive, bool isRow)
    {
        public string Name { get; } = name;

        public Holder Root { get; } = root;

        public bool IsExclusive { get; } = isExclusive;

        public bool IsRow { get; } = isRow;

        /// <summary>For a list: its place in the outer one.</summary>
        public int Index { get; init; }
    }

    private sealed class Owned(string name)
    {
        public string Name { get; } = name;

        public bool IsMoved { get; set; }
    }

    public OwnershipProgram Generate()
    {
        _plan = Plans[_random.Next(Plans.Length)];
        _functionStarts.Add(1);
        Line(0, "using System;", "#![allow(unused, non_snake_case)]");
        Line(0, "using System.Collections.Generic;", "use std::collections::*;");
        Line(0, "sealed class Item", "struct Item { V: i32 }");
        Line(0, "{", "type Obj = Box<Item>;");
        Line(1, "public int V;", "");
        Line(1, "public Item(int v) { V = v; }", "");
        Line(0, "}", "");
        Line(0, "static class Program", "");
        Line(0, "{", "");
        Line(1, "static Item Make(int v) => new Item(v);", "fn Make(v: i32) -> Obj { Box::new(Item { V: v }) }");
        foreach (var kind in Enum.GetValues<Kind>())
        {
            var (type, rustType) = TypesOf(kind);
            string item = kind == Kind.Rows ? "new List<Item> { Make(i), Make(i + 1) }" : "Make(i * 3 + 1)";
            string rustItem = kind == Kind.Rows ? "vec![Make(i), Make(i + 1)]" : "Make(i * 3 + 1)";
            string add = kind switch { Kind.Stack => $"a.Push({item})", Kind.Queue => $"a.Enqueue({item})", Kind.Map => $"a.Add(i, {item})", _ => $"a.Add({item})" };
            string rustAdd = kind switch { Kind.Queue => $"a.push_back({rustItem})", Kind.Map => $"a.insert(i, {rustItem})", _ => $"a.push({rustItem})" };
            string loop = kind switch { Kind.Map => "foreach (var (k, x) in a) { s += k + x.V; }", Kind.Rows => "foreach (var row in a) { foreach (var x in row) { s += x.V; } }", _ => "foreach (var x in a) { s += x.V; }" };
            string rustLoop = kind switch { Kind.Map => "for (k, x) in a { s += k + x.V; }", Kind.Rows => "for row in a { for x in row { s += x.V; } }", _ => "for x in a { s += x.V; }" };
            Line(1, $"static {type} Make{kind}(int n) {{ var a = new {type}(); for (int i = 0; i < n; i++) {{ {add}; }} return a; }}", $"fn Make{kind}(n: i32) -> {rustType} {{ let mut a = {rustType.Split('<')[0]}::new(); for i in 0..n {{ {rustAdd}; }} a }}");
            Line(1, $"static int Sum{kind}(in {type} a) {{ int s = 0; {loop} return s; }}", $"fn Sum{kind}(a: &{rustType}) -> i32 {{ let mut s = 0; {rustLoop} s }}");
            Line(1, $"static int Eat{kind}({type} a) => a.Count;", $"fn Eat{kind}(a: {rustType}) -> i32 {{ a.len() as i32 }}");
        }

        Line(1, "static int Consume(Item x) => x.V;", "fn Consume(x: Obj) -> i32 { x.V }");
        Line(1, "static Item First(in List<Item> a) => a[0];", "fn First(a: &Vec<Obj>) -> &Obj { &a[0] }");
        Line(1, "static Item Last(ref List<Item> a) => a[a.Count - 1];", "fn Last(a: &mut Vec<Obj>) -> &mut Obj { let n = a.len(); &mut a[n - 1] }");
        Line(1, "static Item Shrink(ref List<Item> a, int v) { a.RemoveAt(a.Count - 1); return Make(v); }", "fn Shrink(a: &mut Vec<Obj>, v: i32) -> Obj { a.pop(); Make(v) }");
        Line(1, "static T Same<T>(T x) => x;", "fn Same<T>(x: T) -> T { x }");
        Line(1, "static void AddTo<T>(ref List<T> a, T x) { a.Add(x); }", "fn AddTo<T>(a: &mut Vec<T>, x: T) { a.push(x); }");
        Line(1, "static int CountOf<T>(in List<T> a) => a.Count;", "fn CountOf<T>(a: &Vec<T>) -> i32 { a.len() as i32 }");
        int count = _random.Next(2, 5);
        var signatures = new List<(Kind Kind, Access Access, int Length)[]>();
        for (int i = 0; i < count; i++)
        {
            var parameters = Enumerable.Range(0, _random.Next(1, 4)).Select(_ => (PickKind(), (Access)_random.Next(3), _random.Next(2, 5))).ToArray();
            signatures.Add(parameters);
            GenerateFunction(i, parameters);
        }

        GenerateMain(signatures);
        Line(0, "}", "fn main() { std::process::exit(Run()); }");
        return new OwnershipProgram(_csharp.ToString(), _rust.ToString(), [.. _functionStarts]);
    }

    private static (string CSharp, string Rust) TypesOf(Kind kind) => kind switch
    {
        Kind.List => ("List<Item>", "Vec<Obj>"),
        Kind.Stack => ("Stack<Item>", "Vec<Obj>"),
        Kind.Queue => ("Queue<Item>", "VecDeque<Obj>"),
        Kind.Map => ("Dictionary<int, Item>", "BTreeMap<i32, Obj>"),
        _ => ("List<List<Item>>", "Vec<Vec<Obj>>"),
    };

    private Kind PickKind() => _random.Next(8) switch { 0 or 1 or 2 => Kind.List, 3 => Kind.Stack, 4 => Kind.Queue, 5 => Kind.Map, _ => Kind.Rows };

    /// <summary>What the methods with <c>Make</c> in their name create.</summary>
    private static List<int> Made(Kind kind, int length) => [.. Enumerable.Range(0, length).Select(i => kind == Kind.Rows ? 2 : i)];

    private void GenerateFunction(int index, (Kind Kind, Access Access, int Length)[] parameters)
    {
        _holders.Clear();
        _lent.Clear();
        _owned.Clear();
        _functionStarts.Add(_line);
        string csharp = string.Join(", ", parameters.Select((p, i) => $"{p.Access switch { Access.Owned => "", Access.Exclusive => "ref ", _ => "in " }}{TypesOf(p.Kind).CSharp} p{i}"));
        string rust = string.Join(", ", parameters.Select((p, i) => $"{(p.Access == Access.Owned ? "mut " : "")}p{i}: {p.Access switch { Access.Owned => "", Access.Exclusive => "&mut ", _ => "&" }}{TypesOf(p.Kind).Rust}"));
        Line(1, $"static int F{index}({csharp})", $"fn F{index}({rust}) -> i32");
        Line(1, "{", "{");
        Line(2, "int s = 0;", "let mut s: i32 = 0;");
        _holders.AddRange(parameters.Select((p, i) => new Holder($"p{i}", p.Kind, p.Access, Made(p.Kind, p.Length))));
        int statements = _random.Next(6, 15);
        for (int i = 0; i < statements; i++)
        {
            GenerateStatement();
        }

        Line(2, "return s;", "return s;");
        Line(1, "}", "}");
    }

    private void GenerateMain(List<(Kind Kind, Access Access, int Length)[]> signatures)
    {
        _functionStarts.Add(_line);
        Line(1, "static int Main()", "fn Run() -> i32");
        Line(1, "{", "{");
        Line(2, "int s = 0;", "let mut s: i32 = 0;");
        for (int i = 0; i < signatures.Count; i++)
        {
            var csharp = new List<string>();
            var rust = new List<string>();
            foreach (var (kind, access, length) in signatures[i])
            {
                string made = $"Make{kind}({length})";
                if (access != Access.Owned)
                {
                    string name = NewName("t");
                    Line(2, $"var {name} = {made};", $"let mut {name} = {made};");
                    made = name;
                }

                csharp.Add(access switch { Access.Owned => made, Access.Exclusive => $"ref {made}", _ => $"in {made}" });
                rust.Add(access switch { Access.Owned => made, Access.Exclusive => $"&mut {made}", _ => $"&{made}" });
            }

            Line(2, $"s += F{i}({string.Join(", ", csharp)});", $"s += F{i}({string.Join(", ", rust)});");
        }

        // All 32 bits of the result, because a Linux exit status has only 8 (ADR-0015).
        Line(2, "Console.WriteLine(s);", "println!(\"{}\", s);");
        Line(2, "return s & 127;", "return s & 127;");
        Line(1, "}", "}");
    }

    private void GenerateStatement()
    {
        if (!_isMade && _plan is Mistake.Shared or Mistake.GivenAway or Mistake.Moved or Mistake.Loaned && _random.Next(3) == 0 && TryMistake())
        {
            _isMade = true;
            _lent.Clear();
            return;
        }

        for (int attempt = 0; attempt < 20; attempt++)
        {
            bool done = _random.Next(17) switch
            {
                0 => NewHolder(),
                1 or 2 or 3 => Lend(),
                4 or 5 => UseLent(),
                6 or 7 => Loop(),
                8 => UseWhole(),
                9 or 10 => TakeOut(),
                11 or 12 => GiveAway(),
                13 or 14 => Change(),
                15 => Direct(),
                _ => MoveHolder(),
            };
            if (done)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Has to come before a use of a collection. The variables whose loans conflict with it are not used any more, except for
    /// the one that is returned, if this is the mistake of the program.
    /// </summary>
    private Lent? Begin(Holder holder, bool isExclusive)
    {
        var conflicts = _lent.Where(l => l.Root == holder && (isExclusive || l.IsExclusive)).ToArray();
        _lent.RemoveAll(conflicts.Contains);
        return !_isMade && _plan == Mistake.Loaned && conflicts.Length > 0 && _random.Next(2) == 0 ? conflicts[_random.Next(conflicts.Length)] : null;
    }

    private bool End(Lent? victim)
    {
        if (victim is not null)
        {
            Read(victim);
            _isMade = true;
        }

        return true;
    }

    private void Read(Lent lent)
    {
        string change = lent.IsExclusive && _random.Next(2) == 0 ? "write" : "read";
        if (lent.IsRow)
        {
            _ = change == "write"
                ? Line(2, $"{lent.Name}.Add(Make(4));", $"{lent.Name}.push(Make(4));")
                : Line(2, $"s += {lent.Name}.Count;", $"s += {lent.Name}.len() as i32;");
            if (change == "write" && lent.Index < lent.Root.Elements.Count)
            {
                lent.Root.Elements[lent.Index]++;
            }
        }
        else
        {
            _ = change == "write" ? Line(2, $"{lent.Name}.V += 2;", $"{lent.Name}.V += 2;") : Line(2, $"s += {lent.Name}.V;", $"s += {lent.Name}.V;");
        }
    }

    private Holder? PickHolder(Func<Holder, bool> condition)
    {
        Holder[] fitting = [.. _holders.Where(h => !h.IsMoved && condition(h))];
        return fitting.Length == 0 ? null : fitting[_random.Next(fitting.Length)];
    }

    private bool NewHolder()
    {
        var kind = PickKind();
        string name = NewName("d");
        int length = _random.Next(2, 5);
        if (kind == Kind.List && _random.Next(3) == 0)
        {
            Line(2, $"var {name} = new List<Item> {{ Make({length}), Make(1) }};", $"let mut {name} = vec![Make({length}), Make(1)];");
            length = 2;
        }
        else
        {
            Line(2, $"var {name} = Make{kind}({length});", $"let mut {name} = Make{kind}({length});");
        }

        _holders.Add(new Holder(name, kind, Access.Owned, Made(kind, length)));
        return true;
    }

    /// <summary>The place of an object in a collection that has one, in both languages.</summary>
    private (string CSharp, string Rust) ObjectIn(Holder holder, bool isExclusive)
    {
        int index = _random.Next(holder.Elements.Count);
        string suffix = isExclusive ? "_mut" : "";
        return holder.Kind switch
        {
            Kind.List => ($"{holder.Name}[{index}]", $"{holder.Name}[{index}]"),
            Kind.Stack => ($"{holder.Name}.Peek()", $"{holder.Name}.last{suffix}().unwrap()"),
            Kind.Queue => ($"{holder.Name}.Peek()", $"{holder.Name}.front{suffix}().unwrap()"),
            Kind.Map => ($"{holder.Name}[{holder.Elements[index]}]", $"{holder.Name}.get{suffix}(&{holder.Elements[index]}).unwrap()"),
            _ => RowWithObject(holder) is var row ? ($"{holder.Name}[{row}][0]", $"{holder.Name}[{row}][0]") : default,
        };
    }

    private static bool HasObject(Holder holder) => holder.Kind == Kind.Rows ? holder.Elements.Any(e => e > 0) : holder.Elements.Count > 0;

    private int RowWithObject(Holder holder)
    {
        int[] rows = [.. Enumerable.Range(0, holder.Elements.Count).Where(i => holder.Elements[i] > 0)];
        return rows[_random.Next(rows.Length)];
    }

    /// <summary>The methods that already return a reference in Rust need no <c>&amp;</c>.</summary>
    private static string Reference(Holder holder, string place, bool isExclusive) =>
        holder.Kind is Kind.List or Kind.Rows ? $"{(isExclusive ? "&mut " : "&")}{place}" : place;

    private bool Lend()
    {
        if (PickHolder(HasObject) is not { } holder)
        {
            return false;
        }

        bool isExclusive = holder.CanChange && _random.Next(2) == 0;
        var victim = Begin(holder, isExclusive);
        string name = NewName("e");
        if (holder.Kind == Kind.Rows && _random.Next(2) == 0)
        {
            int index = _random.Next(holder.Elements.Count);
            string reference = isExclusive ? "&mut " : "&";
            Line(
                2,
                $"var {name} = {holder.Name}[{index}];{(isExclusive ? $" {name}.Add(Make(7));" : "")}",
                $"let {name} = {reference}{holder.Name}[{index}];{(isExclusive ? $" {name}.push(Make(7));" : "")}");
            holder.Elements[index] += isExclusive ? 1 : 0;
            _lent.Add(new Lent(name, holder, isExclusive, isRow: true) { Index = index });
            return End(victim);
        }

        var (csharp, rust) = ObjectIn(holder, isExclusive);
        rust = Reference(holder, rust, isExclusive);
        if (holder.Kind == Kind.List && _random.Next(3) == 0)
        {
            (csharp, rust) = isExclusive ? ($"Last(ref {holder.Name})", $"Last({holder.Exclusive})") : ($"First(in {holder.Name})", $"First({holder.Shared})");
        }

        string change = isExclusive ? $" {name}.V += {_random.Next(1, 5)};" : "";
        Line(2, $"var {name} = {csharp};{change}", $"let {name} = {rust};{change}");
        _lent.Add(new Lent(name, holder, isExclusive, isRow: false));
        return End(victim);
    }

    private bool UseLent()
    {
        if (_lent.Count == 0)
        {
            return false;
        }

        Read(_lent[_random.Next(_lent.Count)]);
        return true;
    }

    private bool Loop()
    {
        if (PickHolder(_ => true) is not { } holder)
        {
            return false;
        }

        bool isExclusive = holder.CanChange && _random.Next(2) == 0;
        var victim = Begin(holder, isExclusive);
        var (start, rustStart, end) = LoopOver(holder, isExclusive);
        string body = isExclusive ? "x.V += 1;" : "s += x.V;";
        string test = _random.Next(3) == 0 ? "if (x.V > 5) { break; } " : "";
        Line(2, $"{start} {test}{body} {end}", $"{rustStart} {test}{body} {end}");
        return End(victim);
    }

    private (string CSharp, string Rust, string End) LoopOver(Holder holder, bool isExclusive)
    {
        string iterate = isExclusive ? "iter_mut" : "iter";
        string values = isExclusive ? "values_mut" : "values";
        return holder.Kind switch
        {
            Kind.Map when _random.Next(2) == 0 => ($"foreach (var x in {holder.Name}.Values) {{", $"for x in {holder.Name}.{values}() {{", "}"),
            Kind.Map => ($"foreach (var (k, x) in {holder.Name}) {{", $"for (k, x) in {holder.Name}.{iterate}() {{", "}"),
            Kind.Rows => ($"foreach (var row in {holder.Name}) {{ foreach (var x in row) {{", $"for row in {holder.Name}.{iterate}() {{ for x in row.{iterate}() {{", "} }"),
            Kind.Stack => ($"foreach (var x in {holder.Name}) {{", $"for x in {holder.Name}.{iterate}().rev() {{", "}"),
            _ => ($"foreach (var x in {holder.Name}) {{", $"for x in {holder.Name}.{iterate}() {{", "}"),
        };
    }

    private bool UseWhole()
    {
        if (PickHolder(_ => true) is not { } holder)
        {
            return false;
        }

        var victim = Begin(holder, isExclusive: false);
        _ = _random.Next(3) switch
        {
            0 when holder.Kind is Kind.List or Kind.Rows => Line(2, $"s += CountOf(in {holder.Name});", $"s += CountOf({holder.Shared});"),
            1 => Line(2, $"s += {holder.Name}.Count;", $"s += {holder.Name}.len() as i32;"),
            _ => Line(2, $"s += Sum{holder.Kind}(in {holder.Name});", $"s += Sum{holder.Kind}({holder.Shared});"),
        };
        return End(victim);
    }

    /// <summary>Reads or changes an object without a variable for it.</summary>
    private bool Direct()
    {
        if (PickHolder(HasObject) is not { } holder)
        {
            return false;
        }

        bool isExclusive = holder.CanChange && _random.Next(2) == 0;
        var victim = Begin(holder, isExclusive);
        var (csharp, rust) = ObjectIn(holder, isExclusive);
        _ = isExclusive ? Line(2, $"{csharp}.V += 3;", $"{rust}.V += 3;") : Line(2, $"s += {csharp}.V;", $"s += {rust}.V;");
        return End(victim);
    }

    /// <summary>Moves an object out of a collection into a variable, or creates one.</summary>
    private bool TakeOut()
    {
        string name = NewName("o");
        if (_random.Next(3) == 0 || PickHolder(h => h.CanChange && h.Kind is Kind.Stack or Kind.Queue or Kind.Map && h.Elements.Count > 0 && !h.IsMoved) is not { } holder || !holder.CanChange)
        {
            string value = $"Make({_random.Next(1, 9)})";
            value = _random.Next(3) == 0 ? $"Same({value})" : value;
            Line(2, $"var {name} = {value};", $"let mut {name} = {value};");
            _owned.Add(new Owned(name));
            return true;
        }

        var victim = Begin(holder, isExclusive: true);
        if (holder.Kind == Kind.Map)
        {
            int key = _random.Next(6);
            Line(2, $"if ({holder.Name}.Remove({key}, out var {name})) {{ s += Consume({name}); }}", $"if let Some({name}) = {holder.Name}.remove(&{key}) {{ s += Consume({name}); }}");
            holder.Elements.Remove(key);
            return End(victim);
        }

        string remove = holder.Kind == Kind.Stack ? "Pop" : "Dequeue";
        string rustRemove = $"{holder.Name}.{(holder.Kind == Kind.Stack ? "pop" : "pop_front")}()";
        if (_random.Next(3) == 0)
        {
            Line(2, $"if ({holder.Name}.Try{remove}(out var {name})) {{ {name}.V++; s += {name}.V; }}", $"if let Some(mut {name}) = {rustRemove} {{ {name}.V += 1; s += {name}.V; }}");
        }
        else
        {
            Line(2, $"var {name} = {holder.Name}.{remove}();", $"let mut {name} = {rustRemove}.unwrap();");
            _owned.Add(new Owned(name));
        }

        holder.Elements.RemoveAt(0);
        return End(victim);
    }

    private bool GiveAway()
    {
        Owned[] available = [.. _owned.Where(o => !o.IsMoved)];
        if (available.Length == 0)
        {
            return false;
        }

        var owned = available[_random.Next(available.Length)];
        if (_random.Next(5) == 0 || PickHolder(h => h.CanChange) is not { } holder)
        {
            Line(2, $"s += Consume({owned.Name});", $"s += Consume({owned.Name});");
            owned.IsMoved = true;
            return true;
        }

        var victim = Begin(holder, isExclusive: true);
        MoveInto(holder, owned.Name);
        owned.IsMoved = true;
        return End(victim);
    }

    /// <param name="value">An expression that owns an object, the same in both languages.</param>
    private void MoveInto(Holder holder, string value)
    {
        string name = holder.Name;
        int count = holder.Elements.Count;
        int index = _random.Next(Math.Max(count, 1));
        switch (holder.Kind)
        {
            case Kind.Stack:
                Line(2, $"{name}.Push({value});", $"{name}.push({value});");
                holder.Elements.Add(0);
                break;
            case Kind.Queue:
                Line(2, $"{name}.Enqueue({value});", $"{name}.push_back({value});");
                holder.Elements.Add(0);
                break;
            case Kind.Map:
                int key = _random.Next(6);
                Line(2, $"{name}[{key}] = {value};", $"{name}.insert({key}, {value});");
                holder.Elements.Remove(key);
                holder.Elements.Add(key);
                break;
            case Kind.Rows when count > 0:
                Line(2, $"{name}[{index}].Add({value});", $"{name}[{index}].push({value});");
                holder.Elements[index]++;
                break;
            case Kind.Rows:
                Line(2, $"{name}.Add(new List<Item> {{ {value} }});", $"{name}.push(vec![{value}]);");
                holder.Elements.Add(1);
                break;
            default:
                _ = _random.Next(4) switch
                {
                    0 when count > 0 => Line(2, $"{name}[{index}] = {value};", $"{name}[{index}] = {value};"),
                    1 => Line(2, $"{name}.Insert({index}, {value});", $"{name}.insert({index}, {value});") && Add(),
                    2 => Line(2, $"AddTo(ref {name}, {value});", $"AddTo({holder.Exclusive}, {value});") && Add(),
                    _ => Line(2, $"{name}.Add({value});", $"{name}.push({value});") && Add(),
                };
                break;
        }

        bool Add()
        {
            holder.Elements.Add(0);
            return true;
        }
    }

    /// <summary>Changes a collection without the objects of variables.</summary>
    private bool Change()
    {
        if (PickHolder(h => h.CanChange) is not { } holder)
        {
            return false;
        }

        string name = holder.Name;
        var victim = Begin(holder, isExclusive: true);
        switch (_random.Next(6))
        {
            case 0:
                Line(2, $"{name}.Clear();", $"{name}.clear();");
                holder.Elements.Clear();
                break;
            case 1:
                int length = _random.Next(2, 5);
                Line(2, $"{name} = Make{holder.Kind}({length});", $"{(holder.Access == Access.Exclusive ? "*" : "")}{name} = Make{holder.Kind}({length});");
                holder.Elements = Made(holder.Kind, length);
                break;
            case 2 when holder.Kind is Kind.List or Kind.Rows && holder.Elements.Count > 0:
                int index = _random.Next(holder.Elements.Count);
                Line(2, $"{name}.RemoveAt({index});", $"{name}.remove({index});");
                holder.Elements.RemoveAt(index);
                break;
            case 3 when holder.Kind is Kind.List or Kind.Rows:
                Line(2, $"{name}.Reverse();", $"{name}.reverse();");
                holder.Elements.Reverse();
                break;
            case 4 when holder.Kind == Kind.List && holder.Elements.Count > 0:
                // C# loads the list first, which is a reference in .NET. Rust needs a variable for the same order.
                Line(2, $"{name}.Add(Shrink(ref {name}, 5));", $"let t = Shrink({holder.Exclusive}, 5); {name}.push(t);");
                break;
            default:
                MoveInto(holder, "Make(6)");
                break;
        }

        return End(victim);
    }

    private bool MoveHolder()
    {
        if (_random.Next(2) == 0 || PickHolder(h => h.Access == Access.Owned) is not { } holder)
        {
            return false;
        }

        var victim = Begin(holder, isExclusive: true);
        if (holder.Kind == Kind.List && PickHolder(h => h.Kind == Kind.Rows && h.CanChange) is { } rows)
        {
            var second = Begin(rows, isExclusive: true);
            Line(2, $"{rows.Name}.Add({holder.Name});", $"{rows.Name}.push({holder.Name});");
            rows.Elements.Add(holder.Elements.Count);
            holder.IsMoved = true;
            return End(second) && End(victim);
        }

        if (_random.Next(2) == 0)
        {
            string name = NewName("d");
            Line(2, $"var {name} = {holder.Name};", $"let mut {name} = {holder.Name};");
            _holders.Add(new Holder(name, holder.Kind, Access.Owned, [.. holder.Elements]));
        }
        else
        {
            Line(2, $"s += Eat{holder.Kind}({holder.Name});", $"s += Eat{holder.Kind}({holder.Name});");
        }

        holder.IsMoved = true;
        return End(victim);
    }

    private bool TryMistake() => _plan switch
    {
        Mistake.Loaned => ChangeInItsLoop(),
        Mistake.Shared => ChangeThroughIn(),
        Mistake.GivenAway => GiveLentAway(),
        _ => UseAfterMove(),
    };

    private bool ChangeInItsLoop()
    {
        if (_random.Next(2) == 0 || PickHolder(h => h.CanChange && HasObject(h)) is not { } holder)
        {
            return false; // Most of these mistakes come from Begin.
        }

        _ = Begin(holder, isExclusive: true);
        string name = holder.Name;
        bool isExclusive = _random.Next(2) == 0;
        var (start, rustStart, end) = LoopOver(holder, isExclusive);
        string body = isExclusive ? "x.V += 1;" : "s += x.V;";
        var (change, rustChange) = _random.Next(3) switch
        {
            0 when isExclusive => ($"s += {name}.Count;", $"s += {name}.len() as i32;"),
            1 => ($"{name} = Make{holder.Kind}(2);", $"{(holder.Access == Access.Exclusive ? "*" : "")}{name} = Make{holder.Kind}(2);"),
            _ => ($"{name}.Clear();", $"{name}.clear();"),
        };
        Line(2, $"{start} {body} {change} {end}", $"{rustStart} {body} {rustChange} {end}");
        return true;
    }

    private bool ChangeThroughIn()
    {
        if (PickHolder(h => h.Access == Access.Shared && HasObject(h)) is not { } holder)
        {
            return false;
        }

        var (csharp, rust) = ObjectIn(holder, isExclusive: false);
        string name = NewName("e");
        var (start, rustStart, end) = LoopOver(holder, isExclusive: false);
        return _random.Next(4) switch
        {
            0 => Line(2, $"{csharp}.V += 1;", $"{rust}.V += 1;"),
            1 => Line(2, $"var {name} = {csharp}; {name}.V += 1;", $"let {name} = {Reference(holder, rust, isExclusive: false)}; {name}.V += 1;"),
            2 => Line(2, $"{start} x.V += 1; {end}", $"{rustStart} x.V += 1; {end}"),
            _ => Line(2, $"{holder.Name}.Clear();", $"{holder.Name}.clear();"),
        };
    }

    private bool GiveLentAway()
    {
        if (_lent.Where(l => !l.IsRow).ToArray() is { Length: > 0 } variables && _random.Next(2) == 0)
        {
            string lent = variables[_random.Next(variables.Length)].Name;
            return Line(2, $"s += Consume({lent});", $"s += Consume(*{lent});");
        }

        if (PickHolder(HasObject) is not { } holder)
        {
            return false;
        }

        _ = Begin(holder, isExclusive: false);
        var (csharp, rust) = ObjectIn(holder, isExclusive: false);
        string moved = holder.Kind is Kind.List or Kind.Rows ? rust : $"*{rust}";
        var (start, rustStart, end) = LoopOver(holder, isExclusive: false);
        return _random.Next(3) switch
        {
            0 => Line(2, $"{start} s += Consume(x); {end}", $"{rustStart} s += Consume(*x); {end}"),
            1 when PickHolder(h => h.Kind == Kind.List && h.CanChange && h != holder) is { } other =>
                Begin(other, isExclusive: true) is null && Line(2, $"{other.Name}.Add({csharp});", $"{other.Name}.push({moved});"),
            _ => Line(2, $"s += Consume({csharp});", $"s += Consume({moved});"),
        };
    }

    private bool UseAfterMove()
    {
        if (_owned.Where(o => o.IsMoved).ToArray() is { Length: > 0 } objects && _random.Next(2) == 0)
        {
            string name = objects[_random.Next(objects.Length)].Name;
            return _random.Next(2) == 0 ? Line(2, $"s += {name}.V;", $"s += {name}.V;") : Line(2, $"s += Consume({name});", $"s += Consume({name});");
        }

        if (_holders.Where(h => h.IsMoved).ToArray() is { Length: > 0 } holders)
        {
            var holder = holders[_random.Next(holders.Length)];
            return _random.Next(3) switch
            {
                0 => Line(2, $"s += {holder.Name}.Count;", $"s += {holder.Name}.len() as i32;"),
                1 => Line(2, $"{holder.Name}.Clear();", $"{holder.Name}.clear();"),
                _ => Line(2, $"s += Eat{holder.Kind}({holder.Name});", $"s += Eat{holder.Kind}({holder.Name});"),
            };
        }

        return false;
    }

    private string NewName(string prefix) => $"{prefix}{_nextName++}";

    private bool Line(int indent, string csharp, string rust)
    {
        _csharp.Append(' ', indent * 4).Append(csharp).Append('\n');
        _rust.Append(' ', indent * 4).Append(rust).Append('\n');
        _line++;
        return true;
    }
}
