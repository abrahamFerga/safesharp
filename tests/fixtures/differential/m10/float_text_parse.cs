using System;
using System.Text;

static class Program
{
    static void Read(string text)
    {
        bool isDouble = double.TryParse(text, out double value);
        bool isSingle = float.TryParse(text, out var single);
        Console.WriteLine($"{isDouble} {value} {isSingle} {single}");
    }

    static string Zeros(int count) => new string('0', count);

    static void Main()
    {
        string[] texts =
        {
            "", " ", "1", " 1 ", "\t\n\v\f1\n", "+1", "-1", "- 1", "--1", "+-1", "1-", "(1)", "1.", ".1", ".", "-.5", "+.e1", "1..2", "1.2.3",
            "1,000", "1,,0,", ",1", "1.0,0", "1,2.5", "1e5", "1E+5", "1e-5", "1e", "1e+", "e1", "1e 5", "1 e5", "1e5.5", "1.e2", "1,e2", "1e5e5",
            "1\0", "1\0\0", "1 \0\0", "1\0 ", "\01", "\0", "1\x0085", "\x00A01", "0x10", "1_000", "1f", "1d", "$1", "1%",
            "NaN", "nan", " NAN ", "-NaN", "+nan", "NaNs", "Na", "NaN\0", "Infinity", "INFINITY", "-infinity", "+Infinity", "--Infinity", "- Infinity", "inf",
            "\x2003Infinity\x3000", "\x2003" + "1", "0", "-0", "-0.0e5", "-1e-999", "1e999", "-1e999", "1e2147483647", "1e2147483648", "1e4294967297",
            "1e-2147483649", "1e18446744073709551617", "-1e-18446744073709551617", "0e99999999999", "1e-99999999999999999999999", "1e00000000000000000003",
            // Between two numbers: to the even one, but any digit behind decides.
            "9007199254740993", "9007199254740993.0000000000000000000", "9007199254740993.0000000000000000001", "9007199254740992.9999999999999999999", "9007199254740995",
            "9007199254740992.5", "4503599627370496.5", "4503599627370497.5", "0.500000000000000055511151231257827021181583404541015625",
            "0.500000000000000166533453693773481063544750213623046875", "16777217", "16777217.0000000001", "16777219", "0.500000029802322387695312",
            "0.50000002980232238769531250", "0.500000029802322387695312501", "0.50000008940696716308593750",
            // The largest numbers, and the first that are infinite.
            "1.7976931348623157e308", "1.7976931348623158079372897140530e308", "1.7976931348623158079372897140531e308", "1.7976931348623159e308",
            "179769313486231580793728971405301e276", "3.4028235e38", "3.40282356779733661637539395458142568447e38",
            "3.40282356779733661637539395458142568448e38", "3.4028236e38",
            // The smallest numbers, and those that become zero.
            "4.9406564584124654e-324", "2.4703282292062327e-324", "2.4703282292062328e-324", "7.4109846876186981e-324", "7.4109846876186982e-324",
            "2.2250738585072011e-308", "2.2250738585072012e-308", "2.2250738585072014e-308", "2.2250738585072013830e-308", "1.4012984643248170e-45",
            "7.0064923216240853e-46", "7.0064923216240854e-46", "2.1019476964872256e-45", "1.17549435e-38", "1.1754942e-38",
            // The longest products of the fast way.
            "9999999999999999999", "18446744073709551615", "18446744073709551616", "99999999999999999999e-20", "9999999999999999999e289", "1e-342",
            "9999999999999999999e-343", "1234567890123456789012345678901234567890e-60", "8.5e22", "6.02214076e23", "1e23", "123456789e-27",
        };
        foreach (string text in texts)
        {
            Read(text);
        }

        int carriageReturn = 13;
        Read($"{(char)carriageReturn}1{(char)carriageReturn}");

        // The exact middle of zero and the smallest number has 751 digits. No text of 800 digits or fewer may lose one.
        double smallest = double.Epsilon;
        string digits = smallest.ToString("F1074");
        string middle = "0." + digits.Substring(325, digits.Length - 325) + "e-323";
        Read(middle);
        string half = "2" + middle.Substring(4, 6);
        Read(half);
        Read(smallest.ToString("F1074") + "5");
        Read("-" + smallest.ToString("F1074") + Zeros(1000));

        // Zeros and exponents that make up for each other.
        for (int n = 1; n < 20000; n *= 7)
        {
            Read("0." + Zeros(n) + "1e" + (n + 1));
            Read("1" + Zeros(n) + "e-" + n);
            Read("9007199254740993" + Zeros(n) + "e-" + n);
            Read("9007199254740993." + Zeros(n) + "1");
            Read("0." + Zeros(n) + "1");
            Read("1" + Zeros(n));
            Read(Zeros(n) + "1.5" + Zeros(n));
        }

        var builder = new StringBuilder();
        for (int i = 0; i < 3000; i++)
        {
            builder.Append((char)('0' + i % 10));
        }

        string many = builder.ToString();
        Read("0." + many);
        Read(many + "e-3000");
        Read("0." + many + "x");

        Console.WriteLine(double.TryParse((string?)null, out double none) ? "number" : "no number");
        Console.WriteLine(none);
        double kept = 5;
        Console.WriteLine(double.TryParse("5x", out kept));
        Console.WriteLine(kept);
        Console.WriteLine(double.Parse("-1.25e2") + float.Parse(" 0.1 "));
        Console.WriteLine(double.TryParse("7", out _));
    }
}
