static class Program
{
    static int Main()
    {
        string text = "a\\b";
        char escape = '\e';
        return text.Length + escape;
    }
}
