sealed class C
{
    public int Value = 1;
    public C() { Value = Program.Read(this); }
}
static class Program
{
    public static int Read(C c) { return c.Value; }
    static int Main() { return new C().Value; }
}
