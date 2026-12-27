using SafeSharp;

static class Program
{
    static Option<string> F(string? s) => new Some<string>(s);

    static int Main() { return F("a").Unwrap().Length; }
}
