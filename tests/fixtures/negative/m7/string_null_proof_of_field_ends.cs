sealed class Cell { public string? Text; public Cell? Next; }

static class Program
{
    static string? Make(int n) => n == 0 ? null : "made";

    static int Length(string s) => s.Length;

    static void Change(ref string s) { s = s + "!"; }

    static void Lose(ref string? s) { s = null; }

    static void Hand(out string? s) { s = null; }

    static int Main()
    {
        string? s = Make(1);
        var cell = new Cell();
        if (cell.Text != null) { cell = new Cell(); Length(cell.Text); }
        return 1;
    }
}
