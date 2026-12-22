using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Renders the same random program in both languages, line by line. It loosely tracks which owners are still usable and
/// which variables are borrowed, and usually respects that, so that both valid programs and programs with a single
/// mistake are common. Loops are bounded by counters that only the loop itself changes, and conditions are never constant.
/// <para>
/// The generator decides at some point that it needs a reference no longer. Then its loan is over in both languages, see
/// ADR-0017, unless the program uses the reference by mistake.
/// </para>
/// </summary>
/// <param name="hasArrays">Whether owners own an array instead of an object. Such a program can fail at run time.</param>
internal sealed class OwnershipProgramGenerator(int seed, bool hasArrays)
{
    /// <summary>One in this many indexes may be out of range.</summary>
    private const int IndexMistakeRate = 60;

    /// <summary>One in this many choices ignores what is usable.</summary>
    private const int MistakeRate = 110;

    /// <summary>One in this many checks ignores a loan.</summary>
    private const int BorrowMistakeRate = 12;

    private readonly Random _random = new(seed);
    private readonly StringBuilder _csharp = new();
    private readonly StringBuilder _rust = new();
    private readonly List<int> _functionStarts = [];
    private readonly List<string> _owners = [];
    private readonly List<Scalar> _integers = [];
    private readonly List<Scalar> _flags = [];
    private readonly List<Reference> _references = [];
    private readonly HashSet<string> _usable = [];

    /// <summary>The references that the program should not use any more.</summary>
    private readonly HashSet<string> _retired = [];

    /// <summary>Per variable: the number of shared loans, minus 1,000 for every exclusive one.</summary>
    private readonly Dictionary<string, int> _loans = [];
    private int _lines;
    private int _nextName;
    private int _loopDepth;

    /// <summary>The number of references that are declared outside of the innermost loop, whose next iteration may need them.</summary>
    private int _outerReferences;
    private string _returnType = "int";

    /// <summary>The same expression in both languages.</summary>
    private readonly record struct Code(string CSharp, string Rust)
    {
        public static implicit operator Code(string same) => new(same, same);
    }

    /// <summary>A scalar variable or reference. Only variables can be borrowed.</summary>
    private readonly record struct Scalar(Code Text, bool IsWritable, bool IsVariable);

    /// <summary>An open reference local.</summary>
    private readonly record struct Reference(string Name, string Root, bool IsExclusive);

    /// <summary>A scalar place to borrow, without the C# keyword.</summary>
    private readonly record struct Loanable(string CSharp, string Rust, string Root, bool IsExclusive);

