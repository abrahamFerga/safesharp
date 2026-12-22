using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Renders the same random program in both languages, line by line, with lists and trees: <c>Node?</c> in C# is
/// <c>Option&lt;Box&lt;Node&gt;&gt;</c> in Rust. The programs compare with null, move owners out of fields and put them
/// back, walk along lists with references, loop over the array in an object, and call methods. Like <see cref="NestedOwnerGenerator"/>, the generator
/// breaks exactly one rule at a time, but rarely.
/// <para>
/// rustc does not know a comparison with null, so the generator tracks which places certainly have an object. Everywhere
/// else it writes <c>!</c>, and the program can fail. The programs avoid what SafeSharp and Rust decide differently:
/// Rust borrows everything behind an <c>Option</c> to use one part of it, and forbids moving a part out of a reference,
/// which SafeSharp allows if the part is assigned again. The latter is <c>take()</c> in Rust.
/// </para>
/// </summary>
internal sealed class NullableOwnerGenerator(int seed)
{
    /// <summary>One in this many choices breaks a rule, if there is something to break.</summary>
    private const int MistakeRate = 16;

    private const int MaxIndent = 5;
    private const string Object = "Node";
    private const string Nullable = "Node?";

    private static readonly Broken[] Mistakes = [Broken.Moved, Broken.Moved, Broken.Loaned, Broken.Loaned, Broken.Loaned, Broken.Loaned, Broken.Shared, Broken.NotOwned];

    /// <summary>
    /// Whether the program can move an owner out of a reference without assigning it again. SafeSharp reports the misuse
    /// of references that it finds earlier without looking for this, so a program has only one of the two.
    /// </summary>
    private readonly bool _canLoseParts = seed % 2 == 0;

    private static readonly string[] Types = [Object, Object, Nullable, Nullable, Nullable, "int"];

    private readonly Random _random = new(seed);
    private readonly StringBuilder _csharp = new();
    private readonly StringBuilder _rust = new();
    private readonly List<int> _functionStarts = [];
    private readonly List<Function> _functions = [];
    private readonly List<Variable> _scope = [];
    private readonly List<Loan> _loans = [];

    /// <summary>The references that the program does not use any more.</summary>
    private readonly HashSet<string> _retired = [];

    /// <summary>The references whose loans a mistake broke. They are used later, which makes it a mistake in both languages.</summary>
    private readonly HashSet<string> _broken = [];

    /// <summary>The variables and fields whose object may be gone.</summary>
    private HashSet<string> _moved = [];

    /// <summary>The places of type <c>Node?</c> that certainly have an object.</summary>
    private HashSet<string> _known = [];

    /// <summary>Whether the current statement has moved something out of a field, or the value of such a move.</summary>
    private bool _hasMovedPart;

    /// <summary>The variables with a value that was moved out of a field. SafeSharp learns something if it is null, Rust does not.</summary>
    private readonly HashSet<string> _holders = [];

    /// <summary>The places behind references that were not assigned again, which is a mistake.</summary>
    private readonly HashSet<string> _lost = [];

    /// <summary>The number of variables outside of the loop, and what is moved when it starts and after it.</summary>
    private readonly Stack<(int Scope, HashSet<string> Before, HashSet<string> After)> _loops = [];
    private int _line = 1;
    private int _nextName;

    /// <summary>Whether the current function must not contain loops or calls of functions.</summary>
    private bool _isLeaf;
    private bool _canMakeMistakes = true;

    private enum Mode
    {
        Value,
        Exclusive,
        Shared,
    }

    /// <param name="IsObject">Whether the value is certainly not null.</param>
    /// <param name="HasType">Whether C# infers the type of the variable from the expression.</param>
    private sealed record Code(string CSharp, string Rust, bool IsObject = false, bool HasType = false);

    private sealed record Variable(string Name, string Type, Mode Mode);

    /// <param name="Path">Like n.L!.V, where the exclamation mark is the step from an owner that can be null to its object.</param>
    private sealed record Place(Variable Root, string Path, string Type)
    {
        public bool IsWhole => Path == Root.Name;
    }

    /// <param name="Depth">The number of variables outside of the block that the loan belongs to.</param>
    /// <param name="IsOutdated">
    /// Whether the reference in the path has moved on. The loan is then one of the object before. Rust knows that, but
    /// for SafeSharp the same path is still the same place.
    /// </param>
    /// <param name="Holder">The reference whose use keeps the loan.</param>
    private sealed record Loan(string Path, bool IsExclusive, int Depth, string? Holder = null, bool IsOutdated = false);

    private sealed record Function(string Name, string ReturnType, (string Type, Mode Mode)[] Parameters, bool IsLeaf);

    [Flags]
    private enum Broken
    {
        None = 0,
        Moved = 1,
        Loaned = 2,
        Shared = 4,

        /// <summary>Moves an owner that cannot be null out of a reference.</summary>
        NotOwned = 8,

        /// <summary>SafeSharp and Rust have different rules, so the place must not be used like this at all.</summary>
        Different = 16,
    }

    private enum Access
    {
        Read,

        /// <summary>An assignment, also of a variable that has nothing to lose.</summary>
        Write,

        /// <summary>An exclusive loan.</summary>
        Change,
        Move,
    }

