using System;

// The result of parsing: a list of nodes, or an error with a text. The caller takes the list out of it.
sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next) { Value = value; Next = next; }
}

struct Parsed
{
    public Node? List;
    public int Length;
    public Parsed(Node? list, int length) { List = list; Length = length; }
}

struct ParseError
{
    public string? Message;
    public int Position;
    public ParseError(string? message, int position) { Message = message; Position = position; }
}

union ParseResult(Parsed, ParseError);

static class Program
{
    static ParseResult Parse(string text)
    {
        if (text.Length == 0) { return new ParseError(null, 0); }
        Node? list = null;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c < '0' || c > '9') { return new ParseError($"'{c}' is no digit", i); }
            list = new Node(c - '0', list);
        }

        return new Parsed(list, text.Length);
    }

    static Node? ListOf(ParseResult result)
    {
        switch (result)
        {
            case Parsed parsed:
                return parsed.List;
            case ParseError error:
                Console.WriteLine($"error at {error.Position}: {error.Message ?? "nothing there"}");
                return null;
            default:
                return null;
        }
    }

    static bool TryParse(string text, out Node? list, out string? message)
    {
        ParseResult result = Parse(text);
        if (result is ParseError error)
        {
            list = null;
            message = error.Message;
            return false;
        }

        message = null;
        list = result is Parsed parsed ? parsed.List : null;
        return true;
    }

    static ParseResult AndThen(ParseResult first, string text)
    {
        if (first is not Parsed parsed) { return first; }
        ParseResult second = Parse(text);
        if (second is Parsed more)
        {
            Node? last = more.List;
            if (last != null)
            {
                last.Next = parsed.List;
                more.Length += parsed.Length;
                more.List = last;
            }

            return more;
        }

        return second;
    }

    static string Show(Node? list)
    {
        string text = "";
        while (list != null)
        {
            text += list.Value;
            var next = list.Next;
            list = next;
        }

        return text + ".";
    }

    static void Main()
    {
        Console.WriteLine(Show(ListOf(Parse("123"))));
        Console.WriteLine(Show(ListOf(Parse("12x"))));
        Console.WriteLine(Show(ListOf(Parse(""))));
        Console.WriteLine($"{TryParse("45", out var list, out var message)} {Show(list)} {message ?? "fine"}");
        Console.WriteLine($"{TryParse("4y", out list, out message)} {Show(list)} {message ?? "fine"}");
        Console.WriteLine(Show(ListOf(AndThen(Parse("12"), "3"))));
        Console.WriteLine(Show(ListOf(AndThen(Parse("1a"), "3"))));
        Console.WriteLine(Show(ListOf(AndThen(Parse("12"), "b"))));
        var result = AndThen(Parse("12"), "7");
        Console.WriteLine(result is Parsed parsed ? parsed.Length : -1);
    }
}
