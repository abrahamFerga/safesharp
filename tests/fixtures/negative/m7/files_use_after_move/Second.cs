sealed class Box { public int Value; }

static class Second
{
    static int Take(Box box) => box.Value;

    public static int Run(Box box)
    {
        int first = Take(box);
        return first + box.Value; //!
    }
}
