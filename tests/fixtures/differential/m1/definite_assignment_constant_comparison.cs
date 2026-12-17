static class Program
{
    static int EqualTrue(bool a) { int x; if ((a && (x = 7) == 7) == true) return x; return 1; }
    static int TrueOnTheLeft(bool a) { int x; if (true == (a && (x = 7) == 7)) return x; return 1; }
    static int NotEqualFalse(bool a) { int x; if ((a && (x = 7) == 7) != false) return x; return 1; }
    static int EqualFalse(bool a) { int x; if ((a && (x = 7) == 7) == false) return 1; return x; }
    static int FoldedConstant(bool a) { int x; if ((a && (x = 7) == 7) == (1 < 2)) return x; return 1; }
    static int Loop(bool a) { int x; while ((a && (x = 7) == 7) == true) return x; return 1; }
    static int Twice(bool a) { int x; if (((a && (x = 7) == 7) == true) != false) return x; return 1; }
    static int Main()
    {
        if (EqualTrue(true) != 7 || EqualTrue(false) != 1) return 1;
        if (TrueOnTheLeft(true) != 7 || TrueOnTheLeft(false) != 1) return 2;
        if (NotEqualFalse(true) != 7 || NotEqualFalse(false) != 1) return 3;
        if (EqualFalse(true) != 7 || EqualFalse(false) != 1) return 4;
        if (FoldedConstant(true) != 7 || FoldedConstant(false) != 1) return 5;
        if (Loop(true) != 7 || Loop(false) != 1) return 6;
        if (Twice(true) != 7 || Twice(false) != 1) return 7;
        return 0;
    }
}
