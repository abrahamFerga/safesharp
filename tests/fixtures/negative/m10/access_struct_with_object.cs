using System;

struct S
{
    public N? O;
    public int K;
}

sealed class A
{
    public S V;
    public SN Get() => new SN();
}

sealed class N
{
    public int V;
    public string S = "";
    public N? X;
}

struct SN
{
    public N? O;
    public int K;
}

static class Program
{
    static void Main()
    {
        A? a = new A();
        var x = a?.V;
        Console.WriteLine();
    }
}
