using System;
using static H;

static class H
{
    public static void W(int v)
    {
        Console.Write(v + " ");
    }

    public static void W(string? v)
    {
        Console.Write("[" + (v ?? "null") + "] ");
    }

    public static void W(bool v)
    {
        Console.Write(v ? "T " : "F ");
    }
}

static class Program
{
    static void Main()
    {
        int? n = 5;
        int? m = null;
        double? d = 1.5;
        char? c = 'q';
        bool? b = false;
        long? l = long.MinValue;
        string s = "<" + n + m + d + c + b + l + ">";
        W(s);
        s += n;
        s += m;
        W(s);
        W($"{n, 4}|{m, 4}|{n, -4}|{n:X2}|{m:D3}|{d:F2}|{c}|{(n is null ? m : n)}|{n + m}|{n * 2}");
        var sb = new System.Text.StringBuilder();
        sb.Append($"{n}-{m}-{d}");
        W(sb.ToString());
        byte? y = 200;
        W($"{y}{y:x}");
        W("" + (int? )null + (int? )7);
        Console.WriteLine($"{n} {m}!");
        Console.WriteLine();
    }
}
