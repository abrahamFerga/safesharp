using System;
using System.Collections;
using System.Collections.Generic;

// foreach over types with GetEnumerator(), MoveNext() and Current: structs and classes, with every kind of Current.
internal struct RangeEnumerator
{
    private readonly int _end;
    private int _current;

    public RangeEnumerator(int start, int end)
    {
        _current = start - 1;
        _end = end;
    }

    public int Current => _current;

    public bool MoveNext()
    {
        _current++;
        return _current < _end;
    }

    // C# does not call it, because a struct needs IDisposable for that.
    public void Dispose()
    {
        Console.WriteLine("never");
    }
}

internal readonly struct Range
{
    private readonly int _start;
    private readonly int _end;

    public Range(int start, int end)
    {
        _start = start;
        _end = end;
    }

    public RangeEnumerator GetEnumerator() => new RangeEnumerator(_start, _end);
}

// A class that .NET closes at the end of the loop, on every way out.
internal sealed class Countdown : IEnumerator<int>
{
    public Countdown(int start)
    {
        Current = start + 1;
    }

    public int Current { get; private set; }

    object IEnumerator.Current => Current;

    public bool MoveNext()
    {
        Current--;
        return Current > 0;
    }

    public void Reset()
    {
    }

    public void Dispose()
    {
        Console.WriteLine($"closed at {Current}");
    }
}

internal sealed class Rocket : IEnumerable<int>
{
    private readonly int _start;

    public Rocket(int start)
    {
        _start = start;
    }

    public int Loops { get; private set; }

    public Countdown GetEnumerator()
    {
        Loops++;
        return new Countdown(_start);
    }

    IEnumerator<int> IEnumerable<int>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

internal sealed class CellEnumerator
{
    private readonly int[] _cells;
    private int _index = -1;

    public CellEnumerator(int length)
    {
        _cells = new int[length];
    }

    public ref int Current => ref _cells[_index];

    public bool MoveNext()
    {
        _index++;
        if (_index < _cells.Length)
        {
            return true;
        }

        int sum = 0;
        foreach (int cell in _cells)
        {
            sum += cell;
        }

        Console.WriteLine($"sum {sum}");
        return false;
    }
}

internal sealed class Cells
{
    public CellEnumerator GetEnumerator() => new CellEnumerator(3);
}

internal sealed class Person
{
    public Person(string name)
    {
        Name = name;
    }

    public string Name { get; }
}

// Lends objects that it has.
internal sealed class TeamEnumerator
{
    private readonly List<Person> _people = new List<Person>();
    private int _index = -1;

    public TeamEnumerator()
    {
        _people.Add(new Person("Ann"));
        _people.Add(new Person("Bob"));
    }

    public Person Current => _people[_index];

    public bool MoveNext()
    {
        _index++;
        return _index < _people.Count;
    }
}

internal sealed class Team
{
    public TeamEnumerator GetEnumerator() => new TeamEnumerator();
}

// Makes a new object for each round.
internal sealed class CloneEnumerator
{
    private int _index;

    public Person Current => new Person("clone " + _index);

    public bool MoveNext()
    {
        _index++;
        return _index < 3;
    }
}

internal sealed class Clones
{
    public CloneEnumerator GetEnumerator() => new CloneEnumerator();
}

internal sealed class PairEnumerator
{
    private int _index;

    public (int Number, string Text) Current => (_index, "text " + _index);

    public bool MoveNext()
    {
        _index++;
        return _index < 3;
    }
}

internal sealed class Pairs
{
    public PairEnumerator GetEnumerator() => new PairEnumerator();
}

internal static class Program
{
    private static int Sum(IEnumerable<int> numbers)
    {
        int sum = 0;
        foreach (int number in numbers)
        {
            sum += number;
        }

        return sum;
    }

    private static int Find(ref Rocket rocket, int wanted)
    {
        foreach (int number in rocket)
        {
            if (number == wanted)
            {
                return number * 10;
            }
        }

        return -1;
    }

    private static void Main()
    {
        foreach (int x in new Range(2, 4))
        {
            foreach (int y in new Range(0, 2))
            {
                Console.WriteLine($"{x} {y}");
            }
        }

        foreach (int x in new Range(4, 2))
        {
            Console.WriteLine($"empty {x}");
        }

        var rocket = new Rocket(4);
        foreach (int number in rocket)
        {
            if (number == 3)
            {
                continue;
            }

            if (number == 1)
            {
                break;
            }

            Console.WriteLine(number);
        }

        Console.WriteLine(Find(ref rocket, 2));
        Console.WriteLine(Find(ref rocket, 9));
        Console.WriteLine(Sum(rocket));
        Console.WriteLine($"{rocket.Loops} loops");

        foreach (ref int cell in new Cells())
        {
            cell += 5;
        }

        foreach (int cell in new Cells())
        {
            Console.WriteLine(cell);
        }

        foreach (ref readonly int cell in new Cells())
        {
            Console.WriteLine(cell);
        }

        foreach (Person person in new Team())
        {
            Console.WriteLine(person.Name);
        }

        foreach (var person in new Clones())
        {
            Console.WriteLine(person.Name);
        }

        foreach (var (number, text) in new Pairs())
        {
            Console.WriteLine($"{number} {text}");
        }

        foreach (var pair in new Pairs())
        {
            Console.WriteLine(pair.Text + pair.Number);
        }
    }
}
