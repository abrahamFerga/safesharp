using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text;
using SafeSharp.Frontend.Roslyn;

namespace SafeSharp.UnitTests;

/// <summary>
/// The members of ADR-0043 against .NET, both as managed code: the source of the library is compiled as it is. Everything that .NET answers
/// with an exception must be a failure, which the library reports by calling a method that does nothing here.
/// </summary>
public class LibraryTextTests
{
    /// <summary>Where the rules of case, white space, surrogate pairs or terminators are special.</summary>
    private const string Special = "aAbB\0\u00AD\u200D\u0301\u00E9\u00C9\u00DF\u0130\u0131\u017FK\u212A\ud83d\ude00\ud801\udc00\udc28 zZ09[_`\t\u00A0\u2003,,;";

    private static readonly Assembly Library = Load();

    private static readonly StringComparison[] Comparisons = Enum.GetValues<StringComparison>();

    public static TheoryData<string> CharMembers =>
    [
        "IsAscii", "IsAsciiDigit", "IsAsciiLetter", "IsAsciiLetterLower", "IsAsciiLetterUpper", "IsAsciiLetterOrDigit", "IsAsciiHexDigit", "IsAsciiHexDigitLower",
        "IsAsciiHexDigitUpper", "IsControl", "IsDigit", "IsHighSurrogate", "IsLetter", "IsLetterOrDigit", "IsLower", "IsLowSurrogate", "IsNumber", "IsPunctuation",
        "IsSurrogate", "IsSymbol", "IsUpper", "IsWhiteSpace", "ToLower", "ToLowerInvariant", "ToUpper", "ToUpperInvariant",
    ];

    [Theory]
    [MemberData(nameof(CharMembers))]
    public void Every_character_has_the_category_and_case_of_dotnet(string name)
    {
        if (name.StartsWith("Is", StringComparison.Ordinal))
        {
            Compare(Ours<Func<char, bool>>("Char", name), typeof(char).GetMethod(name, [typeof(char)])!.CreateDelegate<Func<char, bool>>());
        }
        else
        {
            Compare(Ours<Func<char, char>>("Char", name), typeof(char).GetMethod(name, [typeof(char)])!.CreateDelegate<Func<char, char>>());
        }

        static void Compare<T>(Func<char, T> ours, Func<char, T> theirs) =>
            Assert.Equal([], Enumerable.Range(0, 0x10000).Select(c => (char)c).Where(c => !EqualityComparer<T>.Default.Equals(ours(c), theirs(c))).Select(c => $"{(int)c:X4}"));
    }

    [Fact]
    public void Every_code_point_has_the_case_of_dotnet()
    {
        var upper = Ours<Func<string, string>>("String", "ToUpperInvariant");
        var lower = Ours<Func<string, string>>("String", "ToLowerInvariant");
        foreach (var rune in Enumerable.Range(0, 0x110000).Where(Rune.IsValid).Select(c => new Rune(c)))
        {
            string text = $"x{rune}Y";
            Assert.Equal(text.ToUpperInvariant(), upper(text));
            Assert.Equal(text.ToLowerInvariant(), lower(text));
        }
    }

    /// <summary>All pairs of random texts with the same few characters, so that they have much in common.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Searching_and_comparing_gives_what_dotnet_gives(int seed)
    {
        var random = new Random(seed);
        var members = new TextMembers();
        for (int i = 0; i < 15_000; i++)
        {
            string text = Text(random, 8);
            string value = random.Next(3) switch
            {
                0 => Text(random, 3),
                1 => text[random.Next(text.Length + 1)..],
                _ => text[..random.Next(text.Length + 1)],
            };
            value = random.Next(4) switch { 0 => value.ToUpperInvariant(), 1 => value.ToLowerInvariant(), _ => value };
            members.Check(text, value, random);
        }
    }

