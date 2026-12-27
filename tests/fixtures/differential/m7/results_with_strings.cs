using System;
using SafeSharp;
struct Bad { public string? Text; public int Line; }
static class Program
{
    static Result<int, string> Number(string text)
    {
        int value = 0;
        foreach (char c in text)
        {
            if (c is < '0' or > '9') return new Err<string>("not a digit: " + c);
            value = value * 10 + (c - '0');
        }
        return new Ok<int>(value);
    }
    static Bad B(int i) { var b = new Bad(); b.Text = "bad" + i; b.Line = i; return b; }
    static Result<string, Bad> Name(int i) { if (i > 1) return new Err<Bad>(B(i)); return new Ok<string>("name" + i); }
    
    static int Main()
    {
        for (int i = 0; i < 3; i++)
        {
            var r = Number(i == 1 ? "1x" : "12");
            var copy = r;
            Console.WriteLine(r switch { Ok<int> ok => $"ok {ok.Value}", Err<string> e => e.Error + "!" });
            if (copy.IsErr) Console.WriteLine(copy.UnwrapErr());
            var n = Name(i);
            string shown = n is Ok<string> fine ? fine.Value + fine.Value : n.UnwrapErr().Text ?? "";
            Console.WriteLine(shown);
        }
        Option<string> o = new Some<string>("x"); Console.WriteLine(o.Unwrap() + o.IsSome); o = new None(); Console.WriteLine(o.IsNone);
        return Name(0).Unwrap().Length;
    }
}
