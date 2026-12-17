sealed class Mixed
{
    public bool A;
    public int B;
    public bool C;
    public bool D;
    public int E;
}

static class Program
{
    static bool Check(Mixed m, bool a, int b, bool c, bool d, int e)
    {
        return m.A == a && m.B == b && m.C == c && m.D == d && m.E == e;
    }

    static Mixed Fill()
    {
        var m = new Mixed();
        m.A = true;
        m.B = 2147483647;
        m.D = true;
        m.E = -7;
        return m;
    }

    static int Main()
    {
        if (!Check(Fill(), true, 2147483647, false, true, -7)) return 1;
        var m = Fill();
        m.A = false;
        if (!Check(m, false, 2147483647, false, true, -7)) return 2;
        m = Fill();
        m.B = -1;
        if (!Check(m, true, -1, false, true, -7)) return 3;
        m = Fill();
        m.C = true;
        if (!Check(m, true, 2147483647, true, true, -7)) return 4;
        m = Fill();
        m.D = false;
        if (!Check(m, true, 2147483647, false, false, -7)) return 5;
        m = Fill();
        m.E = m.E + m.B;
        if (!Check(m, true, 2147483647, false, true, 2147483640)) return 6;
        return 0;
    }
}
