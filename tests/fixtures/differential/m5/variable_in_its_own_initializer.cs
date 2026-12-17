using System;

struct S { public int X; public int Y; public T Inner; }
struct T { public long A; }

static class Program
{
    static int F(out int a) { a = 5; return a * 2; }
    static int G(out S s) { s = new S { X = 8 }; return 1; }
    static string H(out string s) { s = "written"; return "result"; }
    static int Add(int a, int b) => a * 10 + b;

    static int Main()
    {
        int z = F(out z);
        int y = (y = 3) + y;
        int w = Add(F(out w), w);
        S s = new S { X = s.X = 4, Y = s.X + 1 };
        S t = new S { X = G(out t), Y = t.X };
        S u = new S { Inner = new T { A = u.Inner.A = 9 } };
        string text = H(out text);
        bool b = (b = true) && b;
        for (int i = F(out i) - 9; i < 3; i++)
        {
            int again = i == 1 ? F(out again) : (again = i);
            S inner = new S { X = inner.X = i + again };
            Console.Write($"{again} {inner.X} ");
        }

        Console.WriteLine($"{z} {y} {w} {s.X} {s.Y} {t.X} {t.Y} {u.Inner.A} {text} {b}");
        return 0;
    }
}
