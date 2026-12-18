using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var ages = new Dictionary<char, int> { ['a'] = 10, ['b'] = 20 };
        Console.Write(ages.Remove('a'));
        Console.Write(ages['b']);
        Console.Write(ages['a']);
    }
}
