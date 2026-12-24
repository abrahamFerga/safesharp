[System.Runtime.CompilerServices.Union]
struct U : System.Runtime.CompilerServices.IUnion {
  public U(int i) { Value = i; } public U(bool b) { Value = b; } public object? Value { get; } }
static class Program
{
    static int Main() { return 0; }
}
