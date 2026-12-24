// 25,000,000 steps that copy strings between the elements of two arrays, through a variable, parameters and a result.
static class Program
{
    static string? Pick(string? a, string? b, bool first) => first ? a : b;

    static int Main()
    {
        var names = new string?[1000];
        var other = new string?[1000];
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = "name" + i;
            other[i] = "other" + i;
        }

        for (int round = 0; round < 25000; round++)
        {
            for (int i = 0; i < names.Length; i++)
            {
                string? name = names[i];
                names[i] = Pick(other[i], name, (i + round) % 3 == 0);
                other[i] = name;
            }
        }

        int sum = 0;
        for (int i = 0; i < names.Length; i++)
        {
            string? name = names[i];
            if (name != null)
            {
                sum = sum * 31 + name.Length;
            }
        }

        return sum == 0 ? 1 : 42;
    }
}
