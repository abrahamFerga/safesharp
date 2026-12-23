static class Program
{
    static T Nothing<T>() { return default!; }
    static int Main() { return Nothing<int>(); }
}
