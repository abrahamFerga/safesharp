static class Program
{
    static int Main(string[] args)
    {
        return args.Length == 0 ? 0 : Main(args);
    }
}
