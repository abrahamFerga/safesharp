using System;

static class Program
{
    static void Main()
    {
        byte? b = (byte?)((int?)null); long? a = (int?)null; double? d = 1.5; double? e = d + (int?)null; Console.WriteLine($"{b == null} {a == null} {e == null}"); int? n = (int?)null ?? 4; Console.WriteLine(n == 4);
        (int?, long?) t = ((int?)null, (int?)null); Console.WriteLine($"{t.Item1 == null} {t.Item2 == null}"); byte? m = (byte?)(int?)5; Console.WriteLine(m!.Value); double z = -0.0; Console.WriteLine($"{e == z} {e == 0.0} {d == -z}");
    }
}
