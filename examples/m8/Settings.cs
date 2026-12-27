using System;
using System.Collections.Generic;
using System.Text;
using SafeSharp;

namespace Settings;

// Each line of the input is a JSON value. The program says what is in it, or what is wrong with it, and then looks up some
// settings, of which later ones win. It shows how to handle errors without exceptions: the parser returns either a tree
// or an error, and an error has the details that its message needs. Numbers have no exponent here.
internal static class Program
{
    private static int Main()
    {
        var documents = new Documents();
        int number = 0;
        int failed = 0;
        string? line = Console.ReadLine();
        while (line != null)
        {
            number++;
            var parsed = new Parser(line).Parse();
            Console.WriteLine($"line {number}: {Describe(in parsed)}");
            if (parsed.IsErr)
            {
                failed++;
            }
            else
            {
                documents.Add(parsed.Unwrap()); // Takes the tree out of the result.
            }

            line = Console.ReadLine();
        }

        Show("host", documents.Find("host"));
        Show("port", documents.Find("port"));
        Show("user", documents.Find("user"));
        return failed == 0 ? 0 : 1;
    }

    // Only looks at the result, which stays with the caller.
    private static string Describe(in Result<JsonValue, JsonError> parsed)
    {
        return parsed switch
        {
            Ok<JsonValue> ok => $"{ok.Value.Count()} values, {ok.Value.ToText()}",
            Err<JsonError> err => $"error, {err.Error.Message()}",
        };
    }

    private static void Show(string name, Option<string> setting)
    {
        if (setting is Some<string> some)
        {
            Console.WriteLine($"{name} = {some.Value}");
        }
        else
        {
            Console.WriteLine($"{name} is not set");
        }
    }
}

internal sealed class Documents
{
    private readonly List<JsonValue> _all = new List<JsonValue>();

    public void Add(JsonValue document)
    {
        _all.Add(document);
    }

    public Option<string> Find(string name)
    {
        for (int i = _all.Count - 1; i >= 0; i--)
        {
            var found = _all[i].Find(name);
            if (found != null)
            {
                return new Some<string>(found.ToText());
            }
        }

        return new None();
    }
}

// One struct for each kind of error. Texts have a '?', because the default value of a struct has none. Columns start at 1.
internal readonly struct UnexpectedEnd
{
    public UnexpectedEnd(string expected)
    {
        Expected = expected;
    }

    public string? Expected { get; }
}

internal readonly struct UnexpectedCharacter
{
    public UnexpectedCharacter(int column, char found, string expected)
    {
        Column = column;
        Found = found;
        Expected = expected;
    }

    public int Column { get; }

    public char Found { get; }

    public string? Expected { get; }
}

internal readonly struct UnknownWord
{
    public UnknownWord(int column, string word)
    {
        Column = column;
        Word = word;
    }

    public int Column { get; }

    public string? Word { get; }
}

internal readonly struct RepeatedName
{
    public RepeatedName(string name)
    {
        Name = name;
    }

    public string? Name { get; }
}

internal readonly struct TooDeep
{
}

internal union JsonError(UnexpectedEnd, UnexpectedCharacter, UnknownWord, RepeatedName, TooDeep)
{
    public readonly string Message()
    {
        return this switch
        {
            UnexpectedEnd end => $"the line ends, but {end.Expected} is missing",
            UnexpectedCharacter wrong => $"column {wrong.Column} has '{wrong.Found}' instead of {wrong.Expected}",
            UnknownWord unknown => $"'{unknown.Word}' in column {unknown.Column} needs quotes",
            RepeatedName repeated => $"{repeated.Name} is there twice",
            TooDeep => $"there are more than {Parser.MaxDepth} levels",
        };
    }
}

internal sealed class Member
{
    public readonly string Name; // With its quotes.
    public readonly JsonValue Value;

    public Member(string name, JsonValue value)
    {
        Name = name;
        Value = value;
    }
}

// An array has items and an object has members. Everything else is a text, as it was in the input.
internal sealed class JsonValue
{
    private readonly string? _text;
    private readonly List<JsonValue>? _items;
    private readonly List<Member>? _members;

    public JsonValue(string text)
    {
        _text = text;
    }

    public JsonValue(List<JsonValue> items)
    {
        _items = items;
    }

    public JsonValue(List<Member> members)
    {
        _members = members;
    }

    // How many texts are in the value.
    public int Count()
    {
        int count = _text == null ? 0 : 1;
        if (_items != null)
        {
            foreach (var item in _items)
            {
                count += item.Count();
            }
        }

        if (_members != null)
        {
            foreach (var member in _members)
            {
                count += member.Value.Count();
            }
        }

        return count;
    }

    public JsonValue? Find(string name)
    {
        if (_members != null)
        {
            string quoted = $"\"{name}\"";
            for (int i = 0; i < _members.Count; i++)
            {
                if (_members[i].Name == quoted)
                {
                    return _members[i].Value;
                }
            }
        }

        return null;
    }

    public string ToText()
    {
        var text = new StringBuilder();
        Write(ref text);
        return text.ToString();
    }

