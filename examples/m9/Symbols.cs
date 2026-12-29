using System;
using System.Collections.Generic;
using SafeSharp;

/// <summary>
/// Objects with more than one owner (ADR-0054): names that exist once, formulas with common parts, options that many objects use,
/// a graph of modules, and listeners that several objects know.
/// </summary>
static class Program
{
    static int Main()
    {
        var options = new Shared<Options>(new Options("  ", true));
        var changes = new Shared<Locked<Journal>>(new Locked<Journal>(new Journal()));

        var names = new Names();
        var x = names.Get("x");
        var y = names.Get("y");
        Console.WriteLine($"{names.Count} names, x is x: {names.Get("x") == x}, x is y: {x == y}");

        // (x + y) exists once, and is a part of the product in two places.
        var sum = Formula.Of('+', Formula.Of(x), Formula.Of(y));
        var product = Formula.Of('*', sum, sum);
        var all = Formula.Of('+', product, sum);
        var printer = new Printer(options);
        printer.Print(in all);
        Console.WriteLine($"the same part: {product.Value.Left == product.Value.Right}");

        // Both modules use the third one, and it stays as long as one of them does.
        var core = new Shared<Module>(new Module("core", options, changes));
        var text = new Shared<Module>(new Module("text", options, changes));
        var files = new Shared<Module>(new Module("files", options, changes));
        Module.Connect(in text, core);
        Module.Connect(in files, core);
        Module.Connect(in files, text);
        core = files;
        core.Value.Show(0);

        var show = new ShowJournal();
        changes.Value.Change(ref show);
        return 0;
    }
}

/// <summary>What many objects read and none changes.</summary>
sealed class Options
{
    public string Indent { get; }
    public bool HasBrackets { get; }

    public Options(string indent, bool hasBrackets)
    {
        Indent = indent;
        HasBrackets = hasBrackets;
    }
}

/// <summary>Each name exists once, so comparing two of them is comparing two addresses.</summary>
sealed class Names
{
    private readonly Dictionary<string, Shared<Name>> _known = new();

    public int Count => _known.Count;

    public Shared<Name> Get(string text)
    {
        if (_known.TryGetValue(text, out var known))
        {
            return known;
        }

        var added = new Shared<Name>(new Name(text));
        _known.Add(text, added);
        return added;
    }
}

sealed class Name
{
    public string Text { get; }

    public Name(string text)
    {
        Text = text;
    }
}

/// <summary>A name, or an operator with two parts.</summary>
sealed class Formula
{
    public Shared<Name>? Name { get; }
    public char Operator { get; }
    public Shared<Formula>? Left { get; }
    public Shared<Formula>? Right { get; }

    private Formula(Shared<Name>? name, char @operator, Shared<Formula>? left, Shared<Formula>? right)
    {
        Name = name;
        Operator = @operator;
        Left = left;
        Right = right;
    }

    public static Shared<Formula> Of(Shared<Name> name) => new Shared<Formula>(new Formula(name, ' ', null, null));

    public static Shared<Formula> Of(char @operator, Shared<Formula> left, Shared<Formula> right) =>
        new Shared<Formula>(new Formula(null, @operator, left, right));
}

sealed class Printer
{
    private readonly Shared<Options> _options;

    public Printer(Shared<Options> options)
    {
        _options = options;
    }

    public void Print(in Shared<Formula> formula)
    {
        Write(in formula);
        Console.WriteLine();
    }

    private void Write(in Shared<Formula> formula)
    {
        var name = formula.Value.Name;
        if (name != null)
        {
            Console.Write(name.Value.Text);
            return;
        }

        bool hasBrackets = _options.Value.HasBrackets;
        Console.Write(hasBrackets ? "(" : "");
        WritePart(formula.Value.Left);
        Console.Write($" {formula.Value.Operator} ");
        WritePart(formula.Value.Right);
        Console.Write(hasBrackets ? ")" : "");
    }

    private void WritePart(Shared<Formula>? part)
    {
        if (part != null)
        {
            Write(in part);
        }
    }
}

/// <summary>A module, what it uses, and who wants to know about each new use. Only what is behind a lock can change.</summary>
sealed class Module
{
    private readonly string _name;
    private readonly Shared<Options> _options;
    private readonly Shared<Locked<Journal>> _changes;
    private readonly Locked<List<Shared<Module>>> _uses = new Locked<List<Shared<Module>>>(new List<Shared<Module>>());

    public Module(string name, Shared<Options> options, Shared<Locked<Journal>> changes)
    {
        _name = name;
        _options = options;
        _changes = changes;
    }

    public static void Connect(in Shared<Module> user, Shared<Module> used)
    {
        var note = new Note($"{user.Value._name} uses {used.Value._name}");
        user.Value._changes.Value.Change(ref note);
        var add = new Use { Added = used };
        user.Value._uses.Change(ref add);
    }

    public void Show(int depth)
    {
        for (int i = 0; i < depth; i++)
        {
            Console.Write(_options.Value.Indent);
        }

        Console.WriteLine(_name);
        var show = new ShowUses { Depth = depth + 1 };
        _uses.Change(ref show);
    }
}

struct Use : IChange<List<Shared<Module>>>
{
    public Shared<Module>? Added;

    public void Change(ref List<Shared<Module>> uses)
    {
        var added = Added;
        if (added != null)
        {
            uses.Add(added);
        }
    }
}

struct ShowUses : IChange<List<Shared<Module>>>
{
    public int Depth;

    public void Change(ref List<Shared<Module>> uses)
    {
        foreach (var used in uses)
        {
            used.Value.Show(Depth);
        }
    }
}

/// <summary>What happened, told by all modules.</summary>
sealed class Journal
{
    public List<string> Lines { get; } = new();
}

readonly struct Note : IChange<Journal>
{
    private readonly string? _text;

    public Note(string text)
    {
        _text = text;
    }

    public void Change(ref Journal journal)
    {
        journal.Lines.Add(_text ?? "");
    }
}

struct ShowJournal : IChange<Journal>
{
    public void Change(ref Journal journal)
    {
        foreach (string line in journal.Lines)
        {
            Console.WriteLine(line);
        }
    }
}
