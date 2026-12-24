static class Program
{
    static int Main() => new C().N;
}

sealed class C
{
    public string S;
    public int N;

    public C()
    {
        N = S switch { _ => 3 };
        S = "a";
    }
}