    public OwnershipProgram Generate()
    {
        Line(0, "using System;", "#![allow(unused, non_snake_case)]");
        Line(0, "", "type Own = Box<Node>;");
        Line(0, "", "type Opt = Option<Box<Node>>;");
        GenerateClass();
        Line(0, "static class Program", "");
        Line(0, "{", "");
        int count = _random.Next(3, 6);
        for (int i = 0; i < count; i++)
        {
            GenerateFunction(new Function(
                $"F{i}",
                Pick(Types),
                [.. Enumerable.Range(0, _random.Next(1, 4)).Select(_ => (Pick(Types), (Mode)_random.Next(3)))],
                IsLeaf: i < 2));
        }

        GenerateMain();
        Line(0, "}", "");
        return new OwnershipProgram(_csharp.ToString(), _rust.ToString(), [.. _functionStarts]);
    }

    private void GenerateClass()
    {
        Line(0, "sealed class Node", "struct Node { V: i32, W: i32, L: Opt, R: Opt, A: Vec<i32> }");
        Line(0, "{", "impl Node {");
        Line(1, "public int V; public int W; public Node? L; public Node? R; public int[] A;", "");
        Line(1, "public Node(int v, Node? l, Node? r) { V = v; W = v * 2; L = l; R = r; A = new int[(v & 3) + 1]; A[0] = v; }", "fn new(v: i32, l: Opt, r: Opt) -> Own { let mut a = vec![0; ((v & 3) + 1) as usize]; a[0] = v; Box::new(Node { V: v, W: v.wrapping_mul(2), L: l, R: r, A: a }) }");
        Line(1, "public int Get() => V * 3 + W;", "fn Get(&self) -> i32 { self.V * 3 + self.W }");
        Line(1, "public int Sum()", "fn Sum(&self) -> i32");
        Line(1, "{", "{");
        Line(2, "int s = V * 3 + W;", "let mut s = self.V * 3 + self.W;");
        Line(2, "foreach (int a in A) { s = s * 3 + a; }", "for a in self.A.iter() { s = s * 3 + *a; }");
        Line(2, "if (L != null) { s = s * 3 + L.Sum(); }", "if self.L.is_some() { s = s * 3 + self.L.as_ref().unwrap().Sum(); }");
        Line(2, "if (R is not null) { s = s * 5 + R.Sum(); }", "if self.R.is_some() { s = s * 5 + self.R.as_ref().unwrap().Sum(); }");
        Line(2, "return s;", "return s;");
        Line(1, "}", "}");
        Line(1, "public void Add(int v) { W = W + v; }", "fn Add(&mut self, v: i32) { self.W = self.W + v; }");
        Line(1, "public void Push(int v) { L = new Node(v, L, null); }", "fn Push(&mut self, v: i32) { self.L = Some(Node::new(v, self.L.take(), None)); }");
        Line(1, "public void Swap(int v) { V = v; var x = L; L = R; R = x; }", "fn Swap(&mut self, v: i32) { self.V = v; let x = self.L.take(); self.L = self.R.take(); self.R = x; }");
        Line(1, "public void Pop(int v) { var x = R; if (x == null) { return; } R = x.L; W = x.V + v; }", "fn Pop(&mut self, v: i32) { let x = self.R.take(); if x.is_none() { return; } let y = x.unwrap(); self.R = y.L; self.W = y.V + v; }");
        Line(0, "}", "}");
    }

    private void GenerateFunction(Function function)
    {
        Begin(function.IsLeaf);
        foreach (var (type, mode) in function.Parameters)
        {
            _scope.Add(new Variable($"p{_scope.Count}", type, mode));
        }

        string csharp = string.Join(", ", _scope.Select(p => $"{Keyword(p.Mode)}{p.Type} {p.Name}"));
        string rust = string.Join(", ", _scope.Select(p => $"mut {p.Name}: {Reference(p.Mode)}{RustType(p.Type)}"));
        Line(1, $"static {function.ReturnType} {function.Name}({csharp})", $"fn {function.Name}({rust}) -> {RustType(function.ReturnType)}");
        Line(1, "{", "{");
        Line(2, "int h = 1;", "let mut h: i32 = 1;");
        Statements(2, function.IsLeaf ? _random.Next(1, 5) : _random.Next(3, 8));
        End(function.ReturnType);
        _functions.Add(function);
    }

    private void GenerateMain()
    {
        Begin(isLeaf: false);
        Line(1, "static int Main()", "fn main()");
        Line(1, "{", "{");
        Line(2, "int h = 1;", "let mut h: i32 = 1;");
        DeclareOwner(2, Object, NewObject(2));
        DeclareOwner(2, Nullable, NewObject(2));
        DeclareOwner(2, Nullable, NewObject(1));
        foreach (var function in _functions.ToArray())
        {
            if (_random.Next(3) == 0)
            {
                DeclareOwner(2, _random.Next(2) == 0 ? Object : Nullable);
            }

            CallStatement(2, function);
        }

        Statements(2, _random.Next(2, 6));

        // Everything that is left, so that the result depends on it.
        foreach (var variable in _scope.Where(v => v.Mode == Mode.Value && v.Type != "int").ToArray())
        {
            var place = PlaceOf(variable);
            if (Check(place, Access.Read) != Broken.None || IsIncomplete(place))
            {
                UseAtEnd(2, variable);
            }
            else if (variable.Type == Object)
            {
                Line(2, $"h = h * 5 + {variable.Name}.Sum();", $"h = h * 5 + {variable.Name}.Sum();");
            }
            else
            {
                Line(2, $"if ({variable.Name} != null) {{ h = h * 5 + {variable.Name}.Sum(); }}", $"if {variable.Name}.is_some() {{ h = h * 5 + {variable.Name}.as_ref().unwrap().Sum(); }}");
            }
        }

        UseReferences(2, 0);

        // All 32 bits of the result, because a Linux exit status has only 8 (ADR-0015).
        Line(2, "Console.WriteLine(h);", "println!(\"{}\", h);");
        Line(2, "return h & 127;", "std::process::exit(h & 127);");
        Line(1, "}", "}");
    }

