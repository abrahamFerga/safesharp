static class Program
{
    static T Add<T>(T a, T b) where T : System.Numerics.INumber<T> { return a + b; }
    static int Main() { return Add(1, 2); }
}
