using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Text;

namespace Formulas;

// Reads a formula with 'x' in each line, such as "3*x*x + 2*x", and writes its derivative and the values of both for some x.
// A formula is a tree of objects behind one interface. Each class knows what to do with itself, and Simplify looks at the classes.
internal static class Program
{
    private static int Main()
    {
        int failures = 0;
        int nodes = 0;
        for (string? line = Console.ReadLine(); line != null; line = Console.ReadLine())
        {
            var parser = new Parser(line);
            IFormula? parsed = parser.ParseAll();
            if (parsed == null)
            {
                Console.WriteLine($"error at column {parser.Position + 1}");
                failures++;
                continue;
            }

            IFormula formula = Simplifier.Simplify(parsed);
            IFormula derived = Simplifier.Simplify(formula.Derive());
            Console.WriteLine($"{TextOf(in formula)}  =>  {TextOf(in derived)}");
            for (int x = -1; x <= 2; x++)
            {
                Console.WriteLine($"  x = {x}: {formula.Evaluate(x)}, {derived.Evaluate(x)}");
            }

            nodes += Count(in formula) + Count(in derived);
        }

        Console.WriteLine($"{nodes} nodes");
        return failures;
    }

    private static string TextOf(in IFormula formula)
    {
        var text = new StringBuilder();
        formula.Write(ref text);
        return text.ToString();
    }

    // Looks at the class behind the interface without taking the object.
    private static int Count(in IFormula formula)
    {
        switch (formula)
        {
            case Sum sum:
                int count = 1;
                foreach (IFormula term in sum.Terms)
                {
                    count += Count(in term);
                }

                return count;
            case Product product:
                return 1 + Count(in product.Left) + Count(in product.Right);
            default:
                return 1;
        }
    }
}

internal interface IFormula
{
    [Pure]
    long Evaluate(long x);

    // A new formula. It shares nothing with this one, because every object has one owner.
    [Pure]
    IFormula Derive();

    [Pure]
    IFormula Copy();

    [Pure]
    void Write(ref StringBuilder text);
}

internal sealed class Number : IFormula
{
    public readonly long Value;

    public Number(long value)
    {
        Value = value;
    }

    public long Evaluate(long x) => Value;

    public IFormula Derive() => new Number(0);

    public IFormula Copy() => new Number(Value);

    public void Write(ref StringBuilder text)
    {
        text.Append(Value);
    }
}

internal sealed class Variable : IFormula
{
    public long Evaluate(long x) => x;

    public IFormula Derive() => new Number(1);

    public IFormula Copy() => new Variable();

    public void Write(ref StringBuilder text)
    {
        text.Append('x');
    }
}

internal sealed class Sum : IFormula
{
    public readonly List<IFormula> Terms = new();

    public long Evaluate(long x)
    {
        long sum = 0;
        foreach (IFormula term in Terms)
        {
            sum += term.Evaluate(x);
        }

        return sum;
    }

    public IFormula Derive()
    {
        var derived = new Sum();
        foreach (IFormula term in Terms)
        {
            derived.Terms.Add(term.Derive());
        }

        return derived;
    }

    public IFormula Copy()
    {
        var copy = new Sum();
        foreach (IFormula term in Terms)
        {
            copy.Terms.Add(term.Copy());
        }

        return copy;
    }

    public void Write(ref StringBuilder text)
    {
        text.Append('(');
        for (int i = 0; i < Terms.Count; i++)
        {
            text.Append(i == 0 ? "" : " + ");
            Terms[i].Write(ref text);
        }

        text.Append(')');
    }
}

internal sealed class Product : IFormula
{
    public readonly IFormula Left;
    public readonly IFormula Right;

    public Product(IFormula left, IFormula right)
    {
        Left = left;
        Right = right;
    }

    public long Evaluate(long x) => Left.Evaluate(x) * Right.Evaluate(x);

    public IFormula Derive()
    {
        var derived = new Sum();
        derived.Terms.Add(new Product(Left.Derive(), Right.Copy()));
        derived.Terms.Add(new Product(Left.Copy(), Right.Derive()));
        return derived;
    }

