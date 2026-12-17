using System;

sealed class Box { public int V; }

static class Program
{
    static int Switch(int k)
    {
        int x = 1;
        switch (k)
        {
            case 0:
                ref int r = ref x;
                r += 10;
                break;
            case 1:
                ref readonly int s = ref x;
                if (s > 0) break;
                return s;
            case 2:
                var box = new Box();
                ref int v = ref box.V;
                v = 5;
                break;
            default:
                {
                    ref int q = ref x;
                    q = 7;
                    {
                        var inner = new Box();
                        ref int i = ref inner.V;
                        if (k > 5) break;
                        i = 2;
                    }
                    q = 8;
                    break;
                }
        }

        x *= 2;
        return x;
    }

    static int Loops(int n)
    {
        int x = 0;
        var items = new int[4];
        for (int i = 0; i < n; i++)
        {
            ref int r = ref x;
            var box = new Box { V = i };
            if (i == 1) continue;
            ref int item = ref items[i & 3];
            item += box.V;
            switch (i)
            {
                case 2:
                    ref int nested = ref box.V;
                    nested = 100;
                    continue;
                case 5:
                    ref readonly int last = ref box.V;
                    if (n > 6) break;
                    return last;
            }

            r += box.V;
            if (i == 7) break;
        }

        x += 1000;
        items[0] += x;
        while (x > 0)
        {
            ref int r = ref x;
            r -= 600;
            if (r < 500) continue;
            r = 1;
        }

        foreach (int item in items)
        {
            ref int r = ref x;
            r += item;
            if (r > 2000) break;
        }

        do
        {
            ref int r = ref x;
            r++;
            if (r % 2 == 0) break;
        } while (x % 7 != 0);
        x++;
        items[1]++;
        return x + items[1];
    }

    static int Main()
    {
        for (int k = 0; k < 8; k++) Console.Write($"{Switch(k)} ");
        for (int n = 0; n < 9; n++) Console.Write($"{Loops(n)} ");
        return 0;
    }
}
