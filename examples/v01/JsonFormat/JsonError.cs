namespace JsonFormat;

// Lines and columns start at 1. A column is a UTF-16 unit.
internal readonly struct Position
{
    public Position(int line, int column)
    {
        Line = line;
        Column = column;
    }

    public int Line { get; }

    public int Column { get; }
}

internal enum JsonErrorKind
{
    None,
    UnexpectedEnd,
    UnexpectedCharacter,
    UnknownWord,
    UnterminatedString,
    ControlCharacter,
    InvalidEscape,
    LeadingZero,
    ExpectedDigit,
    ExpectedValue,
    ExpectedName,
    ExpectedColon,
    ExpectedCommaOrBracket,
    ExpectedCommaOrBrace,
    ExpectedEnd,
    TooDeep,
}

internal readonly struct JsonError
{
    public JsonError(JsonErrorKind kind, Position position)
    {
        Kind = kind;
        Position = position;
    }

    public JsonErrorKind Kind { get; }

    public Position Position { get; }

    public string Message => Kind switch
    {
        JsonErrorKind.UnexpectedEnd => "the input ends too early",
        JsonErrorKind.UnexpectedCharacter => "this character can only be inside a string",
        JsonErrorKind.UnknownWord => "only true, false and null can be written without quotes",
        JsonErrorKind.UnterminatedString => "this string has no closing quote on its line",
        JsonErrorKind.ControlCharacter => "a control character in a string must be written as an escape sequence",
        JsonErrorKind.InvalidEscape => "this is not a valid escape sequence",
        JsonErrorKind.LeadingZero => "a number cannot start with an extra 0",
        JsonErrorKind.ExpectedDigit => "a digit is expected here",
        JsonErrorKind.ExpectedValue => "a value is expected here",
        JsonErrorKind.ExpectedName => "a name in double quotes is expected here",
        JsonErrorKind.ExpectedColon => "':' is expected here",
        JsonErrorKind.ExpectedCommaOrBracket => "',' or ']' is expected here",
        JsonErrorKind.ExpectedCommaOrBrace => "',' or '}' is expected here",
        JsonErrorKind.ExpectedEnd => "the input must end after the first value",
        JsonErrorKind.TooDeep => $"arrays and objects can be nested {Parser.MaxDepth} levels deep at most",
        _ => "no error",
    };
}