    public IFormula Copy() => new Product(Left.Copy(), Right.Copy());

    public void Write(ref StringBuilder text)
    {
        Left.Write(ref text);
        text.Append('*');
        Right.Write(ref text);
    }
}

internal static class Simplifier
{
    // Takes the formula. What is simple already comes back as the same object.
    public static IFormula Simplify(IFormula formula)
    {
        if (formula is Sum sum)
        {
            return SimplifySum(in sum);
        }

        if (formula is Product product)
        {
            return SimplifyProduct(in product);
        }

        return formula;
    }

    private static IFormula SimplifySum(in Sum sum)
    {
        long known = 0;
        var simple = new Sum();
        foreach (IFormula term in sum.Terms)
        {
            Add(Simplify(term.Copy()), ref simple, ref known);
        }

        if (simple.Terms.Count == 0)
        {
            return new Number(known);
        }

        if (known != 0)
        {
            simple.Terms.Add(new Number(known));
        }

        return simple.Terms.Count == 1 ? simple.Terms[0].Copy() : simple;
    }

    // The terms of a sum in a sum are terms of the outer one, and all numbers become one.
    private static void Add(IFormula term, ref Sum sum, ref long known)
    {
        if (term is Number number)
        {
            known += number.Value;
        }
        else if (term is Sum inner)
        {
            foreach (IFormula part in inner.Terms)
            {
                Add(part.Copy(), ref sum, ref known);
            }
        }
        else
        {
            sum.Terms.Add(term);
        }
    }

    private static IFormula SimplifyProduct(in Product product)
    {
        IFormula left = Simplify(product.Left.Copy());
        IFormula right = Simplify(product.Right.Copy());
        if (left is Number a && right is Number b)
        {
            return new Number(a.Value * b.Value);
        }

        if (IsNumber(in left, 0) || IsNumber(in right, 0))
        {
            return new Number(0);
        }

        if (IsNumber(in left, 1))
        {
            return right;
        }

        return IsNumber(in right, 1) ? left : new Product(left, right);
    }

    private static bool IsNumber(in IFormula formula, long value) => formula is Number number && number.Value == value;
}

// A sum of products of numbers, 'x' and sums in parentheses.
internal sealed class Parser
{
    private readonly string _text;

    public Parser(string text)
    {
        _text = text;
    }

    // Where the parser stands, which is the place of the error if there is one.
    public int Position { get; private set; }

    // Null if the text is not a formula.
    public IFormula? ParseAll()
    {
        IFormula? formula = ParseSum();
        SkipSpaces();
        return Position == _text.Length ? formula : null;
    }

    private IFormula? ParseSum()
    {
        var sum = new Sum();
        do
        {
            IFormula? term = ParseProduct();
            if (term == null)
            {
                return null;
            }

            sum.Terms.Add(term);
        }
        while (Accept('+'));
        return sum;
    }

    private IFormula? ParseProduct()
    {
        IFormula? product = ParseValue();
        while (product != null && Accept('*'))
        {
            IFormula? factor = ParseValue();
            if (factor == null)
            {
                return null;
            }

            product = new Product(product, factor);
        }

        return product;
    }

    private IFormula? ParseValue()
    {
        if (Accept('x'))
        {
            return new Variable();
        }

        if (Accept('('))
        {
            IFormula? inner = ParseSum();
            return Accept(')') ? inner : null;
        }

        bool isNegative = Accept('-');
        if (Position == _text.Length || !IsDigit(_text[Position]))
        {
            return null;
        }

        long value = 0;
        while (Position < _text.Length && IsDigit(_text[Position]))
        {
            value = value * 10 + (_text[Position] - '0');
            Position++;
        }

        return new Number(isNegative ? -value : value);
    }

    private static bool IsDigit(char c) => c is >= '0' and <= '9';

    private bool Accept(char expected)
    {
        SkipSpaces();
        if (Position == _text.Length || _text[Position] != expected)
        {
            return false;
        }

        Position++;
        return true;
    }

    private void SkipSpaces()
    {
        while (Position < _text.Length && _text[Position] == ' ')
        {
            Position++;
        }
    }
}
