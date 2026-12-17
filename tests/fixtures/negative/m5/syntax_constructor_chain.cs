sealed class C
{
    public int Value;
    public C(int value) { Value = value; }
    public C() : this(5) { }
}
static class Program { static int Main() { return new C().Value; } }
