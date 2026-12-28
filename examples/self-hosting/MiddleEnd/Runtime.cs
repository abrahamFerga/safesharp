using System.Collections.Generic;
using System.Text;

namespace SafeSharp.MiddleEnd;

internal struct RuntimeFunction
{
    public string? Name;

    // The names of the functions that this one needs, with a space between them.
    public string? Needs;
    public string? Text;
    public bool IsUsed;
}

// The runtime functions of one module, which only gets those that it uses: LlvmRuntime.cs of the compiler.
internal sealed class Runtime
{
    private readonly int _use;
    private readonly List<RuntimeFunction> _functions = new();
    private readonly Dictionary<string, int> _positions = new();

    public Runtime(bool isWindows, bool hasThreads)
    {
        IsWindows = isWindows;
        HasThreads = hasThreads;
        _use = (isWindows ? 1 : 2) * (hasThreads ? 4 : 1);
    }

    public bool IsWindows { get; }

    public bool HasThreads { get; }

    public void Add(int uses, string name, string needs, string text)
    {
        if ((uses & _use) != 0)
        {
            _positions.Add(name, _functions.Count);
            _functions.Add(new RuntimeFunction { Name = name, Needs = needs, Text = text });
        }
    }

    // Adds a function and everything that it needs to the module, and returns its symbol.
    public string Use(string name)
    {
        var pending = new Stack<string>();
        pending.Push(name);
        while (pending.TryPop(out string? next))
        {
            int position = _positions[next];
            var function = _functions[position];
            if (!function.IsUsed)
            {
                function.IsUsed = true;
                _functions[position] = function;
                Split(function.Needs ?? "", ref pending);
            }
        }

        return name == "free" ? "@free" : $"@safesharp_{name}";
    }

    private static void Split(string names, ref Stack<string> parts)
    {
        var part = new StringBuilder();
        foreach (char c in names)
        {
            if (c != ' ')
            {
                part.Append(c);
                continue;
            }

            parts.Push(part.ToString());
            part.Clear();
        }

        if (part.Length > 0)
        {
            parts.Push(part.ToString());
        }
    }

    // Adds the function that ends the program for this reason, and returns its symbol.
    public string UseFailure(Failure reason)
    {
        string name = reason switch
        {
            Failure.ArgumentOutOfRange => "argument_out_of_range",
            Failure.InvalidArgument => "invalid_argument",
            Failure.EmptyCollection => "empty_collection",
            Failure.KeyNotFound => "key_not_found",
            Failure.ArithmeticOverflow => "arithmetic_overflow",
            Failure.NotANumber => "not_a_number",
            Failure.NoResultValue => "no_result_value",
            Failure.NoResultError => "no_result_error",
            Failure.NoOptionValue => "no_option_value",
            Failure.UnmatchedValue => "unmatched_value",
            Failure.InvalidFormat => "invalid_format",
            _ => "thrown",
        };
        Use(name);
        return $"@safesharp_fail_{name}";
    }

    public bool IsUsed(string name) => _positions.TryGetValue(name, out int position) && _functions[position].IsUsed;

    public void Write(ref StringBuilder text)
    {
        foreach (var function in _functions)
        {
            if (function.IsUsed)
            {
                text.Append('\n').Append(function.Text).Append('\n');
            }
        }
    }
}
