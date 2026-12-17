struct Pair { public int A; public int B; public bool Flag; }
struct Wide { public int F0, F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12, F13, F14, F15, F16, F17, F18, F19, F20, F21, F22, F23, F24, F25, F26, F27, F28, F29, F30, F31, F32, F33, F34, F35, F36, F37, F38, F39, F40, F41, F42, F43, F44, F45, F46, F47, F48, F49, F50, F51, F52, F53, F54, F55, F56, F57, F58, F59, F60, F61, F62, F63; }
static class Program
{
    static Pair Make(int a, int b) { var p = new Pair(); p.A = a; p.B = b; return p; }
    static Pair Swap(Pair p) { int t = p.A; p.A = p.B; p.B = t; return p; }
    static int Total(Pair p) { if (p.Flag) { return p.A + p.B + 100; } return p.A + p.B; }
    static int AddTo(ref int target, int amount) { target = target + amount; return target; }
    static int Sum(in int a, in int b) { return a * 10 + b; }
    static int Mix(ref int target, Pair p) { target = target + p.B; return target; }
    static Wide Fill(Wide w, int v) { w.F0 = v + 0; w.F1 = v + 1; w.F2 = v + 2; w.F3 = v + 3; w.F4 = v + 4; w.F5 = v + 5; w.F6 = v + 6; w.F7 = v + 7; w.F8 = v + 8; w.F9 = v + 9; w.F10 = v + 10; w.F11 = v + 11; w.F12 = v + 12; w.F13 = v + 13; w.F14 = v + 14; w.F15 = v + 15; w.F16 = v + 16; w.F17 = v + 17; w.F18 = v + 18; w.F19 = v + 19; w.F20 = v + 20; w.F21 = v + 21; w.F22 = v + 22; w.F23 = v + 23; w.F24 = v + 24; w.F25 = v + 25; w.F26 = v + 26; w.F27 = v + 27; w.F28 = v + 28; w.F29 = v + 29; w.F30 = v + 30; w.F31 = v + 31; w.F32 = v + 32; w.F33 = v + 33; w.F34 = v + 34; w.F35 = v + 35; w.F36 = v + 36; w.F37 = v + 37; w.F38 = v + 38; w.F39 = v + 39; w.F40 = v + 40; w.F41 = v + 41; w.F42 = v + 42; w.F43 = v + 43; w.F44 = v + 44; w.F45 = v + 45; w.F46 = v + 46; w.F47 = v + 47; w.F48 = v + 48; w.F49 = v + 49; w.F50 = v + 50; w.F51 = v + 51; w.F52 = v + 52; w.F53 = v + 53; w.F54 = v + 54; w.F55 = v + 55; w.F56 = v + 56; w.F57 = v + 57; w.F58 = v + 58; w.F59 = v + 59; w.F60 = v + 60; w.F61 = v + 61; w.F62 = v + 62; w.F63 = v + 63; return w; }
    static int Check(Wide w) { return w.F0 + w.F1 + w.F2 + w.F3 + w.F4 + w.F5 + w.F6 + w.F7 + w.F8 + w.F9 + w.F10 + w.F11 + w.F12 + w.F13 + w.F14 + w.F15 + w.F16 + w.F17 + w.F18 + w.F19 + w.F20 + w.F21 + w.F22 + w.F23 + w.F24 + w.F25 + w.F26 + w.F27 + w.F28 + w.F29 + w.F30 + w.F31 + w.F32 + w.F33 + w.F34 + w.F35 + w.F36 + w.F37 + w.F38 + w.F39 + w.F40 + w.F41 + w.F42 + w.F43 + w.F44 + w.F45 + w.F46 + w.F47 + w.F48 + w.F49 + w.F50 + w.F51 + w.F52 + w.F53 + w.F54 + w.F55 + w.F56 + w.F57 + w.F58 + w.F59 + w.F60 + w.F61 + w.F62 + w.F63; }

    static int Main()
    {
        var w = new Wide();
        w = Fill(w, 3);
        Wide copy = w;
        w.F0 = 100;
        if (copy.F0 != 3 || copy.F63 != 66 || copy.F31 != 34) { return 1; }
        if (Check(w) != 100 - 3 + 2208) { return 2; }
        return 200;
    }
}
