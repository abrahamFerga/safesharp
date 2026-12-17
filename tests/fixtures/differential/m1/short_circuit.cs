static class Program
{
    static int And(bool left)
    {
        int count = 0;
        bool r = left && (count = count + 1) == 1;
        if (r != left) return 100;
        return count;
    }
    static int Or(bool left)
    {
        int count = 0;
        bool r = left || (count = count + 1) == 2;
        if (r != left) return 100;
        return count;
    }
    static int Mixed(bool a, bool b, bool c)
    {
        int trace = 1;
        if ((a && (trace = trace * 2) > 0 && b) || !(c || (trace = trace * 3) < 0)) trace = trace + 1000;
        return trace;
    }
    static int Main()
    {
        if (And(false) != 0) return 1;
        if (And(true) != 1) return 2;
        if (Or(true) != 0) return 3;
        if (Or(false) != 1) return 4;
        if (Mixed(true, true, true) != 1002) return 5;
        if (Mixed(true, false, true) != 2) return 6;
        if (Mixed(true, false, false) != 1006) return 7;
        if (Mixed(false, true, false) != 1003) return 8;
        if (Mixed(false, true, true) != 1) return 9;
        return 0;
    }
}
