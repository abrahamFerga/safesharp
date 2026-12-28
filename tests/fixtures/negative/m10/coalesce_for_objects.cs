using System;

sealed class Box { public int Value; }

static class Program
{
    static int Main()
    {
        Box? box = null;
        return (box ?? new Box()).Value;
    }
}
