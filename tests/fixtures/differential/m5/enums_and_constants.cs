using System;

enum Plain { A, B, C = 10, D }
enum Flags : uint { None = 0, Read = 1, Write = 2, Execute = 4, All = Read | Write | Execute }
enum Tiny : sbyte { Min = -128, Minus = -1, Zero }
enum Huge : ulong { Max = ulong.MaxValue }

static class Limits
{
    public const int Size = 1 << Shift;
    public const int Shift = 4;
    public const long Wide = Size * 1000000000L;
    public const double Half = 1.0 / 2;
    public const char Letter = (char)('a' + 1);
    public const string Name = "limits";
    public const bool Enabled = Size > 10 && !false;
    public const Flags Default = Flags.Read | Flags.Write;
}

static class Program
{
    static bool Has(Flags value, Flags flag) => (value & flag) == flag;

    static int Main()
    {
        Console.WriteLine($"{(int)Plain.B} {(int)Plain.C} {(int)Plain.D}");
        var flags = Limits.Default;
        Console.WriteLine($"{Has(flags, Flags.Write)} {Has(flags, Flags.Execute)} {Has(flags, Flags.None)}");
        flags |= Flags.Execute;
        Console.WriteLine(flags == Flags.All);
        flags &= ~Flags.Read;
        Console.WriteLine((uint)flags);
        flags ^= Flags.All;
        Console.WriteLine((uint)flags);
        Console.WriteLine((uint)~flags);
        var tiny = Tiny.Min;
        Console.WriteLine($"{tiny < Tiny.Zero} {(int)Tiny.Minus} {(byte)tiny} {(ulong)Huge.Max}");
        Plain p = 0;
        for (p = Plain.A; p < Plain.C; p = (Plain)((int)p + 4)) Console.Write($"{(int)p} ");
        Console.WriteLine();
        var items = new Plain[2];
        Console.WriteLine(items[1] == default);
        const int Local = Limits.Size / 3;
        Console.WriteLine($"{Limits.Size} {Limits.Wide} {Limits.Half * 2 == 1} {Limits.Letter} {Limits.Name} {Limits.Enabled} {Local}");
        Console.WriteLine(unchecked(int.MaxValue + 1));
        Console.WriteLine(unchecked((byte)300));
        return Limits.Size;
    }
}
