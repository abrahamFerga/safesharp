static class Program
{
    static void Grow(this int[] array)
    {
        array = new int[array.Length + 1];
    }

    static void Main()
    {
        int[] array = new int[1];
        array.Grow();
    }
}
