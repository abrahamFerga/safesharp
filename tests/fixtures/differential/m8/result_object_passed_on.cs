using System;
using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next = null) { Value = value; Next = next; }
    public void Raise() { Value++; }
    public int Sum() => Next == null ? Value : Value + Next.Sum();
}

struct Fault
{
    public int Code;
    public string? Text;
    public Fault(int code, string? text) { Code = code; Text = text; }
}

static class Program
{
    static Result<Node, int> Make(int value) => value < 0 ? new Err<int>(value) : new Ok<Node>(new Node(value));

    static Result<Node, Fault> Double(int value)
    {
        var result = Make(value);
        if (result.IsErr) { return new Err<Fault>(new Fault(result.UnwrapErr(), $"no node of {value}")); }
        Node node = result.Unwrap();
        node.Value *= 2;
        return new Ok<Node>(node);
    }

    // The whole result, the case, or a new case.
    static Result<Node, Fault> Pass(int value, int way)
    {
        var result = Double(value);
        if (way == 0 && result.IsErr) { return result; }
        if (way == 1 && result is Err<Fault> err) { return err; }
        if (way == 2 && result.IsErr) { return new Err<Fault>(result.UnwrapErr()); }
        if (result is Ok<Node> ok)
        {
            ok.Value.Next = new Node(way);
            return ok;
        }

        return result;
    }

    static Result<int, Fault> Total(int first, int second)
    {
        int sum = 0;
        for (int value = first; value <= second; value++)
        {
            var result = Pass(value, value % 3);
            if (result.IsErr) { return new Err<Fault>(result.UnwrapErr()); }
            sum += result.Unwrap().Sum();
        }

        return new Ok<int>(sum);
    }

    static void Main()
    {
        for (int way = 0; way < 4; way++)
        {
            var good = Pass(way + 3, way);
            Console.Write(good.Unwrap().Sum());
            var bad = Pass(-3 - way, way);
            Console.WriteLine($" {bad.UnwrapErr().Code} {bad.UnwrapErr().Text}");
        }

        Console.WriteLine(Total(1, 4).Unwrap());
        Console.WriteLine(Total(-1, 4).UnwrapErr().Text);
    }
}
