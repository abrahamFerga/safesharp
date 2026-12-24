using System.Collections.Generic;

namespace JsonFormat;

// Builds the tree of the input by recursive descent. A method that returns null has set Error.
internal sealed class Parser
{
    // Each level is a call, so the limit keeps the program from running out of stack.
    public const int MaxDepth = 512;

    private readonly Lexer _lexer;
    private Token _token;

    public Parser(Input input)
    {
        _lexer = new Lexer(input);
    }

    public JsonError Error { get; private set; }

    public JsonValue? Parse()
    {
        if (!Advance())
        {
            return null;
        }

        var value = ParseValue(1);
        if (value == null || !Advance())
        {
            return null;
        }

        return _token.Kind == TokenKind.End ? value : Fail(JsonErrorKind.ExpectedEnd);
    }

    // The value starts with the current token. Afterwards, the current token is the last one of the value.
    private JsonValue? ParseValue(int depth)
    {
        switch (_token.Kind)
        {
            case TokenKind.String:
            case TokenKind.Number:
            case TokenKind.Word:
                return new JsonValue(_lexer.TextOf(_token));
            case TokenKind.OpenBracket:
                return depth > MaxDepth ? Fail(JsonErrorKind.TooDeep) : ParseArray(depth);
            case TokenKind.OpenBrace:
                return depth > MaxDepth ? Fail(JsonErrorKind.TooDeep) : ParseObject(depth);
            default:
                return Fail(JsonErrorKind.ExpectedValue);
        }
    }

    private JsonValue? ParseArray(int depth)
    {
        var items = new List<JsonValue>();
        if (!Advance())
        {
            return null;
        }

        if (_token.Kind == TokenKind.CloseBracket)
        {
            return new JsonValue(items);
        }

        while (true)
        {
            var item = ParseValue(depth + 1);
            if (item == null || !Advance())
            {
                return null;
            }

            items.Add(item);
            if (_token.Kind == TokenKind.CloseBracket)
            {
                return new JsonValue(items);
            }

            if (_token.Kind != TokenKind.Comma)
            {
                return Fail(JsonErrorKind.ExpectedCommaOrBracket);
            }

            if (!Advance())
            {
                return null;
            }
        }
    }

    private JsonValue? ParseObject(int depth)
    {
        var members = new List<JsonMember>();
        if (!Advance())
        {
            return null;
        }

        if (_token.Kind == TokenKind.CloseBrace)
        {
            return new JsonValue(members);
        }

        while (true)
        {
            if (_token.Kind != TokenKind.String)
            {
                return Fail(JsonErrorKind.ExpectedName);
            }

            string name = _lexer.TextOf(_token);
            if (!Advance())
            {
                return null;
            }

            if (_token.Kind != TokenKind.Colon)
            {
                return Fail(JsonErrorKind.ExpectedColon);
            }

            if (!Advance())
            {
                return null;
            }

            var value = ParseValue(depth + 1);
            if (value == null || !Advance())
            {
                return null;
            }

            members.Add(new JsonMember(name, value));
            if (_token.Kind == TokenKind.CloseBrace)
            {
                return new JsonValue(members);
            }

            if (_token.Kind != TokenKind.Comma)
            {
                return Fail(JsonErrorKind.ExpectedCommaOrBrace);
            }

            if (!Advance())
            {
                return null;
            }
        }
    }

    private bool Advance()
    {
        var next = _lexer.Next();
        if (next.IsErr)
        {
            Error = next.UnwrapErr();
            return false;
        }

        _token = next.Unwrap();
        return true;
    }

    // The current token does not fit. If it is the end of the input, that is the better explanation.
    private JsonValue? Fail(JsonErrorKind kind)
    {
        Error = new JsonError(_token.Kind == TokenKind.End ? JsonErrorKind.UnexpectedEnd : kind, _token.Position);
        return null;
    }
}
