using System;
using System.Collections.Generic;

sealed class CtorA { private readonly int _x; private string _s; public CtorNode N; public (int, string) T; public int? Q = 4; public CtorA(int x, string s, CtorNode n) => (_x, _s, N, T) = (x, s, n, (x, s)); public string Show() => $"{_x} {_s} {N.V} {T.Item1}{T.Item2} {Q!.Value}"; }
struct CtorS { public int A; public int B; public CtorS(int a, int b) { (A, B) = (a, b); (A, B) = (B, A); } }
sealed class CtorNode { public int V; }
static class Ctor { public static void Run() { var a = new CtorA(1, "s", new CtorNode { V = 7 }); Console.WriteLine(a.Show()); var s = new CtorS(1, 2); Console.WriteLine($"{s.A}{s.B}"); } }

static class Outs { static void F(out int a, out string b, ref int c) { (a, b, c) = (1, "b", c + 1); } public static void Run() { int c = 5; F(out var a, out var b, ref c); Console.WriteLine($"{a} {b} {c}"); } }

sealed class OwnerCond2Node { public int V; }
static class OwnerCond2 { static (OwnerCond2Node, int) M(bool b) { var x = new OwnerCond2Node { V = 1 }; var y = new OwnerCond2Node { V = 2 }; return b ? (x, 1) : (y, 2); } static (OwnerCond2Node?, string) K(int k) { switch (k) { case 0: return (null, "zero"); case 1: return (new OwnerCond2Node { V = 9 }, "one"); default: return (null, "many"); } } public static void Run() { var (n, i) = M(true); var (m, j) = M(false); Console.WriteLine($"{n.V}{i}{m.V}{j}"); for (int q = 0; q < 3; q++) { var (o, s) = K(q); Console.WriteLine($"{o == null} {s}"); } } }

static class LentStructTuple { static void F(ref (int, int[]) t) { t.Item2[0] = t.Item1; t.Item2 = new int[2]; } static int L(in (int, int[]) t) => t.Item2.Length; public static void Run() { var t = (3, new int[1]); F(ref t); Console.WriteLine(L(in t)); Console.WriteLine(L(in t) + t.Item2[0]); } }

static class LetTextMove { static string F((string, string) p) { var (a, b) = p; return b + a; } public static void Run() { var t = ("x" + 1, "y" + 2); Console.WriteLine(F(t) + F(t) + t.Item1); var l = new List<(string, string)>(); l.Add(t); l.Add(l[0]); l.Insert(0, ("q", "r")); l.RemoveAt(1); l[0] = l[1]; Console.WriteLine(l[0].Item1 + l.Count); l.Clear(); } }

sealed class EarlyReturnNode { public int V; }
static class EarlyReturn { static int F(int k) { var t = (new EarlyReturnNode { V = k }, "s" + k, new int[k]); if (k == 1) { return t.Item1.V; } var n = t.Item1; if (k == 2) { return n.V + t.Item3.Length; } t.Item1 = new EarlyReturnNode { V = 40 }; var u = t; return u.Item1.V + u.Item3.Length + u.Item2.Length; } public static void Run() { Console.WriteLine($"{F(1)} {F(2)} {F(3)}"); } }

sealed class WithOwnerNode { public int V; }
struct WithOwnerS { public WithOwnerNode? N; public int K; public string? T; }
static class WithOwner { public static void Run() { var s = new WithOwnerS { N = new WithOwnerNode { V = 1 }, K = 2, T = "t" }; var u = s with { N = new WithOwnerNode { V = 5 } }; Console.WriteLine($"{u.N!.V} {u.K} {u.T}"); var t = (new WithOwnerNode { V = 8 }, 1) with { Item2 = 3 }; Console.WriteLine(t.Item1.V + t.Item2); } }

sealed class RecordOwnerNode { public int V; }
record struct RecordOwnerR(RecordOwnerNode? N, int[]? A);
static class RecordOwner { public static void Run() { var r = new RecordOwnerR(new RecordOwnerNode { V = 2 }, new int[3]); var (n, a) = r; Console.WriteLine($"{n!.V}{a!.Length}"); var q = new RecordOwnerR(null, null); (q.N, q.A) = (n, a); Console.WriteLine(q.N!.V); } }

record struct TupleMethodOfRecordP(int X, int Y) { public static TupleMethodOfRecordP operator +(TupleMethodOfRecordP a, TupleMethodOfRecordP b) => new TupleMethodOfRecordP(a.X + b.X, a.Y + b.Y); public readonly (int, int) Pair => (X, Y); public void Deconstruct(out int x, out int y, out int z) { x = X; y = Y; z = 0; } }
static class TupleMethodOfRecord { public static void Run() { var p = new TupleMethodOfRecordP(1, 2) + new TupleMethodOfRecordP(3, 4); var (a, b) = p.Pair; var (c, d) = p; var (e, f, g) = p; Console.WriteLine($"{a}{b}{c}{d}{e}{f}{g}"); } }

sealed class IndexerTargetM { private int[] _a = new int[4]; public int this[int i] { get { Console.Write("g"); return _a[i]; } set { Console.Write("s" + value); _a[i] = value; } } }
static class IndexerTarget { static int I(int i) { Console.Write("i" + i); return i; } public static void Run() { var m = new IndexerTargetM(); (m[I(0)], m[I(1)]) = (I(2), I(3)); (m[0], m[1]) = (m[1], m[0]); Console.WriteLine(m[0]); } }

