static class Program
{
    static int Main()
    {
        var a = 10;
        int b = 4, c = 2;
        int d;
        bool flag = true;
        var other = false;
        if (flag == other) { d = 0; } else { d = 1; }
        return a * b + c * d;
    }
}
