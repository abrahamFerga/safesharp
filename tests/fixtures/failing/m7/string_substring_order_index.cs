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
        var all = new Person?[1];
        Person? p = null;
        s = all[5]!.Name.Substring(p!.Name.Length);
        return s.Length;
    }
}
