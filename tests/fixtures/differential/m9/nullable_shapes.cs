using System;
using System.Collections.Generic;

struct NullableBig2S { public int? A; public (int, int?)? B; }
static class NullableBig2 { public static void Run() { NullableBig2S s = default; s.B = (1, 5); if (s.B is { } v && v.Item2 is { } z && z > 3) { Console.WriteLine(z); } if (!(s.B is { } w)) { return; } Console.WriteLine(w.Item1); int? q = s.A; int r = q.HasValue ? q.Value : -1; Console.WriteLine(r); long l = q ?? 5L; Console.WriteLine(l); uint? u = 3; int? i = 4; Console.WriteLine((u + i) == 7); char? c = 'x'; Console.WriteLine(c == 'x'); } }

static class LiftedShift { static string S(long? v) => v is { } x ? x.ToString() : "null"; public static void Run() { int? a = -9; int? s = 1; byte? b = 200; Console.WriteLine($"{S(a >> s)} {S(a >>> 28)} {S(a % 4)} {S(b + b)} {S(a ^ 1)} {S(a | s)} {S(a & null)}"); b += 100; Console.WriteLine(S(b)); b <<= 1; Console.WriteLine(S(b)); a <<= s; Console.WriteLine(S(a)); long? w = 1; w <<= s; Console.WriteLine(S(w)); int? z = null; z += 1; z ??= a; Console.WriteLine(S(z)); bool? t = null; t |= true; Console.WriteLine(t == true); bool? p = true; p ^= t; Console.WriteLine(p == false); } }

static class IfNullableBool { public static void Run() { bool? t = null; if (t ?? false) { Console.WriteLine(1); } if (t == true || t != false) { Console.WriteLine(2); } if (t is true) { Console.WriteLine(3); } while (t is null) { t = true; } Console.WriteLine(t is true and not false); } }

static class CompareMixed { public static void Run() { string? s = null; var t = (s, 1); (string, int) u = ("a", 1); Console.WriteLine(t == u); Console.WriteLine((s, u.Item2) != t); Console.WriteLine((1, (2, "x")) == (1, (2, "x"))); } }

static class Program
{
    static void Main()
    {
        NullableBig2.Run();
        LiftedShift.Run();
        IfNullableBool.Run();
        CompareMixed.Run();
    }
}
