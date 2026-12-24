using System;

readonly struct Ok<T> where T : unmanaged { public Ok(T value) { Value = value; } public T Value { get; } }
readonly struct Err<E> where E : unmanaged { public Err(E error) { Error = error; } public E Error { get; } }

union Result<T, E>(Ok<T>, Err<E>)
    where T : unmanaged
    where E : unmanaged
{
    public bool IsOk => this is Ok<T>;
    public T Or(T other) => this switch { Ok<T> ok => ok.Value, Err<E> => other };
}

// The two case types are the same if T is long.
union Number<T>(T, long) where T : unmanaged;

enum Reason { Empty, NoDigit, TooLarge }
struct Size { public long Width; public byte Depth; }

static class Program
{
    static Result<int, Reason> Digit(char c) => c is >= '0' and <= '9' ? new Ok<int>(c - '0') : new Err<Reason>(Reason.NoDigit);

    static Result<int, Reason> Parse(string text)
    {
        if (text is "")
        {
            return new Err<Reason>(Reason.Empty);
        }

        int sum = 0;
        foreach (char c in text)
        {
            switch (Digit(c))
            {
                case Ok<int> ok: sum = sum * 10 + ok.Value; break;
                case Err<Reason> err: return err;
            }

            if (sum > 1000)
            {
                return new Err<Reason>(Reason.TooLarge);
            }
        }

        return new Ok<int>(sum);
    }

    static Result<U, E> With<T, U, E>(Result<T, E> result, U value) where T : unmanaged where U : unmanaged where E : unmanaged =>
        result switch { Ok<T> => new Ok<U>(value), Err<E> e => e };

    static Number<T> Of<T>(T value) where T : unmanaged => value;
    static Number<T> OfLong<T>(long value, T _) where T : unmanaged => new Number<T>(value);
    static string Which<T>(Number<T> number) where T : unmanaged => number switch { T => "T", long n => $"long {n}" };
    static string Turned<T>(Number<T> number) where T : unmanaged => number switch { long n => $"long {n}", T => "T" };

    static void Show(string text)
    {
        string shown = Parse(text) switch
        {
            Ok<int> ok => $"ok {ok.Value}",
            Err<Reason> err => err.Error switch { Reason.Empty => "empty", Reason.NoDigit => "no digit", _ => "too large" },
        };
        Console.WriteLine(shown);
    }

    static int Main()
    {
        Show("42");
        Show("");
        Show("4x");
        Show("99999");
        Show("0");
        var size = With(Parse("7"), new Size { Width = 1L << 40, Depth = 3 });
        Console.WriteLine($"{size.IsOk} {size.Or(default).Width} {size.Or(default).Depth} {With(Parse("a"), 'c').Or('d')}");
        Console.WriteLine($"{Which(Of(5L))} {Which(Of('c'))} {Which(OfLong(6, 'c'))} {Which(OfLong(7, 7L))} {Which(Of(Reason.Empty))} {Which(Of(8))}");
        Console.WriteLine($"{Turned(Of(5L))} {Turned(Of('c'))} {Turned(OfLong(6, 'c'))} {Turned(OfLong(7, 7L))}");
        return Parse("30").Or(1) + Parse("x").Or(2);
    }
}
