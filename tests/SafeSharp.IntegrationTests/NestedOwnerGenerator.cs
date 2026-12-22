using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Renders the same random program in both languages, line by line, with objects that own other objects and arrays.
/// The programs move, replace and borrow owners and their parts, borrow again through references, and call methods.
/// The generator tracks moves and loans, and breaks exactly one rule at a time, but rarely.
/// <para>
/// The programs avoid what SafeSharp rejects and Rust accepts, see ADR-0009: nothing moves a part out of an object in a
/// variable, and no expression changes an object that another part of the same expression refers to. The Rust program
/// evaluates the arguments of methods first, as SafeSharp does.
/// </para>
/// </summary>
internal sealed class NestedOwnerGenerator(int seed)
{
    /// <summary>One in this many choices breaks a rule, if there is something to break.</summary>
    private const int MistakeRate = 20;

    private const int MaxIndent = 5;

    /// <summary>By class, the type and name of every field.</summary>
    private static readonly Dictionary<string, (string Type, string Name)[]> Fields = new()
    {
        ["Leaf"] = [("int", "Value"), ("int", "Extra")],
        ["Node"] = [("Leaf", "A"), ("Leaf", "B"), ("int", "N")],
        ["Tree"] = [("Node", "L"), ("Leaf", "X"), ("int[]", "Data"), ("int", "M")],
    };

    /// <summary>
    /// Loans are the rarest reason for a rejection, because most programs have few of them, and a loan only matters if its
    /// reference is used later.
    /// </summary>
    private static readonly Broken[] Mistakes = [Broken.Moved, Broken.Moved, Broken.Shared, Broken.NotOwned, Broken.Loaned, Broken.Loaned, Broken.Loaned, Broken.Loaned];

    private static readonly string[] Owners = ["Leaf", "Node", "Tree", "int[]"];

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

    /// <summary>The variables whose object may be gone.</summary>
    private HashSet<string> _moved = [];
    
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

    private sealed record Code(string CSharp, string Rust);

    private sealed record Variable(string Name, string Type, Mode Mode);

    /// <param name="Path">Like n.A.Value. The path of a part starts with the path of the whole.</param>
    private sealed record Place(Code Code, string Path, string Type, Variable Root);

    /// <param name="Depth">The number of variables outside of the block that the loan belongs to.</param>
    /// <param name="Holder">The reference whose use keeps the loan.</param>
    private sealed record Loan(string Path, bool IsExclusive, int Depth, string? Holder = null);

    /// <param name="Class">For a method, its class and whether it changes its object.</param>
    private sealed record Function(string Name, string ReturnType, (string Type, Mode Mode)[] Parameters, bool IsLeaf, (string Type, Mode Mode)? Class = null);

    [Flags]
    private enum Broken
    {
        None = 0,
        Moved = 1,
        Loaned = 2,
        Shared = 4,
        NotOwned = 8,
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
        Line(0, "", "type Array = std::boxed::Box<[i32]>;");
        Line(0, "", "fn NewArray() -> Array { vec![0; 4].into_boxed_slice() }");
        GenerateClass("Leaf", "int v", "Value = v; Extra = v * 2;", "v: i32", "Value: v, Extra: v * 2");
        GenerateClass("Node", "Leaf a, Leaf b", "A = a; B = b; N = 7;", "a: Leaf, b: Leaf", "A: a, B: b, N: 7");
        GenerateClass("Tree", "Node l, Leaf x, int m", "L = l; X = x; Data = new int[4]; M = m;", "l: Node, x: Leaf, m: i32", "L: l, X: x, Data: NewArray(), M: m");
        Line(0, "static class Program", "");
        Line(0, "{", "");
        int count = _random.Next(3, 6);
        for (int i = 0; i < count; i++)
        {
            GenerateFunction(new Function(
                $"F{i}",
                _random.Next(2) == 0 ? "int" : Pick(Owners),
                [.. Enumerable.Range(0, _random.Next(1, 4)).Select(_ => (_random.Next(5) == 0 ? "int" : Pick(Owners), AnyMode()))],
                IsLeaf: i < 2));
        }

        GenerateMain();
        Line(0, "}", "");
        return new OwnershipProgram(_csharp.ToString(), _rust.ToString(), [.. _functionStarts]);
    }