    private void Begin(bool isLeaf)
    {
        _functionStarts.Add(_line);
        _scope.Clear();
        _loans.Clear();
        _holders.Clear();
        _lost.Clear();
        _moved = [];
        _known = [];
        _isLeaf = isLeaf;
    }

    private void End(string returnType)
    {
        UseReferences(2, 0);

        // Breaking a loan would be no mistake in Rust here, because nothing uses the references any more.
        _canMakeMistakes = false;
        var result = returnType == "int" ? new Code("h", "h") : Owner(returnType);
        _canMakeMistakes = true;
        Line(2, $"return {result.CSharp};", $"return {AsType(result, returnType)};");
        Line(1, "}", "}");
    }

    private void Statements(int indent, int count)
    {
        for (int i = 0; i < count; i++)
        {
            _hasMovedPart = false;
            Statement(indent);
        }
    }

    private void Block(int indent, int count, Action? last = null)
    {
        int outer = _scope.Count;
        Line(indent, "{", "{");
        Statements(indent + 1, count);
        UseReferences(indent + 1, outer);
        last?.Invoke();
        Line(indent, "}", "}");
        _loans.RemoveAll(l => l.Depth > outer);
        var ended = _scope.Skip(outer).Select(v => v.Name).ToHashSet();
        _moved.RemoveWhere(p => ended.Contains(RootOf(p)));
        _scope.RemoveRange(outer, _scope.Count - outer);
    }

    private void Statement(int indent)
    {
        bool canNest = indent < MaxIndent;
        switch (_random.Next(25))
        {
            case 0:
                string name = NextName("v");
                var initial = Integer(0);
                Line(indent, $"int {name} = {initial.CSharp};", $"let mut {name}: i32 = {initial.Rust};");
                _scope.Add(new Variable(name, "int", Mode.Value));
                break;

            case 1 or 2 or 3:
                DeclareOwner(indent, _random.Next(3) == 0 ? Object : Nullable);
                break;

            case 4 or 5 or 6:
                string type = Pick(Types);
                var value = type == "int" ? Integer(0) : Owner(type);
                if (PickPlace(type, Access.Write) is { } target)
                {
                    Assign(indent, target, value);
                }

                break;

            case 7 when !_isLeaf && PickFunction() is { } function:
                CallStatement(indent, function);
                break;

            case 8 or 9:
                Borrow(indent);
                break;

            case 10 or 11 when canNest && PickPlace(Nullable, Access.Read) is { } tested && !_holders.Contains(tested.Path):
                NullTest(indent, tested);
                break;

            case 12 when canNest:
                var condition = Condition();
                Branch(indent, $"if ({condition.CSharp})", $"if {condition.Rust}", [], []);
                break;

            case 13 when canNest:
                Block(indent, _random.Next(1, 4));
                break;

            case 14 when canNest && !_isLeaf && _loops.Count < 2:
                string counter = NextName("i");
                Line(indent, $"int {counter} = 0;", $"let mut {counter} = 0;");
                Loop(indent, $"while ({counter} < {_random.Next(1, 4)})", $"while {counter} < 3", inner =>
                {
                    Line(inner, $"{counter} = {counter} + 1;", $"{counter} = {counter} + 1;");
                    Block(inner, _random.Next(1, 5));
                });
                break;

            case 15 when canNest && _loops.Count < 2:
                Walk(indent);
                break;

            case 16 or 17:
                MoveAndPutBack(indent);
                break;

            case 18:
                string method = Pick(["Add", "Push", "Swap", "Pop"]);
                var argument = Integer(1);
                if (PickPlace(Object, Access.Change, isReceiver: true) is { } receiver)
                {
                    var code = Render(receiver, Access.Change);
                    Line(indent, $"{code.CSharp}.{method}({argument.CSharp});", $"{{ let a = {argument.Rust}; {code.Rust}.{method}(a); }}");
                    Forget(receiver.Path);
                }

                break;

            case 19 or 20 when canNest && _loops.Count < 2 && PickPlace("int[]", Access.Read) is { } array:
                Iterate(indent, array);
                break;

            case 21 when _scope.Where(v => v.Mode != Mode.Value && v.Type != "int" && !_retired.Contains(v.Name)).ToArray() is { Length: > 0 } references:
                MoveOn(indent, references[_random.Next(references.Length)]);
                break;

            case 22 or 23:
                Retire();
                break;

            default:
                var added = Integer(0);
                Line(indent, $"h = h * 3 + {added.CSharp};", $"h = h * 3 + {added.Rust};");
                break;
        }
    }

