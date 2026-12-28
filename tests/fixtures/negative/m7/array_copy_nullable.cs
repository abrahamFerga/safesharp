using System;

static class Program
{
    static void Main()
    {
        int n = 1;
        string?[] a = { null };
        string[] b = { "b" };
        Array.Copy(a, b, 1);
    }
}
