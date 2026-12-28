using System;

static class Program
{
    static void Try(string? text)
    {
        bool a = sbyte.TryParse(text, out sbyte i8);
        bool b = byte.TryParse(text, out byte u8);
        bool c = short.TryParse(text, out short i16);
        bool d = ushort.TryParse(text, out ushort u16);
        bool e = int.TryParse(text, out int i32);
        bool f = uint.TryParse(text, out uint u32);
        bool g = long.TryParse(text, out long i64);
        bool h = ulong.TryParse(text, out ulong u64);
        Console.WriteLine($"{a}{i8} {b}{u8} {c}{i16} {d}{u16} {e}{i32} {f}{u32} {g}{i64} {h}{u64}");
    }

    static void Main()
    {
        string?[] texts =
        {
            null, "", " ", "0", "-0", "+7", " 12 ", "\t12" + (char)13 + "\n", "1 2", "- 1", "1-", "--1", "12\0\0", "\0" + 12, "12\0 ", "0x1", "1.0", "\u0661", "\u00a01",
            "127", "128", "-128", "-129", "255", "256", "32767", "32768", "-32768", "-32769", "65535", "65536", "2147483647", "2147483648", "-2147483648",
            "-2147483649", "4294967295", "4294967296", "9223372036854775807", "9223372036854775808", "-9223372036854775808", "-9223372036854775809",
            "18446744073709551615", "18446744073709551616", "99999999999999999999999999", "00000000000000000000000000000000001",
        };
        foreach (string? text in texts)
        {
            Try(text);
        }

        Console.WriteLine($"{sbyte.Parse("-128")} {byte.Parse("255")} {short.Parse(" -5")} {ushort.Parse("5 ")} {int.Parse("-2147483648")} {uint.Parse("4294967295")} {long.Parse("-9223372036854775808")} {ulong.Parse("18446744073709551615")}");
        Console.WriteLine($"{bool.Parse("True")} {bool.Parse(" fALSE\0")} {bool.TryParse("yes", out bool yes)} {yes} {bool.TryParse("true", out yes)} {yes}");

        // A sum, as programs read it.
        int sum = 0;
        foreach (string part in "1, 2, x, 40".Split(','))
        {
            if (int.TryParse(part, out int value))
            {
                sum += value;
            }
        }

        Console.WriteLine(sum);
        if (int.TryParse("5", out _) && !int.TryParse("5x", out int zero))
        {
            Console.WriteLine(zero);
        }
    }
}
