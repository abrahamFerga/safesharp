static class Program
{
    static string Show(long value) => value.ToString();

    static int Main()
    {
        System.Console.WriteLine(sbyte.MinValue.ToString() + " " + byte.MaxValue.ToString() + " " + short.MinValue.ToString() + " " + ushort.MaxValue.ToString());
        int a = int.MinValue; uint b = uint.MaxValue; long c = long.MinValue; ulong d = ulong.MaxValue;
        System.Console.WriteLine(a.ToString() + " " + b.ToString() + " " + c.ToString() + " " + d.ToString());
        System.Console.WriteLine(int.MaxValue.ToString() + long.MaxValue.ToString());
        System.Console.WriteLine(0.ToString() + (-1).ToString() + 10.ToString() + (-10).ToString() + 99.ToString() + 100.ToString());
        System.Console.WriteLine('c'.ToString() + true.ToString() + (a > 0).ToString());
        string s = "s" + a;
        string t = s.ToString();
        s = "changed" + "";
        System.Console.WriteLine(t + s + "literal".ToString());
        ulong power = 1;
        for (int i = 0; i < 20; i++)
        {
            System.Console.Write((power - 1).ToString() + "," + power + ";");
            power *= 10;
        }

        System.Console.WriteLine(Show(-7).Length);
        a.ToString();
        return 0;
    }
}
