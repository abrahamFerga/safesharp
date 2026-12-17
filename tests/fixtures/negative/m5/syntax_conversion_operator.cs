struct Meters
{
    public int Value;
    public static implicit operator int(Meters m) => m.Value;
}
static class Program { static int Main() { return 0; } }
