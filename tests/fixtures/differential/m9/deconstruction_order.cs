using System;
using System.Collections.Generic;

sealed class D { public int A; public D(int a) { A = a; } public void Deconstruct(out int x, out int y) { Console.Write("D" + A + " "); x = A; y = A + 1; } }
struct S { public int A; public S(int a) { A = a; } public void Deconstruct(out int x, out int y) { Console.Write("S" + A + " "); x = A; y = A + 1; A = 100; } }
sealed class E { public int A; public E(int a) { A = a; } public void Deconstruct(out S x, out S y) { Console.Write("E" + A + " "); x = new S(A * 10); y = new S(A * 10 + 1); } }
record struct P(int X, int Y);
static class Q
{
    public static int T(string s, int v) { Console.Write(s + " "); return v; }
    public static (int, int) Pair(int i) { Console.Write("t" + i + " "); return (i, i + 1); }
    public static D Class(int i) { Console.Write("d" + i + " "); return new D(i); }
    public static S Struct(int i) { Console.Write("s" + i + " "); return new S(i); }
    public static E Outer(int i) { Console.Write("e" + i + " "); return new E(i); }
    public static P Record(int i) { Console.Write("p" + i + " "); return new P(i, i + 1); }
    public static KeyValuePair<int, int> Entry(int i) { Console.Write("k" + i + " "); return new KeyValuePair<int, int>(i, i + 1); }
    public static ((int, int), D) Nested(int i) { Console.Write("n" + i + " "); return ((i, i), new D(i)); }
    public static int Set(ref (int, int) t) { t = (8, 9); return 1; }
    public static int SetStruct(ref S t) { t.A = 50; return 1; }
    public static int SetRecord(ref P t) { t = new P(8, 9); return 1; }
}

static class Program
{
    static void Main()
    {
        // A tuple that is no expression of its own parts is evaluated last. An object or struct is evaluated in its turn, and only its method runs last.
        { var ((a, b), c) = (Q.Pair(1), Q.T("late", 3)); Console.WriteLine($"{a}{b}{c}"); }
        { var ((a, b), c) = (Q.Class(1), Q.T("late", 3)); Console.WriteLine($"{a}{b}{c}"); }
        { var ((a, b), c) = (Q.Struct(1), Q.T("late", 3)); Console.WriteLine($"{a}{b}{c}"); }
        { var ((a, b), c) = (Q.Record(1), Q.T("late", 3)); Console.WriteLine($"{a}{b}{c}"); }
        { var ((a, b), c) = (Q.Entry(1), Q.T("late", 3)); Console.WriteLine($"{a}{b}{c}"); }
        { var ((a, b), c, (d, e), f, (g, h)) = (Q.Pair(1), Q.T("l1", 3), Q.Class(4), Q.T("l2", 5), Q.Pair(6)); Console.WriteLine($"{a}{b}{c}{d}{e}{f}{g}{h}"); }
        { var (((a, b), (c, d)), e, ((f, g), h)) = (Q.Outer(1), Q.T("l1", 3), Q.Nested(2)); Console.WriteLine($"{a} {b} {c} {d} {e} {f} {g} {h.A}"); }
        { var (((a, b), c), (d, e), f) = ((Q.Pair(1), Q.T("i", 2)), Q.Record(3), Q.T("l", 4)); Console.WriteLine($"{a}{b}{c}{d}{e}{f}"); }
        { var ((a, b), c) = Q.Nested(3); Console.WriteLine($"{a}{b}{c.A}"); var (x, (y, z)) = Q.Nested(4); Console.WriteLine($"{x.Item1}{y}{z}"); }
        { var t = (1, 2); var ((a, b), c) = (t, Q.Set(ref t)); Console.WriteLine($"{a} {b} {c}"); }
        { var t = new S(1); var ((a, b), c) = (t, Q.SetStruct(ref t)); Console.WriteLine($"{a} {b} {c} {t.A}"); }
        { var t = new P(1, 2); var ((a, b), c) = (t, Q.SetRecord(ref t)); Console.WriteLine($"{a} {b} {c}"); }
        { var t = new D(1); var ((a, b), c) = (t, t.A = 50); Console.WriteLine($"{a} {b} {c} {t.A}"); }
        { int i = 1; int a, b, c; ((a, b), c) = ((i, i), i = 7); Console.WriteLine($"{a} {b} {c}"); }
    }
}