    private void DeclareOwner(int indent, string type, Code? value = null)
    {
        value ??= Owner(type);
        string name = NextName("o");
        string declared = value.HasType && !(type == Nullable && value.IsObject) && _random.Next(2) == 0 ? "var" : type;
        Line(indent, $"{declared} {name} = {value.CSharp};", $"let mut {name}: {RustType(type)} = {AsType(value, type)};");
        _scope.Add(new Variable(name, type, Mode.Value));
        SetHolder(name);
        if (type == Nullable && value.IsObject)
        {
            _known.Add(name);
        }
    }

    private void Assign(int indent, Place target, Code value)
    {
        var code = Render(target, Access.Write);
        Line(indent, $"{code.CSharp} = {value.CSharp};", $"{code.Rust} = {AsType(value, target.Type)};");
        Forget(target.Path);
        _moved.RemoveWhere(p => IsWithin(p, target.Path));
        if (target.IsWhole)
        {
            SetHolder(target.Path);
        }

        if (target.Type == Nullable && value.IsObject)
        {
            _known.Add(target.Path);
        }
    }

    /// <summary>The variable has a new value, which can come from a field that the statement moved.</summary>
    private void SetHolder(string variable)
    {
        if (_hasMovedPart)
        {
            _holders.Add(variable);
        }
        else if (_loops.Count == 0)
        {
            _holders.Remove(variable);
        }
    }

    /// <summary>Declares a reference, which the rest of the block can use.</summary>
    private Variable? Borrow(int indent, string? type = null)
    {
        var mode = _random.Next(2) == 0 ? Mode.Exclusive : Mode.Shared;
        type ??= Pick(Types);
        if (PickPlace(type, mode == Mode.Exclusive ? Access.Change : Access.Read) is not { } place)
        {
            return null;
        }

        string name = NextName("r");
        var code = Lend(place, mode);
        Line(
            indent,
            $"ref {(mode == Mode.Exclusive ? "" : "readonly ")}{type} {name} = ref {code.CSharp};",
            $"let mut {name}: {Reference(mode)}{RustType(type)} = {code.Rust};");
        var variable = new Variable(name, type, mode);
        _scope.Add(variable);
        _loans.Add(new Loan(place.Path, mode == Mode.Exclusive, _scope.Count, name));
        return variable;
    }

    /// <summary>The C# place, and the Rust expression that borrows it.</summary>
    private Code Lend(Place place, Mode mode)
    {
        var access = mode == Mode.Exclusive ? Access.Change : Access.Read;
        var code = Render(place, access);
        if (access == Access.Change)
        {
            Forget(place.Path);
        }

        return place.Path.EndsWith('!') ? code : code with { Rust = Reference(mode) + code.Rust };
    }

    private void NullTest(int indent, Place tested)
    {
        var code = Render(tested, Access.Read);
        switch (_random.Next(5))
        {
            case 0:
                Branch(indent, $"if ({code.CSharp} == null)", $"if {code.Rust}.is_none()", [], [tested.Path]);
                break;
            case 1:
                Branch(indent, $"if ({code.CSharp} is null)", $"if {code.Rust}.is_none()", [], [tested.Path]);
                break;
            case 2:
                var condition = Condition();
                Branch(indent, $"if ({code.CSharp} != null && {condition.CSharp})", $"if {code.Rust}.is_some() && {condition.Rust}", [tested.Path], []);
                break;
            default:
                Branch(indent, $"if ({code.CSharp} {Pick(["!= null", "is not null"])})", $"if {code.Rust}.is_some()", [tested.Path], []);
                break;
        }
    }

    private void Branch(int indent, string csharp, string rust, string[] knownThen, string[] knownElse)
    {
        Line(indent, csharp, rust);
        var movedBefore = _moved.ToHashSet();
        var knownBefore = _known.ToHashSet();
        _known.UnionWith(knownThen);
        Block(indent, _random.Next(1, 4), _loops.Count > 0 && _random.Next(3) == 0 ? () => LeaveIteration(indent + 1) : null);
        var movedAfterThen = _moved;
        var knownAfterThen = _known;
        _moved = movedBefore;
        _known = knownBefore;
        _known.UnionWith(knownElse);
        if (_random.Next(2) == 0 || knownElse.Length > 0)
        {
            Line(indent, "else", "else");
            Block(indent, _random.Next(1, 3));
        }

        _moved.UnionWith(movedAfterThen);
        _known.IntersectWith(knownAfterThen);
    }

    /// <summary>Goes along a list with a reference, which the rest of the block can use.</summary>
    private void Walk(int indent)
    {
        if (Borrow(indent, Nullable) is not { } reference)
        {
            return;
        }

        // The loop can also replace what comes next, so it needs another reason to end.
        string name = reference.Name;
        string counter = NextName("i");
        Line(indent, $"int {counter} = 0;", $"let mut {counter} = 0;");
        Loop(indent, $"while ({name} != null && {counter} < 6)", $"while {name}.is_some() && {counter} < 6", inner =>
        {
            Line(inner, $"{counter} = {counter} + 1;", $"{counter} = {counter} + 1;");
            _known.Add(name);
            if (_random.Next(2) == 0)
            {
                Block(inner, _random.Next(1, 3));
            }

            string field = Pick(["L", "R"]);
            var next = new Place(reference, $"{name}!.{field}", Nullable);
            if (_lost.Any(p => RootOf(p) == name))
            {
                Line(inner, "break;", "break;");
                return;
            }

            var read = Render(new Place(reference, $"{name}!.V", "int"), Access.Read);
            Line(inner, $"h = h * 3 + {read.CSharp};", $"h = h * 3 + {read.Rust};");
            var code = Lend(next, reference.Mode);
            Line(inner, $"{name} = ref {code.CSharp};", $"{name} = {code.Rust};");
            Forget(name);
        });
    }