    private void GenerateClass(string name, string parameters, string body, string rustParameters, string rustFields)
    {
        var fields = Fields[name].ToArray();
        _random.Shuffle(fields);
        Line(0, $"sealed class {name}", $"struct {name} {{ {string.Join(", ", Fields[name].Select(f => $"{f.Name}: {RustType(f.Type)}"))} }}");
        Line(0, "{", $"impl {name} {{");
        Line(1, string.Join(" ", fields.Select(f => $"public {f.Type} {f.Name};")), "");
        Line(1, $"public {name}({parameters}) {{ {body} }}", $"fn new({rustParameters}) -> {name} {{ {name} {{ {rustFields} }} }}");

        // Expressions need one method without parameters that only reads.
        string first = Fields[name].First(f => f.Type == "int").Name;
        Line(1, $"public int Get() => {first} * 3;", $"fn Get(&self) -> i32 {{ self.{first} * 3 }}");
        for (int i = 0; i < 2; i++)
        {
            GenerateFunction(new Function(
                $"{name}{i}",
                "int",
                [.. Enumerable.Range(0, _random.Next(3)).Select(_ => (_random.Next(3) == 0 ? "int" : Pick(Owners), AnyMode()))],
                IsLeaf: true,
                (name, i == 0 ? Mode.Exclusive : Mode.Shared)));
        }

        Line(0, "}", "}");
    }

    private void GenerateFunction(Function function)
    {
        Begin(function.IsLeaf);
        string self = "";
        if (function.Class is { } @class)
        {
            _scope.Add(new Variable("this", @class.Type, @class.Mode));
            self = @class.Mode == Mode.Exclusive ? "&mut self, " : "&self, ";
        }

        foreach (var (type, mode) in function.Parameters)
        {
            _scope.Add(new Variable($"p{_scope.Count}", type, mode));
        }

        var parameters = _scope.Where(v => v.Name != "this").ToArray();
        string csharp = string.Join(", ", parameters.Select(p => $"{Keyword(p.Mode)}{p.Type} {p.Name}"));
        string rust = string.Join(", ", parameters.Select(p => $"{(p.Mode == Mode.Value ? "mut " : "")}{p.Name}: {Reference(p.Mode)}{RustType(p.Type)}"));
        Line(
            1,
            $"{(function.Class is null ? "static" : "public")} {function.ReturnType} {function.Name}({csharp})",
            $"fn {function.Name}({self}{rust}) -> {RustType(function.ReturnType)}");
        Line(1, "{", "{");
        Line(2, "int h = 1;", "let mut h: i32 = 1;");
        if (function.Class is { Mode: Mode.Exclusive } changed)
        {
            // Otherwise SafeSharp infers that the method only reads.
            string field = Fields[changed.Type].First(f => f.Type == "int").Name;
            Line(2, $"{field} = {field} + 1;", $"self.{field} = self.{field} + 1;");
        }

        Statements(2, function.IsLeaf ? _random.Next(1, 4) : _random.Next(3, 8));
        End(function.ReturnType);
        _functions.Add(function);
    }