    public OwnershipProgram Generate()
    {
        Line(0, "using System;", "#![allow(warnings)]");
        string[] classes = ["Box", "Tiny", "Large"];
        _random.Shuffle(classes);
        foreach (string name in classes)
        {
            if (hasArrays && name == "Box")
            {
                Line(0, "", "type Owner = Box<[i32]>;");
            }
            else
            {
                Class(name);
            }
        }

        Line(0, "static class Program", "");
        Line(0, "{", "");
        Line(1, Typed("static void Drop(Box box) { }"), "fn Drop(b: Owner) { }");
        Line(1, Typed("static Box Pass(Box box) { return box; }"), "fn Pass(b: Owner) -> Owner { return b; }");
        Line(1, Typed("static Box Pick(bool first, Box a, Box b) { if (first) { return a; } return b; }"),
            "fn Pick(first: bool, a: Owner, b: Owner) -> Owner { if first { return a; } return b; }");
        if (hasArrays)
        {
            ArrayFunctions();
        }
        else
        {
            Line(1, "static int Take(Box box) { return box.Value; }", "fn Take(b: Owner) -> i32 { return b.Value; }");
            Line(1, "static Box Make(int value) { var box = new Box(); box.Value = value; box.Flag = value > 3; return box; }",
                "fn Make(value: i32) -> Owner { let mut b = Owner::default(); b.Value = value; b.Flag = value > 3; return b; }");
            Line(1, "static int Put(ref int x, Box box) { x = x * 5 + box.Value; return x; }",
                "fn Put(x: &mut i32, b: Owner) -> i32 { *x = *x * 5 + b.Value; return *x; }");
        }

        Line(1, "static int Other(int x) { var t = new Tiny(); var l = new Large(); l.Last = x; t.Last = x > 2; if (t.Last) { return l.Last; } return l.First + 1; }",
            "fn Other(x: i32) -> i32 { let mut t = Tiny::default(); let mut l = Large::default(); l.Last = x; t.Last = x > 2; if t.Last { return l.Last; } return l.First + 1; }");
        Line(1, "static int Bump(scoped ref int x) { x = x * 3 + 1; return x; }", "fn Bump(x: &mut i32) -> i32 { *x = *x * 3 + 1; return *x; }");
        Line(1, "static int Read(in int x) { return x; }", "fn Read(x: &i32) -> i32 { return *x; }");
        Line(1, "static bool Flip(ref bool x) { x = !x; return x; }", "fn Flip(x: &mut bool) -> bool { *x = !*x; return *x; }");
        Line(1, "static bool Test(scoped in bool x) { return x; }", "fn Test(x: &bool) -> bool { return *x; }");
        Line(1, "static int Mix(ref int x, in int y, int z) { x = x - y * z; return x + y; }",
            "fn Mix(x: &mut i32, y: &i32, z: i32) -> i32 { *x = *x - *y * z; return *x + *y; }");
        Function(Typed("static int First(Box p, Box q, int n)"), "fn First(mut p: Owner, mut q: Owner, mut n: i32) -> i32", "int", ["p", "q"], hasReferences: false);
        Function(Typed("static Box Second(Box p, int n)"), "fn Second(mut p: Owner, mut n: i32) -> Owner", "Box", ["p"], hasReferences: false);
        Function(
            Typed("static int Third(ref int a, scoped in int b, ref bool c, Box p, int n)"),
            "fn Third(a: &mut i32, b: &i32, c: &mut bool, mut p: Owner, mut n: i32) -> i32",
            "int",
            ["p"],
            hasReferences: true);
        _functionStarts.Add(_lines + 1);
        Line(1, "static int Main()", "fn main()");
        Line(1, "{", "{");
        Line(2, "int h = 7; int s = 3; bool f = false;", "let mut h: i32 = 7; let mut s: i32 = 3; let mut f: bool = false;");
        for (int i = 0; i < 4; i++)
        {
            Line(2, $"h = h * 31 + First(Make({i}), Make({i * 3}), {i + 1});");
            Line(2, $"h = h * 31 + Take(Second(Make({i + 2}), {i})) + Other({i + 1});");
            Line(2, $"h = Third(ref s, in h, ref f, Make({i}), {i + 2}) + h * 31 + s;", $"h = Third(&mut s, &h, &mut f, Make({i}), {i + 2}) + h * 31 + s;");
            Line(2, "if (f) { h = h + 1; }", "if f { h = h + 1; }");
        }

        // All 32 bits of the result, because a Linux exit status has only 8 (ADR-0015).
        Line(2, "Console.WriteLine(h);", "println!(\"{}\", h);");
        Line(2, "return h & 127;", "std::process::exit(h & 127);");
        Line(1, "}", "}");
        Line(0, "}", "");
        return new OwnershipProgram(_csharp.ToString(), _rust.ToString(), [.. _functionStarts]);
    }

    /// <summary>C# source for objects, or the same for arrays.</summary>
    private string Typed(string csharp) => hasArrays ? csharp.Replace("Box ", "int[] ", StringComparison.Ordinal) : csharp;

