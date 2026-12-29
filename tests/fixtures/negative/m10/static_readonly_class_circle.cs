static class First
{
    public static readonly int Value = Second.Value;
    public static readonly int Last = 3;
}

static class Second
{
    public static readonly int Value = 4;
    public static readonly int Other = First.Last;
}

static class Program
{
    static int Main() => First.Value * 10 + Second.Other;
}