    private void GenerateMain()
    {
        Begin(isLeaf: false);
        Line(1, "static int Main()", "fn main()");
        Line(1, "{", "{");
        Line(2, "int h = 1;", "let mut h: i32 = 1;");
        foreach (string type in Owners)
        {
            DeclareOwner(2, type, NewOwner(type));
        }

        foreach (var function in _functions.ToArray())
        {
            if (_random.Next(3) == 0)
            {
                DeclareOwner(2, Pick(Owners));
            }

            Checked(() => CallStatement(2, function));
        }

        Statements(2, _random.Next(2, 6));
        foreach (var variable in _scope.Where(v => v.Mode == Mode.Value && !_moved.Contains(v.Name)).ToArray())
        {
            UseAtEnd(2, variable);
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
        _moved = [];
        _isLeaf = isLeaf;
    }

    private void End(string returnType)
    {
        UseReferences(2, 0);

        // Breaking a loan would be no mistake in Rust here, because nothing uses the references any more.
        _canMakeMistakes = false;
        var result = returnType == "int" ? new Code("h", "h")
            : Places(returnType).FirstOrDefault(p => Check(p, Access.Move) == Broken.None)?.Code ?? NewOwner(returnType);
        _canMakeMistakes = true;
        Line(2, $"return {result.CSharp};", $"return {result.Rust};");
        Line(1, "}", "}");
    }

    private void Statements(int indent, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Checked(() => Statement(indent));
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
        _moved.ExceptWith(_scope.Skip(outer).Select(v => v.Name));
        _scope.RemoveRange(outer, _scope.Count - outer);
    }

    /// <summary>
    /// Runs a statement. If it writes nothing, it must leave the moves, loans and variables as they were, except that it
    /// can retire references (ADR-0025): then exactly the loans that they held end.
    /// </summary>
    private void Checked(Action statement)
    {
        int line = _line;
        var (moved, loans, scope, retired) = (_moved.ToHashSet(), _loans.ToArray(), _scope.ToArray(), _retired.ToHashSet());
        statement();
        string[] retiredNow = [.. _retired.Except(retired)];
        var kept = loans.Where(l => l.Holder is null || !retiredNow.Contains(l.Holder));
        if (_line == line && !(_moved.SetEquals(moved) && _loans.SequenceEqual(kept) && _scope.SequenceEqual(scope)))
        {
            throw new InvalidOperationException($"A statement that was not written at line {line} changed what the generator knows.");
        }
    }

    private void Statement(int indent)
    {
        bool canNest = indent < MaxIndent;
        switch (_random.Next(18))
        {
            case 0:
                string name = NextName("v");
                var initial = Integer(0);
                Line(indent, $"int {name} = {initial.CSharp};", $"let mut {name}: i32 = {initial.Rust};");
                _scope.Add(new Variable(name, "int", Mode.Value));
                break;

            case 1 or 2:
                DeclareOwner(indent, Pick(Owners));
                break;

            case 3 or 4 or 5:
                string type = _random.Next(3) == 0 ? "int" : Pick(Owners);
                var movedBefore = _moved.ToHashSet();
                var value = type == "int" ? Integer(0) : Owner(type);
                if (PickPlace(type, Access.Write) is { } target)
                {
                    Line(indent, $"{target.Code.CSharp} = {value.CSharp};", $"{target.Code.Rust} = {value.Rust};");
                    _moved.Remove(target.Path);
                }
                else
                {
                    // Without a place for it, the value is not written, and nothing in it is moved.
                    _moved = movedBefore;
                }

                break;

            case 6 or 7 or 8 when PickFunction() is { } function:
                CallStatement(indent, function);
                break;

            case 9 or 10 or 11:
                Borrow(indent);
                break;

            case 12 when canNest:
                var condition = Condition();
                Line(indent, $"if ({condition.CSharp})", $"if {condition.Rust}");
                var before = _moved.ToHashSet();
                Block(indent, _random.Next(1, 4), _loops.Count > 0 && _random.Next(3) == 0 ? () => LeaveIteration(indent + 1) : null);
                var afterThen = _moved;
                _moved = before;
                if (_random.Next(2) == 0)
                {
                    Line(indent, "else", "else");
                    Block(indent, _random.Next(1, 3));
                }

                _moved.UnionWith(afterThen);
                break;

            case 13 when canNest:
                Block(indent, _random.Next(1, 4));
                break;

            case 14 when canNest && !_isLeaf && _loops.Count < 2:
                Loop(indent);
                break;

            case 15 or 16:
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
        Line(indent, $"{(_random.Next(2) == 0 ? "var" : type)} {name} = {value.CSharp};", $"let mut {name}: {RustType(type)} = {value.Rust};");
        _scope.Add(new Variable(name, type, Mode.Value));
    }

    /// <summary>Declares a reference, which the rest of the block can use.</summary>
    private void Borrow(int indent)
    {
        bool isExclusive = _random.Next(2) == 0;
        string type = _random.Next(3) == 0 ? "int" : Pick(Owners);
        if (PickPlace(type, isExclusive ? Access.Change : Access.Read) is not { } place)
        {
            return;
        }

        string name = NextName("r");
        var mode = isExclusive ? Mode.Exclusive : Mode.Shared;
        Line(
            indent,
            $"ref {(isExclusive ? "" : "readonly ")}{type} {name} = ref {place.Code.CSharp};",
            $"let {name}: {Reference(mode)}{RustType(type)} = {Reference(mode)}{place.Code.Rust};");
        _scope.Add(new Variable(name, type, mode));
        _loans.Add(new Loan(place.Path, isExclusive, _scope.Count, name));
    }

    private void Loop(int indent)
    {
        string counter = NextName("i");
        Line(indent, $"int {counter} = 0;", $"let mut {counter} = 0;");
        Line(indent, $"while ({counter} < {_random.Next(1, 4)})", $"while {counter} < 3");
        int outer = _scope.Count;
        Line(indent, "{", "{");
        Line(indent + 1, $"{counter} = {counter} + 1;", $"{counter} = {counter} + 1;");
        var before = _moved.ToHashSet();
        _loops.Push((outer, before, _moved.ToHashSet()));
        Block(indent + 1, _random.Next(1, 5));

        // The next iteration needs everything that was there before this one, or else the loop is a mistake.
        foreach (var variable in _scope.Where(v => _moved.Contains(v.Name) && !before.Contains(v.Name)).ToArray())
        {
            if (_random.Next(20) != 0 && Check(PlaceOf(variable), Access.Write) is Broken.None or Broken.Moved)
            {
                var again = NewOwner(variable.Type);
                Line(indent + 1, $"{variable.Name} = {again.CSharp};", $"{PlaceOf(variable).Code.Rust} = {again.Rust};");
                _moved.Remove(variable.Name);
            }
        }

        Line(indent, "}", "}");
        _moved.UnionWith(_loops.Pop().After);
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
    /// Stops using a reference, so that its loan ends, see ADR-0025. The next iteration of a loop may need the references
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
        if (variable.Type == "int[]" && Check(place, Access.Read) == Broken.None)
        {
            Line(indent, $"h = h + {place.Code.CSharp}.Length;", $"h = h + {place.Code.Rust}.len() as i32;");
        }
        else if (Parts(place).FirstOrDefault(p => p.Type == "int" && Check(p, Access.Read) == Broken.None) is { } part)
        {
            part = WithIndexes(part);
            Line(indent, $"h = h * 5 + {part.Code.CSharp};", $"h = h * 5 + {part.Code.Rust};");
        }
    }

    private Function? PickFunction()
    {
        var candidates = _functions.Where(f => f.Class is not null || (!_isLeaf && (f.IsLeaf || _loops.Count == 0))).ToArray();
        return candidates.Length == 0 ? null : candidates[_random.Next(candidates.Length)];
    }

    private void CallStatement(int indent, Function function)
    {
        int loans = _loans.Count;
        var moved = _moved.ToHashSet();
        var arguments = new List<Code>();
        foreach (var (type, mode) in function.Parameters)
        {
            var argument = mode == Mode.Value ? type == "int" ? Integer(1) : Owner(type) : Lend(type, mode);
            if (argument is null)
            {
                // The call is not written, so its arguments neither borrow nor move anything.
                _loans.RemoveRange(loans, _loans.Count - loans);
                _moved = moved;
                return;
            }

            arguments.Add(argument);
        }

        string csharp = string.Join(", ", arguments.Select(a => a.CSharp));
        string rust = string.Join(", ", arguments.Select(a => a.Rust));
        Code call;
        if (function.Class is { } @class)
        {
            if (PickPlace(@class.Type, @class.Mode == Mode.Exclusive ? Access.Change : Access.Read, isReceiver: true) is not { } receiver)
            {
                _loans.RemoveRange(loans, _loans.Count - loans);
                _moved = moved;
                return;
            }

            // C# evaluates the arguments before the call changes the object.
            string names = string.Join(", ", arguments.Select((_, i) => $"a{i}"));
            string values = string.Concat(arguments.Select((a, i) => $"let a{i} = {a.Rust}; "));
            string target = receiver.Path == "this" && _random.Next(2) == 0 ? "" : receiver.Code.CSharp + ".";
            call = new Code($"{target}{function.Name}({csharp})", $"{{ {values}{receiver.Code.Rust}.{function.Name}({names}) }}");
        }
        else
        {
            call = new Code($"{function.Name}({csharp})", $"{function.Name}({rust})");
        }

        _loans.RemoveRange(loans, _loans.Count - loans);
        if (function.ReturnType == "int")
        {
            Line(indent, $"h = h * 7 + {call.CSharp};", $"h = h * 7 + {call.Rust};");
        }
        else if (_random.Next(3) == 0
            && _scope.Where(v => v.Type == function.ReturnType && v.Mode == Mode.Value && (Check(PlaceOf(v), Access.Write) & ~Broken.Moved) == 0).FirstOrDefault() is { } target)
        {
            Line(indent, $"{target.Name} = {call.CSharp};", $"{target.Name} = {call.Rust};");
            _moved.Remove(target.Name);
        }
        else
        {
            DeclareOwner(indent, function.ReturnType, call);
        }
    }

    /// <summary>A reference argument. Its loan lasts until the call.</summary>
    private Code? Lend(string type, Mode mode)
    {
        if (PickPlace(type, mode == Mode.Exclusive ? Access.Change : Access.Read) is not { } place)
        {
            return null;
        }

        _loans.Add(new Loan(place.Path, mode == Mode.Exclusive, Depth: int.MaxValue));
        return new Code($"{Keyword(mode)}{place.Code.CSharp}", $"{Reference(mode)}{place.Code.Rust}");
    }

    private Code NewOwner(string type)
    {
        switch (type)
        {
            case "Leaf":
                var value = Integer(1);
                return new Code($"new Leaf({value.CSharp})", $"Leaf::new({value.Rust})");
            case "Node":
                var (a, b) = (NewOwner("Leaf"), NewOwner("Leaf"));
                return new Code($"new Node({a.CSharp}, {b.CSharp})", $"Node::new({a.Rust}, {b.Rust})");
            case "Tree":
                var (l, x, m) = (NewOwner("Node"), NewOwner("Leaf"), Integer(1));
                return new Code($"new Tree({l.CSharp}, {x.CSharp}, {m.CSharp})", $"Tree::new({l.Rust}, {x.Rust}, {m.Rust})");
            default:
                return new Code("new int[4]", "NewArray()");
        }
    }

    /// <summary>An expression that gives an owner away.</summary>
    private Code Owner(string type)
    {
        if (_random.Next(5) < 2 && PickPlace(type, Access.Move) is { } moved)
        {
            _moved.Add(moved.Root.Name);
            return moved.Code;
        }

        switch (type)
        {
            case "Node" when _random.Next(2) == 0:
                var a = Owner("Leaf");
                var b = Owner("Leaf");
                return new Code($"new Node({a.CSharp}, {b.CSharp})", $"Node::new({a.Rust}, {b.Rust})");
            case "Tree" when _random.Next(2) == 0:
                var l = Owner("Node");
                var x = Owner("Leaf");
                var m = Integer(1);
                return new Code($"new Tree({l.CSharp}, {x.CSharp}, {m.CSharp})", $"Tree::new({l.Rust}, {x.Rust}, {m.Rust})");
            default:
                return NewOwner(type);
        }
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
                return PickPlace("int", Access.Read) is { } place ? place.Code : new Code("h", "h");
            case 4 when PickPlace("int[]", Access.Read) is { } array:
                return new Code($"{array.Code.CSharp}.Length", $"({array.Code.Rust}.len() as i32)");
            case 5 when PickPlace(Pick(["Leaf", "Node", "Tree"]), Access.Read, isReceiver: true) is { } receiver:
                return new Code($"{receiver.Code.CSharp}.Get()", $"{receiver.Code.Rust}.Get()");
            default:
                string op = Pick(["+", "-", "*"]);
                var left = Integer(depth + 1);
                var right = Integer(depth + 1);
                return new Code($"({left.CSharp} {op} {right.CSharp})", $"({left.Rust} {op} {right.Rust})");
        }
    }

    /// <summary>A random place that can be accessed like this, or rarely one for which exactly one rule forbids it.</summary>
    private Place? PickPlace(string type, Access access, bool isReceiver = false)
    {
        var broken = _canMakeMistakes && _random.Next(MistakeRate) == 0 ? Mistakes[_random.Next(Mistakes.Length)] : Broken.None;
        var candidates = Places(type).Where(p => (isReceiver || p.Path != "this") && Check(p, access) == broken).ToArray();
        if (candidates.Length == 0 && broken != Broken.None)
        {
            candidates = [.. Places(type).Where(p => (isReceiver || p.Path != "this") && Check(p, access) == Broken.None)];
        }

        if (candidates.Length == 0)
        {
            return null;
        }

        var chosen = candidates[_random.Next(candidates.Length)];
        if (Check(chosen, access).HasFlag(Broken.Loaned))
        {
            _broken.UnionWith(_loans.Where(l => (l.IsExclusive || access != Access.Read) && Overlap(l.Path, chosen.Path) && l.Holder is not null).Select(l => l.Holder!));
        }

        return WithIndexes(chosen);
    }

    private Broken Check(Place place, Access access)
    {
        bool isWhole = place.Path == place.Root.Name;
        var result = Broken.None;
        if (_moved.Contains(place.Root.Name) && !(access == Access.Write && isWhole))
        {
            result |= Broken.Moved;
        }

        if (_loans.Exists(l => (l.IsExclusive || access != Access.Read) && Overlap(l.Path, place.Path)))
        {
            result |= Broken.Loaned;
        }

        if (access is Access.Write or Access.Change && place.Root.Mode == Mode.Shared)
        {
            // In a method, this is no mistake. SafeSharp then infers that the method changes its object. C# itself
            // protects the variable, but not the parts of its object.
            result |= place.Root.Name == "this" || isWhole ? Broken.Shared | Broken.NotOwned : Broken.Shared;
        }

        if (access == Access.Move && (place.Root.Mode != Mode.Value || !isWhole))
        {
            // Rust allows taking a part out of an object in a variable. Taking one out of the object of a method that
            // only reads is no single mistake either: SafeSharp then infers that the method changes its object, which
            // makes every call of it through a shared reference an error too, while Rust keeps the signature.
            result |= place.Root.Mode == Mode.Value || (place.Root.Name == "this" && place.Root.Mode == Mode.Shared)
                ? Broken.NotOwned | Broken.Shared
                : Broken.NotOwned;
        }

        return result;
    }

    private static bool Overlap(string a, string b) => a == b
        || a.StartsWith(b + ".", StringComparison.Ordinal)
        || b.StartsWith(a + ".", StringComparison.Ordinal);

    private IEnumerable<Place> Places(string type) => _scope.Where(v => !_retired.Contains(v.Name)).SelectMany(v => Parts(PlaceOf(v))).Where(p => p.Type == type);

    private static string RootOf(string path) => path.Split('.')[0];

    private static Place PlaceOf(Variable variable)
    {
        string rust = variable.Name == "this" ? "self" : variable.Name;
        return new Place(
            new Code(variable.Name, variable.Mode == Mode.Value ? rust : $"(*{rust})"),
            variable.Name,
            variable.Type,
            variable);
    }

    /// <summary>The place and everything in it. The index of an array element is written as $.</summary>
    private static IEnumerable<Place> Parts(Place place)
    {
        yield return place;
        if (place.Type == "int[]")
        {
            yield return new Place(new Code($"{place.Code.CSharp}[$]", $"{place.Code.Rust}[$]"), place.Path + ".[]", "int", place.Root);
        }

        if (Fields.TryGetValue(place.Type, out var fields))
        {
            foreach (var (type, name) in fields)
            {
                var field = new Place(new Code($"{place.Code.CSharp}.{name}", $"{place.Code.Rust}.{name}"), $"{place.Path}.{name}", type, place.Root);
                foreach (var part in Parts(field))
                {
                    yield return part;
                }
            }
        }
    }

    private Place WithIndexes(Place place)
    {
        if (!place.Code.CSharp.Contains('$'))
        {
            return place;
        }

        // Only variables that nothing can borrow, so that the index itself is never a mistake.
        bool isConstant = _random.Next(2) == 0;
        int index = _random.Next(4);
        var code = isConstant ? new Code($"{index}", $"{index}") : new Code($"(h + {index}) & 3", $"((h + {index}) & 3) as usize");
        return place with { Code = new Code(place.Code.CSharp.Replace("$", code.CSharp), place.Code.Rust.Replace("$", code.Rust)) };
    }

    private Mode AnyMode() => (Mode)_random.Next(3);

    private static string Keyword(Mode mode) => mode switch { Mode.Exclusive => "ref ", Mode.Shared => "in ", _ => "" };

    private static string Reference(Mode mode) => mode switch { Mode.Exclusive => "&mut ", Mode.Shared => "&", _ => "" };

    private static string RustType(string type) => type switch { "int" => "i32", "int[]" => "Array", _ => type };

    private string NextName(string prefix) => $"{prefix}{_nextName++}";

    private string Pick(string[] choices) => choices[_random.Next(choices.Length)];

    private void Line(int indent, string csharp, string rust)
    {
        _csharp.Append(' ', indent * 4).Append(csharp).Append('\n');
        _rust.Append(' ', indent * 4).Append(rust).Append('\n');
        _line++;
    }
}
