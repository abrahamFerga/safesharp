using System;

sealed class Table
{
    private int _total;
    private string _text = "";

    public int this[string key]
    {
        get { Console.Write("get " + key + ";"); return _total + key.Length; }
        set { Console.Write("set " + key + ";"); _total = value; }
    }

    public string this[string? key, int n]
    {
        get => _text + (key ?? "null") + n;
        set { _text = value + key; }
    }
}

static class Program
{
    static string Key(string s) { Console.Write("key;"); return s + s.Length; }

    static int Main()
    {
        var table = new Table();
        string key = "a";
        table[key] += 1;
        table[Key(key)]++;
        int before = table[key + "b"]--;
        Console.WriteLine(before + " " + table[key]);
        table[key, 1] += "x";
        table[null, 2] += key + table[Key("k"), 3];
        string s = table[key, 4] += key = "changed";
        Console.WriteLine(s + key);
        Console.WriteLine(table["end", 5]);
        return table["k"] += 2;
    }
}
