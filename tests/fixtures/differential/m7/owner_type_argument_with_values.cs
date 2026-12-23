using System;

enum Color { Red, Green }

struct Point
{
    public int X;
    public long Y;
    public Point(int x, long y) { X = x; Y = y; }
}

sealed class Box<T>
{
    private T _value;
    private T? _spare;
    public Box(T value) { _value = value; }
    public T Value => _value;
    public void Set(T value) { _value = value; }
    public T? Spare => _spare;
    public bool IsValueNull => _value == null;
    public bool IsSpareNull => _spare is null;
    public void Keep(T value) { _spare = value; }
    public void Clear() { _spare = default; }
}

static class Program
{
    static bool IsNull<T>(T x) => x == null;
    static T? Default<T>() => default;

    static int Main()
    {
        var number = new Box<int>(3);
        int before = number.Value;
        number.Set(before + number.Value);
        number.Keep(number.Value);
        number.Set(number.Value + 1);
        Console.WriteLine(before * 100 + number.Value * 10 + number.Spare);
        number.Clear();
        Console.WriteLine(number.Spare);
        Console.WriteLine(number.IsSpareNull);

        var point = new Box<Point>(new Point(1, 2));
        var copy = point.Value;
        copy.X = 9;
        point.Keep(point.Value);
        point.Set(copy);
        Console.WriteLine(point.Value.X * 10 + point.Spare.X);
        Console.WriteLine(point.IsValueNull);

        var text = new Box<char>('a');
        text.Keep(text.Value);
        Console.WriteLine(text.Spare);
        var color = new Box<Color>(Color.Green);
        Console.WriteLine(color.Value == Color.Green && color.Spare == Color.Red);
        Console.WriteLine(IsNull(0) || IsNull(2.5) || IsNull(default(Point)));
        Console.WriteLine((int)Default<double>() + Default<short>());
        Console.WriteLine(Default<bool>());
        return number.Value;
    }
}
