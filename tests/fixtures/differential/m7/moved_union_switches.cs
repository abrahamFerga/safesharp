using System;

// Each section and each arm decides for itself whether it takes the case.
sealed class Node { public int Value; public Node? Next; public Node(int value) { Value = value; } }

struct Good { public Node? Value; public int Count; public Good(int value) { Value = new Node(value); Count = value; } }

struct Bad { public int Code; public Bad(int code) { Code = code; } }

union Outcome(Good, Bad, Node)
{
    public readonly int Look() => this switch { Good g => g.Count, Bad b => b.Code * 100, Node n => n.Value * 10000 };
}

static class Program
{
    static int UseNode(Node? node) => node == null ? 0 : node.Value;

    static Outcome Make(int i)
    {
        switch (i % 3)
        {
            case 0: return new Good(i + 1);
            case 1: return new Bad(i + 1);
            default: return new Node(i + 1);
        }
    }

    static int SomeTake(Outcome outcome)
    {
        int result;
        switch (outcome)
        {
            case Good good:
                result = UseNode(good.Value) + 1000;
                break;
            case Node node:
                result = node.Value;
                break;
            default:
                result = outcome.Look();
                break;
        }

        return result;
    }

    static int AllLend(ref Outcome outcome)
    {
        switch (outcome)
        {
            case Good good:
                good.Value!.Value++;
                break;
            case Node node:
                node.Value++;
                break;
            case Bad:
                break;
        }

        return outcome.Look();
    }

    static int Groups(Outcome outcome)
    {
        switch (outcome)
        {
            case Good or Bad:
                return outcome.Look();
            default:
                return outcome is Node node ? UseNode(node) : -2;
        }
    }

    static void Nested(ref Outcome outcome, ref Outcome other)
    {
        switch (outcome)
        {
            case Node node:
                switch (other)
                {
                    case Node second:
                        other = new Bad(1);
                        node.Next = second;
                        break;
                    case Good good:
                        node.Next = new Node(good.Count);
                        break;
                }

                break;
            case Bad bad:
                outcome = new Node(bad.Code);
                break;
        }
    }

    static int Arms(Outcome outcome) => outcome switch
    {
        Good good => UseNode(good.Value) * 2,
        Node node => UseNode(node) * 3,
        _ => outcome.Look(),
    };

    static int ArmsLend(in Outcome outcome) => outcome switch
    {
        Good => 1,
        Node => 2,
        Bad => 3,
    };

    static void Main()
    {
        for (int i = 0; i < 6; i++)
        {
            var outcome = Make(i);
            Console.WriteLine($"{SomeTake(Make(i))} {AllLend(ref outcome)} {Groups(Make(i))} {Arms(Make(i))} {ArmsLend(in outcome)}");
            var other = Make(i + i / 3);
            Nested(ref outcome, ref other);
            int next = outcome is Node node && node.Next != null ? node.Next.Value : 0;
            Console.WriteLine($"{outcome.Look()} {other.Look()} {next}");
        }
    }
}
