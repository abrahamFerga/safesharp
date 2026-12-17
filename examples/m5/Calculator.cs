using System;

namespace Calculator;

// Reads one expression per line from the input and writes its value, for example "2 * (3 + 4) % 5" gives 4.
internal static class Program
{
    private static int Main()
    {
        var line = new TextBuffer(16);
        int failures = 0;
        while (ReadLine(ref line))
        {
            if (line.Length == 0)
            {
                continue;
            }

            var parser = new Parser(Tokenizer.Tokenize(in line));
            long value = parser.ParseAll();
            if (parser.Error == ParseError.None)
            {
                Console.WriteLine($"= {value}");
            }
            else
            {
                Console.WriteLine($"error: {Describe(parser.Error)} at column {parser.ErrorColumn}");
                failures++;
            }
        }

        return failures;
    }

    // The buffer keeps its memory from line to line.
    private static bool ReadLine(ref TextBuffer line)
    {
        line.Clear();
        int next = Console.Read();
        if (next < 0)
        {
            return false;
        }

        while (next >= 0 && next != '\n')
        {
            if (next != '\r')
            {
                line.Append((char)next);
            }

            next = Console.Read();
        }

        return true;
    }

    private static string Describe(ParseError error)
    {
        switch (error)
        {
            case ParseError.UnexpectedCharacter:
                return "unexpected character";
            case ParseError.ExpectedValue:
                return "expected a number or '('";
            case ParseError.ExpectedClose:
                return "expected ')'";
            case ParseError.DivisionByZero:
                return "division by zero";
            default:
                return "expected an operator";
        }
    }
}

internal sealed class TextBuffer
{
    private char[] characters;

    public TextBuffer(int capacity)
    {
        characters = new char[capacity];
    }

    public int Length { get; private set; }

    public char this[int index] => characters[index];

    public void Clear() => Length = 0;

    public void Append(char character)
    {
        if (Length == characters.Length)
        {
            var larger = new char[characters.Length * 2];
            for (int i = 0; i < Length; i++)
            {
                larger[i] = characters[i];
            }

            characters = larger;
        }

        characters[Length++] = character;
    }
}

internal enum TokenKind
{
    End,
    Number,
    Operator,
    Unknown,
}

internal readonly struct Token
{
    public readonly TokenKind Kind;
    public readonly long Value;
    public readonly int Column;

    public Token(TokenKind kind, long value, int column)
    {
        Kind = kind;
        Value = value;
        Column = column;
    }

    public bool Is(char character) => Kind == TokenKind.Operator && Value == character;
}

internal static class Tokenizer
{
    public static Token[] Tokenize(in TextBuffer text)
    {
        // Every token has at least one character, and one more marks the end.
        var tokens = new Token[text.Length + 1];
        int count = 0;
        int position = 0;
        while (position < text.Length)
        {
            char character = text[position];
            if (character == ' ' || character == '\t')
            {
                position++;
                continue;
            }

            int start = position++;
            if (IsDigit(character))
            {
                long value = character - '0';
                while (position < text.Length && IsDigit(text[position]))
                {
                    value = value * 10 + (text[position++] - '0');
                }

                tokens[count++] = new Token(TokenKind.Number, value, start + 1);
            }
            else
            {
                tokens[count++] = new Token(IsOperator(character) ? TokenKind.Operator : TokenKind.Unknown, character, start + 1);
            }
        }

        tokens[count] = new Token(TokenKind.End, 0, text.Length + 1);
        return tokens;
    }

    private static bool IsDigit(char character) => character >= '0' && character <= '9';

    private static bool IsOperator(char character)
    {
        foreach (char known in "+-*/%()")
        {
            if (known == character)
            {
                return true;
            }
        }

        return false;
    }
}

internal enum ParseError
{
    None,
    UnexpectedCharacter,
    ExpectedValue,
    ExpectedClose,
    ExpectedOperator,
    DivisionByZero,
}

internal sealed class Parser
{
    private readonly Token[] tokens;
    private int position;

    public Parser(Token[] tokens)
    {
        this.tokens = tokens;
    }

    public ParseError Error { get; private set; }

    public int ErrorColumn { get; private set; }

    private Token Current => tokens[position];

    public long ParseAll()
    {
        long value = ParseSum();
        if (Current.Kind != TokenKind.End)
        {
            Fail(Current.Kind == TokenKind.Unknown ? ParseError.UnexpectedCharacter : ParseError.ExpectedOperator);
        }

        return value;
    }

    private long ParseSum()
    {
        long value = ParseProduct();
        while (true)
        {
            if (Accept('+'))
            {
                value += ParseProduct();
            }
            else if (Accept('-'))
            {
                value -= ParseProduct();
            }
            else
            {
                return value;
            }
        }
    }

    private long ParseProduct()
    {
        long value = ParseFactor();
        while (Current.Is('*') || Current.Is('/') || Current.Is('%'))
        {
            var operation = Current;
            position++;
            long right = ParseFactor();
            if (operation.Is('*'))
            {
                value *= right;
            }
            else if (right == 0)
            {
                Fail(ParseError.DivisionByZero);
                return 0;
            }
            else
            {
                value = operation.Is('/') ? value / right : value % right;
            }
        }

        return value;
    }

    private long ParseFactor()
    {
        if (Accept('-'))
        {
            return -ParseFactor();
        }

        if (Accept('('))
        {
            long inner = ParseSum();
            if (!Accept(')'))
            {
                Fail(ParseError.ExpectedClose);
            }

            return inner;
        }

        if (Current.Kind == TokenKind.Number)
        {
            return tokens[position++].Value;
        }

        Fail(Current.Kind == TokenKind.Unknown ? ParseError.UnexpectedCharacter : ParseError.ExpectedValue);
        return 0;
    }

    private bool Accept(char character)
    {
        if (!Current.Is(character))
        {
            return false;
        }

        position++;
        return true;
    }

    // Only the first error counts.
    private void Fail(ParseError error)
    {
        if (Error == ParseError.None)
        {
            Error = error;
            ErrorColumn = Current.Column;
        }
    }
}
