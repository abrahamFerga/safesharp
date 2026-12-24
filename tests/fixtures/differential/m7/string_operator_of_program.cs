struct Money { public int Cents; public static string operator +(string text, Money m) => text + m.Cents + "c"; public static string operator +(Money m, int n) => (m.Cents + n) + "?"; }

sealed class Label { public string Text = "l"; public string Both { get => Text; set => Text = value; } }

static class Program
{
    static int Main()
    {
        var m = new Money { Cents = 5 };
        string s = "s" + 1.ToString();
        s += m;
        var label = new Label();
        label.Text += m;
        label.Both += m;
        System.Console.WriteLine(s + m);
        System.Console.WriteLine(label.Text + (m + 3));
        string t = s += m;
        System.Console.WriteLine(t);
        return t.Length;
    }
}
