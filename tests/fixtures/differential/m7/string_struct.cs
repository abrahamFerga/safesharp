using System;

struct Label
{
    public string? Text;
    public int Size;

    public Label(string? text, int size) { Text = text; Size = size; }

    public string Shown => Text ?? "none";

    public void Grow(string by) { Text = Text + by; Size += by.Length; }

    public readonly string Quoted() => "'" + Text + "'" + Size;

    public static Label operator +(Label a, Label b) => new Label(a.Text + b.Text, a.Size + b.Size);
}

struct Pair
{
    public Label First;
    public Label Second { get; set; }
    public bool IsOn;
    public string? Note;
}

struct Named<T> where T : unmanaged
{
    public string? Name;
    public T Value;
}

sealed class Shelf
{
    public Label Label;
    public Label[] All = new Label[2];
    public Pair Pair { get; set; }
    private readonly Label _fixed;
    public Shelf(Label label) { Label = label; _fixed = label; _fixed.Grow("!"); }
    public string Fixed() { _fixed.Grow("?"); return _fixed.Shown + Label.Shown; }
}

static class Program
{
    static string Make(int n) => "m" + n;

    static Label Create(int n) => new Label(Make(n), n);

    static Label Same(Label l) { l.Grow("?"); return l; }

    static string Change(ref Pair p) { p.First.Text = Make(77); p.Note = null; return "changed" + p.Second.Shown; }

    static void Fill(out Label l, int n) { l = default; if (n > 1) { l = Create(n); } }

    static int Length(in Label l) => l.Shown.Length + l.Quoted().Length;

    // Without 'readonly' on the method, C# calls it on a hidden copy.
    static string Hidden(in Label l) { l.Grow("z"); return l.Quoted(); }

    static void Show(in Pair p) { Console.WriteLine(p.First.Shown + "|" + p.Second.Shown + "|" + p.IsOn + "|" + p.Note); }

    static int Main()
    {
        Label a = Create(1);
        Label b = a;
        b.Grow("x" + a.Size);
        Console.WriteLine(a.Quoted() + b.Quoted());
        a = b;
        b = b;
        a.Text = null;
        Console.WriteLine(a.Shown + b.Shown + Same(b).Quoted() + b.Quoted());
        Label chained;
        Label other = chained = Create(5);
        other.Text += "!";
        Console.WriteLine(chained.Shown + other.Shown + Create(6).Shown + Create(7).Quoted());

        var p = new Pair { First = b, Second = Create(2), IsOn = true };
        Pair q = p;
        q.First.Grow("q");
        q.Second = q.First;
        q.Note = Change(ref q);
        p.Note = q.First.Text + p.Second.Text;
        Show(in p);
        Show(in q);
        p = default;
        Show(in p);

        a = Create(3) + b + Create(4);
        a += a;
        Console.WriteLine(a.Quoted() + Length(in a));
        Fill(out Label filled, 9);
        Fill(out a, 1);
        Fill(out _, 8);
        Console.WriteLine(filled.Shown + a.Shown);

        var shelf = new Shelf(filled);
        shelf.All[1] = shelf.Label;
        shelf.Label.Text = shelf.All[1].Text + "+";
        shelf.All[0].Grow("grown");
        shelf.Pair = q;
        q = shelf.Pair;
        foreach (var l in shelf.All) { Console.Write(l.Quoted() + ";"); }
        shelf.All = new[] { Create(10), shelf.Label, default };
        foreach (Label l in shelf.All) { Console.Write(l.Shown + ";"); if (l.Text == null) { break; } }
        Console.WriteLine(shelf.Pair.First.Shown);

        var named = new Named<int> { Name = Make(11), Value = 3 };
        Named<int> copy = named;
        copy.Name = copy.Name + copy.Value;
        Console.WriteLine(named.Name + copy.Name);

        Label picked = p.IsOn ? a : Create(12);
        for (int i = 0; i < 50; i++)
        {
            Label round = i % 2 == 0 ? picked : Create(i);
            if (i % 7 == 3) { continue; }
            picked = round;
        }

        Console.WriteLine(Hidden(in a) + Hidden(in filled) + shelf.Fixed());
        Create(13);
        _ = Create(14);
        if (picked.Text != null) { Console.WriteLine(picked.Text.Length + picked.Text); }
        return picked.Size;
    }
}
