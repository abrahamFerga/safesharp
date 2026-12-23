using System;

enum S8 : sbyte { A }
enum U8 : byte { A }
enum S16 : short { A }
enum U16 : ushort { A }
enum S32 { A }
enum U32 : uint { A }
enum S64 : long { A }
enum U64 : ulong { A }

static class Program
{
    static int Main()
    {
        double nan = Zero() / Zero();
        double infinity = 1 / Zero();
        double[] doubles =
        {
            nan, infinity, -infinity, -Zero(), 0.4, 0.5, 0.9, -0.4, -0.5, -0.9, -0.9999999999999999, -1,
            -129, -128.9, -128.5, -128, 127, 127.5, 127.9, 128,
            255, 255.5, 255.9, 256,
            -32769, -32768.5, -32768, 32767, 32767.5, 32768,
            65535, 65535.5, 65536,
            -2147483649.0, -2147483648.9999995, -2147483648.5, -2147483648.0, 2147483647.0, 2147483647.5, 2147483647.9999998, 2147483648.0,
            4294967295.0, 4294967295.5, 4294967295.9999995, 4294967296.0,
            -9223372036854777856.0, -9223372036854775808.0, 9223372036854774784.0, 9223372036854775808.0,
            18446744073709549568.0, 18446744073709551616.0,
            1e300, -1e300, 1.7976931348623157e308, 4.9e-324,
        };
        foreach (double d in doubles)
        {
            Console.WriteLine($"{(sbyte)d} {(byte)d} {(short)d} {(ushort)d} {(int)(char)d} {(int)d} {(uint)d} {(long)d} {(ulong)d}");
        }

        float[] floats =
        {
            (float)nan, (float)infinity, (float)-infinity, -(float)Zero(), 0.5f, -0.5f, -0.9f, -1f,
            -129f, -128.5f, 127.5f, 128f, 255.5f, 256f,
            -32769f, -32768.5f, 32767.5f, 32768f, 65535.5f, 65536f,
            -2147483904f, -2147483648f, 2147483520f, 2147483648f,
            4294967040f, 4294967296f,
            -9223373136366403584f, -9223372036854775808f, 9223371487098961920f, 9223372036854775808f,
            18446742974197923840f, 18446744073709551616f,
            3.4028235e38f, (float)1e300, 1e-45f,
        };
        foreach (float f in floats)
        {
            Console.WriteLine($"{(sbyte)f} {(byte)f} {(short)f} {(ushort)f} {(int)(char)f} {(int)f} {(uint)f} {(long)f} {(ulong)f}");
        }

        // An enum converts like its underlying type.
        double[] forEnums = { nan, infinity, -infinity, -0.9, -1, -129, 128, 255.5, 256, -32769, 65536, -2147483649.0, 4294967296.0, -9223372036854777856.0, 18446744073709551616.0 };
        foreach (double d in forEnums)
        {
            float f = (float)d;
            Console.WriteLine($"{(sbyte)(S8)d} {(byte)(U8)d} {(short)(S16)d} {(ushort)(U16)d} {(int)(S32)d} {(uint)(U32)d} {(long)(S64)d} {(ulong)(U64)d}; {(sbyte)(S8)f} {(byte)(U8)f} {(short)(S16)f} {(ushort)(U16)f} {(int)(S32)f} {(uint)(U32)f} {(long)(S64)f} {(ulong)(U64)f}");
        }

        // Constants: the official compiler folds these, and so does SafeSharp's frontend.
        Console.WriteLine($"{unchecked((sbyte)300.7)} {unchecked((byte)-1.5)} {unchecked((short)70000.2)} {unchecked((ushort)-0.9)} {unchecked((int)(char)1e10)}");
        Console.WriteLine($"{unchecked((int)(0.0 / 0.0))} {unchecked((uint)(1.0 / 0.0))} {unchecked((long)(-1.0 / 0.0))} {unchecked((ulong)-1.0)} {unchecked((byte)(0.0 / 0.0))}");
        return 0;
    }

    static double Zero() => 0;
}
