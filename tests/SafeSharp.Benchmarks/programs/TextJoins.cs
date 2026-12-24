// 3,000,000 strings of 6 to 25 characters, each joined from another string, a number and a character, compared and dropped.
static class Program
{
    static string Name(string start, int number) => start + number + '/' + start;

    static int Main()
    {
        string start = "a" + 1;
        string last = "";
        int sum = 0;
        for (int i = 0; i < 3000000; i++)
        {
            string name = Name(start, i);
            if (name == last)
            {
                return 1;
            }

            sum = sum * 31 + name.Length + name[name.Length - 1];
            last = name;
            if (i % 1000 == 0)
            {
                start = start.Length < 9 ? start + "b" : "a" + i % 7;
            }
        }

        return sum == 0 ? 1 : 42;
    }
}