    private void Write(ref StringBuilder text)
    {
        if (_text != null)
        {
            text.Append(_text);
        }

        if (_items != null)
        {
            string before = "[";
            foreach (var item in _items)
            {
                text.Append(before);
                item.Write(ref text);
                before = ", ";
            }

            text.Append(_items.Count == 0 ? "[]" : "]");
        }

        if (_members != null)
        {
            string before = "{";
            foreach (var member in _members)
            {
                text.Append($"{before}{member.Name}: ");
                member.Value.Write(ref text);
                before = ", ";
            }

            text.Append(_members.Count == 0 ? "{}" : "}");
        }
    }
}

// Recursive descent. Each method starts at the first character of what it reads, and ends behind it.
internal sealed class Parser
{
    public const int MaxDepth = 20;

    private readonly string _line;
    private int _next;

    public Parser(string line)
    {
        _line = line;
    }

    public Result<JsonValue, JsonError> Parse()
    {
        SkipSpace();
        var value = ParseValue(1);
        SkipSpace();
        if (value.IsOk && _next < _line.Length)
        {
            return Unexpected("the end of the line");
        }

        return value;
    }

    private Result<JsonValue, JsonError> ParseValue(int depth)
    {
        if (depth > MaxDepth)
        {
            return new Err<JsonError>(new TooDeep());
        }

        switch (Current())
        {
            case '[':
                return ParseArray(depth);
            case '{':
                return ParseObject(depth);
            case '"':
                return ParseText();
            default:
                return ParseWord();
        }
    }

    private Result<JsonValue, JsonError> ParseText()
    {
        var text = ParseString();
        if (text.IsErr)
        {
            return new Err<JsonError>(text.UnwrapErr()); // The same error, in a result of another type.
        }

        return new Ok<JsonValue>(new JsonValue(text.Unwrap()));
    }

    private Result<JsonValue, JsonError> ParseArray(int depth)
    {
        var items = new List<JsonValue>();
        _next++;
        SkipSpace();
        while (Current() != ']')
        {
            if (items.Count > 0 && !Skip(','))
            {
                return Unexpected("',' or ']'");
            }

            var item = ParseValue(depth + 1);
            if (item.IsErr)
            {
                return item;
            }

            items.Add(item.Unwrap());
            SkipSpace();
        }

        _next++;
        return new Ok<JsonValue>(new JsonValue(items));
    }

    private Result<JsonValue, JsonError> ParseObject(int depth)
    {
        var members = new List<Member>();
        var names = new HashSet<string>();
        _next++;
        SkipSpace();
        while (Current() != '}')
        {
            if (members.Count > 0 && !Skip(','))
            {
                return Unexpected("',' or '}'");
            }

            var parsedName = ParseString();
            if (parsedName.IsErr)
            {
                return new Err<JsonError>(parsedName.UnwrapErr());
            }

            string name = parsedName.Unwrap();
            if (!names.Add(name))
            {
                return new Err<JsonError>(new RepeatedName(name));
            }

            SkipSpace();
            if (!Skip(':'))
            {
                return Unexpected("':'");
            }

            var value = ParseValue(depth + 1);
            if (value.IsErr)
            {
                return value;
            }

            members.Add(new Member(name, value.Unwrap()));
            SkipSpace();
        }

        _next++;
        return new Ok<JsonValue>(new JsonValue(members));
    }

    // Keeps the quotes and the escape sequences as they are.
    private Result<string, JsonError> ParseString()
    {
        if (Current() != '"')
        {
            return new Err<JsonError>(ErrorHere("a name in quotes"));
        }

        int start = _next;
        _next++;
        while (Current() != '"')
        {
            _next += Current() == '\\' ? 2 : 1;
            if (_next >= _line.Length)
            {
                return new Err<JsonError>(new UnexpectedEnd("a quote"));
            }
        }

        _next++;
        return new Ok<string>(_line.Substring(start, _next - start));
    }

    // A number, true, false or null.
    private Result<JsonValue, JsonError> ParseWord()
    {
        int start = _next;
        bool isNumber = true;
        while (IsPartOfWord(Current()))
        {
            isNumber = isNumber && Current() is >= '0' and <= '9' or '-' or '.';
            _next++;
        }

        if (_next == start)
        {
            return Unexpected("a value");
        }

        string word = _line.Substring(start, _next - start);
        if (!isNumber && word is not ("true" or "false" or "null"))
        {
            return new Err<JsonError>(new UnknownWord(start + 1, word));
        }

        return new Ok<JsonValue>(new JsonValue(word));
    }

    private static bool IsPartOfWord(char c)
    {
        return c is >= '0' and <= '9' or >= 'a' and <= 'z' or >= 'A' and <= 'Z' or '-' or '.';
    }

    private Result<JsonValue, JsonError> Unexpected(string expected)
    {
        return new Err<JsonError>(ErrorHere(expected));
    }

    private JsonError ErrorHere(string expected)
    {
        if (_next >= _line.Length)
        {
            return new UnexpectedEnd(expected);
        }

        return new UnexpectedCharacter(_next + 1, _line[_next], expected);
    }

    // Behind the end of the line, a character that is in no JSON.
    private char Current()
    {
        return _next < _line.Length ? _line[_next] : '\0';
    }

    private bool Skip(char expected)
    {
        if (Current() != expected)
        {
            return false;
        }

        _next++;
        SkipSpace();
        return true;
    }

    private void SkipSpace()
    {
        while (Current() is ' ' or '\t')
        {
            _next++;
        }
    }
}
