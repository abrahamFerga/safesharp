using System;
using System.Text;

sealed class Log
{
    public StringBuilder Text = new StringBuilder();
    public int Count { get; private set; }
    private int _lineEnds; // Their length differs between the hosts.
    public int Next() { Count++; Text.Append('#'); return Count; }
    public void Note(string s) { Text.AppendLine($"{Next()}: {s} {Text.Length - _lineEnds}"); _lineEnds += Environment.NewLine.Length; }
    public void Pair(int a, bool b) => Text.Append($"({a}, {b})");
}

static class Program
{
    static int Main()
    {
        var sb = new StringBuilder("xy");
        sb.Append($"a{sb.Length}b{sb.Length}");
        Console.WriteLine(sb.ToString());

        // Two interpolated strings together are appended in parts; with an ordinary operand they are one string.
        sb.Clear().Append("xy");
        sb.Append($"a{sb.Length}" + $"b{sb.Length}");
        sb.Append($"a{sb.Length}" + "b" + sb.Length);
        Console.WriteLine(sb.ToString());

        // The inner string is created before it is appended.
        sb.Clear().Append("xy");
        sb.Append($"a{$"b{sb.Length}c{sb.Length}"}d{sb.Length}");
        Console.WriteLine(sb.ToString());

        // Parentheses change nothing, and each branch of a condition is one string.
        sb.Clear().Append("xy");
        sb.Append(($"a{sb.Length}b{sb.Length}")).Append("|");
        sb.Append(sb.Length > 1 ? $"a{sb.Length}b{sb.Length}" : $"c{sb.Length}").Append("|");
        sb.Append($"a{sb.Length}" + ($"b{sb.Length}" + $"c{sb.Length}")).Append("|");
        sb.AppendLine((($"{sb.Length}")));
        Console.Write(sb.ToString());

        string? none = null;
        sb.Clear();
        string made = "m" + (sb.Length + 9);
        long big = -9876543210;
        sb.Append($"{made}{none}{null}|{big}|{(byte)200}|{'c'}|{sb.Length > 3}|{{}}|{made + made}|{7u}|{ulong.MaxValue}|{(short)-5}").Append("end").AppendLine($"{made}").AppendLine($"").Append($"constant");
        Console.WriteLine(sb.ToString());

        var log = new Log();
        log.Note("first" + made);
        log.Note($"second{log.Count}");
        log.Pair(-1, true);
        log.Text.Append($"{log.Count}{log.Text[0]}");
        Console.WriteLine(log.Text.ToString());

        // The other object is replaced while this one is only held.
        var other = new StringBuilder("old");
        sb.Append($"<{Replace(ref other, "new")}{other.ToString()}{Replace(ref other, "last")}>");
        Console.WriteLine(sb.ToString() + other.ToString());
        Console.WriteLine(new StringBuilder().Append($"{made}!").Append($"{1}{2}").ToString());
        for (int i = 0; i < 4; i++)
        {
            if (i == 2) { continue; }
            other.Append($"{i}{(i > 1 ? made : "n")}");
        }

        Console.WriteLine(other.ToString());
        return sb.Length - 2 * Environment.NewLine.Length;
    }

    static string Replace(ref StringBuilder b, string s) { string old = b.ToString(); b = new StringBuilder(s); return old; }
}
