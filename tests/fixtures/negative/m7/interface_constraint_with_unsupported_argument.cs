interface IMaker<T>
{
    int Make(in T from);
}

static class Program
{
    static int Area<T>(in T shape)
        where T : IMaker<object> => 0;

    static int Main() => 0;
}
