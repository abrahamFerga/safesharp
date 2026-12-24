using System;

interface IShape
{
    [Obsolete]
    int Area();
}

static class Program
{
    static int Main() => 0;
}
