using System;

sealed class Person
{
    public int Age;
    public Person(int age) { Age = age; }
}

static class Program
{
    static T Same<T>(T x) => x;

    static T Choose<T>(T first, T second, bool takeFirst)
    {
        T unused = takeFirst ? second : first;
        return Made<T>(takeFirst) ? Same(unused) : unused;
    }

    static bool Made<T>(bool result)
    {
        Console.WriteLine(result ? "yes" : "no");
        return result;
    }

    static T? OrNothing<T>(T x, bool keep)
    {
        if (keep)
        {
            return x;
        }

        return default;
    }

    static void Swap<T>(ref T? x, ref T? y)
    {
        T? t = x;
        x = y;
        y = t;
    }

    static void Replace<T>(ref T target, T value) { target = value; }

    static int Main()
    {
        var a = Same(new Person(1));
        a = Same<Person>(Same(a));
        Console.WriteLine(a.Age);
        var b = Choose(a, new Person(2), takeFirst: true);
        Console.WriteLine(b.Age);
        Console.WriteLine(Choose(3, 4, takeFirst: true));
        var none = OrNothing(b, keep: false);
        Console.WriteLine(none == null);
        Person? x = new Person(5);
        Person? y = null;
        Swap(ref x, ref y);
        Console.WriteLine(x is null);
        int i = 6;
        int j = 7;
        Swap(ref i, ref j);
        Console.WriteLine(i * 10 + j);
        var c = new Person(8);
        Replace(ref c, new Person(9));
        Replace(ref i, c.Age);
        return i + y!.Age;
    }
}
