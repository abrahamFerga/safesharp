static class Program
{
    static string Find(string text, char wanted)
    {
        string seen = "" + wanted;
        for (int i = 0; i < text.Length; i++)
        {
            string prefix = text.Substring(0, i);
            if (text[i] == wanted)
            {
                return prefix + seen;
            }

            if (i % 2 == 0)
            {
                continue;
            }

            string odd = seen + i;
            if (odd == "z5")
            {
                break;
            }

            seen = odd == "never" ? odd : seen;
        }

        return seen + "?";
    }

    static int Nested(int n)
    {
        int total = 0;
        foreach (char c in "abc" + n)
        {
            string outer = "o" + c;
            foreach (char d in outer + n)
            {
                string inner = outer + d;
                if (d == 'b')
                {
                    break;
                }

                if (inner == "oc1")
                {
                    return total + inner.Length;
                }

                total += inner.Length;
            }

            switch (outer + n)
            {
                case "oa1":
                    string first = outer + "first";
                    total += first.Length;
                    break;
                case "ob1":
                    continue;
                default:
                    total++;
                    break;
            }
        }

        return total;
    }

    static int Main()
    {
        int n = 1;
        System.Console.WriteLine(Find("hello" + n, 'l') + Find("hello" + n, 'z') + Find("a" + n, 'b'));
        string late;
        if (n > 0) { late = "late" + n; } else { return 1; }
        do { string again = late + n; if (again.Length > 3 && late + again != "") { break; } } while (true);
        System.Console.WriteLine(late);
        return Nested(1);
    }
}