    /// <summary>
    /// Long values with few different characters, so that they repeat and nearly match everywhere. The algorithm for values above eight
    /// characters is also called for shorter ones.
    /// </summary>
    [Theory]
    [InlineData(1, "ab")]
    [InlineData(2, "aab")]
    [InlineData(3, "aAb")]
    [InlineData(4, "abc\u00E9\u00C9")]
    [InlineData(5, "\ud801\udc00\udc28")]
    [InlineData(6, "\ud801\udc00\udc28a")]
    [InlineData(7, "\udc28\udc00")]
    [InlineData(8, "K\u212Ak\ud801\udc00\udc28")]
    public void Searching_for_long_values_gives_what_dotnet_gives(int seed, string letters)
    {
        var random = new Random(seed);
        var members = new TextMembers();
        var find = Ours<Func<string, int, int, string, bool, bool, int>>("SafeSharp.Library.TwoWay", "Find");
        for (int i = 0; i < 40_000; i++)
        {
            string text = From(random, letters, 60);
            string value = random.Next(4) switch
            {
                0 => From(random, letters, 14),
                1 => Repeated(From(random, letters, 5), random.Next(1, 30)),
                2 => Repeated(From(random, letters, 4), random.Next(1, 20)) + From(random, letters, 2),
                _ => From(random, letters, 2) + Repeated(From(random, letters, 4), random.Next(1, 20)),
            };
            text = random.Next(3) switch { 0 => text, 1 => Repeated(value, random.Next(60)) + text, _ => text + value + text };
            if (i % 8 == 0)
            {
                members.Check(text, value, random);
            }

            if (value.Length == 0)
            {
                continue;
            }

            int start = random.Next(text.Length + 1);
            int count = random.Next(text.Length - start + 1);
            string part = text.Substring(start, count);
            foreach (bool ignoresCase in (bool[])[false, true])
            {
                var comparison = ignoresCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                string what = $"{seed} {i} {start} {count} {ignoresCase} {string.Concat(text.Select(c => $"{(int)c:X4}"))} {string.Concat(value.Select(c => $"{(int)c:X4}"))}";
                Assert.Equal((what, Moved(part.IndexOf(value, comparison))), (what, find(text, start, count, value, ignoresCase, false)));
                Assert.Equal((what, Moved(part.LastIndexOf(value, comparison))), (what, find(text, start, count, value, ignoresCase, true)));
            }

            int Moved(int index) => index < 0 ? -1 : start + index;
        }

        static string Repeated(string part, int length) => part.Length == 0 ? "" : string.Concat(Enumerable.Repeat(part, length / part.Length + 1))[..length];
    }

