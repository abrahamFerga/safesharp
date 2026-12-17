using System;

struct Vector
{
    public int X, Y;
    public int Calls { get; private set; }

    public Vector(int x, int y) { X = x; Y = y; Calls = 0; }

    public int Length2 => X * X + Y * Y;
    public void Add(Vector other) { X += other.X; Y += other.Y; Calls++; }
    public readonly Vector Scaled(int factor) => new Vector(X * factor, Y * factor);
    public Vector AddTwice(Vector other) { Add(other); Add(other); return this; }
    public void Reset() { this = new Vector(1, 1); }
    public static Vector operator +(Vector a, Vector b) => new(a.X + b.X, a.Y + b.Y);
    public static Vector operator -(Vector a) => new(-a.X, -a.Y);
    public static bool operator <(Vector a, Vector b) => a.Length2 < b.Length2;
    public static bool operator >(Vector a, Vector b) => b < a;
    public int this[int axis] { readonly get => axis == 0 ? X : Y; set { if (axis == 0) X = value; else Y = value; } }
}

readonly struct Segment
{
    public readonly Vector From;
    public Vector To { get; }
    public Segment(Vector from, Vector to) { From = from; To = to; }
}

sealed class Holder
{
    public readonly Vector Fixed = new(5, 5);
    public Vector Free = new(6, 6);
    public Segment Line;
}

static class Program
{
    static void Show(Vector v) => Console.WriteLine($"({v.X}, {v.Y}) calls {v.Calls} length {v.Length2}");
    static void Change(Vector v) { v.X = 100; v.Add(v); }
    static void ChangeReal(ref Vector v) { v.X = 100; v.Add(v); }
    static void ReadOnly(in Vector v) { v.Reset(); Show(v); }

    static int Main()
    {
        var a = new Vector(1, 2);
        var b = a;
        b.X = 10;
        Show(a);
        Show(b);
        a.Add(b);
        a.Add(a);
        Show(a);
        Show(a.AddTwice(new(1, 0)).Scaled(2));
        Show(a);
        Change(a);
        Show(a);
        ChangeReal(ref a);
        Show(a);

        // Methods that may change a struct work on a hidden copy of a readonly one.
        ReadOnly(in a);
        Show(a);
        var holder = new Holder();
        holder.Fixed.Add(new(1, 1));
        holder.Free.Add(new(1, 1));
        Show(holder.Fixed);
        Show(holder.Free);
        holder.Line = new(a, -a);
        holder.Line.From.Reset();
        holder.Line.To.Reset();
        Show(holder.Line.From);
        Show(holder.Line.To);

        var many = new Vector[3];
        many[1].Add(new(3, 4));
        many[1][0]++;
        many[2] = many[1];
        many[2].Y = 9;
        foreach (var v in many) { v.Add(v); Show(v); }
        Show(many[1] + many[2]);
        Console.WriteLine($"{many[1] < many[2]} {many[1] > many[2]} {many[0] > default(Vector)}");
        a = default;
        Show(a);
        a[1] = 7;
        a[0] -= 3;
        Show(a);
        {
            ref var slot = ref many[0];
            slot.Reset();
            slot += slot;
        }

        Show(many[0]);
        return 0;
    }
}
