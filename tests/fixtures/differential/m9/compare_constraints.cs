using System;
using System.Collections.Generic;

sealed class Version : IComparable<Version>, IEquatable<Version>
{
    public int Major { get; }
    public int Minor { get; }

    public Version(int major, int minor)
    {
        Major = major;
        Minor = minor;
    }

    public int CompareTo(Version? other)
    {
        if (other == null)
        {
            return 1;
        }

        int order = Major.CompareTo(other.Major);
        return order != 0 ? order : Minor.CompareTo(other.Minor);
    }

    public bool Equals(Version? other) => CompareTo(other) == 0;
}

enum Color
{
    Red,
    Green,
}

sealed class Ordered<T>
    where T : IComparable<T>
{
    private readonly List<T> _items = new List<T>();

    public int Count => _items.Count;

    public void Add(T item)
    {
        int position = 0;
        while (position < _items.Count && _items[position].CompareTo(item) < 0)
        {
            position++;
        }

        _items.Insert(position, item);
    }

    public bool IsSorted()
    {
        for (int i = 1; i < _items.Count; i++)
        {
            if (_items[i - 1].CompareTo(_items[i]) > 0)
            {
                return false;
            }
        }

        return true;
    }
}

static class Program
{
    static int IndexOfLargest<T>(in List<T> items)
        where T : IComparable<T>
    {
        int best = 0;
        for (int i = 1; i < items.Count; i++)
        {
            if (items[i].CompareTo(items[best]) > 0)
            {
                best = i;
            }
        }

        return best;
    }

    static int CountEqual<T>(in List<T> items, in T wanted)
        where T : IEquatable<T>
    {
        int count = 0;
        foreach (var item in items)
        {
            if (item.Equals(wanted))
            {
                count++;
            }
        }

        return count;
    }

    static T Larger<T>(T a, T b)
        where T : unmanaged, IComparable<T> => a.CompareTo(b) >= 0 ? a : b;

    static bool AreBoth<T>(in T a, in T b)
        where T : IComparable<T>, IEquatable<T> => a.Equals(b) && a.CompareTo(b) == 0;

    static void Main()
    {
        var versions = new List<Version> { new Version(1, 2), new Version(2, 0), new Version(1, 9), new Version(2, 0) };
        Console.WriteLine(IndexOfLargest(in versions));
        var wanted = new Version(2, 0);
        Console.WriteLine(CountEqual(in versions, in wanted));
        Console.WriteLine(AreBoth(in wanted, in wanted));
        versions.Sort();
        foreach (var version in versions)
        {
            Console.Write($"{version.Major}.{version.Minor} ");
        }

        Console.WriteLine();
        var words = new List<string> { "b", "c", "a", "c" };
        string word = "c";
        Console.WriteLine($"{IndexOfLargest(in words)} {CountEqual(in words, in word)} {AreBoth(in word, in word)}");
        Console.WriteLine($"{Larger(3, 4)} {Larger(2.5, double.NaN) > 2} {Larger(double.NaN, 2.5) > 2} {Larger('x', 'y')} {Larger(-1L, -2L)} {Larger((byte)1, (byte)200)}");
        var ordered = new Ordered<Version>();
        for (int i = 0; i < 9; i++)
        {
            ordered.Add(new Version(i * 7 % 5, i));
        }

        Console.WriteLine($"{ordered.Count} {ordered.IsSorted()}");
        var colors = new List<Color> { Color.Green, Color.Red };
        colors.Sort();
        Console.WriteLine((int)colors[0]);
    }
}
