interface IValue
{
    int Get();
}

ref struct Holder : IValue
{
    public int Value;

    public int Get()
    {
        return Value;
    }
}

static class Program
{
    static int Main()
    {
        Holder holder = new Holder();
        holder.Value = 3;
        return holder.Get();
    }
}
