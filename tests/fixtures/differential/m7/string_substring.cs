sealed class Line { public string Text = "field"; }

static class Program
{
    static int Swap(ref string s, int result) { s = "swapped" + result; return result; }

    static int Main()
    {
        string s = "hello " + 42;
        System.Console.WriteLine(s.Substring(0) == s);
        System.Console.WriteLine(s.Substring(6));
        System.Console.WriteLine(s.Substring(s.Length).Length);
        System.Console.WriteLine(s.Substring(0, 5) + "|" + s.Substring(4, 3) + "|" + s.Substring(s.Length, 0) + "|" + s.Substring(length: 2, startIndex: 1));
        System.Console.WriteLine("literal".Substring(3) + "literal".Substring(1, 2));
        System.Console.WriteLine(s.Substring(Swap(ref s, 2), 3) + s);
        System.Console.WriteLine(s.Substring(Swap(ref s, 1)) + s);
        var line = new Line();
        line.Text = line.Text.Substring(1, line.Text.Length - 2);
        System.Console.WriteLine(line.Text + line.Text.Substring(1).Substring(1).Length);
        s.Substring(1);
        string rest = s + s + s;
        int count = 0;
        while (rest.Length > 0)
        {
            if (rest[0] == 'p')
            {
                count++;
            }

            rest = rest.Substring(1);
        }

        return count;
    }
}
