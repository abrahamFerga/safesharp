using System;

// Many numbers of every size, without writing them: the text of each goes into a hash.
static class Program
{
    static ulong Next(ref ulong state)
    {
        state ^= state << 13;
        state ^= state >> 7;
        state ^= state << 17;
        return state;
    }

    static double Number(ref ulong state)
    {
        double value = Next(ref state) >> (11 + (int)(Next(ref state) % 53)) | 1;
        int exponent = (int)(Next(ref state) % 2150) - 1100;
        double factor = exponent < 0 ? 0.5 : 2;
        for (int rest = exponent < 0 ? -exponent : exponent; rest > 0; rest >>= 1)
        {
            if ((rest & 1) != 0)
            {
                value *= factor;
            }

            factor *= factor;
        }

        return (Next(ref state) & 1) == 0 ? value : -value;
    }

    static ulong Add(ulong hash, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            hash = (hash ^ text[i]) * 1099511628211;
        }

        return hash * 31 + 7;
    }

    static void Main()
    {
        ulong state = 88172645463325252;
        ulong hash = 14695981039346656037;
        int wrong = 0;
        int finite = 0;
        for (int i = 0; i < 20000; i++)
        {
            double value = Number(ref state);
            string text = value.ToString();
            hash = Add(hash, text);
            wrong += double.Parse(text) == value ? 0 : 1;
            finite += value - value == 0 ? 1 : 0;

            float single = (float)(value * 1e100 * 1e-100);
            text = single.ToString();
            hash = Add(hash, text);
            wrong += float.Parse(text) == single ? 0 : 1;

            double small = (long)(Next(ref state) >> 20) / 1000000.0;
            hash = Add(hash, $"{small:F3} {small:F7} {(float)small:F0} {small}");

            string mantissa = $"{Next(ref state)}{Next(ref state) % 1000}.{Next(ref state)}";
            string digits = $"{mantissa}e{(int)(Next(ref state) % 660) - 350}";
            hash = Add(hash, double.Parse(digits).ToString());
            hash = Add(hash, float.Parse(mantissa).ToString());
            if (i % 2000 == 0)
            {
                Console.WriteLine($"{value} {single} {small} {digits} {hash}");
            }
        }

        Console.WriteLine($"{hash} {wrong} {finite}");
    }
}
