sealed class Box
{
    public string Text = "";
    public string Doubled { get => Text; set => Text = value + value; }
}

static class Program
{
    static int Length(string s) => s.Length;

    static int Main()
    {
        int n = 7;
        string a, b;
        a = b = "x" + n;
        System.Console.WriteLine(a + b);
        System.Console.WriteLine(Length(b = "yy" + n) + b);
        var box = new Box();
        a = box.Text = b = b + a;
        System.Console.WriteLine(a + "," + b + "," + box.Text);
        a = box.Doubled = "d" + n;
        System.Console.WriteLine(a + "," + box.Doubled);
        a = b += "e" + n;
        System.Console.WriteLine(a + "," + b);
        a = box.Doubled += 'f';
        System.Console.WriteLine(a + "," + box.Doubled);
        switch (a = "case" + n)
        {
            case "case7":
                System.Console.WriteLine("seven " + a);
                break;
            default:
                System.Console.WriteLine("other");
                break;
        }

        if ((a = "p" + n) == "p7" && (b = a + a) != a)
        {
            System.Console.WriteLine(b);
        }

        _ = a + b;
        _ = a = "gone" + n;
        a = a;
        a = (b = a);
        System.Console.WriteLine((a += b) + a);
        return a.Length;
    }
}
