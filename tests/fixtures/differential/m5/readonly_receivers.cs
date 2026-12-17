using System;

struct Meter
{
    public int Value;
    public int Bump() { Value++; return Value; }
    public readonly int Peek() => Value;
}

struct Wrapper
{
    public readonly Meter Fixed;
    public Meter Free;
    public Wrapper(int start)
    {
        Fixed = new Meter { Value = start };
        Fixed.Bump();
        Free = default;
        Free.Bump();
        Console.WriteLine($"{Fixed.Value} {Free.Value}");
    }

    public int Change() => Fixed.Bump() * 100 + Free.Bump();
    public readonly int ChangeCopy() => Fixed.Bump() * 100 + Free.Bump();
    public int Outer { get => Fixed.Value; init { Fixed.Bump(); Fixed.Bump(); Free.Value = value; } }
}

sealed class Machine
{
    private readonly Meter _fixed;
    public readonly Wrapper Wrapped = new(40);
    private Meter _auto { get; set; }
    public Machine() { _fixed.Bump(); _fixed.Bump(); Wrapped.Free.Bump(); Wrapped.Change(); _auto.Bump(); }
    public Meter Auto => _auto;
    public int Run() { _fixed.Bump(); return _fixed.Value; }
    public int RunWrapped() { Wrapped.Change(); Wrapped.Free.Bump(); return Wrapped.Free.Value; }
}

static class Program
{
    static int Through(in Meter m) => m.Bump() + m.Bump() + m.Peek();
    static int ThroughRef(ref Meter m) => m.Bump() + m.Bump() + m.Peek();
    static int ByValue(Meter m) => m.Bump() + m.Bump() + m.Peek();
    static Meter Make() => new Meter { Value = 70 };

    static int Main()
    {
        var m = new Meter { Value = 10 };
        Console.WriteLine($"{Through(in m)} {m.Value} {ByValue(m)} {m.Value} {ThroughRef(ref m)} {m.Value}");
        var w = new Wrapper(5);
        Console.WriteLine($"{w.Change()} {w.Change()} {w.ChangeCopy()} {w.ChangeCopy()} {w.Fixed.Value} {w.Free.Value}");
        var i = new Wrapper(1) { Outer = 9 };
        Console.WriteLine($"{i.Outer} {i.Free.Value}");
        var machine = new Machine();
        Console.WriteLine($"{machine.Run()} {machine.Run()} {machine.RunWrapped()} {machine.Auto.Value}");
        Console.WriteLine(Make().Bump());
        ref readonly Meter r = ref m;
        Console.WriteLine($"{r.Bump()} {r.Bump()} {r.Value}");
        var all = new Meter[2];
        foreach (var each in all) Console.Write($"{each.Bump()} {each.Bump()} {each.Value};");
        var wraps = new Wrapper[1];
        foreach (var each in wraps) Console.Write($"{each.Free.Bump()} {each.Free.Bump()} {each.Fixed.Bump()} {each.Fixed.Value} {each.Change()} {each.Free.Value};");
        Console.WriteLine(all[0].Value);
        return 0;
    }
}
