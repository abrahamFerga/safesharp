using System;
using SafeSharp;

sealed class Number { public int Value; public Number(int value) { Value = value; } }

sealed class Sum
{
    public Expression Left;
    public Expression Right;
    public Sum(Expression left, Expression right) { Left = left; Right = right; }
}

union Expression(Number, Sum);

struct Wrong { public char Found; public Wrong(char found) { Found = found; } }

struct TooShort { public string? Missing; public TooShort(string missing) { Missing = missing; } }

union Problem(Wrong, TooShort);

static class Program
{
    static Result<Expression, Problem> Parse(string text, int start)
    {
        if (start == text.Length) { return new Err<Problem>(new TooShort("a digit")); }
        char c = text[start];
        if (c is < '0' or > '9') { return new Err<Problem>(new Wrong(c)); }
        Expression left = new Number(c - '0');
        if (start + 1 == text.Length) { return new Ok<Expression>(left); }
        if (text[start + 1] != '+') { return new Err<Problem>(new Wrong(text[start + 1])); }
        var right = Parse(text, start + 2);
        if (right is not Ok<Expression> ok) { return right; }
        return new Ok<Expression>(new Sum(left, ok.Value));
    }

    static int Evaluate(in Expression expression)
    {
        if (expression is Number number) { return number.Value; }
        if (expression is Sum sum) { return Evaluate(in sum.Left) + Evaluate(in sum.Right); }
        return 0;
    }

    static string Describe(Problem problem) => problem switch { Wrong wrong => $"wrong '{wrong.Found}'", TooShort end => $"{end.Missing} is missing" };

    static void Main()
    {
        foreach (string text in new string[] { "7", "1+2+3", "1+", "1-2", "1+x", "" })
        {
            var result = Parse(text, 0);
            if (result.IsErr) { Console.WriteLine(Describe(result.UnwrapErr())); continue; }
            Expression expression = result.Unwrap();
            Console.WriteLine(Evaluate(in expression));
        }

        // A pattern in the content of a pattern.
        var other = Parse("4+5", 0);
        if (other is Ok<Expression> ok && ok.Value is Sum sum)
        {
            sum.Left = new Number(50);
            Console.WriteLine(Evaluate(in sum.Left));
        }

        if (other.Unwrap() is Sum taken) { Console.WriteLine(Evaluate(in taken.Left) + Evaluate(in taken.Right)); }
        if (Parse("6", 0) is Ok<Expression> six && six.Value is Number number) { Console.WriteLine(number.Value); }
    }
}
