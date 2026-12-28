using System;

static class Program
{
    static int Main()
    {
        int day = 8;
        return day switch
        {
            1 or 2 => 3,
            > 7 => throw new ArgumentOutOfRangeException("day", "too late"),
            _ => 0,
        };
    }
}
