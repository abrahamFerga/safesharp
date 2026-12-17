static class Program
{
    static int Main()
    {
        string s = "a";
        s = s ?? "b";
        return s.Length;
    }
}