    private void ArrayFunctions()
    {
        Line(1, "static int Take(int[] a) { int t = a.Length; int i = 0; while (i < a.Length) { t = t * 3 + a[i]; i = i + 1; } return t; }",
            "fn Take(a: Owner) -> i32 { let mut t = a.len() as i32; let mut i = 0; while i < a.len() as i32 { t = t * 3 + a[i as usize]; i = i + 1; } return t; }");
        Line(1, "static int Low(int x) { if (x > 3) { return 3; } return x; }", "fn Low(x: i32) -> i32 { if x > 3 { return 3; } return x; }");
        Line(1, "static int[] Make(int value) { int n = Low(value); if (n < 1) { n = 1; } var a = new int[n]; a[0] = value; a[n - 1] = a[0] * 5 + n; return a; }",
            "fn Make(value: i32) -> Owner { let mut n = Low(value); if n < 1 { n = 1; } let mut a = vec![0; n as usize].into_boxed_slice(); a[0] = value; a[(n - 1) as usize] = a[0] * 5 + n; return a; }");
        Line(1, "static int Put(ref int x, int[] a) { x = x * 5 + a[a.Length - 1]; return x; }",
            "fn Put(x: &mut i32, a: Owner) -> i32 { *x = *x * 5 + a[a.len() - 1]; return *x; }");
        Line(1, "static int At(int i, int n) { if (i >= n) { return n - 1; } if (i < 0) { return 0; } return i; }",
            "fn At(i: i32, n: i32) -> i32 { if i >= n { return n - 1; } if i < 0 { return 0; } return i; }");
    }

    /// <summary>An index into the array: usually valid, unless the array is empty.</summary>
    private Code Index(string array, Code value) => _random.Next(IndexMistakeRate) == 0
        ? value
        : new Code($"At({value.CSharp}, {array}.Length)", $"At({value.Rust}, {array}.len() as i32)");

    private Code Element(string array, Code value)
    {
        var index = Index(array, value);
        return new Code($"{array}[{index.CSharp}]", $"{array}[({index.Rust}) as usize]");
    }

    /// <summary>C# evaluates the index before the value, Rust after it.</summary>
    private void ElementAssignment(int indent)
    {
        var position = Integer(1);
        var value = Integer(0);
        string array = OwnerVariable(CanWrite);
        var index = Index(array, position);
        Line(
            indent,
            $"{array}[{index.CSharp}] = {value.CSharp};",
            $"{{ let index = ({index.Rust}) as usize; {array}[index] = {value.Rust}; }}");
    }

    /// <summary>The fields that the program uses, in random order between random unused ones.</summary>
    private void Class(string name)
    {
        string[] used = name switch
        {
            "Box" => ["int Value", "bool Flag"],
            "Tiny" => ["bool Last"],
            _ => ["int First", "int P1", "int P2", "bool P3", "int Last"],
        };
        string[] fields = [.. used, .. Enumerable.Range(0, name == "Tiny" ? 0 : _random.Next(4)).Select(i => $"{Pick(["int", "bool"])} Pad{i}")];
        _random.Shuffle(fields);
        Line(
            0,
            $"sealed class {name} {{ {string.Concat(fields.Select(f => $"public {f}; "))}}}",
            $"#[derive(Default)] struct {(name == "Box" ? "Owner" : name)} {{ {string.Join(", ", fields.Select(f => f.Split(' ')).Select(f => $"{f[1]}: {(f[0] == "int" ? "i32" : "bool")}"))} }}");
    }

