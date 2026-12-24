sealed class Cell { public string Text = "field"; public int Count; }

static class Program
{
    static string Say(string s) { System.Console.Write("<" + s + ">"); return s; }

    static int Number(int n) { System.Console.Write("(" + n + ")"); return n; }

    static string Replace(ref string s, string by) { string old = s; s = by; return old + by; }

    static int Count(ref int n) => ++n;

    static string Change(ref Cell cell) { cell.Text = cell.Text + "+"; cell.Count++; return cell.Text; }

    static Cell Get(in Cell cell) { System.Console.Write("get"); return new Cell { Text = cell.Text + cell.Count }; }

    static int Main()
    {
        System.Console.WriteLine(Say("a") + Number(1) + Say("b") + Number(2));
        string s = "old";
        System.Console.WriteLine(s + Replace(ref s, "new") + s);
        s = "old" + 1;
        s = s + Replace(ref s, "new" + 2) + s;
        System.Console.WriteLine(s);
        s = "old" + 3;
        s += Replace(ref s, "new" + 4);
        System.Console.WriteLine(s);
        int n = 5;
        System.Console.WriteLine("n" + n + Count(ref n) + n + n++ + n);
        var cell = new Cell();
        cell.Text += Change(ref cell) + cell.Text;
        System.Console.WriteLine(cell.Text + cell.Count);
        string t = $"{cell.Text}{Change(ref cell)}{cell.Text}{cell.Count}";
        System.Console.WriteLine(t);
        Get(in cell).Text += Number(7);
        System.Console.WriteLine();
        System.Console.WriteLine($"{Say("x")}|{Say("y" + n)}|{Replace(ref s, "z")}|{s}");
        return 0;
    }
}
