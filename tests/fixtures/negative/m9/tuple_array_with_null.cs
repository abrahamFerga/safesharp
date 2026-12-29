static class Program
{
    static int Count((string, int)[] a) => a.Length;

    static void Main()
    {
        var a = new (string?, int)[] { (null, 1) };
        System.Console.WriteLine(Count(a));
    }
}
