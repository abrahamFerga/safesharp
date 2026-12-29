static class Program
{
    static int Say(int value)
    {
        System.Console.WriteLine(value);
        return value;
    }

    static void Main()
    {
        int[]? numbers = null;
        Say(1);
        numbers![^Say(2)] = Say(3);
    }
}
