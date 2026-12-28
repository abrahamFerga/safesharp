using System;
using System.Collections.Generic;
using System.Text;

struct Point
{
    public double X;
    public float Y;

    public string Text() => $"({X}, {Y})";
}

sealed class Item
{
    public double Weight;
    public float[] Parts = new float[2];
    public string Name = "";
    public double Double => Weight * 2;
}

static class Program
{
    static int Count(ref int count)
    {
        count++;
        return count;
    }

    static double Next(ref double value)
    {
        value += 0.5;
        return value;
    }

    static string Describe(double value)
    {
        if (value < 0)
        {
            return "minus " + -value;
        }

        string text = "";
        for (int i = 0; i < 3; i++)
        {
            text += value / (i + 1);
            if (text.Length > 20)
            {
                return text;
            }

            text += ';';
        }

        return text;
    }

    static T Last<T>(in List<T> list) where T : unmanaged => list[list.Count - 1];

    static string? Maybe(bool isThere, float value) => isThere ? value.ToString() : null;

    static void Main()
    {
        Point point;
        point.X = 1.5;
        point.Y = 0.1f;
        Console.WriteLine(point.Text());
        Console.WriteLine(point.X);
        Console.Write(point.Y);
        Console.Write(' ');
        Console.Write(point.X);
        Console.WriteLine();

        var item = new Item { Weight = 1e100, Name = "x" };
        item.Parts[1] = 2.5f;
        item.Name += item.Weight;
        item.Name += item.Parts[1] + "|" + item.Double + null + 'c' + true + 7;
        Console.WriteLine(item.Name);

        // Each operand is read when C# evaluates it.
        double value = 1;
        Console.WriteLine($"{value} {Next(ref value)} {value} {Next(ref value):F2} {value:F3}");
        Console.WriteLine(value + " " + Next(ref value) + " " + value.ToString("F1") + Next(ref value).ToString());
        var builder = new StringBuilder();
        builder.Append(value).Append(' ').Append(0.1f).Append($"[{value} {Next(ref value)} {value:F1}]").Append(double.NaN).Append(float.NegativeInfinity);
        builder.Append($"{builder.Length} {value} {builder.Length}").AppendLine($"{value:F4}{0.5f}");
        for (int i = 0; i < 40; i++)
        {
            builder.Append(i / 7.0).Append(-i / 7f);
        }

        Console.WriteLine(builder.ToString());

        Console.WriteLine(Describe(-0.1));
        Console.WriteLine(Describe(1));
        Console.WriteLine(Describe(2));
        Console.WriteLine(Maybe(true, 3.25f) ?? "nothing");
        Console.WriteLine(Maybe(false, 3.25f) ?? "nothing");

        var list = new List<double> { 1.1, 2.2 };
        list.Add(3.3);
        foreach (double element in list)
        {
            Console.WriteLine(element);
        }

        Console.WriteLine(Last(in list));
        var names = new Dictionary<string, double> { ["a"] = 0.25 };
        names[0.5.ToString()] = 2;
        Console.WriteLine($"{names["a"]} {names["0.5"]}");

        int count = 0;
        Console.WriteLine($"{(Count(ref count) > 0 ? 1.5 : 2.5)} {count}");
        Console.WriteLine($"{1.5}{2.5f}" == "1.52.5");
        Console.WriteLine($"{$"{1.5:F0}"}{(double)3}{(float)0.1}{(double)0.1f}");
        1.5.ToString();
        _ = 2.5.ToString("F1");
    }
}
