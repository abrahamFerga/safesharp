using System;
using SafeSharp;

// Parses trees such as (1 (2 . .) .), where a dot is no tree.
sealed class Tree
{
    public int Value;
    public Tree? Left;
    public Tree? Right;
    public Tree(int value, Tree? left, Tree? right) { Value = value; Left = left; Right = right; }
    public int Sum() => Value + (Left == null ? 0 : Left.Sum()) + (Right == null ? 0 : Right.Sum());
    public int Depth() => 1 + Math.Max(Left == null ? 0 : Left.Depth(), Right == null ? 0 : Right.Depth());
}

readonly struct ParseError
{
    public readonly int Position;
    public readonly string? Expected;
    public ParseError(int position, string expected) { Position = position; Expected = expected; }
}

sealed class Parser
{
    private readonly string _text;
    private int _next;
    public Parser(string text) { _text = text; }

    public Result<Tree, ParseError> Parse()
    {
        var tree = ParseTree();
        if (tree.IsOk && _next < _text.Length) { return Expected("the end"); }
        return tree;
    }

    private Result<Tree, ParseError> ParseTree()
    {
        if (!Skip('(')) { return Expected("'('"); }
        var value = ParseNumber();
        if (value.IsErr) { return new Err<ParseError>(value.UnwrapErr()); }
        var left = ParseChild();
        if (left is Err<ParseError> error) { return error; }
        var right = ParseChild();
        if (right.IsErr) { return new Err<ParseError>(right.UnwrapErr()); }
        if (!Skip(')')) { return Expected("')'"); }
        return new Ok<Tree>(new Tree(value.Unwrap(), left.Unwrap(), right.Unwrap()));
    }

    // No tree is fine here, so the value can be null.
    private Result<Tree?, ParseError> ParseChild()
    {
        if (Skip('.')) { return new Ok<Tree?>(null); }
        var tree = ParseTree();
        if (tree.IsErr) { return new Err<ParseError>(tree.UnwrapErr()); }
        return new Ok<Tree?>(tree.Unwrap());
    }

    private Result<int, ParseError> ParseNumber()
    {
        int start = _next;
        int value = 0;
        while (_next < _text.Length && _text[_next] is >= '0' and <= '9')
        {
            value = value * 10 + (_text[_next] - '0');
            _next++;
        }

        if (_next == start) { return new Err<ParseError>(new ParseError(_next, "a number")); }
        SkipSpace();
        return new Ok<int>(value);
    }

    private Err<ParseError> Expected(string what) => new Err<ParseError>(new ParseError(_next, what));

    private bool Skip(char c)
    {
        if (_next == _text.Length || _text[_next] != c) { return false; }
        _next++;
        SkipSpace();
        return true;
    }

    private void SkipSpace()
    {
        while (_next < _text.Length && _text[_next] == ' ') { _next++; }
    }
}

static class Program
{
    static string Describe(in Result<Tree, ParseError> result) => result switch
    {
        Ok<Tree> ok => $"sum {ok.Value.Sum()}, depth {ok.Value.Depth()}",
        Err<ParseError> err => $"{err.Error.Expected} expected at {err.Error.Position}",
    };

    static int Main()
    {
        Tree? all = null;
        int failed = 0;
        foreach (string text in new string[] { "(1 . .)", "(1 (2 . .) (3 (4 . .) .))", "", "(", "(1 (2 . x) .)", "(1 . .", "(1 . .) .", "(7 (x . .) .)" })
        {
            var result = new Parser(text).Parse();
            Console.WriteLine($"{text}: {Describe(in result)}");
            if (result.IsErr) { failed++; continue; }
            all = new Tree(100, all, result.Unwrap());
        }

        Console.WriteLine(all == null ? 0 : all.Sum());
        return failed;
    }
}