    /// <summary>The array stays borrowed until the end of the loop, also if the reference to the object moves on.</summary>
    private void Iterate(int indent, Place array)
    {
        string name = NextName("e");
        var code = Render(array, Access.Read);
        int loan = _loans.Count;
        _loans.Add(new Loan(array.Path, IsExclusive: false, Depth: 0));
        Loop(indent, $"foreach (int {name} in {code.CSharp})", $"let a{name} = &{code.Rust}; for {name} in a{name}.iter()", inner =>
        {
            Line(inner, $"h = h * 3 + {name};", $"h = h * 3 + *{name};");
            if (array.Root.Mode != Mode.Value && _random.Next(2) == 0)
            {
                MoveOnIfPossible(inner, array.Root);
            }

            Block(inner, _random.Next(1, 5));
        });
        _loans.RemoveRange(loan, _loans.Count - loan);
    }

    private void MoveOnIfPossible(int indent, Variable reference)
    {
        string field = Pick(["L", "R"]);
        var tested = new Place(reference, reference.Type == Object ? $"{reference.Name}.{field}" : reference.Name, Nullable);
        if (Check(tested, Access.Read) != Broken.None)
        {
            return;
        }

        var code = Render(tested, Access.Read);
        Line(indent, $"if ({code.CSharp} != null)", $"if {code.Rust}.is_some()");
        Line(indent, "{", "{");
        _known.Add(tested.Path);
        MoveOn(indent + 1, reference, field);
        Line(indent, "}", "}");
        Forget(reference.Name);
    }

    /// <summary>Lets a reference refer to an object inside the one that it refers to now.</summary>
    private void MoveOn(int indent, Variable reference, string? field = null)
    {
        field ??= Pick(["L", "R"]);
        var next = new Place(reference, reference.Type == Object ? $"{reference.Name}.{field}!" : $"{reference.Name}!.{field}", reference.Type);
        if (_lost.Any(p => RootOf(p) == reference.Name)
            || !IsProven(next)
            || Check(next, reference.Mode == Mode.Exclusive ? Access.Change : Access.Read) != Broken.None)
        {
            return;
        }

        var code = Lend(next, reference.Mode);
        Line(indent, $"{reference.Name} = ref {code.CSharp};", $"{reference.Name} = {code.Rust};");
        Forget(reference.Name);
        for (int i = 0; i < _loans.Count; i++)
        {
            if (RootOf(_loans[i].Path) == reference.Name)
            {
                _loans[i] = _loans[i] with { IsOutdated = true };
            }
        }
    }

    /// <summary>
    /// Moves an owner out of a place that Rust can only take from, and assigns it in the next statement. Without the
    /// second statement, it is a mistake if the place is behind a reference.
    /// </summary>
    private void MoveAndPutBack(int indent)
    {
        if (PickPlace(Nullable, Access.Move, isPutBack: true) is not { } place)
        {
            return;
        }

        string name = NextName("o");
        var variable = new Variable(name, Nullable, Mode.Value);
        bool isLost = _canLoseParts && _canMakeMistakes && place.Root.Mode == Mode.Exclusive && _random.Next(MistakeRate / 2) == 0;
        var code = Render(place, Access.Change);
        Line(indent, $"{Pick(["var", Nullable])} {name} = {code.CSharp};", $"let mut {name}: Opt = {code.Rust}{(isLost ? "" : ".take()")};");
        _scope.Add(variable);
        _holders.Add(name);
        Forget(place.Path);
        if (isLost)
        {
            _lost.Add(place.Path);
            return;
        }

        // Nothing can use the place or what contains it before it has a value again.
        _moved.Add(place.Path);
        bool couldMakeMistakes = _canMakeMistakes;
        _canMakeMistakes = false;
        var value = Owner(Nullable);
        _canMakeMistakes = couldMakeMistakes;
        _hasMovedPart = false;
        Assign(indent, place, value);
    }

    private void Loop(int indent, string csharp, string rust, Action<int> body)
    {
        // What is known before may not be true in the second iteration.
        _known.Clear();
        Line(indent, csharp, rust);
        int outer = _scope.Count;
        Line(indent, "{", "{");
        var before = _moved.ToHashSet();
        _loops.Push((outer, before, _moved.ToHashSet()));
        body(indent + 1);

        // The next iteration needs everything that was there before this one, or else the loop is a mistake.
        foreach (string path in _moved.Where(p => !before.Any(b => IsWithin(p, b))).Order(StringComparer.Ordinal).ToArray())
        {
            var root = _scope.First(v => v.Name == RootOf(path));
            var place = new Place(root, path, path == root.Name ? root.Type : Nullable);
            if (_moved.Contains(path) && _random.Next(20) != 0 && Check(place, Access.Write) is Broken.None or Broken.Moved)
            {
                _hasMovedPart = false;
                Assign(indent + 1, place, NewObject(1));
            }
        }

        Line(indent, "}", "}");
        _moved.UnionWith(_loops.Pop().After);
        _known.Clear();
    }

