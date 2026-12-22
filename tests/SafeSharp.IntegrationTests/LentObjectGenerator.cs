using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Renders the same random program in both languages, line by line, with objects that methods and indexers lend
/// (ADR-0017): <c>Node? First()</c> in C# is <c>First</c> and <c>First_mut</c> in Rust. Lists are owned by local
/// variables and by parameters that are passed by value, by <c>ref</c> and by <c>in</c>. Variables with lent objects are
/// read, changed, moved on along the list and lent on, while the program changes, replaces and moves the lists.
/// <para>
/// Each program has at most one mistake, chosen before it starts: a loan that is still needed, a change through shared
/// access, a lent object that is given away, or the use of a list after a move. Without the mistake, the generator only
/// uses a variable again if nothing has conflicted with its loan since. SafeSharp infers whether a loan is exclusive
/// from the uses, so a variable that the Rust program borrows with <c>_mut</c> is changed right away, and a variable that
/// Rust borrows shared is never changed.
/// </para>
/// </summary>
internal sealed class LentObjectGenerator(int seed)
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
    private readonly List<Chain> _chains = [];
    private readonly List<Lent> _lent = [];
    private Mistake _plan;
    private bool _isMade;
    private int _line = 1;
    private int _nextName;

    private enum Mistake
    {
        None,

        /// <summary>A list is used in a way that conflicts with a variable that is used again afterwards.</summary>
        Loaned,

        /// <summary>Something is changed that the program only has shared access to.</summary>
        Shared,

        /// <summary>A lent object is passed to a method that takes ownership.</summary>
        GivenAway,

        /// <summary>A list is used after it was moved.</summary>
        Moved,
    }

    /// <summary>How the function has a list: as its owner, by <c>ref</c>, or by <c>in</c>.</summary>
    private enum Access
    {
        Owned,
        Exclusive,
        Shared,
    }

    private sealed class Chain(string name, Access access)
    {
        public string Name { get; } = name;

        public Access Access { get; } = access;

        public bool IsMoved { get; set; }

        /// <summary>The Rust argument for a parameter of type <c>&amp;Chain</c>.</summary>
        public string Shared => Access == Access.Owned ? $"&{Name}" : Name;

        /// <summary>The Rust argument for a parameter of type <c>&amp;mut Chain</c>.</summary>
        public string Exclusive => Access == Access.Owned ? $"&mut {Name}" : Name;
    }

    /// <param name="Parent">The variable that this one was made from, if any.</param>
    private sealed class Lent(string name, Chain root, Lent? parent, bool isExclusive)
    {
        public string Name { get; } = name;

        public Chain Root { get; } = root;

        public Lent? Parent { get; } = parent;

        public bool IsExclusive { get; } = isExclusive;

        /// <summary>Whether the program must not use the variable any more.</summary>
        public bool IsRetired { get; set; }

        /// <summary>Whether the variable has moved on. It does so only once, so that it rarely ends at null.</summary>
        public bool HasMoved { get; set; }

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

        public string RustRead => IsExclusive ? $"{Name}.as_ref().unwrap().V" : $"{Name}.unwrap().V";

        public string RustWrite => $"{Name}.as_mut().unwrap().V";

        public string RustNext => IsExclusive ? $"{Name}.unwrap().N.as_deref_mut()" : $"{Name}.unwrap().N.as_deref()";
    }

    public OwnershipProgram Generate()
    {
        _plan = Plans[_random.Next(Plans.Length)];
        _functionStarts.Add(1);
        Line(0, "using System;", "#![allow(unused, non_snake_case)]");
        Line(0, "", "type Opt = Option<Box<Node>>;");
        GenerateClasses();
        Line(0, "static class Program", "");
        Line(0, "{", "");
        Line(1, "static Chain Make(int k) { var c = new Chain(); for (int i = 0; i < k; i++) { c.Push(i * 3 + 1); } return c; }", "fn Make(k: i32) -> Chain { let mut c = Chain::new(); for i in 0..k { c.Push(i * 3 + 1); } c }");
        Line(1, "static int Take(Node? n) { if (n == null) { return 0; } return n.V; }", "fn Take(n: Opt) -> i32 { match n { None => 0, Some(m) => m.V } }");
        Line(1, "static Node? Front(ref Chain c) => c.H;", "fn Front(c: &mut Chain) -> Option<&mut Node> { c.H.as_deref_mut() }");
        Line(1, "static Node? Peek(in Chain c) => c.H;", "fn Peek(c: &Chain) -> Option<&Node> { c.H.as_deref() }");
        int count = _random.Next(2, 5);
        var signatures = new List<Access[]>();
        for (int i = 0; i < count; i++)
        {
            var parameters = Enumerable.Range(0, _random.Next(1, 4)).Select(_ => (Access)_random.Next(3)).ToArray();
            signatures.Add(parameters);
            GenerateFunction(i, parameters);
        }

        GenerateMain(signatures);
        Line(0, "}", "fn main() { std::process::exit(Run()); }");
        return new OwnershipProgram(_csharp.ToString(), _rust.ToString(), [.. _functionStarts]);
    }

    private void GenerateClasses()
    {
        Line(0, "sealed class Node", "struct Node { V: i32, N: Opt }");
        Line(0, "{", "impl Node {");
        Line(1, "public int V; public Node? N;", "");
        Line(1, "public Node(int v, Node? n) { V = v; N = n; }", "fn new(v: i32, n: Opt) -> Node { Node { V: v, N: n } }");
        Line(
            1,
            "public Node? Find(int v) { if (V == v) { return this; } if (N == null) { return null; } return N.Find(v); }",
            "fn Find(&self, v: i32) -> Option<&Node> { if self.V == v { return Some(self); } match &self.N { None => None, Some(n) => n.Find(v) } } "
                + "fn Find_mut(&mut self, v: i32) -> Option<&mut Node> { if self.V == v { return Some(self); } match &mut self.N { None => None, Some(n) => n.Find_mut(v) } }");
        Line(
            1,
            "public Node Last() { if (N == null) { return this; } return N.Last(); }",
            "fn Last(&self) -> &Node { if self.N.is_none() { return self; } self.N.as_ref().unwrap().Last() } "
                + "fn Last_mut(&mut self) -> &mut Node { if self.N.is_none() { return self; } self.N.as_mut().unwrap().Last_mut() }");
        Line(0, "}", "}");
        Line(0, "sealed class Chain", "struct Chain { H: Opt }");
        Line(0, "{", "impl Chain {");
        Line(1, "public Node? H;", "fn new() -> Chain { Chain { H: None } }");
        Line(1, "public Node? First() => H;", "fn First(&self) -> Option<&Node> { self.H.as_deref() } fn First_mut(&mut self) -> Option<&mut Node> { self.H.as_deref_mut() }");
        Line(
            1,
            "public Node? this[int i] { get { ref Node? n = ref H; while (n != null && i > 0) { n = ref n.N; i--; } return n; } }",
            "fn At(&self, mut i: i32) -> Option<&Node> { let mut n = &self.H; while n.is_some() && i > 0 { n = &n.as_ref().unwrap().N; i -= 1; } n.as_deref() } "
                + "fn At_mut(&mut self, mut i: i32) -> Option<&mut Node> { let mut n = &mut self.H; while n.is_some() && i > 0 { n = &mut n.as_mut().unwrap().N; i -= 1; } n.as_deref_mut() }");
        Line(1, "public void Push(int v) { H = new Node(v, H); }", "fn Push(&mut self, v: i32) { self.H = Some(Box::new(Node::new(v, self.H.take()))); }");
        Line(
            1,
            "public Node? Pop() { var n = H; if (n == null) { return null; } H = n.N; n.N = null; return n; }",
            "fn Pop(&mut self) -> Opt { let n = self.H.take(); if n.is_none() { return None; } let mut m = n.unwrap(); self.H = m.N.take(); Some(m) }");
        Line(
            1,
            "public int Total() { int s = 0; var n = First(); while (n != null) { s += n.V; n = n.N; } return s; }",
            "fn Total(&self) -> i32 { let mut s = 0; let mut n = self.First(); while let Some(m) = n { s += m.V; n = m.N.as_deref(); } s }");
        Line(0, "}", "}");
    }

    private void GenerateFunction(int index, Access[] parameters)
    {
        _chains.Clear();
        _lent.Clear();
        var names = parameters.Select((_, i) => $"p{i}").ToArray();
        string CSharpParameter(Access access, string name) => access switch
        {
            Access.Owned => $"Chain {name}",
            Access.Exclusive => $"ref Chain {name}",
            _ => $"in Chain {name}",
        };
        string RustParameter(Access access, string name) => access switch
        {
            Access.Owned => $"mut {name}: Chain",
            Access.Exclusive => $"{name}: &mut Chain",
            _ => $"{name}: &Chain",
        };

        _functionStarts.Add(_line);
        Line(
            1,
            $"static int F{index}({string.Join(", ", parameters.Select((p, i) => CSharpParameter(p, names[i])))})",
            $"fn F{index}({string.Join(", ", parameters.Select((p, i) => RustParameter(p, names[i])))}) -> i32");
        Line(1, "{", "{");
        Line(2, "int s = 0;", "let mut s: i32 = 0;");
        _chains.AddRange(parameters.Select((p, i) => new Chain(names[i], p)));
        int statements = _random.Next(6, 15);
        for (int i = 0; i < statements; i++)
        {
            GenerateStatement();
        }

        Line(2, "return s;", "return s;");
        Line(1, "}", "}");
    }

    private void GenerateMain(List<Access[]> signatures)
    {
        _functionStarts.Add(_line);
        Line(1, "static int Main()", "fn Run() -> i32");
        Line(1, "{", "{");
        Line(2, "int s = 0;", "let mut s: i32 = 0;");
        for (int i = 0; i < signatures.Count; i++)
        {
            var csharp = new List<string>();
            var rust = new List<string>();
            foreach (var access in signatures[i])
            {
                int size = _random.Next(3, 7);
                if (access == Access.Owned)
                {
                    csharp.Add($"Make({size})");
                    rust.Add($"Make({size})");
                    continue;
                }

                string name = NewName("t");
                Line(2, $"var {name} = Make({size});", $"let mut {name} = Make({size});");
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
        if (!_isMade && _plan == Mistake.Moved && !_chains.Any(c => c.IsMoved) && _random.Next(2) == 0)
        {
            if (!_chains.Any(c => c is { Access: Access.Owned, IsMoved: false }))
            {
                NewChain();
            }
            else
            {
                MoveChain();
            }

            return;
        }

        if (!_isMade && _plan is Mistake.Shared or Mistake.GivenAway or Mistake.Moved && _random.Next(3) == 0 && TryMistake())
        {
            return;
        }

        for (int attempt = 0; attempt < 20; attempt++)
        {
            bool done = _random.Next(13) switch
            {
                0 => NewChain(),
                1 or 2 => Lend(),
                3 => Write(),
                4 => Read(),
                5 => MoveOn(),
                6 => Walk(),
                7 => Derive(),
                8 => UseChain(isExclusive: false),
                9 => UseChain(isExclusive: true),
                10 => Direct(),
                11 => ReplaceChain(),
                _ => MoveChain(),
            };
            if (done)
            {
                return;
            }
        }
    }

    private bool NewChain()
    {
        string name = NewName("d");
        int size = _random.Next(3, 7);
        Line(2, $"var {name} = Make({size});", $"let mut {name} = Make({size});");
        _chains.Add(new Chain(name, Access.Owned));
        return true;
    }

    /// <summary>A new variable with an object of a list.</summary>
    private bool Lend()
    {
        if (PickChain() is not { } chain)
        {
            return false;
        }

        bool isExclusive = chain.Access != Access.Shared && _random.Next(2) == 0;
        int kind = _random.Next(chain.Access == Access.Shared ? 4 : 5);
        if (kind == 3)
        {
            isExclusive = false; // Peek
        }
        else if (kind == 4)
        {
            isExclusive = true; // Front
        }

        var conflict = Resolve(Lents(chain), isExclusive);
        string name = NewName("x");
        int i = _random.Next(2);
        int value = _random.Next(1, 3) * 3 + 1;
        string csharp = kind switch
        {
            0 => $"{chain.Name}.First()",
            1 => $"{chain.Name}[{i}]",
            2 => $"{chain.Name}.H!.Find({value})",
            3 => $"Peek(in {chain.Name})",
            _ => $"Front(ref {chain.Name})",
        };
        string rust = (kind, isExclusive) switch
        {
            (0, true) => $"{chain.Name}.First_mut()",
            (0, false) => $"{chain.Name}.First()",
            (1, true) => $"{chain.Name}.At_mut({i})",
            (1, false) => $"{chain.Name}.At({i})",
            (2, true) => $"{chain.Name}.H.as_deref_mut().unwrap().Find_mut({value})",
            (2, false) => $"{chain.Name}.H.as_deref().unwrap().Find({value})",
            (3, _) => $"Peek({chain.Shared})",
            _ => $"Front({chain.Exclusive})",
        };
        Line(2, $"var {name} = {csharp};", $"let mut {name} = {rust};");
        var lent = new Lent(name, chain, null, isExclusive);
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
        if (PickLent(exclusive: true) is not { } lent)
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
        Line(2, $"s += {lent.Name}!.V;", $"s += {lent.RustRead};");
        return true;
    }

    /// <summary>The variable moves on to the next object. What was made from it is not used any more.</summary>
    private bool MoveOn()
    {
        if (PickLent(exclusive: false) is not { HasMoved: false } lent)
        {
            return false;
        }

        lent.HasMoved = true;

        foreach (var descendant in Descendants(lent))
        {
            descendant.IsRetired = true;
        }

        if (_random.Next(4) == 0)
        {
            Line(2, $"{lent.Name} = {lent.Name}!.N;", $"{lent.Name} = {lent.RustNext};");
        }
        else
        {
            Line(2, $"if ({lent.Name} != null) {{ {lent.Name} = {lent.Name}.N; }}", $"if {lent.Name}.is_some() {{ {lent.Name} = {lent.RustNext}; }}");
        }

        return true;
    }

    /// <summary>A loop over the whole list, with a variable that is not used after it.</summary>
    private bool Walk()
    {
        if (PickChain() is not { } chain)
        {
            return false;
        }

        bool isExclusive = chain.Access != Access.Shared && _random.Next(2) == 0;
        var conflict = Resolve(Lents(chain), isExclusive);
        string name = NewName("w");
        if (isExclusive)
        {
            int k = _random.Next(1, 10);
            Line(
                2,
                $"var {name} = {chain.Name}.First(); while ({name} != null) {{ {name}.V += {k}; {name} = {name}.N; }}",
                $"let mut {name} = {chain.Name}.First_mut(); while let Some(n) = {name} {{ n.V += {k}; {name} = n.N.as_deref_mut(); }}");
        }
        else
        {
            Line(
                2,
                $"var {name} = {chain.Name}.First(); while ({name} != null) {{ s += {name}.V; {name} = {name}.N; }}",
                $"let mut {name} = {chain.Name}.First(); while let Some(n) = {name} {{ s += n.V; {name} = n.N.as_deref(); }}");
        }

        Break(conflict);
        return true;
    }

    /// <summary>A new variable that borrows the object of another one.</summary>
    private bool Derive()
    {
        if (PickLent(exclusive: false) is not { } parent)
        {
            return false;
        }

        bool isExclusive = parent.IsExclusive && _random.Next(2) == 0;
        var conflict = Resolve(Descendants(parent), isExclusive);
        string name = NewName("y");
        string rust = !parent.IsExclusive ? parent.Name : isExclusive ? $"{parent.Name}.as_deref_mut()" : $"{parent.Name}.as_deref()";
        Line(2, $"var {name} = {parent.Name};", $"let mut {name} = {rust};");
        var lent = new Lent(name, parent.Root, parent, isExclusive);
        _lent.Add(lent);
        if (isExclusive)
        {
            Change(lent);
        }

        Break(conflict);
        return true;
    }

    private bool UseChain(bool isExclusive)
    {
        if (PickChain() is not { } chain || (isExclusive && chain.Access == Access.Shared))
        {
            return false;
        }

        var conflict = Resolve(Lents(chain), isExclusive);
        if (!isExclusive)
        {
            Line(2, $"s += {chain.Name}.Total();", $"s += {chain.Name}.Total();");
        }
        else if (_random.Next(4) != 0)
        {
            int k = _random.Next(1, 10);
            Line(2, $"{chain.Name}.Push({k});", $"{chain.Name}.Push({k});");
        }
        else
        {
            Line(2, $"s += Take({chain.Name}.Pop());", $"s += Take({chain.Name}.Pop());");
        }

        Break(conflict);
        return true;
    }

    /// <summary>Uses a lent object in the expression that lends it.</summary>
    private bool Direct()
    {
        if (PickChain() is not { } chain)
        {
            return false;
        }

        bool isExclusive = chain.Access != Access.Shared && _random.Next(2) == 0;
        var conflict = Resolve(Lents(chain), isExclusive);
        int k = _random.Next(1, 10);
        int i = _random.Next(3);
        switch (_random.Next(3), isExclusive)
        {
            case (0, true):
                Line(2, $"{chain.Name}.First()!.V += {k};", $"{chain.Name}.First_mut().unwrap().V += {k};");
                break;
            case (0, false):
                Line(2, $"s += {chain.Name}[{i}]!.V;", $"s += {chain.Name}.At({i}).unwrap().V;");
                break;
            case (1, true):
                Line(2, $"{chain.Name}.H!.Last().V += {k};", $"{chain.Name}.H.as_deref_mut().unwrap().Last_mut().V += {k};");
                break;
            case (1, false):
                Line(2, $"s += {chain.Name}.H!.Last().V;", $"s += {chain.Name}.H.as_deref().unwrap().Last().V;");
                break;
            case (_, true):
                Line(2, $"{chain.Name}[{i}]!.V = {k};", $"{chain.Name}.At_mut({i}).unwrap().V = {k};");
                break;
            default:
                Line(2, $"s += Peek(in {chain.Name})!.V;", $"s += Peek({chain.Shared}).unwrap().V;");
                break;
        }

        Break(conflict);
        return true;
    }

    private bool ReplaceChain()
    {
        if (PickChain(includeMoved: true) is not { Access: not Access.Shared } chain)
        {
            return false;
        }

        var conflict = Resolve(Lents(chain), isExclusive: true);
        int size = _random.Next(3, 7);
        Line(2, $"{chain.Name} = Make({size});", chain.Access == Access.Owned ? $"{chain.Name} = Make({size});" : $"*{chain.Name} = Make({size});");
        chain.IsMoved = false;
        Break(conflict);
        return true;
    }

    private bool MoveChain()
    {
        if (PickChain() is not { Access: Access.Owned } chain || (_plan != Mistake.Moved && _random.Next(2) == 0))
        {
            return false;
        }

        var conflict = Resolve(Lents(chain), isExclusive: true);
        string name = NewName("d");
        Line(2, $"var {name} = {chain.Name};", $"let mut {name} = {chain.Name};");
        chain.IsMoved = true;
        _chains.Add(new Chain(name, Access.Owned));
        Break(conflict);
        return true;
    }

    private bool TryMistake()
    {
        switch (_plan)
        {
            case Mistake.Moved when _chains.FirstOrDefault(c => c.IsMoved) is { } chain:
                Line(2, $"s += {chain.Name}.Total();", $"s += {chain.Name}.Total();");
                break;

            case Mistake.GivenAway when PickLent(exclusive: false) is { } lent:
                foreach (var descendant in Descendants(lent))
                {
                    descendant.IsRetired = true;
                }

                Line(2, $"s += Take({lent.Name});", $"s += Take(Some(Box::new(*{lent.Name}.unwrap())));");
                lent.IsRetired = true;
                break;

            case Mistake.Shared when PickChain() is { } chain:
                Break(Resolve(Lents(chain), isExclusive: false));
                if (chain.Access == Access.Shared && _random.Next(2) == 0)
                {
                    Line(2, $"{chain.Name}.First()!.V = 1;", $"{chain.Name}.First_mut().unwrap().V = 1;");
                }
                else
                {
                    Line(2, $"Peek(in {chain.Name})!.V = 1;", $"Peek({chain.Shared}).unwrap().V = 1;");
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
            Line(2, $"s += {lent.Name}!.V;", $"s += {lent.RustRead};");
        }

        lent.IsRetired = true;
    }

    private void Change(Lent lent)
    {
        int k = _random.Next(1, 10);
        Line(2, $"{lent.Name}!.V += {k};", $"{lent.RustWrite} += {k};");
    }

    private Chain? PickChain(bool includeMoved = false)
    {
        var chains = _chains.Where(c => includeMoved || !c.IsMoved).ToList();
        return chains.Count == 0 ? null : chains[_random.Next(chains.Count)];
    }

    private Lent? PickLent(bool exclusive)
    {
        var lent = _lent.Where(l => !l.IsRetired && (!exclusive || l.IsExclusive)).ToList();
        return lent.Count == 0 ? null : lent[_random.Next(lent.Count)];
    }

    private IEnumerable<Lent> Lents(Chain chain) => _lent.Where(l => !l.IsRetired && l.Root == chain).ToList();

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