    /// <param name="hasReferences">Whether the function has the parameters <c>ref int a</c>, <c>in int b</c> and <c>ref bool c</c>.</param>
    private void Function(string csharp, string rust, string returnType, string[] owners, bool hasReferences)
    {
        _owners.Clear();
        _integers.Clear();
        _flags.Clear();
        _usable.Clear();
        _owners.AddRange(owners);
        _usable.UnionWith(owners);
        if (hasReferences)
        {
            _integers.Add(new Scalar(new Code("a", "*a"), IsWritable: true, IsVariable: false));
            _integers.Add(new Scalar(new Code("b", "*b"), IsWritable: false, IsVariable: false));
            _flags.Add(new Scalar(new Code("c", "*c"), IsWritable: true, IsVariable: false));
        }

        _integers.Add(new Scalar("n", IsWritable: true, IsVariable: true));
        _returnType = returnType;
        _functionStarts.Add(_lines + 1);
        Line(1, csharp, rust);
        Line(1, "{", "{");
        Declare(2, isInt: true, "h", "n");
        Declare(2, isInt: true, "k", "n * 5 - 2");
        Declare(2, isInt: false, "g", "n > 2");
        Statements(2, _random.Next(4, 10));
        Return(2);
        EndScope(0);
        Line(1, "}");
    }

    private void Line(int indent, string same) => Line(indent, same, same);

    private void Line(int indent, string csharp, string rust)
    {
        _lines++;
        _csharp.Append(' ', indent * 4).Append(csharp).Append('\n');
        _rust.Append(' ', indent * 4).Append(rust).Append('\n');
    }

    private void Declare(int indent, bool isInt, string name, Code value)
    {
        Line(indent, $"{(isInt ? "int" : "bool")} {name} = {value.CSharp};", $"let mut {name}: {(isInt ? "i32" : "bool")} = {value.Rust};");
        (isInt ? _integers : _flags).Add(new Scalar(name, IsWritable: true, IsVariable: true));
    }

    private void Return(int indent)
    {
        var value = _returnType == "int" ? Integer(1) : Owner(1);
        Line(indent, $"return {value.CSharp};", $"return {value.Rust};");
    }

    /// <summary>Ends the loans of all references except the first ones.</summary>
    private void EndScope(int firstCount)
    {
        foreach (var reference in _references.Skip(firstCount))
        {
            Retire(reference);
        }

        _references.RemoveRange(firstCount, _references.Count - firstCount);
    }

    private void Retire(Reference reference)
    {
        if (_retired.Add(reference.Name))
        {
            EndLoan(reference.Root, reference.IsExclusive);
        }
    }

    private void StartLoan(string root, bool isExclusive) =>
        _loans[root] = _loans.GetValueOrDefault(root) + (isExclusive ? -1_000 : 1);

    private void EndLoan(string root, bool isExclusive) => _loans[root] -= isExclusive ? -1_000 : 1;

    private bool CanRead(string variable) => _loans.GetValueOrDefault(variable) >= 0 || IgnoresLoan();

    private bool CanWrite(string variable) => _loans.GetValueOrDefault(variable) == 0 || IgnoresLoan();

    private bool IgnoresLoan() => _random.Next(BorrowMistakeRate) == 0;