    private void LeaveIteration(int indent)
    {
        var (scope, before, after) = _loops.Peek();
        UseReferences(indent, scope);
        if (_moved.IsSubsetOf(before) && _random.Next(2) == 0)
        {
            Line(indent, "continue;", "continue;");
        }
        else
        {
            Line(indent, "break;", "break;");
            after.UnionWith(_moved);
        }
    }

    /// <summary>
    /// Stops using a reference, so that its loan ends, see ADR-0017. The next iteration of a loop may need the references
    /// from outside, and other references may still refer to a part of the same object.
    /// </summary>
    private void Retire()
    {
        int outer = _loops.Count == 0 ? 0 : _loops.Peek().Scope;
        var references = _scope.Skip(outer)
            .Where(v => v.Name.StartsWith('r') && !_retired.Contains(v.Name) && !_broken.Contains(v.Name) && !_loans.Exists(l => RootOf(l.Path) == v.Name))
            .ToArray();
        if (references.Length > 0)
        {
            string name = references[_random.Next(references.Length)].Name;
            _retired.Add(name);
            _loans.RemoveAll(l => l.Holder == name);
        }
    }

    /// <summary>Uses most of the references that are declared after the first ones of the scope.</summary>
    private void UseReferences(int indent, int outer)
    {
        foreach (var reference in _scope.Skip(outer).Where(v => v.Name.StartsWith('r') && !_retired.Contains(v.Name)).Reverse().ToArray())
        {
            if (_random.Next(4) != 0 || _broken.Contains(reference.Name))
            {
                UseAtEnd(indent, reference);
            }
        }
    }

    private void UseAtEnd(int indent, Variable variable)
    {
        // If everything in it is borrowed, then the use of another reference also keeps this loan.
        var place = PlaceOf(variable);
        if (variable.Type == Nullable)
        {
            if (Check(place, Access.Read) == Broken.None)
            {
                // SafeSharp would learn something about a holder from a condition, but not from a variable.
                var tested = Render(place, Access.Read);
                string name = NextName("t");
                bool isHolder = _holders.Contains(place.Path);
                Line(
                    indent,
                    isHolder ? $"bool {name} = {tested.CSharp} == null;" : $"if ({tested.CSharp} == null) {{ h = h + 1; }}",
                    isHolder ? $"let {name} = {tested.Rust}.is_none();" : $"if {tested.Rust}.is_none() {{ h = h + 1; }}");
            }

            return;
        }

        if (Parts(place, 0).FirstOrDefault(p => p.Type == "int" && Check(p, Access.Read) == Broken.None) is { } part)
        {
            var code = Render(part, Access.Read);
            Line(indent, $"h = h * 5 + {code.CSharp};", $"h = h * 5 + {code.Rust};");
        }
    }

    private Function? PickFunction()
    {
        var candidates = _functions.Where(f => f.IsLeaf || _loops.Count == 0).ToArray();
        return candidates.Length == 0 ? null : candidates[_random.Next(candidates.Length)];
    }

    private void CallStatement(int indent, Function function)
    {
        _hasMovedPart = false;
        int loans = _loans.Count;
        var arguments = new List<Code>();
        foreach (var (type, mode) in function.Parameters)
        {
            Code? argument;
            if (mode == Mode.Value)
            {
                argument = type == "int" ? Integer(1) : Owner(type);
                argument = argument with { Rust = AsType(argument, type) };
            }
            else if (PickPlace(type, mode == Mode.Exclusive ? Access.Change : Access.Read) is { } place)
            {
                // The loan lasts until the call.
                _loans.Add(new Loan(place.Path, mode == Mode.Exclusive, Depth: int.MaxValue));
                argument = Lend(place, mode);
                argument = argument with { CSharp = Keyword(mode) + argument.CSharp };
            }
            else
            {
                // The arguments before this one are not evaluated after all. What they moved only counts as moved.
                _loans.RemoveRange(loans, _loans.Count - loans);
                return;
            }

            arguments.Add(argument);
        }

        var call = new Code(
            $"{function.Name}({string.Join(", ", arguments.Select(a => a.CSharp))})",
            $"{function.Name}({string.Join(", ", arguments.Select(a => a.Rust))})",
            HasType: true);
        _loans.RemoveRange(loans, _loans.Count - loans);

        // The result is a new value. The analysis does not know where it comes from.
        _hasMovedPart = false;
        if (function.ReturnType == "int")
        {
            Line(indent, $"h = h * 7 + {call.CSharp};", $"h = h * 7 + {call.Rust};");
        }
        else if (_random.Next(3) == 0
            && _scope.Find(v => v.Type == function.ReturnType && v.Mode == Mode.Value && (Check(PlaceOf(v), Access.Write) & ~Broken.Moved) == 0) is { } target)
        {
            Assign(indent, PlaceOf(target), call);
        }
        else
        {
            DeclareOwner(indent, function.ReturnType, call);
        }
    }

    private static string AsType(Code value, string type) =>
        type == Nullable && value.IsObject ? $"Some({value.Rust})" : value.Rust;

    private Code NewObject(int depth)
    {
        var value = Integer(1);
        var (l, r) = (Child(), Child());
        return new Code($"new Node({value.CSharp}, {l.CSharp}, {r.CSharp})", $"Node::new({value.Rust}, {AsType(l, Nullable)}, {AsType(r, Nullable)})", IsObject: true, HasType: true);

        Code Child() => depth > 0 && _random.Next(3) > 0 ? NewObject(depth - 1) : new Code("null", "None");
    }

