using System;

enum Color : byte { Red, Green, Blue = 200 }
enum Wide : long { Low = long.MinValue, High = long.MaxValue }

readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public bool Barks; public long Weight; }
readonly struct None { }
union Pet(Cat, Dog, int, None)
{
    public bool IsCat => this is Cat;
    public int Age() => this is Cat c ? c.Age : -1;
    public int Kind() { switch (this) { case Cat: return 1; case Dog: return 2; default: return 0; } }
}
readonly struct Ok<T> where T : unmanaged { public Ok(T value) { Value = value; } public T Value { get; } }
readonly struct Err<E> where E : unmanaged { public Err(E error) { Error = error; } public E Error { get; } }
union Result<T, E>(Ok<T>, Err<E>) where T : unmanaged where E : unmanaged
{
    public bool IsOk => this is Ok<T>;
    public T Or(T other) => this is Ok<T> ok ? ok.Value : other;
}
union Two<T>(T, int) where T : unmanaged;

sealed class Holder { private Pet _pet = new None(); public Pet Current { get; set; } = 7; public void Set(Pet p) { _pet = p; } public int Sum() => _pet.Age() + (Current is int i ? i : 100); }

static class Program
{
    static string Class(char c) => c switch
    {
        '{' or '}' => "brace",
        '-' or >= '0' and <= '9' => "digit",
        >= 'a' and <= 'z' or >= 'A' and <= 'Z' => "letter",
        not (< '\u0080') => "high",
        _ => "other",
    };
    static int Of(Color c) => c switch { Color.Red => 1, Color.Green => 2, > Color.Green and < Color.Blue => 3, (Color)255 => 4, _ => 5 };
    static int OfWide(Wide w) => w switch { Wide.Low => 1, Wide.High => 2, _ => 3 };
    static int OfULong(ulong u) => u switch { 0 => 0, < 10 => 1, >= 0x8000_0000_0000_0000 and < ulong.MaxValue => 2, ulong.MaxValue => 3, _ => 4 };
    static int OfSByte(sbyte b) => b switch { < 0 => -1, 0 => 0, > 0 => 1 };
    static int Text(string? s) => s switch { null => 0, "a" => 1, "b" or "c" => 2, not "d" => s.Length + 10, _ => 3 };
    static int Len(string? s) { if (s is null or "") return -1; return s.Length; }
    static bool Word(string s) => s.Substring(1) is "true" or "false";
    static int Describe(Pet p) => p switch { Cat c => c.Age, Dog d => d.Barks ? 1000 : (int)d.Weight, int i => i * 2, None => -5 };
    static int Not(Pet p) { if (p is not Dog d) return -1; return d.Barks ? 1 : 0; }
    static Result<int, Color> Parse(char c) => c is >= '0' and <= '9' ? new Ok<int>(c - '0') : new Err<Color>(Color.Blue);
    static Result<int, Color> Parse2(char c) => c switch { >= '0' and <= '9' => new Ok<int>(c - '0'), _ => new Err<Color>((Color)c) };
    static int First<T>(Two<T> t) where T : unmanaged { switch (t) { case T: return 1; case int: return 2; } return 3; }
    static Two<T> Make<T>(T t) where T : unmanaged => t;
    static int Range(int i) { switch (i) { case 1 or 2: case 7: return 1; case > 5 and < 100: return 2; case int.MinValue: return 4; default: return 3; } }
    static bool B(bool b) => b switch { true => false, false => true };
    static int Q(bool q, Pet p) => (q ? p is Cat c : false) ? 1 : 0;

    static int Main()
    {
        foreach (char c in "{}-059az AZ@[`") Console.Write($"{Class(c)} ");
        Console.WriteLine(Class('\u0080'));
        Console.WriteLine($"{Of(Color.Red)}{Of(Color.Green)}{Of((Color)2)}{Of((Color)199)}{Of(Color.Blue)}{Of((Color)255)}{Of((Color)201)}");
        Console.WriteLine($"{OfWide(Wide.Low)}{OfWide(Wide.High)}{OfWide(0)}");
        Console.WriteLine($"{OfULong(0)}{OfULong(9)}{OfULong(10)}{OfULong(0x8000_0000_0000_0000)}{OfULong(ulong.MaxValue)}{OfULong(ulong.MaxValue - 1)}");
        Console.WriteLine($"{OfSByte(-128)}{OfSByte(0)}{OfSByte(127)}");
        Console.WriteLine($"{Text(null)} {Text("a")} {Text("b")} {Text("c")} {Text("d")} {Text("e")} {Text("")} {Len(null)} {Len("")} {Len("xy")}");
        Console.WriteLine($"{Word("xtrue")} {Word("xfalse")} {Word("x")}");
        Pet cat = new Cat(3); Pet dog = new Dog { Weight = 77 }; Pet number = 21; var none = new Pet(new None());
        Console.WriteLine($"{Describe(cat)} {Describe(dog)} {Describe(number)} {Describe(none)} {cat.IsCat} {dog.Age()} {Not(dog)} {Not(cat)}");
        var r = Parse('7'); var e = Parse('x');
        Console.WriteLine($"{r.IsOk} {r.Or(1)} {e.IsOk} {e.Or(99)} {Parse2('5').Or(0)} {(int)(Parse2('A') switch { Ok<int> => (Color)0, Err<Color> x => x.Error })}");
        var a = Make(5); Two<char> b = 'x'; Two<char> d = 5; Two<Color> f = Color.Green;
        Console.WriteLine($"{First(a)}{First(b)}{First(d)}{First(f)} {Range(1)}{Range(7)}{Range(6)}{Range(99)}{Range(100)}{Range(3)}{Range(int.MinValue)} {B(true)} {Q(true, cat)}{Q(false, cat)}{Q(true, dog)}");
        var h = new Holder(); Console.WriteLine($"{h.Sum()}"); h.Set(cat); h.Current = dog; Console.WriteLine($"{h.Sum()}");
        cat = dog; dog = 1; Console.WriteLine($"{Describe(cat)} {5 is 5} {5 is > 6} {"q" is "q"} {"q" is not "z"}");
        return 0;
    }
}