    /// <summary>With a search that compares in each position, each of these would take 10 billion steps.</summary>
    [Fact]
    public void Searching_takes_time_that_grows_with_the_lengths()
    {
        const int length = 200_000;
        string many = new('a', length);
        string half = many[(length / 2)..];
        var watch = System.Diagnostics.Stopwatch.StartNew();
        foreach (var comparison in (StringComparison[])[StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase])
        {
            var find = Ours<Func<string, string, StringComparison, int>>("String", "IndexOf");
            var findLast = Ours<Func<string, string, StringComparison, int>>("String", "LastIndexOf");
            Assert.Equal(length / 2, find(many + "b", half + "b", comparison));
            Assert.Equal(-1, find(many, half + "b", comparison));
            Assert.Equal(-1, find(many, "b" + half, comparison));
            Assert.Equal(0, findLast("b" + many, "b" + half, comparison));
            Assert.Equal(-1, findLast(many, half + "b", comparison));
            Assert.Equal(-1, findLast(many, half[1..] + "b" + half, comparison));
            Assert.Equal(-1, find(new string('\udc28', length), "\udc00" + new string('\udc28', length / 2), comparison));
        }

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"{watch.Elapsed}");
    }

    [Fact]
    public void Null_and_unknown_comparisons_are_handled_as_by_dotnet()
    {
        var members = new TextMembers();
        string?[] texts = [null, "", "a", "\0", "\0\0", "a\0", "\0b", "aB", "ab"];
        foreach (string? a in texts)
        {
            foreach (string? b in texts)
            {
                members.CheckStatic(a, b);
            }
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void Splitting_and_changing_gives_what_dotnet_gives(int seed)
    {
        var random = new Random(seed);
        const string letters = "a,, ;b\t\u00A0,";
        var splitChar = Ours<Func<string, char, int, StringSplitOptions, string[]>>("String", "Split");
        var splitAll = Ours<Func<string, char, StringSplitOptions, string[]>>("String", "Split");
        var splitText = Ours<Func<string, string?, int, StringSplitOptions, string[]>>("String", "Split");
        var splitAllText = Ours<Func<string, string?, StringSplitOptions, string[]>>("String", "Split");
        var replaceChar = Ours<Func<string, char, char, string>>("String", "Replace");
        var replace = Ours<Func<string, string, string?, string>>("String", "Replace");
        var trims = new[] { "Trim", "TrimStart", "TrimEnd" }.Select(n => (Ours<Func<string, string>>("String", n), Theirs<Func<string, string>>(typeof(string), n))).ToArray();
        var trimChars = new[] { "Trim", "TrimStart", "TrimEnd" }.Select(n => (Ours<Func<string, char, string>>("String", n), Theirs<Func<string, char, string>>(typeof(string), n))).ToArray();
        var pads = new[] { "PadLeft", "PadRight" }.Select(n => (Ours<Func<string, int, char, string>>("String", n), Theirs<Func<string, int, char, string>>(typeof(string), n))).ToArray();
        var pads1 = new[] { "PadLeft", "PadRight" }.Select(n => (Ours<Func<string, int, string>>("String", n), Theirs<Func<string, int, string>>(typeof(string), n))).ToArray();
        var remove = Ours<Func<string, int, int, string>>("String", "Remove");
        var insert = Ours<Func<string, int, string, string>>("String", "Insert");
        var toArray = Ours<Func<string, int, int, char[]>>("String", "ToCharArray");
        for (int i = 0; i < 15_000; i++)
        {
            string text = From(random, letters, 12);
            char separator = letters[random.Next(letters.Length)];
            string value = From(random, letters, 2);
            int count = random.Next(-1, 6);
            var options = (StringSplitOptions)random.Next(5);
            string what = $"[{text}] '{separator}' [{value}] {count} {options}";
            Same(what, () => splitChar(text, separator, count, options), () => text.Split(separator, count, options));
            Same(what, () => splitAll(text, separator, options), () => text.Split(separator, options));
            Same(what, () => splitText(text, value, count, options), () => text.Split(value, count, options));
            Same(what, () => splitAllText(text, null, options), () => text.Split((string?)null, options));
            Same(what, () => replaceChar(text, separator, ';'), () => text.Replace(separator, ';'));
            string? by = random.Next(5) == 0 ? null : From(random, letters, 4);
            Same(what + by, () => replace(text, value, by), () => text.Replace(value, by));
            foreach (var (ours, theirs) in trims)
            {
                Same(what, () => ours(text), () => theirs(text));
            }

            foreach (var (ours, theirs) in trimChars)
            {
                Same(what, () => ours(text, separator), () => theirs(text, separator));
            }

            int width = random.Next(-1, 20);
            foreach (var (ours, theirs) in pads)
            {
                Same($"{what} {width}", () => ours(text, width, separator), () => theirs(text, width, separator));
            }

            foreach (var (ours, theirs) in pads1)
            {
                Same($"{what} {width}", () => ours(text, width), () => theirs(text, width));
            }

            int start = random.Next(-1, text.Length + 2);
            Same($"{what} {start}", () => remove(text, start, count), () => text.Remove(start, count));
            Same($"{what} {start}", () => insert(text, start, value), () => text.Insert(start, value));
            Same($"{what} {start}", () => toArray(text, start, count), () => text.ToCharArray(start, count));
        }
    }

    [Fact]
    public void Joining_gives_what_dotnet_gives()
    {
        var present = Ours<JoinArray<string>>("SafeSharp.Library.Pieces", "JoinPresent");
        var nullable = Ours<JoinArray<string?>>("SafeSharp.Library.Pieces", "Join");
        string?[][] all = [[], [""], ["a"], ["a", "b"], ["", ""], ["ab", "", "c"], [null], [null, "x", null]];
        foreach (var values in all)
        {
            foreach (string? separator in (string?[])[null, "", ",", "--"])
            {
                Assert.Equal(string.Join(separator, values), nullable(separator, in values));
                if (!values.Contains(null))
                {
                    Assert.Equal(string.Join(separator, values), present(separator, in values!));
                }
            }
        }
    }

    [Fact]
    public void Integers_are_read_and_written_as_by_dotnet()
    {
        CheckInteger<sbyte>("SByte");
        CheckInteger<byte>("Byte");
        CheckInteger<short>("Int16");
        CheckInteger<ushort>("UInt16");
        CheckInteger<int>("Int32");
        CheckInteger<uint>("UInt32");
        CheckInteger<long>("Int64");
        CheckInteger<ulong>("UInt64");
    }

    [Fact]
    public void Bools_are_read_as_by_dotnet()
    {
        var parse = Ours<Func<string, bool>>("Boolean", "Parse");
        var tryParse = Ours<TryParse<bool>>("Boolean", "TryParse");
        string?[] texts =
        [
            null, "", "true", "True", "TRUE", "tRuE", "false", "FALSE", " true ", "\0true\0", "\0 false\0 ", "tru", "truee", "true false", "1", "0", "\u00A0true\u2003", "\u200Btrue",
            "\u0154rue", "T\u0052UE", "fal\u017Fe", "\u0014rue", "TRU\u0005", " ", "\0",
        ];
        foreach (string? text in texts)
        {
            Assert.Equal((bool.TryParse(text, out bool theirs), theirs), (tryParse(text, out bool ours), ours));
            if (text is not null)
            {
                Same(text, () => parse(text), () => bool.Parse(text));
            }
        }

        foreach (bool a in (bool[])[false, true])
        {
            foreach (bool b in (bool[])[false, true])
            {
                Assert.Equal(a.CompareTo(b), Ours<Func<bool, bool, int>>("Boolean", "CompareTo")(a, b));
                Assert.Equal(a.Equals(b), Ours<Func<bool, bool, bool>>("Boolean", "Equals")(a, b));
            }
        }
    }

    [Fact]
    public void Numbers_are_compared_as_by_dotnet()
    {
        double[] numbers = [double.NaN, BitConverter.UInt64BitsToDouble(0x7FF8_0000_0000_0001), double.NegativeInfinity, -1.5, -0.0, 0.0, double.Epsilon, 1.5, double.PositiveInfinity];
        foreach (double a in numbers)
        {
            foreach (double b in numbers)
            {
                Assert.Equal(a.CompareTo(b), Ours<Func<double, double, int>>("Double", "CompareTo")(a, b));
                Assert.Equal(a.Equals(b), Ours<Func<double, double, bool>>("Double", "Equals")(a, b));
                Assert.Equal(((float)a).CompareTo((float)b), Ours<Func<float, float, int>>("Single", "CompareTo")((float)a, (float)b));
                Assert.Equal(((float)a).Equals((float)b), Ours<Func<float, float, bool>>("Single", "Equals")((float)a, (float)b));
            }
        }

        foreach (char a in "\0a\uFFFF")
        {
            foreach (char b in "\0a\uFFFF")
            {
                Assert.Equal(a.CompareTo(b), Ours<Func<char, char, int>>("Char", "CompareTo")(a, b));
                Assert.Equal(a.Equals(b), Ours<Func<char, char, bool>>("Char", "Equals")(a, b));
                Assert.Equal(char.IsBetween('b', a, b), Ours<Func<char, char, char, bool>>("Char", "IsBetween")('b', a, b));
            }
        }
    }

    [Fact]
    public void Bits_are_counted_and_moved_as_by_dotnet()
    {
        var random = new Random(8);
        ulong[] numbers = [.. Enumerable.Range(0, 64).SelectMany(i => (ulong[])[1UL << i, (1UL << i) - 1, ulong.MaxValue << i]), .. Enumerable.Range(0, 2_000).Select(_ => (ulong)random.NextInt64(long.MinValue, long.MaxValue) >> random.Next(64))];
        Check<ulong, int>(n => n);
        Check<uint, int>(n => (uint)n);
        Check<long, int>(n => (long)n);
        Check<int, int>(n => (int)n);
        Check<ulong, bool>(n => n);
        Check<uint, bool>(n => (uint)n);
        Check<long, bool>(n => (long)n);
        Check<int, bool>(n => (int)n);
        Check<ulong, ulong>(n => n);
        Check<uint, uint>(n => (uint)n);
        foreach (string name in (string[])["RotateLeft", "RotateRight"])
        {
            var ours32 = Ours<Func<uint, int, uint>>("System.Numerics.BitOperations", name);
            var theirs32 = Theirs<Func<uint, int, uint>>(typeof(BitOperations), name);
            var ours64 = Ours<Func<ulong, int, ulong>>("System.Numerics.BitOperations", name);
            var theirs64 = Theirs<Func<ulong, int, ulong>>(typeof(BitOperations), name);
            foreach (ulong number in numbers)
            {
                foreach (int offset in (int[])[0, 1, -1, 31, 32, 33, 63, 64, 65, int.MinValue, int.MaxValue, random.Next()])
                {
                    Assert.Equal(theirs32((uint)number, offset), ours32((uint)number, offset));
                    Assert.Equal(theirs64(number, offset), ours64(number, offset));
                }
            }
        }

        // Every member with this type.
        void Check<T, TResult>(Func<ulong, T> convert)
        {
            foreach (var method in Library.GetType("System.Numerics.BitOperations", throwOnError: true)!.GetMethods()
                .Where(m => m.ReturnType == typeof(TResult) && m.GetParameters() is [var only] && only.ParameterType == typeof(T)))
            {
                var ours = method.CreateDelegate<Func<T, TResult>>();
                var theirs = Theirs<Func<T, TResult>>(typeof(BitOperations), method.Name);
                Assert.All(numbers, n => Assert.Equal(theirs(convert(n)), ours(convert(n))));
            }
        }
    }

    private delegate bool TryParse<T>(string? text, out T result);

    private delegate string JoinArray<T>(string? separator, in T[] values);

    private static void CheckInteger<T>(string name)
        where T : struct, IBinaryInteger<T>, IMinMaxValue<T>
    {
        var parse = Ours<Func<string, T>>(name, "Parse");
        var tryParse = Ours<TryParse<T>>(name, "TryParse");
        var format = Ours<Func<T, string?, string>>(name, "ToString");
        var compare = Ours<Func<T, T, int>>(name, "CompareTo");
        var equals = Ours<Func<T, T, bool>>(name, "Equals");
        var random = new Random(9);
        BigInteger[] limits = [BigInteger.CreateChecked(T.MinValue), BigInteger.CreateChecked(T.MaxValue), 0, 10, -10, BigInteger.Pow(10, 19), BigInteger.Pow(10, 30)];
        var texts = limits.SelectMany(l => Enumerable.Range(-2, 5).Select(d => $"{l + d}")).Concat(limits.Select(l => $"{l * 10}")).ToList();
        texts.AddRange(texts.ToArray().Select(t => $" \t{t} \0\0"));
        texts.AddRange(from c in Enumerable.Range(0, 0x100) from t in new[] { $"{(char)c}12", $"12{(char)c}" } select t);
        texts.AddRange(["", " ", "-", "+", "+5", "-0", "- 5", "5-", "+-5", "--5", "5 ", "5\0", "5\0 ", "5 \0", "\05", "5x", "x5", "5 5", "5\u00A0", "\u20035", "\u0665", "5.0", "5,0", "0x5", "\u22125", "0000000000000000000000000000000000000005", "99999999999999999999999x"]);
        for (int i = 0; i < 20_000; i++)
        {
            texts.Add(From(random, "0123456789- +\0\t", 6));
        }

        foreach (string text in texts)
        {
            Assert.Equal((text, T.TryParse(text, NumberStyles.Integer, null, out var theirs), theirs), (text, tryParse(text, out var ours), ours));
            Same(text, () => parse(text), () => T.Parse(text, NumberStyles.Integer, null));
        }

        Assert.False(tryParse(null, out var none));
        Assert.Equal(T.Zero, none);

        T[] numbers = [T.MinValue, T.MinValue + T.One, T.MaxValue, T.MaxValue - T.One, T.Zero, T.One, T.Zero - T.One, .. Enumerable.Range(0, 200).Select(_ => T.CreateTruncating(random.NextInt64(long.MinValue, long.MaxValue) >> random.Next(64)))];
        string?[] formats = [null, "", "G", "g", "D", "d", "D0", "D1", "D3", "D00025", "X", "x", "X0", "X1", "X2", "x8", "X20", "B", "b", "B1", "b8", "B70"];
        foreach (var a in numbers)
        {
            Assert.All(formats, f => Assert.Equal(a.ToString(f, CultureInfo.InvariantCulture), format(a, f)));
            foreach (var b in numbers)
            {
                Assert.Equal((a.CompareTo(b), a.Equals(b)), (compare(a, b), equals(a, b)));
            }
        }
    }

    private static string Text(Random random, int length) => string.Concat(Enumerable.Range(0, random.Next(length + 1)).Select(_ => random.Next(30) == 0 ? (char)random.Next(0x10000) : Special[random.Next(Special.Length)]));

    private static string From(Random random, string characters, int length) => string.Concat(Enumerable.Range(0, random.Next(length + 1)).Select(_ => characters[random.Next(characters.Length)]));

    /// <summary>A failure of the library must be an exception of the same kind on .NET. The library goes on after one, so what it does then is ignored.</summary>
    private static void Same<T>(string what, Func<T> ours, Func<T> theirs)
    {
        T? expected = default;
        string? exception = null;
        try
        {
            expected = theirs();
        }
        catch (Exception e) when (e is ArgumentException or FormatException or OverflowException)
        {
            exception = e switch { ArgumentOutOfRangeException => "ArgumentOutOfRange", ArgumentException => "InvalidArgument", FormatException => "InvalidFormat", _ => "ArithmeticOverflow" };
        }

        T? actual = default;
        string? failure = null;
        try
        {
            actual = ours();
        }
        catch (FailureException e)
        {
            failure = e.Message;
        }
        catch (ArgumentOutOfRangeException)
        {
            failure = "ArgumentOutOfRange"; // Of Substring, which the compiler implements.
        }

        Assert.Equal((what, exception), (what, failure));
        Assert.Equal(expected, actual);
    }

    private static T Ours<T>(string type, string method)
        where T : Delegate => Find<T>(Library.GetType(type.Contains('.', StringComparison.Ordinal) ? type : $"System.{type}", throwOnError: true)!, method, isLibrary: true);

    private static T Theirs<T>(Type type, string method)
        where T : Delegate => Find<T>(type, method, isLibrary: false);

    /// <summary>A delegate for an instance method of .NET has the object as its first parameter, as in the library.</summary>
    private static T Find<T>(Type type, string method, bool isLibrary)
        where T : Delegate
    {
        Type[] parameters = [.. typeof(T).GetMethod("Invoke")!.GetParameters().Select(p => p.ParameterType)];
        return (type.GetMethod(method, BindingFlags.Static | BindingFlags.Public, parameters)
            ?? (isLibrary ? null : type.GetMethod(method, BindingFlags.Instance | BindingFlags.Public, parameters[1..]))
            ?? throw new InvalidOperationException($"No {type}.{method} for {typeof(T)}.")).CreateDelegate<T>();
    }

    /// <summary>The library with failures that throw, so that nothing goes on after one.</summary>
    private static Assembly Load()
    {
        var compilation = StandardLibrary.CreateCompilation();
        var failure = compilation.SyntaxTrees.Single(t => t.ToString().Contains("static class Failure", StringComparison.Ordinal));
        string text = System.Text.RegularExpressions.Regex.Replace(failure.ToString(), @"void (\w+)\(\) \{ \}", "void $1() => throw new SafeSharp.UnitTests.FailureException(\"$1\");");
        using var image = new MemoryStream();
        var result = compilation
            .ReplaceSyntaxTree(failure, failure.WithChangedText(Microsoft.CodeAnalysis.Text.SourceText.From(text)))
            .AddReferences(Microsoft.CodeAnalysis.MetadataReference.CreateFromFile(typeof(FailureException).Assembly.Location))
            .Emit(image);
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error)));
        return Assembly.Load(image.ToArray());
    }

    /// <summary>The members of strings that search or compare.</summary>
    private sealed class TextMembers
    {
        private readonly (string Name, Func<string, string, bool> Ours, Func<string, string, bool> Theirs)[] _tests = [.. Both<Func<string, string, bool>>("StartsWith", "EndsWith", "Contains")];
        private readonly (string Name, Func<string, string, StringComparison, bool> Ours, Func<string, string, StringComparison, bool> Theirs)[] _testsWith = [.. Both<Func<string, string, StringComparison, bool>>("StartsWith", "EndsWith", "Contains")];
        private readonly (string Name, Func<string, char, bool> Ours, Func<string, char, bool> Theirs)[] _testsOfChar = [.. Both<Func<string, char, bool>>("StartsWith", "EndsWith", "Contains")];
        private readonly (string Name, Func<string, string, int> Ours, Func<string, string, int> Theirs)[] _searches = [.. Both<Func<string, string, int>>("IndexOf", "LastIndexOf", "CompareTo")];
        private readonly (string Name, Func<string, string, StringComparison, int> Ours, Func<string, string, StringComparison, int> Theirs)[] _searchesWith = [.. Both<Func<string, string, StringComparison, int>>("IndexOf", "LastIndexOf")];
        private readonly (string Name, Func<string, string, int, int> Ours, Func<string, string, int, int> Theirs)[] _searchesFrom = [.. Both<Func<string, string, int, int>>("IndexOf", "LastIndexOf")];
        private readonly (string Name, Func<string, string, int, StringComparison, int> Ours, Func<string, string, int, StringComparison, int> Theirs)[] _searchesFromWith = [.. Both<Func<string, string, int, StringComparison, int>>("IndexOf", "LastIndexOf")];
        private readonly (string Name, Func<string, char, int> Ours, Func<string, char, int> Theirs)[] _searchesOfChar = [.. Both<Func<string, char, int>>("IndexOf", "LastIndexOf")];
        private readonly (string Name, Func<string, char, int, int> Ours, Func<string, char, int, int> Theirs)[] _searchesOfCharFrom = [.. Both<Func<string, char, int, int>>("IndexOf", "LastIndexOf")];
        private readonly Func<string, char, int, int, int> _searchOfCharIn = Ours<Func<string, char, int, int, int>>("String", "IndexOf");
        private readonly Func<string, string, int, int, int> _searchIn = Ours<Func<string, string, int, int, int>>("String", "IndexOf");
        private readonly (string Name, Func<string?, string?, int> Ours, Func<string?, string?, int> Theirs)[] _compares = [.. Both<Func<string?, string?, int>>("Compare", "CompareOrdinal")];
        private readonly Func<string?, string?, StringComparison, int> _compareWith = Ours<Func<string?, string?, StringComparison, int>>("String", "Compare");
        private readonly Func<string?, string?, bool, int> _compareIgnoring = Ours<Func<string?, string?, bool, int>>("String", "Compare");
        private readonly Func<string?, string?, StringComparison, bool> _equalsWith = Ours<Func<string?, string?, StringComparison, bool>>("String", "Equals");

        public void Check(string text, string value, Random random)
        {
            CheckStatic(text, value);
            int start = random.Next(-2, text.Length + 3);
            int count = random.Next(-1, text.Length + 2);
            char character = random.Next(2) == 0 && text.Length > 0 ? text[random.Next(text.Length)] : Special[random.Next(Special.Length)];
            string what = $"[{Escape(text)}] [{Escape(value)}] {(int)character:X4} {start} {count}";
            Each(_tests, f => f(text, value));
            Each(_testsOfChar, f => f(text, character));
            Each(_searches, f => f(text, value));
            Each(_searchesFrom, f => f(text, value, start));
            Each(_searchesOfChar, f => f(text, character));
            Each(_searchesOfCharFrom, f => f(text, character, start));
            Same(what, () => _searchOfCharIn(text, character, start, count), () => text.IndexOf(character, start, count));
            Same(what, () => _searchIn(text, value, start, count), () => text.IndexOf(value, start, count));
            foreach (var comparison in Comparisons)
            {
                what = $"{what} {comparison}";
                Each(_testsWith, f => f(text, value, comparison));
                Each(_searchesWith, f => f(text, value, comparison));
                Each(_searchesFromWith, f => f(text, value, start, comparison));
            }

            void Each<TMember, T>((string Name, TMember Ours, TMember Theirs)[] members, Func<TMember, T> call)
            {
                foreach (var (name, ours, theirs) in members)
                {
                    Same($"{name} {what}", () => call(ours), () => call(theirs));
                }
            }
        }

        public void CheckStatic(string? a, string? b)
        {
            foreach (var (name, ours, theirs) in _compares)
            {
                Same($"{name} [{Escape(a)}] [{Escape(b)}]", () => ours(a, b), () => theirs(a, b));
            }

            Same($"[{Escape(a)}] [{Escape(b)}]", () => _compareIgnoring(a, b, true), () => string.Compare(a, b, ignoreCase: true));
            Same($"[{Escape(a)}] [{Escape(b)}]", () => _compareIgnoring(a, b, false), () => string.Compare(a, b, ignoreCase: false));
            foreach (var comparison in (StringComparison[])[.. Comparisons, (StringComparison)(-1), (StringComparison)6])
            {
                Same($"[{Escape(a)}] [{Escape(b)}] {comparison}", () => _compareWith(a, b, comparison), () => string.Compare(a, b, comparison));
                Same($"[{Escape(a)}] [{Escape(b)}] {comparison}", () => _equalsWith(a, b, comparison), () => string.Equals(a, b, comparison));
            }
        }

        private static string Escape(string? text) => text is null ? "null" : string.Concat(text.Select(c => c is > ' ' and < '\x7F' ? $"{c}" : $"\\u{(int)c:X4}"));

        private static IEnumerable<(string Name, T Ours, T Theirs)> Both<T>(params string[] names)
            where T : Delegate => names.Select(n => (n, Ours<T>("String", n), Theirs<T>(typeof(string), n)));
    }
}

/// <summary>What the library calls in these tests instead of ending the program. Public, because its assembly is another one.</summary>
public sealed class FailureException(string message) : Exception(message);
