using System;
using System.Collections.Generic;

// Each round has its own variables. What a round leaves in one is freed by the next round or at the end.
sealed class Node { public int Value; public Node(int value) { Value = value; } }

struct Good { public Node? Value; public int Count; public Good(int value) { Value = new Node(value); Count = value; } }

union Outcome(Good, Node, int);

sealed class Holder { public Outcome Field; public Holder(Outcome field) { Field = field; } }

static class Program
{
    static Outcome Make(int i)
    {
        if (i % 3 == 0) { return new Good(i); }
        if (i % 3 == 1) { return new Node(i); }
        return i;
    }

    static int UseNode(Node? node) => node == null ? 0 : node.Value;

    static int TakenEachRound(int count)
    {
        int sum = 0;
        for (int i = 0; i < count; i++)
        {
            Outcome outcome = Make(i);
            if (outcome is Good good)
            {
                good.Count++;
                if (i == 3) { continue; }
                sum += good.Count;
            }
            else if (outcome is Node node)
            {
                if (i == 7) { break; }
                sum += UseNode(node) * 100;
            }
            else { sum += 10000; }
        }

        return sum;
    }

    // Assigned again in each round, so every round finds a union.
    static int AssignedAgain(Outcome outcome, int count)
    {
        int sum = 0;
        for (int i = 0; i < count; i++)
        {
            if (outcome is Node node) { sum += UseNode(node); outcome = new Good(i); }
            else if (outcome is Good good) { sum += UseNode(good.Value) * 10; outcome = i; }
            else if (outcome is int number) { sum += number * 100; outcome = new Node(i); }
        }

        return sum;
    }

    static int UntilFound(int start)
    {
        while (Make(start) is not Node node) { start++; }
        return start;
    }

    static int LentInLoop(ref Outcome outcome)
    {
        int sum = 0;
        for (int i = 0; i < 3; i++)
        {
            if (outcome is Node node) { node.Value += i; sum += node.Value; }
            if (outcome is Good good) { good.Value!.Value *= 2; sum += good.Value.Value; }
        }

        return sum;
    }

    // The variable of the pattern outside of the loop is used in every round.
    static int UsedInLoop(Outcome outcome)
    {
        int sum = 0;
        if (outcome is Node node)
        {
            for (int i = 0; i < 3; i++) { sum += node.Value; node.Value++; }
            node = new Node(sum);
            for (int i = 0; i < 3; i++) { sum += node.Value; node = new Node(i); }
        }

        return sum;
    }

    static int InCollection(in List<Holder> holders)
    {
        int sum = 0;
        foreach (var holder in holders)
        {
            if (holder.Field is Good good) { sum += good.Count; }
            if (holder.Field is Node node) { sum += node.Value * 100; }
        }

        return sum;
    }

    static List<Node> Collect(int count)
    {
        var nodes = new List<Node>();
        for (int i = 0; i < count; i++)
        {
            if (Make(i) is Node node) { nodes.Add(node); }
            var outcome = Make(i + 1);
            if (outcome is Node other) { nodes.Add(other); }
        }

        return nodes;
    }

    static void Main()
    {
        Console.WriteLine(TakenEachRound(12));
        Console.WriteLine($"{AssignedAgain(new Node(5), 7)} {AssignedAgain(3, 7)}");
        Console.WriteLine(UntilFound(5));
        Outcome outcome = new Node(1);
        Console.WriteLine(LentInLoop(ref outcome));
        outcome = new Good(1);
        Console.WriteLine($"{LentInLoop(ref outcome)} {LentInLoop(ref outcome)}");
        Console.WriteLine(UsedInLoop(new Node(2)));
        var holders = new List<Holder> { new Holder(new Good(1)), new Holder(new Node(2)), new Holder(3) };
        Console.WriteLine(InCollection(in holders));
        holders[0].Field = new Node(7);
        if (holders[0].Field is Node node) { node.Value++; }
        Console.WriteLine(InCollection(in holders));
        var nodes = Collect(6);
        foreach (var item in nodes) { Console.Write($"{item.Value} "); }
        Console.WriteLine(nodes.Count);
    }
}
