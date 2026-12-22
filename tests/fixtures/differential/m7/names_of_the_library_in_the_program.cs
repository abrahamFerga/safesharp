using System.Collections.Generic;

namespace System
{
    static class Math
    {
        // The library sorts with Math.Min of .NET, not with this one.
        public static long Min(long a, long b) => a + b;
    }
}

namespace System.Collections.Generic
{
    struct KeyValuePair<TKey, TValue>
        where TKey : unmanaged
        where TValue : unmanaged
    {
        public TKey Key;
        public int Uses;
    }
}

namespace SafeSharp.Library
{
    sealed class Table<T>
        where T : unmanaged
    {
        public int Count = 42;
    }

    static class Growth
    {
        public static int Next(int length, int needed) => 1000;
    }

    static class Values
    {
        public static bool AreEqual(int left, int right) => true;
    }
}

static class Program
{
    static void Main()
    {
        var list = new List<int> { 5, 3, 9, 1, 7 };
        list.Sort();
        list.Add(2);
        System.Console.WriteLine($"{list[0]}{list[1]}{list[2]}{list[3]}{list[4]}{list[5]} {list.Capacity} {list.Contains(4)}");
        System.Console.WriteLine($"{System.Math.Min(1L, 2L)} {new SafeSharp.Library.Table<int>().Count}");
        System.Console.WriteLine($"{SafeSharp.Library.Growth.Next(1, 2)} {SafeSharp.Library.Values.AreEqual(1, 2)}");

        var map = new Dictionary<int, int> { [1] = 10, [2] = 20 };
        var own = new KeyValuePair<int, int> { Key = 7 };
        foreach (var pair in map)
        {
            own.Uses += pair.Value;
        }

        System.Console.WriteLine($"{own.Key} {own.Uses} {map.Count}");
    }
}