    /// <summary>An expression that gives an owner away. If it has an object, its Rust type is not an <c>Option</c>.</summary>
    private Code Owner(string type)
    {
        if (type == Nullable)
        {
            switch (_random.Next(6))
            {
                case 0:
                    return new Code("null", "None");
                case 1 or 2 when PickPlace(Nullable, Access.Move) is { } moved:
                    var code = Render(moved, Access.Move);
                    Move(moved.Path, isPart: !moved.IsWhole || _holders.Contains(moved.Path));
                    return code with { HasType = true };
            }
        }

        if (_random.Next(5) < 2 && PickPlace(Object, Access.Move) is { } owner)
        {
            var code = Render(owner, Access.Move);
            Move(owner.Path.TrimEnd('!'), isPart: false);
            return owner.IsWhole
                ? code with { IsObject = true, HasType = true }
                : new Code(code.CSharp, $"{code.Rust[..^".as_mut().unwrap()".Length]}.unwrap()", IsObject: true);
        }

        if (_random.Next(2) == 0)
        {
            return NewObject(1);
        }

        var value = Integer(1);
        var l = Owner(Nullable);
        return new Code($"new Node({value.CSharp}, {l.CSharp}, null)", $"Node::new({value.Rust}, {AsType(l, Nullable)}, None)", IsObject: true, HasType: true);
    }

    /// <param name="isPart">Whether the value is, or can be, a part of an object that has nothing there now.</param>
    private void Move(string path, bool isPart)
    {
        _moved.RemoveWhere(p => IsWithin(p, path));
        _moved.Add(path);
        Forget(path);
        _hasMovedPart |= isPart;
    }

    private Code Condition()
    {
        var bound = Integer(1);
        return new Code($"(h & 7) < {bound.CSharp}", $"(h & 7) < {bound.Rust}");
    }

    /// <summary>An expression that only reads.</summary>
    private Code Integer(int depth)
    {
        switch (_random.Next(depth > 1 ? 4 : 8))
        {
            case 0:
                string literal = $"{_random.Next(10)}";
                return new Code(literal, literal);
            case 1 or 2 or 3:
                return PickPlace("int", Access.Read) is { } place ? Render(place, Access.Read) : new Code("h", "h");
            case 4 or 5 when PickPlace(Object, Access.Read, isReceiver: true) is { } receiver:
                var code = Render(receiver, Access.Read);
                string method = Pick(["Get", "Sum"]);
                return new Code($"{code.CSharp}.{method}()", $"{code.Rust}.{method}()");
            default:
                string op = Pick(["+", "-", "*"]);
                var left = Integer(depth + 1);
                var right = Integer(depth + 1);
                return new Code($"({left.CSharp} {op} {right.CSharp})", $"({left.Rust} {op} {right.Rust})");
        }
    }

    /// <summary>A random place that can be accessed like this, or rarely one for which exactly one rule forbids it.</summary>
    /// <param name="isReceiver">Whether a member is used, for which C# allows the exclamation mark.</param>
    /// <param name="isPutBack">Whether a moved owner is assigned again.</param>
    private Place? PickPlace(string type, Access access, bool isReceiver = false, bool isPutBack = false)
    {
        // An owner that can be null and is not proven to be an object is seldom asserted to be one.
        bool canFail = _random.Next(150) == 0;
        var places = _scope
            .Where(v => !_retired.Contains(v.Name))
            .SelectMany(v => Parts(PlaceOf(v), 0))
            .Where(p => p.Type == type && (canFail || IsProven(p)))
            .Where(p => !p.Path.EndsWith('!') || isReceiver || (access != Access.Write && _known.Contains(p.Path[..^1])))
            .Where(p => isReceiver || access != Access.Change || p.Root.Mode != Mode.Shared || p.Path.TrimEnd('!') != p.Root.Name) // C# itself rejects these.
            .ToArray();
        var broken = _canMakeMistakes && _random.Next(MistakeRate) == 0 ? Mistakes[_random.Next(Mistakes.Length)] : Broken.None;
        var candidates = places.Where(p => Check(p, access, isPutBack) == broken).ToArray();
        if (candidates.Length == 0 && broken != Broken.None)
        {
            candidates = [.. places.Where(p => Check(p, access, isPutBack) == Broken.None)];
        }

        if (candidates.Length == 0)
        {
            return null;
        }

        var chosen = candidates[_random.Next(candidates.Length)];
        if (Check(chosen, access, isPutBack) == Broken.Loaned)
        {
            _broken.UnionWith(_loans.Where(l => (l.IsExclusive || access != Access.Read) && Overlap(l.Path, chosen.Path) && l.Holder is not null).Select(l => l.Holder!));
        }

        return chosen;
    }

    private bool IsProven(Place place)
    {
        for (int i = place.Path.IndexOf('!', StringComparison.Ordinal); i >= 0; i = place.Path.IndexOf('!', i + 1))
        {
            if (!_known.Contains(place.Path[..i]))
            {
                return false;
            }
        }

        return true;
    }

