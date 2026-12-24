using System;
using System.Text;

// Reads lines of the form "name amount", and writes a table with the sums. Every line is a string of its own; names are
// kept in the array for as long as the table needs them.

struct Entry
{
    public string? Name;
    public int Amount;
}

sealed class Table
{
    private Entry[] _entries = new Entry[2];
    private int _count;

    public int Count => _count;

    public void Add(string name, int amount)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_entries[i].Name == name)
            {
                _entries[i].Amount += amount;
                return;
            }
        }

        if (_count == _entries.Length)
        {
            var larger = new Entry[_count * 2];
            for (int i = 0; i < _count; i++)
            {
                larger[i] = _entries[i];
            }

            _entries = larger;
        }

        _entries[_count++] = new Entry { Name = name, Amount = amount };
    }

    public string Write(int width)
    {
        var text = new StringBuilder();
        long sum = 0;
        for (int i = 0; i < _count; i++)
        {
            var entry = _entries[i];
            string name = entry.Name ?? "?";
            string amount = entry.Amount.ToString();
            text.Append(name).Append('.', Math.Max(1, width - name.Length - amount.Length)).AppendLine(amount);
            sum += entry.Amount;
        }

        text.Append('=', width).AppendLine().AppendLine($"{_count} names, sum {sum}");
        return text.ToString();
    }
}

static class Program
{
    private static string? ReadLine()
    {
        int c = Console.Read();
        if (c < 0)
        {
            return null;
        }

        var line = new StringBuilder();
        while (c >= 0 && c != '\n')
        {
            if (c != '\r')
            {
                line.Append((char)c);
            }

            c = Console.Read();
        }

        return line.ToString();
    }

    private static bool TryParse(string text, out int value)
    {
        value = 0;
        bool isNegative = text.Length > 0 && text[0] == '-';
        int start = isNegative ? 1 : 0;
        if (start == text.Length)
        {
            return false;
        }

        for (int i = start; i < text.Length; i++)
        {
            if (text[i] < '0' || text[i] > '9')
            {
                return false;
            }

            value = value * 10 + (text[i] - '0');
        }

        value = isNegative ? -value : value;
        return true;
    }

    private static int IndexOf(string text, char wanted)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == wanted)
            {
                return i;
            }
        }

        return -1;
    }

    private static int Main()
    {
        var table = new Table();
        string problems = "";
        int number = 0;
        for (string? line = ReadLine(); line != null; line = ReadLine())
        {
            number++;
            int space = IndexOf(line, ' ');
            if (space > 0 && TryParse(line.Substring(space + 1), out int amount))
            {
                table.Add(line.Substring(0, space), amount);
            }
            else if (line.Length > 0)
            {
                problems += $"line {number}: '{line}' is not a name and an amount" + Environment.NewLine;
            }
        }

        Console.Write(table.Write(24));
        Console.Write(problems);
        return table.Count;
    }
}
