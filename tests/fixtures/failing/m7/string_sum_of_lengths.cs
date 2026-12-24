using System;

static class Program
{
    // 128 times 2^25 characters are 2^32, which is 0 in 32 bits. Both targets add the lengths before they create anything.
    static string Join(string s) =>
        s + s + s + s + s + s + s + s + s + s + s + s + s + s + s + s +
        s + s + s + s + s + s + s + s + s + s + s + s + s + s + s + s +
        s + s + s + s + s + s + s + s + s + s + s + s + s + s + s + s +
        s + s + s + s + s + s + s + s + s + s + s + s + s + s + s + s +
        s + s + s + s + s + s + s + s + s + s + s + s + s + s + s + s +
        s + s + s + s + s + s + s + s + s + s + s + s + s + s + s + s +
        s + s + s + s + s + s + s + s + s + s + s + s + s + s + s + s +
        s + s + s + s + s + s + s + s + s + s + s + s + s + s + s + s;

    static void Main()
    {
        Console.Write("before ");
        Console.Write(Join(new string('a', 1 << 25)).Length);
    }
}