    private Broken Check(Place place, Access access, bool isPutBack = false)
    {
        var result = Broken.None;
        string path = place.Path;
        if (_lost.Any(p => IsWithin(p, path) || IsWithin(path, p)))
        {
            result |= Broken.Different;
        }

        bool isWhole = place.Type != "int" && access is Access.Change or Access.Move or Access.Read;
        if (_moved.Any(p => (IsWithin(path, p) && !(access == Access.Write && path == p)) || (isWhole && IsWithin(p, path))))
        {
            // A comparison with null does not need the parts, but Rust cannot compare a moved object.
            result |= Broken.Moved;
        }

        // Rust borrows everything up to the first owner that can be null.
        foreach (var loan in _loans.Where(l => l.IsExclusive || access != Access.Read))
        {
            if (Overlap(loan.Path, path))
            {
                result |= loan.IsOutdated ? Broken.Loaned | Broken.Different : Broken.Loaned;
            }
            else if (Overlap(loan.Path.Split('!')[0], path.Split('!')[0]))
            {
                result |= Broken.Loaned | Broken.Different;
            }
        }

        if (access is Access.Write or Access.Change && place.Root.Mode == Mode.Shared)
        {
            // C# itself protects the variable, but not the parts of its object.
            result |= place.IsWhole || _canLoseParts ? Broken.Shared | Broken.Different : Broken.Shared;
        }

        if (access == Access.Move)
        {
            // The place of the owner, if it is proven to have an object.
            string owner = path.TrimEnd('!');
            bool isField = place.Root.Type == Object && owner[place.Root.Name.Length..] is ".L" or ".R";
            if (isPutBack)
            {
                // Rust gets take(), which is an exclusive loan and not a move.
                result |= place.Root.Mode switch
                {
                    _ when result.HasFlag(Broken.Loaned) => Broken.Different,
                    Mode.Value when place.IsWhole => Broken.Different,
                    Mode.Shared when place.IsWhole || _canLoseParts => Broken.Different,
                    Mode.Shared => Broken.Shared,
                    _ => Broken.None,
                };
            }
            else if (place.Root.Mode == Mode.Value ? owner != place.Root.Name && !isField : !place.IsWhole || place.Type != Object || _canLoseParts)
            {
                result |= Broken.Different;
            }
            else if (place.Root.Mode != Mode.Value)
            {
                result |= Broken.NotOwned;
            }
        }

        return result;
    }

    /// <summary>Whether a part of the object is moved.</summary>
    private bool IsIncomplete(Place place) => _moved.Any(p => IsWithin(p, place.Path)) || _lost.Any(p => IsWithin(p, place.Path));

    /// <summary>The place can have another value now, or none.</summary>
    private void Forget(string path) => _known.RemoveWhere(p => IsWithin(p, path));

    private static bool IsWithin(string inner, string outer) => inner == outer
        || inner.StartsWith(outer + ".", StringComparison.Ordinal)
        || inner.StartsWith(outer + "!", StringComparison.Ordinal)
        || inner.StartsWith(outer + "[", StringComparison.Ordinal);

    private static bool Overlap(string a, string b) => IsWithin(a, b) || IsWithin(b, a);

    private static string RootOf(string path) => path.Split('.', '!')[0];

    private static Place PlaceOf(Variable variable) => new(variable, variable.Name, variable.Type);

    /// <summary>The place and everything in it, down to a certain depth.</summary>
    private static IEnumerable<Place> Parts(Place place, int depth)
    {
        yield return place;
        if (place.Type == Nullable && depth < 2)
        {
            foreach (var part in Parts(place with { Path = place.Path + "!", Type = Object }, depth + 1))
            {
                yield return part;
            }
        }
        else if (place.Type == Object)
        {
            foreach (var (type, name) in new[] { ("int", "V"), ("int", "W"), (Nullable, "L"), (Nullable, "R"), ("int[]", "A"), ("int", "A[0]") })
            {
                foreach (var part in Parts(place with { Path = $"{place.Path}.{name}", Type = type }, depth))
                {
                    yield return part;
                }
            }
        }
    }

    private Code Render(Place place, Access access)
    {
        string unwrap = access == Access.Read ? ".as_ref().unwrap()" : ".as_mut().unwrap()";
        var csharp = new StringBuilder(place.Root.Name);
        for (int i = place.Root.Name.Length; i < place.Path.Length; i++)
        {
            // Without a proof, the exclamation mark is necessary. With one, it changes nothing.
            if (place.Path[i] != '!')
            {
                csharp.Append(place.Path[i]);
            }
            else if (!_known.Contains(place.Path[..i]) || _random.Next(4) == 0)
            {
                csharp.Append('!');
            }
        }

        // As an argument of ref, an expression with the exclamation mark at the end means the same.
        string rust = place.Path.Replace("!", unwrap, StringComparison.Ordinal);
        return new Code(csharp.ToString(), place.IsWhole && place.Root.Mode != Mode.Value ? $"(*{rust})" : rust);
    }

    private static string Keyword(Mode mode) => mode switch { Mode.Exclusive => "ref ", Mode.Shared => "in ", _ => "" };

    private static string Reference(Mode mode) => mode switch { Mode.Exclusive => "&mut ", Mode.Shared => "&", _ => "" };

    private static string RustType(string type) => type switch { "int" => "i32", Nullable => "Opt", _ => "Own" };

    private string NextName(string prefix) => $"{prefix}{_nextName++}";

    private string Pick(string[] choices) => choices[_random.Next(choices.Length)];

    private void Line(int indent, string csharp, string rust)
    {
        _csharp.Append(' ', indent * 4).Append(csharp).Append('\n');
        _rust.Append(' ', indent * 4).Append(rust).Append('\n');
        _line++;
    }
}