static class DictSwap { public static void Run() { var d = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 }; (d["a"], d["b"]) = (d["b"], d["a"]); Console.WriteLine($"{d["a"]}{d["b"]}"); var e = new Dictionary<(int, int), string?>(); e[(1, 2)] = "x"; foreach ((var (a, b), string? s) in e) { Console.WriteLine(a + b + s); } foreach (((int a, int b), string? s) in e) { Console.WriteLine(a + b + s); } } }

static class DictTypes { public static void Run() { var map = new Dictionary<int, int> { [1] = 2 }; foreach ((int key, int value) in map) { Console.WriteLine(key + value); } foreach ((long key, var _) in map) { Console.WriteLine(key); } } }

struct DefaultParam2S { public int A; }
static class DefaultParam2 { static int F(int? q = 3, DefaultParam2S? r = null, long? z = 4) => (q ?? 0) + (r == null ? 1 : 0) + (int)z!.Value; public static void Run() { Console.WriteLine(F() + F(null, new DefaultParam2S(), 1)); } }

static class TextSwitch { static (int, string) F(int k) => k switch { 0 => (1, "a"), _ => (2, "b") }; static (long, string?) G(bool k) => k ? (1, "a") : (2, null); public static void Run() { var (a, b) = F(1); Console.WriteLine(a + b + F(0).Item2 + G(false).Item1); } }

static class TextAlias { public static void Run() { string a = "a" + 1, b = "b" + 2; for (int i = 0; i < 3; i++) { (a, b) = (b, a + b); } Console.WriteLine(a + " " + b); (a, a) = (b, a); Console.WriteLine(a); (_, _) = (a, b); _ = (a, b); } }

sealed class GenericTupleBox<T> { public T V; public GenericTupleBox(T v) { V = v; } }
static class GenericTuple { static (T, U) Pair<T, U>(T a, U b) where T : unmanaged where U : unmanaged => (a, b); static (U, T) Flip<T, U>((T, U) p) where T : unmanaged where U : unmanaged => (p.Item2, p.Item1); public static void Run() { var p = Flip(Pair(1, 2L)); Console.WriteLine($"{p.Item1} {p.Item2}"); var b = new GenericTupleBox<(int, int)>((3, 4)); b.V.Item1++; Console.WriteLine(b.V.Item1); var n = new GenericTupleBox<int?>(null); n.V ??= 6; Console.WriteLine(n.V!.Value); } }

sealed class TreeFlipNode { public int V; public TreeFlipNode? L; public TreeFlipNode? R; public void Flip() { (L, R) = (R, L); if (L != null) { L.Flip(); } if (R != null) { R.Flip(); } } public int Sum() => V + 2 * (L == null ? 0 : L.Sum()) + 3 * (R == null ? 0 : R.Sum()); }
static class TreeFlip { public static void Run() { var n = new TreeFlipNode { V = 1, L = new TreeFlipNode { V = 2, R = new TreeFlipNode { V = 5 } }, R = new TreeFlipNode { V = 3 } }; Console.WriteLine(n.Sum()); n.Flip(); Console.WriteLine(n.Sum()); } }

sealed class ListReverse2Node { public int V; public ListReverse2Node? Next; }
static class ListReverse2 { public static void Run() { ListReverse2Node? a = new ListReverse2Node { V = 1, Next = new ListReverse2Node { V = 2 } }; ListReverse2Node? r = null; (a!.Next, r) = (r, a.Next); Console.WriteLine($"{a.Next == null} {r!.V}"); } }

sealed class ForeachPartsChangedNode { public int V; }
static class ForeachPartsChanged { public static void Run() { var a = new (string, int)[] { ("a", 1), ("b", 2) }; foreach (var (s, i) in a) { if (i == 1) { continue; } Console.WriteLine(s + i); break; } foreach (var t in a) { Console.WriteLine(t.Item1); } foreach (var (x, y) in "ab".Length > 0 ? a : a) { Console.WriteLine(x); } } }

sealed class CtorTwoA { public (int, string) T { get; } public CtorTwoA(int x) { T = (x, "x"); } public CtorTwoA(string s) { T = (0, s); } }
static class CtorTwo { public static void Run() { Console.WriteLine(new CtorTwoA(1).T.Item2 + new CtorTwoA("q").T.Item2); } }

static class PairDecon { public static void Run() { var d = new Dictionary<int, string> { [1] = "a" }; foreach (var p in d) { var (k, v) = p; Console.WriteLine(k + v); } var (x, y) = new KeyValuePair<int, long>(3, 4); Console.WriteLine(x + y); } }

record struct RecordMutableParamR(int X, int Y) { public int X { get; set; } = X * 2; }
static class RecordMutableParam { public static void Run() { var r = new RecordMutableParamR(1, 2); Console.WriteLine(r.X); } }

static class Program
{
    static void Main()
    {
        Ctor.Run();
        Outs.Run();
        OwnerCond2.Run();
        LentStructTuple.Run();
        LetTextMove.Run();
        EarlyReturn.Run();
        WithOwner.Run();
        RecordOwner.Run();
        TupleMethodOfRecord.Run();
        IndexerTarget.Run();
        DictSwap.Run();
        DictTypes.Run();
        DefaultParam2.Run();
        TextSwitch.Run();
        TextAlias.Run();
        GenericTuple.Run();
        TreeFlip.Run();
        ListReverse2.Run();
        ForeachPartsChanged.Run();
        CtorTwo.Run();
        PairDecon.Run();
        RecordMutableParam.Run();
    }
}
