using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;
using SafeSharp.Frontend.Roslyn;

namespace SafeSharp.UnitTests;

/// <summary>
/// The C# code of the library for floating-point numbers as text (ADR-0044), compiled as it is, against .NET. The fixtures
/// <c>float_text_*</c> run it natively.
/// </summary>
public class FloatTextTests
{
    private const int Count = 100_000;

    private delegate bool TryParse<T>(string? text, out T result);

    private delegate void GetPower(int exponent, out ulong high, out ulong low);

    private static readonly Assembly Library = Load();
    private static readonly Func<double, string> TextOf = Method<Func<double, string>>("FloatText", "Of");
    private static readonly Func<float, string> TextOfSingle = Method<Func<float, string>>("FloatText", "OfSingle");
    private static readonly Func<double, int, string> Fixed = Method<Func<double, int, string>>("FloatText", "Fixed");
    private static readonly TryParse<double> Parse = Method<TryParse<double>>("FloatParser", "TryParse");
    private static readonly TryParse<float> ParseSingle = Method<TryParse<float>>("FloatParser", "TryParseSingle");

    private static Assembly Load()
    {
        using var image = new MemoryStream();
        Assert.True(StandardLibrary.CreateCompilation().Emit(image).Success);
        return Assembly.Load(image.ToArray());
    }

    private static T Method<T>(string type, string name)
        where T : Delegate =>
        Library.GetType($"SafeSharp.Library.{type}", throwOnError: true)!.GetMethod(name)!.CreateDelegate<T>();

    /// <summary>All bits, so that no proof has to say how wrong they can be.</summary>
    [Fact]
    public void Every_power_of_ten_is_exact_to_126_bits()
    {
        var get = Method<GetPower>("PowerOfTen", "Get");
        var log = Method<Func<int, int>>("PowerOfTen", "Log2");
        for (int i = -342; i <= 324; i++)
        {
            get(i, out ulong high, out ulong low);
            int shift = log(i) - 125;
            var numerator = BigInteger.Pow(10, Math.Max(i, 0)) << Math.Max(-shift, 0);
            var denominator = BigInteger.Pow(10, Math.Max(-i, 0)) << Math.Max(shift, 0);
            var expected = BigInteger.DivRem(numerator, denominator, out var rest);

            Assert.Equal(expected, ((BigInteger)high << 64) + low);
            Assert.Equal(126, expected.GetBitLength());
            Assert.Equal(i is >= 0 and <= 54, rest.IsZero);
        }
    }

