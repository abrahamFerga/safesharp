using SafeSharp;

namespace JsonFormat;

internal enum TokenKind
{
    End,
    OpenBrace,
    CloseBrace,
    OpenBracket,
    CloseBracket,
    Colon,
    Comma,
    String,
    Number,
    Word,
}

internal readonly struct Token
{
    public Token(TokenKind kind, Position position, int length)
    {
        Kind = kind;
        Position = position;
        Length = length;
    }

    public TokenKind Kind { get; }

    public Position Position { get; }

    public int Length { get; }
}

// Divides the input into tokens. It keeps one line at a time, because no token of JSON contains a line end.
internal sealed class Lexer
{
    private readonly Input _input;
    private string _line;
    private int _lineNumber = 1;
    private int _index;

    public Lexer(Input input)
    {
        _input = input;
        _line = _input.NextLine() ?? "";
        if (_line.Length > 0 && _line[0] == '\uFEFF')
        {
            _line = _line.Substring(1); // The byte order mark that some editors write.
        }
    }

    public Result<Token, JsonError> Next()
    {
        if (!SkipWhiteSpace())
        {
            return EndToken(TokenKind.End, _index);
        }

        return _line[_index] switch
        {
            '{' => EndToken(TokenKind.OpenBrace, _index + 1),
            '}' => EndToken(TokenKind.CloseBrace, _index + 1),
            '[' => EndToken(TokenKind.OpenBracket, _index + 1),
            ']' => EndToken(TokenKind.CloseBracket, _index + 1),
            ':' => EndToken(TokenKind.Colon, _index + 1),
            ',' => EndToken(TokenKind.Comma, _index + 1),
            '"' => ReadString(),
            '-' or >= '0' and <= '9' => ReadNumber(),
            >= 'a' and <= 'z' or >= 'A' and <= 'Z' => ReadWord(),
            _ => Fail(JsonErrorKind.UnexpectedCharacter, _index),
        };
    }

    // The text of the token that Next returned last.
    public string TextOf(Token token)
    {
        return _line.Substring(token.Position.Column - 1, token.Length);
    }

    // Returns false at the end of the input. The position is then behind the last character of the last line.
    private bool SkipWhiteSpace()
    {
        while (true)
        {
            while (_index < _line.Length && _line[_index] is ' ' or '\t')
            {
                _index++;
            }

            if (_index < _line.Length)
            {
                return true;
            }

            string? next = _input.NextLine();
            if (next == null)
            {
                return false;
            }

            _line = next;
            _lineNumber++;
            _index = 0;
        }
    }

    private Result<Token, JsonError> ReadString()
    {
        int i = _index + 1;
        while (i < _line.Length)
        {
            char c = _line[i];
            if (c == '"')
            {
                return EndToken(TokenKind.String, i + 1);
            }

            if (c < ' ')
            {
                return Fail(JsonErrorKind.ControlCharacter, i);
            }

            if (c == '\\')
            {
                var length = EscapeLength(i);
                if (length.IsNone)
                {
                    return Fail(JsonErrorKind.InvalidEscape, i);
                }

                i += length.Unwrap();
            }
            else
            {
                i++;
            }
        }

        return Fail(JsonErrorKind.UnterminatedString, _index);
    }

    // The length of the escape sequence that starts at this index, if it is valid.
    private Option<int> EscapeLength(int start)
    {
        char c = At(start + 1);
        if (c is '"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't')
        {
            return new Some<int>(2);
        }

        if (c != 'u')
        {
            return new None();
        }

        for (int i = start + 2; i < start + 6; i++)
        {
            if (At(i) is not (>= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F'))
            {
                return new None();
            }
        }

        return new Some<int>(6);
    }

    private Result<Token, JsonError> ReadNumber()
    {
        int start = At(_index) == '-' ? _index + 1 : _index;
        int end = SkipDigits(start);
        if (end == start)
        {
            return Fail(JsonErrorKind.ExpectedDigit, start);
        }

        if (At(start) == '0' && end > start + 1)
        {
            return Fail(JsonErrorKind.LeadingZero, start);
        }

        if (At(end) == '.')
        {
            start = end + 1;
            end = SkipDigits(start);
            if (end == start)
            {
                return Fail(JsonErrorKind.ExpectedDigit, start);
            }
        }

        if (At(end) is 'e' or 'E')
        {
            start = At(end + 1) is '+' or '-' ? end + 2 : end + 1;
            end = SkipDigits(start);
            if (end == start)
            {
                return Fail(JsonErrorKind.ExpectedDigit, start);
            }
        }

        return EndToken(TokenKind.Number, end);
    }

    private Result<Token, JsonError> ReadWord()
    {
        int end = _index;
        while (At(end) is >= 'a' and <= 'z' or >= 'A' and <= 'Z')
        {
            end++;
        }

        return _line.Substring(_index, end - _index) is "true" or "false" or "null"
            ? EndToken(TokenKind.Word, end)
            : Fail(JsonErrorKind.UnknownWord, _index);
    }

    private int SkipDigits(int index)
    {
        while (At(index) is >= '0' and <= '9')
        {
            index++;
        }

        return index;
    }

    // Behind the end of the line, this is a character that no token contains.
    private char At(int index)
    {
        return index < _line.Length ? _line[index] : '\0';
    }

    private Result<Token, JsonError> EndToken(TokenKind kind, int end)
    {
        var token = new Token(kind, new Position(_lineNumber, _index + 1), end - _index);
        _index = end;
        return new Ok<Token>(token);
    }

    private Result<Token, JsonError> Fail(JsonErrorKind kind, int index)
    {
        return new Err<JsonError>(new JsonError(kind, new Position(_lineNumber, index + 1)));
    }
}
