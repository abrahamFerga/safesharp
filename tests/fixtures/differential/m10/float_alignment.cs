using System;
using System.Text;

static class Program
{
    static double Next(ref StringBuilder log)
    {
        log.Append('n');
        return 0.125;
    }

    static void Main()
    {
        double value = 1.5;
        float small = -0.1f;
        Console.WriteLine($"{value,8:F1}|{value,-8:F1}|{value,8}|{value,-8}|{value,0:F0}|{value,1:F3}");
        Console.WriteLine($"{small,8}|{small,-8:F2}|{small,-3}|{small,10:G}|{small,6:F0}|");
        Console.WriteLine($"{double.NaN,6}|{double.PositiveInfinity,-10}|{double.NegativeInfinity,12:F2}|{-0.0,4}|{1e300,8}|{float.Epsilon,-10}|");
        const double Constant = 2.5;
        string text = $"{Constant,5:F0}{small:F1}{value}";
        text += $"{value * 2,6:F2}" + $"{7,4:D2}{'c',3}{true,6}{null,2}{"s",-3}|";
        Console.WriteLine(text);

        var log = new StringBuilder();
        var all = new StringBuilder();
        all.Append($"{Next(ref log),7:F2}|{Next(ref log),-7}|{Next(ref log):F1}|{small,6}|{all.Length,3:X2}|{Next(ref log)}");
        all.AppendLine($"{value,6:R}");
        Console.Write(all.ToString());
        Console.WriteLine(log.ToString() + value.ToString("F2").PadLeft(6) + double.Parse($"{value,9:F4}") + value.CompareTo(2.0) + small.Equals(-0.1f));
    }
}