    [Fact]
    public void Texts_are_those_of_dotnet_near_every_power_of_two_and_ten()
    {
        var numbers = Enumerable.Range(-1074, 2098).Select(e => Math.ScaleB(1, e))
            .Concat(Enumerable.Range(-330, 639).Select(e => double.Parse($"1e{e}", CultureInfo.InvariantCulture)))
            .Concat(Enumerable.Range(0, 1000).Select(n => n / 8.0))
            .Concat([double.NaN, double.PositiveInfinity]);
        foreach (double number in numbers)
        {
            foreach (double value in (double[])[number, -number, Math.BitIncrement(number), Math.BitDecrement(number)])
            {
                Check(value);
                Check((float)value);
                foreach (int digits in (int[])[0, 1, 2, 5, 17, 20, 1074])
                {
                    CheckFixed(value, digits);
                }
            }
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Texts_of_random_numbers_are_those_of_dotnet(int seed)
    {
        var random = new Random(seed);
        for (int i = 0; i < Count; i++)
        {
            double any = BitConverter.Int64BitsToDouble(random.NextInt64(long.MinValue, long.MaxValue));
            Check(any);
            CheckFixed(any, random.Next(0, 40));
            Check(BitConverter.Int32BitsToSingle(random.Next(int.MinValue, int.MaxValue)));
            double small = random.NextInt64(1L << random.Next(1, 60)) * Math.Pow(10, -random.Next(0, 20));
            Check(small);
            CheckFixed(small, random.Next(0, 16));
            CheckFixed(Math.ScaleB(random.NextInt64(1L << random.Next(1, 53)), -random.Next(0, 70)), random.Next(0, 30));
        }
    }

    [Theory]
    [InlineData(3)]
    public void Random_texts_are_read_as_on_dotnet(int seed)
    {
        string[][] parts =
        [
            ["", " ", "\t"], ["", "+", "-", "--"], ["", "0", "12", "1,2", "1,", "007", "NaN", "infinity", ","], ["", ".", ".5", ".0", "..", ".,"],
            ["", "e", "E5", "e+3", "e-", "e-07", "e99999999999", "e-99999999999999999999", "E+400"], ["", " ", "\0", "\0\0", " \0", "\0 ", "x"],
        ];
        var random = new Random(seed);
        for (int i = 0; i < Count; i++)
        {
            CheckParse(string.Concat(parts.Select(p => p[random.Next(p.Length)])));

            var text = new StringBuilder();
            int length = random.Next(1, 40);
            int point = random.Next(-1, length);
            for (int j = 0; j < length; j++)
            {
                text.Append(j == point ? "." : "").Append((char)('0' + random.Next(10)));
            }

            CheckParse($"{text}e{random.Next(-360, 330)}");
        }
    }

    [Fact]
    public void Every_character_is_read_as_on_dotnet()
    {
        for (int i = 0; i <= char.MaxValue; i++)
        {
            char c = (char)i;
            foreach (string text in (string[])[$"{c}", $"{c}1", $"1{c}", $"1{c}2", $"1e{c}5", $"1 {c}", $"1\0{c}", $"-{c}1", $"{c}NaN", $"NaN{c}", $"N{c}N", $"{c}-Infinity", $"-{c}Infinity", $"Inf{c}nity"])
            {
                CheckParse(text);
            }
        }
    }

    /// <summary>The exact middle between two numbers next to each other, which has up to 768 digits, and texts just beside it.</summary>
    [Theory]
    [InlineData(4)]
    public void Texts_in_the_middle_between_two_numbers_are_read_as_on_dotnet(int seed)
    {
        var random = new Random(seed);
        for (int i = 0; i < 2_000; i++)
        {
            bool isDouble = random.Next(3) > 0;
            int size = isDouble ? 52 : 23;
            long bits = random.Next(4) == 0 ? random.NextInt64(1L << size) : random.NextInt64(isDouble ? 0x7FF0_0000_0000_0000 : 0x7F80_0000);
            int exponent = (int)(bits >> size);
            BigInteger mantissa = (bits & ((1L << size) - 1)) | (exponent == 0 ? 0 : 1L << size);
            int power = Math.Max(exponent, 1) - (isDouble ? 1076 : 151);
            string digits = power >= 0 ? ((2 * mantissa + 1) << power).ToString(CultureInfo.InvariantCulture)
                : ((2 * mantissa + 1) * BigInteger.Pow(5, -power)).ToString(CultureInfo.InvariantCulture).PadLeft(1 - power, '0');
            string middle = power >= 0 ? $"{digits}." : $"{digits[..^-power]}.{digits[^-power..]}";

            CheckParse(middle);
            CheckParse(middle + new string('0', random.Next(900)));
            CheckParse(middle + new string('0', random.Next(900)) + "1");
            CheckParse($"{digits}e{Math.Min(power, 0)}");
            string below = middle.TrimEnd('.');
            CheckParse(below[..^1] + (char)(below[^1] - 1) + (power < 0 ? "9999" : ".9999"));
        }
    }

    private static void Check(double value)
    {
        string text = TextOf(value);
        Assert.Equal(value.ToString(CultureInfo.InvariantCulture), text);
        Assert.True(Parse(text, out double read));
        Assert.True(BitConverter.DoubleToInt64Bits(value) == BitConverter.DoubleToInt64Bits(read) || double.IsNaN(value), text);
    }

    private static void Check(float value)
    {
        string text = TextOfSingle(value);
        Assert.Equal(value.ToString(CultureInfo.InvariantCulture), text);
        Assert.True(ParseSingle(text, out float read));
        Assert.True(BitConverter.SingleToInt32Bits(value) == BitConverter.SingleToInt32Bits(read) || float.IsNaN(value), text);
    }

    private static void CheckFixed(double value, int digits) =>
        Assert.Equal(value.ToString($"F{digits}", CultureInfo.InvariantCulture), Fixed(value, digits));

    private static void CheckParse(string text)
    {
        const NumberStyles styles = NumberStyles.Float | NumberStyles.AllowThousands;
        bool isDouble = double.TryParse(text, styles, CultureInfo.InvariantCulture, out double value);
        bool isSingle = float.TryParse(text, styles, CultureInfo.InvariantCulture, out float single);

        Assert.Equal((isDouble, isSingle), (Parse(text, out double read), ParseSingle(text, out float readSingle)));
        Assert.True(BitConverter.DoubleToInt64Bits(value) == BitConverter.DoubleToInt64Bits(read) || (double.IsNaN(value) && double.IsNaN(read)), text);
        Assert.True(BitConverter.SingleToInt32Bits(single) == BitConverter.SingleToInt32Bits(readSingle) || (float.IsNaN(single) && float.IsNaN(readSingle)), text);
    }
}