    private void Statements(int indent, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Statement(indent);
        }
    }

    private void Block(int indent, int count, Action? last = null)
    {
        int owners = _owners.Count;
        int integers = _integers.Count;
        int flags = _flags.Count;
        int references = _references.Count;
        Line(indent, "{");
        Statements(indent + 1, count);
        last?.Invoke();
        EndScope(references);
        Line(indent, "}");
        _usable.ExceptWith(_owners.Skip(owners));
        _owners.RemoveRange(owners, _owners.Count - owners);
        _integers.RemoveRange(integers, _integers.Count - integers);
        _flags.RemoveRange(flags, _flags.Count - flags);
    }

    private void Statement(int indent)
    {
        bool canNest = indent < 5;
        switch (_random.Next(24))
        {
            case 0 or 1:
                string declared = $"v{_nextName++}";
                var initial = Owner(0);
                Line(indent, $"{(_random.Next(2) == 0 ? "var" : hasArrays ? "int[]" : "Box")} {declared} = {initial.CSharp};", $"let mut {declared}: Owner = {initial.Rust};");
                _owners.Add(declared);
                _usable.Add(declared);
                break;

            case 2 when canNest:
                DeferredDeclaration(indent);
                break;

            case 3 or 4:
                var replaced = Owner(0);
                string[] moved = [.. _owners.Except(_usable)];
                bool overwrites = _random.Next(MistakeRate / 2) == 0;
                string target = moved.Length > 0 && !overwrites ? Pick(moved) : Pick([.. _owners]);
                if (replaced.CSharp != target && (moved.Length > 0 || overwrites))
                {
                    Line(indent, $"{target} = {replaced.CSharp};", $"{target} = {replaced.Rust};");
                    _usable.Add(target);
                }

                break;

            case 5 or 6 when hasArrays && HasOwner(CanWrite):
                ElementAssignment(indent);
                break;

            case 5 when !hasArrays && HasOwner(CanWrite):
                var written = Integer(0);
                string owner = OwnerVariable(CanWrite);
                Line(indent, $"{owner}.Value = {written.CSharp};", $"{owner}.Value = {written.Rust};");
                break;

            case 6 when !hasArrays && HasOwner(CanWrite):
                var flag = Condition(0);
                string flagged = OwnerVariable(CanWrite);
                Line(indent, $"{flagged}.Flag = {flag.CSharp};", $"{flagged}.Flag = {flag.Rust};");
                break;

            case 7:
                var discarded = Owner(1);
                string function = Pick(["Take", "Pass", "Drop"]);
                Line(indent, $"{function}({discarded.CSharp});", $"{function}({discarded.Rust});");
                break;

            case 8 or 9 when canNest:
                If(indent);
                break;

            case 10 when canNest && _loopDepth < 2:
                Loop(indent);
                break;

            case 11 when canNest:
                Block(indent, _random.Next(1, 4));
                break;

            case 12:
                // Assigned on one path only. Neither language allows a use before the second assignment.
                string partial = $"v{_nextName++}";
                var onOnePath = Condition(1);
                var early = Owner(1);
                var late = Owner(1);
                Line(indent, Typed($"Box {partial};"), $"let mut {partial}: Owner;");
                Line(indent, $"if ({onOnePath.CSharp}) {{ {partial} = {early.CSharp}; }}", $"if {onOnePath.Rust} {{ {partial} = {early.Rust}; }}");
                Line(indent, $"{partial} = {late.CSharp};", $"{partial} = {late.Rust};");
                _owners.Add(partial);
                _usable.Add(partial);
                break;

            case 13 or 14 or 15:
                ReferenceDeclaration(indent);
                break;

            case 16:
                bool isInt = _random.Next(3) != 0;
                Declare(indent, isInt, $"x{_nextName++}", isInt ? Integer(1) : Condition(1));
                break;

            case 17:
                var condition = Condition(0);
                if (Variable(_flags, CanWrite, isWrite: true) is { } assigned)
                {
                    Line(indent, $"{assigned.CSharp} = {condition.CSharp};", $"{assigned.Rust} = {condition.Rust};");
                }

                break;

            case 18 or 19 or 20 when _references.Skip(_outerReferences).Where(r => !_retired.Contains(r.Name)).ToArray() is { Length: > 0 } references:
                Retire(references[_random.Next(references.Length)]);
                break;

            default:
                var value = Integer(0);
                if (Variable(_integers, CanWrite, isWrite: true) is { } sum)
                {
                    Line(indent, $"{sum.CSharp} = {sum.CSharp} * 7 + {value.CSharp};", $"{sum.Rust} = {sum.Rust} * 7 + {value.Rust};");
                }

                break;
        }
    }

    private void ReferenceDeclaration(int indent)
    {
        bool isInt = _random.Next(3) != 0;
        if (Place(isInt, isExclusive: _random.Next(2) == 0) is not { } place)
        {
            return;
        }

        string name = $"r{_nextName++}";
        string scope = _random.Next(3) == 0 ? "scoped " : "";
        string type = _random.Next(3) == 0 ? "var" : isInt ? "int" : "bool";
        Line(
            indent,
            $"{scope}ref {(place.IsExclusive ? "" : "readonly ")}{type} {name} = ref {place.CSharp};",
            $"let {name}: &{(place.IsExclusive ? "mut " : "")}{(isInt ? "i32" : "bool")} = {place.Rust};");
        (isInt ? _integers : _flags).Add(new Scalar(new Code(name, $"*{name}"), place.IsExclusive, IsVariable: false));
        _references.Add(new Reference(name, place.Root, place.IsExclusive));
        StartLoan(place.Root, place.IsExclusive);
    }

    /// <summary>A variable or a field of an owner, or null if there is none to borrow.</summary>
    private Loanable? Place(bool isInt, bool isExclusive)
    {
        Func<string, bool> canBorrow = isExclusive ? CanWrite : CanRead;
        if (_random.Next(2) == 0 && (isInt || !hasArrays) && HasOwner(canBorrow))
        {
            string owner = OwnerVariable(canBorrow);
            if (hasArrays)
            {
                var element = Element(owner, IntegerVariable());
                return new Loanable(element.CSharp, $"&{(isExclusive ? "mut " : "")}{element.Rust}", owner, isExclusive);
            }

            string field = isInt ? "Value" : "Flag";
            return new Loanable($"{owner}.{field}", $"&{(isExclusive ? "mut " : "")}{owner}.{field}", owner, isExclusive);
        }

        // Borrowing a loop counter would almost always conflict with the end of the loop body.
        var variables = (isInt ? _integers : _flags).Where(v => v.IsVariable && v.Text.CSharp[0] != 'i').ToArray();
        var candidates = _random.Next(MistakeRate) == 0 ? variables : variables.Where(v => canBorrow(v.Text.CSharp)).ToArray();
        if (candidates.Length == 0)
        {
            return null;
        }

        string name = candidates[_random.Next(candidates.Length)].Text.CSharp;
        return new Loanable(name, $"&{(isExclusive ? "mut " : "")}{name}", name, isExclusive);
    }

    private void DeferredDeclaration(int indent)
    {
        string name = $"v{_nextName++}";
        Line(indent, Typed($"Box {name};"), $"let mut {name}: Owner;");
        var condition = Condition(0);
        var first = Owner(1);
        var second = Owner(1);
        Line(indent, $"if ({condition.CSharp}) {{ {name} = {first.CSharp}; }} else {{ {name} = {second.CSharp}; }}",
            $"if {condition.Rust} {{ {name} = {first.Rust}; }} else {{ {name} = {second.Rust}; }}");
        _owners.Add(name);
        _usable.Add(name);
    }

    private void If(int indent)
    {
        var condition = Condition(0);
        Line(indent, $"if ({condition.CSharp})", $"if {condition.Rust}");
        string[] before = [.. _usable];
        bool returns = _random.Next(5) == 0;
        Block(indent, _random.Next(1, 4), returns ? () => Return(indent + 1) : null);
        string[] afterTrue = returns ? before : [.. _usable];
        _usable.Clear();
        _usable.UnionWith(before);
        if (_random.Next(2) == 0)
        {
            Line(indent, "else");
            Block(indent, _random.Next(1, 4));
        }

        if (!returns)
        {
            _usable.IntersectWith(afterTrue);
        }
    }

    private void Loop(int indent)
    {
        string counter = $"i{_nextName++}";
        Line(indent, $"int {counter} = 0;", $"let mut {counter}: i32 = 0;");
        string[] before = [.. _usable];
        var extra = Condition(1);
        bool hasExtra = _random.Next(3) == 0;
        Line(
            indent,
            $"while ({counter} < {_random.Next(1, 4)}{(hasExtra ? $" && {extra.CSharp}" : "")})",
            $"while {counter} < 3{(hasExtra ? $" && {extra.Rust}" : "")}");
        _loopDepth++;
        int outerReferences = _outerReferences;
        _outerReferences = _references.Count;
        _integers.Add(new Scalar(counter, IsWritable: false, IsVariable: true));

        // A loop that consumes an outer owner is only valid if it puts one back, so usually do that.
        Block(indent, _random.Next(1, 4), () =>
        {
            foreach (string consumed in before.Where(o => !_usable.Contains(o)).Where(_ => _random.Next(6) != 0))
            {
                Line(indent + 1, $"{consumed} = Make({counter});");
                _usable.Add(consumed);
            }

            Line(indent + 1, $"{counter} = {counter} + 1;");
        });
        _loopDepth--;
        _outerReferences = outerReferences;
        _usable.IntersectWith(before);
    }

    private Code Owner(int depth)
    {
        switch (_random.Next(depth > 2 ? 4 : 6))
        {
            case 0 when hasArrays:
                var size = IntegerVariable();
                var length = _random.Next(IndexMistakeRate / 2) == 0
                    ? new Code($"Low({size.CSharp})", $"Low({size.Rust})")
                    : $"{_random.Next(1, 4)}";
                return new Code($"new int[{length.CSharp}]", $"vec![0; ({length.Rust}) as usize].into_boxed_slice()");
            case 0:
                return new Code("new Box()", "Owner::default()");
            case 1:
                var value = Integer(depth + 1);
                return new Code($"Make({value.CSharp})", $"Make({value.Rust})");
            case 2 or 3 when HasOwner(CanWrite):
                string moved = OwnerVariable(CanWrite);
                _usable.Remove(moved);
                return moved;
            case 4 when _random.Next(3) == 0:
                var which = Condition(2);
                var one = Owner(depth + 1);
                var other = Owner(depth + 1);
                return new Code($"Pick({which.CSharp}, {one.CSharp}, {other.CSharp})", $"Pick({which.Rust}, {one.Rust}, {other.Rust})");
            case 4:
                var passed = Owner(depth + 1);
                return new Code($"Pass({passed.CSharp})", $"Pass({passed.Rust})");
            default:
                var made = IntegerVariable();
                return new Code($"Make({made.CSharp})", $"Make({made.Rust})");
        }
    }

    private Code Integer(int depth)
    {
        switch (_random.Next(depth > 2 ? 4 : 9))
        {
            case 0:
                return $"{_random.Next(0, 10)}";
            case 1:
                return IntegerVariable();
            case 2 when hasArrays && HasOwner(CanRead):
                var position = depth < 2 ? Integer(depth + 2) : IntegerVariable();
                string array = OwnerVariable(CanRead);
                return _random.Next(4) == 0 ? new Code($"{array}.Length", $"({array}.len() as i32)") : Element(array, position);
            case 2 when !hasArrays && HasOwner(CanRead):
                return $"{OwnerVariable(CanRead)}.Value";
            case 3 when Place(isInt: true, isExclusive: false) is { } read:
                return new Code($"Read(in {read.CSharp})", $"Read({read.Rust})");
            case 2 or 3 or 4:
                var taken = Owner(depth + 1);
                return new Code($"Take({taken.CSharp})", $"Take({taken.Rust})");
            case 5 when Place(isInt: true, isExclusive: true) is { } bumped:
                return new Code($"Bump(ref {bumped.CSharp})", $"Bump({bumped.Rust})");
            case 6 when Place(isInt: true, isExclusive: true) is { } target:
                // The loan of an argument covers the arguments after it.
                StartLoan(target.Root, isExclusive: true);
                var call = CallWithTarget(target, depth);
                EndLoan(target.Root, isExclusive: true);
                return call;
            default:
                var left = Integer(depth + 1);
                var right = Integer(depth + 1);
                string op = Pick(["+", "-", "*"]);

                // A variable operand keeps C# from folding a constant expression.
                var variable = IntegerVariable();
                return new Code($"({variable.CSharp} + {left.CSharp} {op} {right.CSharp})", $"({variable.Rust} + {left.Rust} {op} {right.Rust})");
        }
    }

    private Code CallWithTarget(Loanable target, int depth)
    {
        if (_random.Next(2) == 0 || Place(isInt: true, isExclusive: false) is not { } source)
        {
            var owner = Owner(depth + 1);
            return new Code($"Put(ref {target.CSharp}, {owner.CSharp})", $"Put({target.Rust}, {owner.Rust})");
        }

        StartLoan(source.Root, isExclusive: false);
        var last = Integer(depth + 1);
        EndLoan(source.Root, isExclusive: false);
        return new Code($"Mix(ref {target.CSharp}, in {source.CSharp}, {last.CSharp})", $"Mix({target.Rust}, {source.Rust}, {last.Rust})");
    }

    private Code Condition(int depth)
    {
        switch (_random.Next(depth > 1 ? 5 : 7))
        {
            case 0:
                var compared = IntegerVariable();
                int limit = _random.Next(0, 6);
                return new Code($"{compared.CSharp} > {limit}", $"{compared.Rust} > {limit}");
            case 1 when hasArrays && HasOwner(CanRead):
                string measured = OwnerVariable(CanRead);
                return new Code($"{measured}.Length > 1", $"(({measured}.len() as i32) > 1)");
            case 1 when !hasArrays && HasOwner(CanRead):
                return $"{OwnerVariable(CanRead)}.Flag";
            case 2 when Place(isInt: false, isExclusive: _random.Next(2) == 0) is { } flag:
                return flag.IsExclusive
                    ? new Code($"Flip(ref {flag.CSharp})", $"Flip({flag.Rust})")
                    : new Code($"Test(in {flag.CSharp})", $"Test({flag.Rust})");
            case 3 when Variable(_flags, CanRead, isWrite: false) is { } variable:
                return new Code($"!{variable.CSharp}", $"!{variable.Rust}");
            case 1 or 2 or 3 or 4:
                var left = IntegerVariable();
                var value = Integer(2);
                return new Code($"{left.CSharp} != {value.CSharp}", $"{left.Rust} != {value.Rust}");
            default:
                // The right side may not run, so whatever it moves is only possibly moved.
                var first = Condition(depth + 1);
                var second = Condition(depth + 1);
                string op = Pick(["&&", "||"]);
                return new Code($"({first.CSharp} {op} {second.CSharp})", $"({first.Rust} {op} {second.Rust})");
        }
    }

    /// <summary>An int to read. If earlier arguments borrow every one of them, the choice is a mistake.</summary>
    private Code IntegerVariable() =>
        Variable(_integers, CanRead, isWrite: false) ?? _integers[_random.Next(_integers.Count)].Text;

    private Code? Variable(List<Scalar> variables, Func<string, bool> isUsable, bool isWrite)
    {
        var valid = variables.Where(v => v.IsWritable || !isWrite).ToArray();
        var candidates = _random.Next(MistakeRate) == 0 ? valid : valid.Where(v => v.IsVariable ? isUsable(v.Text.CSharp) : !_retired.Contains(v.Text.CSharp) || IgnoresLoan()).ToArray();
        return candidates.Length == 0 ? (Code?)null : candidates[_random.Next(candidates.Length)].Text;
    }

    /// <summary>Whether to name an owner at all. Without a usable one that is always a mistake, so do it rarely.</summary>
    private bool HasOwner(Func<string, bool> isUsable) => _usable.Any(isUsable) || _random.Next(MistakeRate) == 0;

    private string OwnerVariable(Func<string, bool> isUsable)
    {
        string[] usable = [.. _usable.Where(isUsable).Order(StringComparer.Ordinal)];
        return usable.Length > 0 && _random.Next(MistakeRate) != 0 ? Pick(usable) : Pick([.. _owners]);
    }

    private string Pick(string[] choices) => choices[_random.Next(choices.Length)];
}
