sealed class Person
{
    public string Name = "Ann";
    public string? Maybe;
}

static class Program
{
    static int Say(int n) { System.Console.Write("say" + n + " "); return n; }

    static int Main()
    {
        string s = "abc" + Say(1);
        Person? p = null;
        s = p!.Maybe!.Equals(s + 1 / (s.Length - 4)) ? s : "";
        return s.Length;
    }
}
