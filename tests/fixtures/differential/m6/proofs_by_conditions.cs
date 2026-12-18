using System;

sealed class Node { public int Value; public Node? Next; }

static class Program
{
    static bool True() => true;

    static int And(in Node? n) => n != null && n.Value > 3 ? n.Value : 0;

    static int Or(in Node? n) => n == null || n.Value < 3 ? 0 : n.Value;

    static int Not(in Node? n) => !(n == null) ? n.Value : 0;

    static int NotOr(in Node? n)
    {
        if (!(n == null || True() && n.Next == null))
        {
            return n.Value;
        }

        return 0;
    }

    static int Early(in Node? n)
    {
        if (n is null)
        {
            return 0;
        }

        if (n.Next is not null && True())
        {
            return n.Next.Value;
        }

        return n.Value;
    }

    static int Loops(in Node? n)
    {
        int sum = 0;
        while (true)
        {
            if (n == null)
            {
                break;
            }

            sum += n.Value;
            if (sum > 20)
            {
                return sum;
            }
        }

        return sum - 1;
    }

    static int AtTheEnd(in Node? n)
    {
        int count = 0;
        do
        {
            count++;
            if (n != null)
            {
                continue;
            }

            return -count;
        }
        while (n.Value > count);
        return count;
    }

    static int Switch(in Node? n, int kind)
    {
        switch (kind)
        {
            case 1:
                if (n == null)
                {
                    break;
                }

                return n.Value;
            default:
                return n == null ? 3 : n.Value * 3;
        }

        return 2;
    }

    static int Assigned()
    {
        Node? n = new Node { Value = 4 };
        int first = n.Value;
        n.Next = new Node { Value = 5 };
        int second = n.Next.Value;
        Node? other = n;
        int third = other.Value;
        n = True() ? other : new Node();
        return first * 100 + second * 10 + (n == null ? 0 : third);
    }

    static int Used(in Node? n) => n!.Value + n.Value;

    static int Constant(in Node? n)
    {
        if (true && n != null)
        {
            return n.Value;
        }

        return 0;
    }

    static int Main()
    {
        for (int i = 2; i < 5; i++)
        {
            Node? n = i == 2 ? null : new Node { Value = i * 2, Next = new Node { Value = i } };
            Console.Write(And(in n));
            Console.Write(' ');
            Console.Write(Or(in n));
            Console.Write(' ');
            Console.Write(Not(in n));
            Console.Write(' ');
            Console.Write(NotOr(in n));
            Console.Write(' ');
            Console.Write(Early(in n));
            Console.Write(' ');
            Console.Write(Loops(in n));
            Console.Write(' ');
            Console.Write(AtTheEnd(in n));
            Console.Write(' ');
            Console.Write(Switch(in n, 1));
            Console.Write(' ');
            Console.Write(Switch(in n, 4));
            Console.Write(' ');
            Console.WriteLine(Constant(in n));
        }

        Node? last = new Node { Value = 21 };
        Console.WriteLine(Used(in last));
        return Assigned() % 200;
    }
}
