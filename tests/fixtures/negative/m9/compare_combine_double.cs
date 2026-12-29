using System;

static class Program
{
    static int Main() => HashCode.Combine(1, 2.5) == 0 ? 1 : 0;
}
