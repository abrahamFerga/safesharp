static class Program
{
    static int main(int @int) { return @int; }
    static int exit(int naïve) { return naïve + 1; }
    static int malloc(int Δx) { return Δx * 2; }
    static int @while() { return 20; }
    static int Main() { return main(exit(1) - 0) + malloc(@while()); }
}
