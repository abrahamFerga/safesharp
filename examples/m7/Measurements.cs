using System;
using System.Collections.Generic;

namespace Measurements;

// Reads commands and keeps a sorted list of measurements, with statistics and undo:
// "+ 12.5" adds a measurement, "- 3" removes the one in this position, "u" takes the last change back, "?" reports.
internal static class Program
{
    private static void Main()
    {
        var series = new Series();
        var input = new Input();
        while (input.SkipSpace())
        {
            char command = input.Next();
            switch (command)
            {
                case '+':
                    Console.WriteLine($"added as number {series.Add(input.ReadNumber())}");
                    break;
                case '-':
                    int position = (int)input.ReadNumber();
                    Console.WriteLine(series.TryRemove(position) ? "removed" : "there is no such measurement");
                    break;
                case 'u':
                    Console.WriteLine(series.TryUndo() ? "taken back" : "nothing to take back");
                    break;
                case '?':
                    series.Report();
                    break;
                default:
                    Console.WriteLine($"unknown command {command}");
                    break;
            }
        }
    }
}

internal struct Change
{
    public bool IsRemoval;
    public int Position;
    public double Value;
}

internal sealed class Series
{
    private readonly List<double> _sorted = new();
    private readonly Stack<Change> _changes = new();

    public int Add(double value)
    {
        int position = PositionOf(value);
        _sorted.Insert(position, value);
        _changes.Push(new Change { Position = position, Value = value });
        return position + 1;
    }

    public bool TryRemove(int number)
    {
        if (number != Math.Clamp(number, 1, Math.Max(_sorted.Count, 1)) || _sorted.Count == 0)
        {
            return false;
        }

        _changes.Push(new Change { IsRemoval = true, Position = number - 1, Value = _sorted[number - 1] });
        _sorted.RemoveAt(number - 1);
        return true;
    }

    public bool TryUndo()
    {
        if (!_changes.TryPop(out var change))
        {
            return false;
        }

        if (change.IsRemoval)
        {
            _sorted.Insert(change.Position, change.Value);
        }
        else
        {
            _sorted.RemoveAt(change.Position);
        }

        return true;
    }

    public void Report()
    {
        int count = _sorted.Count;
        if (count == 0)
        {
            Console.WriteLine("no measurements");
            return;
        }

        double sum = 0;
        foreach (double value in _sorted)
        {
            sum += value;
        }

        double mean = sum / count;
        double squares = 0;
        foreach (double value in _sorted)
        {
            squares += (value - mean) * (value - mean);
        }

        double median = (_sorted[(count - 1) / 2] + _sorted[count / 2]) / 2;
        Console.Write($"{count} from ");
        Write(_sorted[0]);
        Console.Write(" to ");
        Write(_sorted[count - 1]);
        Console.Write(", mean ");
        Write(mean);
        Console.Write(", median ");
        Write(median);
        Console.Write(", deviation ");
        Write(Math.Sqrt(squares / count));
        Console.WriteLine();
    }

    // A number with two digits after the point. The format F2 would round the exact number, not its product with 100.
    private static void Write(double value)
    {
        long hundredths = (long)Math.Round(Math.Abs(value) * 100);
        Console.Write($"{(value < 0 && hundredths != 0 ? "-" : "")}{hundredths / 100}.{hundredths / 10 % 10}{hundredths % 10}");
    }

    // Binary search for the first position after all smaller measurements.
    private int PositionOf(double value)
    {
        int low = 0;
        int high = _sorted.Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (_sorted[middle] < value)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }
}

internal sealed class Input
{
    private int _current = Console.Read();

    public bool SkipSpace()
    {
        while (_current == ' ' || _current == '\r' || _current == '\n' || _current == '\t')
        {
            _current = Console.Read();
        }

        return _current >= 0;
    }

    public char Next()
    {
        char c = (char)_current;
        _current = Console.Read();
        return c;
    }

    public double ReadNumber()
    {
        SkipSpace();
        bool isNegative = _current == '-';
        if (isNegative)
        {
            Next();
        }

        double number = 0;
        double unit = 1;
        bool isFraction = false;
        while ((_current >= '0' && _current <= '9') || _current == '.')
        {
            char c = Next();
            if (c == '.')
            {
                isFraction = true;
                continue;
            }

            number = number * 10 + (c - '0');
            unit = isFraction ? unit * 10 : unit;
        }

        return (isNegative ? -number : number) / unit;
    }
}
