using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Renders the same random program in both languages, line by line, with arrays of objects (ADR-0026): <c>Item?[]</c> in
/// C# is <c>Box&lt;[Option&lt;Box&lt;Item&gt;&gt;]&gt;</c> in Rust. Arrays are owned by local variables, by parameters that
/// are passed by value, by <c>ref</c> and by <c>in</c>, and by an object with an indexer that lends. Variables borrow
/// elements, are read, changed, moved on to the next object and lent on, while the program assigns, takes and loops over
/// elements and replaces and moves arrays.
/// <para>
/// Each program has at most one mistake, chosen before it starts: a loan that is still needed, an element that an operand
/// takes out after C# has loaded the object in it, a change through shared access, an element or a borrowed object that is
/// given away, or the use of an array after a move. Like
/// <see cref="LentObjectGenerator"/>, a variable that Rust borrows with <c>&amp;mut</c> is changed right away, so that
/// SafeSharp infers the same kind of loan. The generator knows which elements have an object, and only reads one that
/// may be null after a comparison, except for a rare failure on purpose.
/// </para>
/// </summary>
internal sealed class ObjectArrayGenerator(int seed)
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

        /// <summary>
        /// An array is used in a way that conflicts with a variable that is used again afterwards, or an operand takes out an
        /// element of the array in which C# has already loaded an object to change.
        /// </summary>
        Loaned,

        /// <summary>Something is changed that the program only has shared access to.</summary>
        Shared,

        /// <summary>An element, a part of one, or a borrowed object is passed to a method that takes ownership.</summary>
        GivenAway,

        /// <summary>An array or an object is used after it was moved.</summary>
        Moved,
    }

    /// <summary>How the function has an array: as its owner, by <c>ref</c>, by <c>in</c>, or in an object.</summary>
    private enum Access
    {
        Owned,
        Exclusive,
        Shared,
        Shelf,
    }

    /// <summary>What an element has: nothing, an object, or an object with a next one.</summary>
    private enum Content
    {
        Null,
        One,
        Two,
    }

    private sealed class Holder(string name, Access access, Content[] elements)
    {
        public string Name { get; } = name;

        public Access Access { get; } = access;

        public Content[] Elements { get; set; } = elements;

        public bool IsMoved { get; set; }

        public bool CanChange => Access is Access.Owned or Access.Exclusive;

        /// <summary>The Rust argument for a parameter of type <c>&amp;Arr</c>.</summary>
        public string Shared => Access == Access.Owned ? $"&{Name}" : Name;

        /// <summary>The Rust argument for a parameter of type <c>&amp;mut Arr</c>.</summary>
        public string Exclusive => Access == Access.Owned ? $"&mut {Name}" : Name;
    }

    /// <param name="parent">The variable that this one was made from, if any.</param>
    private sealed class Lent(string name, Holder root, Lent? parent, bool isExclusive, Content content)
    {
        public string Name { get; } = name;

        public Holder Root { get; } = root;

        public Lent? Parent { get; } = parent;

        public bool IsExclusive { get; } = isExclusive;

        /// <summary>What the variable refers to now.</summary>
        public Content Content { get; set; } = content;

        /// <summary>Whether the program must not use the variable any more.</summary>
        public bool IsRetired { get; set; }

        public bool DescendsFrom(Lent other)
        {
            for (var parent = Parent; parent is not null; parent = parent.Parent)
            {
                if (parent == other)
                {
                    return true;
                }
            }

            return false;
        }

        public string RustRead => $"{Name}.as_ref().unwrap().V";

        public string RustWrite => $"{Name}.as_mut().unwrap().V";
    }

    /// <summary>A variable that owns an object or null.</summary>
    private sealed class Owned(string name, Content content)
    {
        public string Name { get; } = name;

        public Content Content { get; } = content;

        public bool IsMoved { get; set; }
    }

    public OwnershipProgram Generate()
    {
        _plan = Plans[_random.Next(Plans.Length)];
        _functionStarts.Add(1);
        Line(0, "using System;", "#![allow(unused, non_snake_case)]");
        Line(0, "", "type Opt = Option<Box<Item>>;");
        Line(0, "", "type Arr = Box<[Opt]>;");
        Line(0, "sealed class Item", "struct Item { V: i32, N: Opt }");
        Line(0, "{", "fn item(v: i32, n: Opt) -> Opt { Some(Box::new(Item { V: v, N: n })) }");
        Line(1, "public int V; public Item? N;", "");
        Line(1, "public Item(int v, Item? n) { V = v; N = n; }", "");
        Line(0, "}", "");
        Line(0, "sealed class Shelf", "struct Shelf { A: Arr }");
        Line(0, "{", "impl Shelf {");
        Line(1, "public Item?[] A;", "");
        Line(1, "public Shelf(Item?[] a) { A = a; }", "fn new(a: Arr) -> Shelf { Shelf { A: a } }");
        Line(1, "public Item? this[int i] => A[i];", "fn At(&self, i: usize) -> &Opt { &self.A[i] } fn At_mut(&mut self, i: usize) -> &mut Opt { &mut self.A[i] }");
        Line(
            1,
            "public int Total() { int s = 0; foreach (var x in A) { if (x != null) { s += x.V; } } return s; }",
            "fn Total(&self) -> i32 { let mut s = 0; for x in self.A.iter() { if let Some(m) = x { s += m.V; } } s }");
        Line(0, "}", "}");
        Line(0, "static class Program", "");
        Line(0, "{", "");
        Line(
            1,
            "static Item?[] Make(int k) { var a = new Item?[k]; for (int i = 0; i < k; i += 2) { a[i] = new Item(i * 3 + 1, new Item(i * 3 + 2, null)); } return a; }",
            "fn Make(k: i32) -> Arr { let mut a: Arr = (0..k).map(|_| None).collect(); let mut i = 0; while i < k { a[i as usize] = item(i * 3 + 1, item(i * 3 + 2, None)); i += 2; } a }");
        Line(1, "static Item? Take(ref Item? slot) { var t = slot; slot = null; return t; }", "fn Take(slot: &mut Opt) -> Opt { slot.take() }");
        Line(1, "static int Use(Item? x) { if (x == null) { return 0; } return x.V; }", "fn Use(x: Opt) -> i32 { match x { None => 0, Some(m) => m.V } }");
        Line(
            1,
            "static int Sum(in Item?[] a) { int s = 0; foreach (var x in a) { if (x != null) { s += x.V; } } return s; }",
            "fn Sum(a: &Arr) -> i32 { let mut s = 0; for x in a.iter() { if let Some(m) = x { s += m.V; } } s }");
        Line(1, "static Item? Peek(in Item?[] a, int i) => a[i];", "fn Peek(a: &Arr, i: usize) -> &Opt { &a[i] }");
        Line(1, "static Item? Front(ref Item?[] a) => a[0];", "fn Front(a: &mut Arr) -> &mut Opt { &mut a[0] }");
        int count = _random.Next(2, 5);
        var signatures = new List<(Access Access, int Length)[]>();
        for (int i = 0; i < count; i++)
        {
            var parameters = Enumerable.Range(0, _random.Next(1, 4)).Select(_ => ((Access)_random.Next(3), _random.Next(2, 6))).ToArray();
            signatures.Add(parameters);
            GenerateFunction(i, parameters);
        }

        GenerateMain(signatures);
        Line(0, "}", "fn main() { std::process::exit(Run()); }");
        return new OwnershipProgram(_csharp.ToString(), _rust.ToString(), [.. _functionStarts]);
    }

    /// <summary>What <c>Make</c> creates: an object with a next one at every even index.</summary>
    private static Content[] Made(int length) => [.. Enumerable.Range(0, length).Select(i => i % 2 == 0 ? Content.Two : Content.Null)];

    private void GenerateFunction(int index, (Access Access, int Length)[] parameters)
    {
        _holders.Clear();
        _lent.Clear();
        _owned.Clear();
        var names = parameters.Select((_, i) => $"p{i}").ToArray();
        string CSharpParameter(Access access, string name) => access switch
        {
            Access.Owned => $"Item?[] {name}",
            Access.Exclusive => $"ref Item?[] {name}",
            _ => $"in Item?[] {name}",
        };
        string RustParameter(Access access, string name) => access switch
        {
            Access.Owned => $"mut {name}: Arr",
            Access.Exclusive => $"{name}: &mut Arr",
            _ => $"{name}: &Arr",
        };

        _functionStarts.Add(_line);
        Line(
            1,
            $"static int F{index}({string.Join(", ", parameters.Select((p, i) => CSharpParameter(p.Access, names[i])))})",
            $"fn F{index}({string.Join(", ", parameters.Select((p, i) => RustParameter(p.Access, names[i])))}) -> i32");
        Line(1, "{", "{");
        Line(2, "int s = 0;", "let mut s: i32 = 0;");
        _holders.AddRange(parameters.Select((p, i) => new Holder(names[i], p.Access, Made(p.Length))));
        int statements = _random.Next(6, 15);
        for (int i = 0; i < statements; i++)
        {
            GenerateStatement();
        }

        Line(2, "return s;", "return s;");
        Line(1, "}", "}");
    }

    private void GenerateMain(List<(Access Access, int Length)[]> signatures)
    {
        _functionStarts.Add(_line);
        Line(1, "static int Main()", "fn Run() -> i32");
        Line(1, "{", "{");
        Line(2, "int s = 0;", "let mut s: i32 = 0;");
        for (int i = 0; i < signatures.Count; i++)
        {
            var csharp = new List<string>();
            var rust = new List<string>();
            foreach (var (access, length) in signatures[i])
            {
                if (access == Access.Owned)
                {
                    csharp.Add($"Make({length})");
                    rust.Add($"Make({length})");
                    continue;
                }

                string name = NewName("t");
                Line(2, $"var {name} = Make({length});", $"let mut {name} = Make({length});");
                csharp.Add(access == Access.Exclusive ? $"ref {name}" : $"in {name}");
                rust.Add(access == Access.Exclusive ? $"&mut {name}" : $"&{name}");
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
        if (!_isMade && _plan == Mistake.Moved && !_holders.Any(h => h.IsMoved) && !_owned.Any(o => o.IsMoved) && _random.Next(2) == 0)
        {
            _ = _random.Next(2) == 0 ? MoveArray() || NewArray() : TakeOut() && GiveAway();
            return;
        }

        if (!_isMade && _plan is Mistake.Loaned or Mistake.Shared or Mistake.GivenAway or Mistake.Moved && _random.Next(3) == 0 && TryMistake())
        {
            return;
        }

        for (int attempt = 0; attempt < 20; attempt++)
        {
            bool done = _random.Next(16) switch
            {
                0 => NewArray(),
                1 or 2 => Lend(),
                3 => Write(),
                4 => Read(),
                5 => MoveOn(),
                6 => Derive(),
                7 => Loop(),
                8 => UseWhole(),
                9 => Direct(),
                10 => Assign(),
                11 => TakeOut(),
                12 => GiveAway(),
                13 => ReplaceArray(),
                14 => NewShelf(),
                _ => MoveArray(),
            };
            if (done)
            {
                return;
            }
        }
    }

    private bool NewArray()
    {
        string name = NewName("d");
        if (_random.Next(3) == 0)
        {
            int k = _random.Next(1, 10);
            Line(2, $"var {name} = new Item?[] {{ new Item({k}, null), null, new Item({k + 1}, new Item({k + 2}, null)) }};", $"let mut {name}: Arr = Box::new([item({k}, None), None, item({k + 1}, item({k + 2}, None))]);");
            _holders.Add(new Holder(name, Access.Owned, [Content.One, Content.Null, Content.Two]));
            return true;
        }

        int length = _random.Next(2, 6);
        Line(2, $"var {name} = Make({length});", $"let mut {name} = Make({length});");
        _holders.Add(new Holder(name, Access.Owned, Made(length)));
        return true;
    }

    private bool NewShelf()
    {
        string name = NewName("h");
        int length = _random.Next(2, 6);
        Line(2, $"var {name} = new Shelf(Make({length}));", $"let mut {name} = Shelf::new(Make({length}));");
        _holders.Add(new Holder(name, Access.Shelf, Made(length)));
        return true;
    }

    /// <summary>A new variable with an element, through the array, a method or an indexer.</summary>
    private bool Lend()
    {
        if (PickHolder() is not { } holder)
        {
            return false;
        }

        int i = PickIndex(holder);
        var content = holder.Elements[i];
        bool isExclusive = holder.Access != Access.Shared && content != Content.Null && _random.Next(2) == 0;
        int kind = holder.Access == Access.Shelf ? 0 : _random.Next(3);
        if (kind == 2 && holder.Access == Access.Shared)
        {
            kind = 1;
        }

        if (kind == 1)
        {
            isExclusive = false; // Peek
        }
        else if (kind == 2)
        {
            i = 0; // Front
            content = holder.Elements[0];
            isExclusive = content != Content.Null;
            if (!isExclusive)
            {
                return false;
            }
        }

        var conflict = Resolve(Lents(holder), isExclusive);
        string name = NewName("x");
        string csharp = (holder.Access, kind) switch
        {
            (Access.Shelf, _) or (_, 0) => $"{holder.Name}[{i}]",
            (_, 1) => $"Peek(in {holder.Name}, {i})",
            _ => $"Front(ref {holder.Name})",
        };
        string rust = (holder.Access, kind, isExclusive) switch
        {
            (Access.Shelf, _, true) => $"{holder.Name}.At_mut({i})",
            (Access.Shelf, _, false) => $"{holder.Name}.At({i})",
            (_, 0, true) => $"&mut {holder.Name}[{i}]",
            (_, 0, false) => $"&{holder.Name}[{i}]",
            (_, 1, _) => $"Peek({holder.Shared}, {i})",
            _ => $"Front({holder.Exclusive})",
        };
        Line(2, $"var {name} = {csharp};", $"let mut {name} = {rust};");
        var lent = new Lent(name, holder, null, isExclusive, content);
        _lent.Add(lent);
        if (isExclusive)
        {
            Change(lent);
        }

        Break(conflict);
        return true;
    }

    private bool Write()
    {
        if (PickLent(exclusive: true) is not { Content: not Content.Null } lent)
        {
            return false;
        }

        Break(Resolve(Descendants(lent), isExclusive: true));
        Change(lent);
        return true;
    }

    private bool Read()
    {
        if (PickLent(exclusive: false) is not { } lent)
        {
            return false;
        }

        Break(Resolve(Descendants(lent), isExclusive: false));
        ReadThrough(lent);
        return true;
    }

    /// <summary>The variable moves on to the next object. What was made from it is not used any more.</summary>
    private bool MoveOn()
    {
        if (PickLent(exclusive: false) is not { Content: not Content.Null } lent)
        {
            return false;
        }

        foreach (var descendant in Descendants(lent))
        {
            descendant.IsRetired = true;
        }

        string rust = lent.IsExclusive ? $"&mut {lent.Name}.as_mut().unwrap().N" : $"&{lent.Name}.as_ref().unwrap().N";
        Line(2, $"{lent.Name} = {lent.Name}!.N;", $"{lent.Name} = {rust};");
        lent.Content = lent.Content == Content.Two ? Content.One : Content.Null;
        return true;
    }

    /// <summary>A new variable that borrows the object of another one.</summary>
    private bool Derive()
    {
        if (PickLent(exclusive: false) is not { } parent)
        {
            return false;
        }

        bool isExclusive = parent.IsExclusive && parent.Content != Content.Null && _random.Next(2) == 0;
        var conflict = Resolve(Descendants(parent), isExclusive);
        string name = NewName("y");
        string rust = !parent.IsExclusive ? parent.Name : isExclusive ? $"&mut *{parent.Name}" : $"&*{parent.Name}";
        Line(2, $"var {name} = {parent.Name};", $"let mut {name} = {rust};");
        var lent = new Lent(name, parent.Root, parent, isExclusive, parent.Content);
        _lent.Add(lent);
        if (isExclusive)
        {
            Change(lent);
        }

        Break(conflict);
        return true;
    }

    /// <summary>A loop over the elements, with a variable that is not used after it.</summary>
    private bool Loop()
    {
        if (PickHolder() is not { Access: not Access.Shelf } holder)
        {
            return false;
        }

        bool isExclusive = holder.CanChange && _random.Next(2) == 0;
        var conflict = Resolve(Lents(holder), isExclusive);
        string name = NewName("w");
        if (isExclusive)
        {
            int k = _random.Next(1, 10);
            Line(
                2,
                $"foreach (var {name} in {holder.Name}) {{ if ({name} != null) {{ {name}.V += {k}; }} }}",
                $"for {name} in {holder.Name}.iter_mut() {{ if let Some(m) = {name} {{ m.V += {k}; }} }}");
        }
        else
        {
            Line(
                2,
                $"foreach (var {name} in {holder.Name}) {{ if ({name} != null) {{ s += {name}.V; }} }}",
                $"for {name} in {holder.Name}.iter() {{ if let Some(m) = {name} {{ s += m.V; }} }}");
        }

        Break(conflict);
        return true;
    }

    /// <summary>Reads the whole array, or sums it with a method.</summary>
    private bool UseWhole()
    {
        if (PickHolder() is not { } holder)
        {
            return false;
        }

        var conflict = Resolve(Lents(holder), isExclusive: false);
        switch (holder.Access, _random.Next(2))
        {
            case (Access.Shelf, _):
                Line(2, $"s += {holder.Name}.Total();", $"s += {holder.Name}.Total();");
                break;
            case (_, 0):
                Line(2, $"s += {holder.Name}.Length;", $"s += {holder.Name}.len() as i32;");
                break;
            default:
                Line(2, $"s += Sum(in {holder.Name});", $"s += Sum({holder.Shared});");
                break;
        }

        Break(conflict);
        return true;
    }

    /// <summary>Uses an element in place.</summary>
    private bool Direct()
    {
        if (PickHolder() is not { } holder)
        {
            return false;
        }

        int i = PickIndex(holder);
        var content = holder.Elements[i];
        bool isExclusive = holder.Access != Access.Shared && content != Content.Null && _random.Next(2) == 0;
        var conflict = Resolve(Lents(holder), isExclusive);
        int k = _random.Next(1, 10);
        string element = holder.Access == Access.Shelf ? $"{holder.Name}[{i}]" : $"{holder.Name}[{i}]";
        string rustShared = holder.Access == Access.Shelf ? $"{holder.Name}.At({i})" : $"{holder.Name}[{i}]";
        string rustExclusive = holder.Access == Access.Shelf ? $"{holder.Name}.At_mut({i})" : $"{holder.Name}[{i}]";
        if (isExclusive)
        {
            Line(2, $"{element}!.V += {k};", $"{rustExclusive}.as_mut().unwrap().V += {k};");
        }
        else if (content == Content.Null && _random.Next(40) == 0)
        {
            // Fails on purpose, on both targets.
            Line(2, $"s += {element}!.V;", $"s += {rustShared}.as_ref().unwrap().V;");
        }
        else if (content == Content.Null || _random.Next(4) == 0)
        {
            Line(2, $"if ({element} != null) {{ s += {element}!.V; }}", $"if {rustShared}.is_some() {{ s += {rustShared}.as_ref().unwrap().V; }}");
        }
        else if (content == Content.Two && _random.Next(2) == 0)
        {
            Line(2, $"s += {element}!.N!.V;", $"s += {rustShared}.as_ref().unwrap().N.as_ref().unwrap().V;");
        }
        else
        {
            Line(2, $"s += {element}!.V;", $"s += {rustShared}.as_ref().unwrap().V;");
        }

        Break(conflict);
        return true;
    }

    /// <summary>Puts a new object, an owned one or null into an element.</summary>
    private bool Assign()
    {
        if (PickHolder() is not { CanChange: true } holder)
        {
            return false;
        }

        int i = PickIndex(holder);
        var conflict = Resolve(Lents(holder), isExclusive: true);
        int k = _random.Next(1, 10);
        if (_random.Next(4) == 0)
        {
            Line(2, $"{holder.Name}[{i}] = null;", $"{holder.Name}[{i}] = None;");
            holder.Elements[i] = Content.Null;
        }
        else if (_owned.FirstOrDefault(o => !o.IsMoved) is { } owned && _random.Next(2) == 0)
        {
            Line(2, $"{holder.Name}[{i}] = {owned.Name};", $"{holder.Name}[{i}] = {owned.Name};");
            owned.IsMoved = true;
            holder.Elements[i] = owned.Content;
        }
        else
        {
            Line(2, $"{holder.Name}[{i}] = new Item({k}, null);", $"{holder.Name}[{i}] = item({k}, None);");
            holder.Elements[i] = Content.One;
        }

        Break(conflict);
        return true;
    }

    /// <summary>Takes an element out with a method that leaves null.</summary>
    private bool TakeOut()
    {
        if (PickHolder() is not { CanChange: true } holder)
        {
            return false;
        }

        int i = PickIndex(holder);
        var conflict = Resolve(Lents(holder), isExclusive: true);
        string name = NewName("o");
        Line(2, $"var {name} = Take(ref {holder.Name}[{i}]);", $"let mut {name} = Take(&mut {holder.Name}[{i}]);");
        _owned.Add(new Owned(name, holder.Elements[i]));
        holder.Elements[i] = Content.Null;
        Break(conflict);
        return true;
    }

    private bool GiveAway()
    {
        if (_owned.FirstOrDefault(o => !o.IsMoved) is not { } owned)
        {
            return false;
        }

        Line(2, $"s += Use({owned.Name});", $"s += Use({owned.Name});");
        owned.IsMoved = true;
        return true;
    }

    private bool ReplaceArray()
    {
        if (PickHolder(includeMoved: true) is not { CanChange: true } holder)
        {
            return false;
        }

        var conflict = Resolve(Lents(holder), isExclusive: true);
        int length = _random.Next(2, 6);
        Line(2, $"{holder.Name} = Make({length});", holder.Access == Access.Owned ? $"{holder.Name} = Make({length});" : $"*{holder.Name} = Make({length});");
        holder.Elements = Made(length);
        holder.IsMoved = false;
        Break(conflict);
        return true;
    }

    private bool MoveArray()
    {
        if (PickHolder() is not { Access: Access.Owned } holder || (_plan != Mistake.Moved && _random.Next(2) == 0))
        {
            return false;
        }

        var conflict = Resolve(Lents(holder), isExclusive: true);
        string name = NewName("d");
        Line(2, $"var {name} = {holder.Name};", $"let mut {name} = {holder.Name};");
        holder.IsMoved = true;
        _holders.Add(new Holder(name, Access.Owned, holder.Elements));
        Break(conflict);
        return true;
    }

    private bool TryMistake()
    {
        switch (_plan)
        {
            // C# loads the object in an element before it evaluates the right operand, which takes out the same element or
            // another one; two indexes can be equal (ADR-0026). The Rust line has the order of C#.
            case Mistake.Loaned when _random.Next(2) == 0 && PickHolder() is { CanChange: true } holder && holder.Elements.Any(c => c != Content.Null):
                _isMade = true; // Before Resolve, which would otherwise keep a variable as the mistake.
                Resolve(Lents(holder), isExclusive: true);
                int[] filled = [.. Enumerable.Range(0, holder.Elements.Length).Where(i => holder.Elements[i] != Content.Null)];
                int target = filled[_random.Next(filled.Length)];
                int taken = _random.Next(2) == 0 ? target : PickIndex(holder);
                string loaded = NewName("l");
                Line(
                    2,
                    $"{holder.Name}[{target}]!.V += Use(Take(ref {holder.Name}[{taken}]));",
                    $"let {loaded} = {holder.Name}[{target}].as_mut().unwrap(); {loaded}.V += Use(Take(&mut {holder.Name}[{taken}]));");
                holder.Elements[taken] = Content.Null;
                return true;

            case Mistake.Moved when _holders.FirstOrDefault(h => h.IsMoved) is { } holder:
                Line(2, $"s += {holder.Name}.Length;", $"s += {holder.Name}.len() as i32;");
                break;

            case Mistake.Moved when _owned.FirstOrDefault(o => o.IsMoved) is { } owned:
                Line(2, $"s += Use({owned.Name});", $"s += Use({owned.Name});");
                break;

            case Mistake.GivenAway when _random.Next(2) == 0 && PickLent(exclusive: false) is { } lent:
                foreach (var descendant in Descendants(lent))
                {
                    descendant.IsRetired = true;
                }

                Line(2, $"s += Use({lent.Name});", $"s += Use(*{lent.Name});");
                lent.IsRetired = true;
                break;

            case Mistake.GivenAway when PickHolder() is { Access: not Access.Shelf } holder:
                Break(Resolve(Lents(holder), isExclusive: true));
                int i = PickIndex(holder);
                switch (_random.Next(3))
                {
                    case 0 when holder.Elements.Length > 1 && holder.CanChange:
                        Line(2, $"{holder.Name}[{(i + 1) % holder.Elements.Length}] = {holder.Name}[{i}];", $"{holder.Name}[{(i + 1) % holder.Elements.Length}] = {holder.Name}[{i}];");
                        break;
                    case 1 when holder.Elements[i] != Content.Null:
                        string part = holder.CanChange ? $"{holder.Name}[{i}].as_mut().unwrap().N" : $"{holder.Name}[{i}].as_ref().unwrap().N";
                        Line(2, $"s += Use({holder.Name}[{i}]!.N);", $"s += Use({part});");
                        break;
                    default:
                        Line(2, $"s += Use({holder.Name}[{i}]);", $"s += Use({holder.Name}[{i}]);");
                        break;
                }

                break;

            case Mistake.Shared when PickHolder() is { Access: not Access.Shelf } holder && holder.Elements.Contains(Content.Two):
                Break(Resolve(Lents(holder), isExclusive: false));
                int index = Array.IndexOf(holder.Elements, Content.Two);
                switch (holder.Access == Access.Shared ? _random.Next(3) : 0)
                {
                    case 0:
                        Line(2, $"Peek(in {holder.Name}, {index})!.V = 1;", $"Peek({holder.Shared}, {index}).as_mut().unwrap().V = 1;");
                        break;
                    case 1:
                        Line(2, $"{holder.Name}[{index}]!.V = 1;", $"{holder.Name}[{index}].as_mut().unwrap().V = 1;");
                        break;
                    default:
                        Line(
                            2,
                            $"foreach (var w in {holder.Name}) {{ if (w != null) {{ w.V = 1; }} }}",
                            $"for w in {holder.Name}.iter_mut() {{ if let Some(m) = w {{ m.V = 1; }} }}");
                        break;
                }

                break;

            default:
                return false;
        }

        _isMade = true;
        return true;
    }

    /// <summary>
    /// Decides what happens to the variables whose loans conflict with an access: they are not used any more, except for
    /// one, if this is the planned mistake. That one is returned, to be used right after the access.
    /// </summary>
    private Lent? Resolve(IEnumerable<Lent> candidates, bool isExclusive)
    {
        var conflicting = candidates.Where(l => isExclusive || l.IsExclusive).ToList();
        Lent? kept = null;
        if (conflicting.Count > 0 && _plan == Mistake.Loaned && !_isMade)
        {
            kept = conflicting[_random.Next(conflicting.Count)];
            _isMade = true;
        }

        foreach (var lent in conflicting.Where(l => l != kept))
        {
            lent.IsRetired = true;
        }

        return kept;
    }

    /// <summary>Uses the variable whose loan the last statement broke, which makes that statement a mistake.</summary>
    private void Break(Lent? lent)
    {
        if (lent is null)
        {
            return;
        }

        foreach (var descendant in Descendants(lent))
        {
            descendant.IsRetired = true;
        }

        if (lent.IsExclusive)
        {
            Change(lent);
        }
        else
        {
            ReadThrough(lent);
        }

        lent.IsRetired = true;
    }

    private void ReadThrough(Lent lent)
    {
        if (lent.Content == Content.Null)
        {
            Line(2, $"if ({lent.Name} != null) {{ s += {lent.Name}.V; }}", $"if let Some(m) = {lent.Name}.as_ref() {{ s += m.V; }}");
        }
        else
        {
            Line(2, $"s += {lent.Name}!.V;", $"s += {lent.RustRead};");
        }
    }

    /// <summary>Only for a variable that has an object, so that the program does not fail.</summary>
    private void Change(Lent lent)
    {
        int k = _random.Next(1, 10);
        Line(2, $"{lent.Name}!.V += {k};", $"{lent.RustWrite} += {k};");
    }

    private Holder? PickHolder(bool includeMoved = false)
    {
        var holders = _holders.Where(h => includeMoved || !h.IsMoved).ToList();
        return holders.Count == 0 ? null : holders[_random.Next(holders.Count)];
    }

    private int PickIndex(Holder holder) => _random.Next(holder.Elements.Length);

    private Lent? PickLent(bool exclusive)
    {
        var lent = _lent.Where(l => !l.IsRetired && (!exclusive || l.IsExclusive)).ToList();
        return lent.Count == 0 ? null : lent[_random.Next(lent.Count)];
    }

    private IEnumerable<Lent> Lents(Holder holder) => _lent.Where(l => !l.IsRetired && l.Root == holder).ToList();

    private IEnumerable<Lent> Descendants(Lent lent) => _lent.Where(l => !l.IsRetired && l.DescendsFrom(lent)).ToList();

    private string NewName(string prefix) => $"{prefix}{_nextName++}";

    private void Line(int indent, string csharp, string rust)
    {
        string padding = new(' ', indent * 4);
        _csharp.Append(csharp.Length == 0 ? "" : padding + csharp).Append('\n');
        _rust.Append(rust.Length == 0 ? "" : padding + rust).Append('\n');
        _line++;
    }
}
