using System;
using SafeSharp;

public enum ParseError { Empty = 1, NotADigit, TooLarge }
public enum ConfigError { MissingPort = 1, BadPort }

public static class Program
{
    public static int Main()
    {
        Show(Port("8080"));
        Show(Port(""));
        Show(Port("80a"));
        Show(Port("70000"));
        Option<int> first = FirstDigit("ab3c");
        Option<int> none = FirstDigit("abc");
        Console.WriteLine($"{first.IsSome} {first.Unwrap()} {none.IsNone}");
        return 0;
    }

    static void Show(Result<ushort, ConfigError> port)
    {
        string text = port switch
        {
            Ok<ushort> ok => ok.Value.ToString(),
            Err<ConfigError> err => err.Error == ConfigError.MissingPort ? "missing port" : "bad port",
        };
        Console.WriteLine(text);
    }

    static Result<int, ParseError> Digit(char c)
    {
        if (c < '0' || c > '9') return new Err<ParseError>(ParseError.NotADigit);
        return new Ok<int>(c - '0');
    }

    static Result<int, ParseError> Number(string text)
    {
        if (text.Length == 0) return new Err<ParseError>(ParseError.Empty);
        int sum = 0;
        foreach (char c in text)
        {
            var digit = Digit(c);
            if (digit.IsErr) return digit; // Rust: let d = digit(c)?;
            if (sum > 214748363) return new Err<ParseError>(ParseError.TooLarge);
            sum = sum * 10 + digit.Unwrap();
        }
        return new Ok<int>(sum);
    }

    static Result<ushort, ConfigError> Port(string text)
    {
        var number = Number(text);
        if (number.IsErr)
        {
            var error = number.UnwrapErr() == ParseError.Empty ? ConfigError.MissingPort : ConfigError.BadPort;
            return new Err<ConfigError>(error); // Rust: .map_err(...)?
        }
        int value = number.Unwrap();
        if (value > 65535) return new Err<ConfigError>(ConfigError.BadPort);
        return new Ok<ushort>((ushort)value);
    }

    static Option<int> FirstDigit(string text)
    {
        foreach (char c in text)
        {
            if (c >= '0' && c <= '9') return new Some<int>(c - '0');
        }
        return new None();
    }
}
