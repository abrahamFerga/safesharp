namespace SafeSharp.Library;

/// <summary>
/// The powers of ten from 10^-342 to 10^324 to 126 bits, for <see cref="FloatText"/> and <see cref="FloatParser"/>. Each is a power of
/// 10^27, of which the table has 128 bits, times 5^0 to 5^26, which are exact. See ADR-0044. A unit test compares all of them with
/// exact numbers.
/// </summary>
internal static class PowerOfTen
{
    public const int Smallest = -342;

    /// <summary>10^n = (high * 2^64 + low + r) * 2^(Log2(n) - 125), where r is at least 0 and less than 1, and 0 for n from 0 to 54.</summary>
    public static void Get(int exponent, out ulong high, out ulong low)
    {
        int row = (exponent + 351) / 27;
        int rest = (exponent + 351) % 27;
        ulong factor = PowerOfFive(rest);
        high = Multiply(High(row), factor, out ulong middle);
        ulong carry = Multiply(Low(row), factor, out _);
        middle += carry;
        if (middle < carry)
        {
            high++;
        }

        int unused = high >> 63 == 0 ? 1 : 2;
        low = (middle >> unused) | (high << (64 - unused));
        high >>= unused;

        // Less than one is missing in the table, which can be one here.
        if (((Corrections(row) >> rest) & 1) != 0)
        {
            low++;
            if (low == 0)
            {
                high++;
            }
        }
    }

    /// <summary>Rounded down. Right for every exponent of the table.</summary>
    public static int Log2(int exponent) => (exponent * 1741647) >> 19;

    /// <summary>The upper half of a product.</summary>
    public static ulong Multiply(ulong left, ulong right, out ulong low)
    {
        ulong a = left >> 32;
        ulong b = (uint)left;
        ulong c = right >> 32;
        ulong d = (uint)right;
        ulong bd = b * d;
        ulong middle = a * d + (bd >> 32);
        ulong other = b * c + (uint)middle;
        low = left * right;
        return a * c + (middle >> 32) + (other >> 32);
    }

    /// <summary>The upper half of 10^(27 * (row - 13)).</summary>
    private static ulong High(int row) => row switch
    {
        0 => 0x8049_A4AC_0C58_11AE,
        1 => 0xCF42_894A_5DCE_35EA,
        2 => 0xA76C_5823_38ED_2621,
        3 => 0x873E_4F75_E222_4E68,
        4 => 0xDA7F_5BF5_9096_6848,
        5 => 0xB080_392C_C434_9DEC,
        6 => 0x8E93_8662_882A_F53E,
        7 => 0xE658_29B3_046B_0AFA,
        8 => 0xBA12_1A46_50E4_DDEB,
        9 => 0x964E_858C_91BA_2655,
        10 => 0xF2D5_6790_AB41_C2A2,
        11 => 0xC428_D05A_A475_1E4C,
        12 => 0x9E74_D1B7_91E0_7E48,
        13 => 0x8000_0000_0000_0000,
        14 => 0xCECB_8F27_F420_0F3A,
        15 => 0xA70C_3C40_A64E_6C51,
        16 => 0x86F0_AC99_B4E8_DAFD,
        17 => 0xDA01_EE64_1A70_8DE9,
        18 => 0xB01A_E745_B101_E9E4,
        19 => 0x8E41_ADE9_FBEB_C27D,
        20 => 0xE5D3_EF28_2A24_2E81,
        21 => 0xB9A7_4A06_37CE_2EE1,
        22 => 0x95F8_3D0A_1FB6_9CD9,
        23 => 0xF24A_01A7_3CF2_DCCF,
        24 => 0xC3B8_3581_09E8_4F07,
        25 => 0x9E19_DB92_B4E3_1BA9,
        _ => 0,
    };

    private static ulong Low(int row) => row switch
    {
        0 => 0x205B_896D_777D_6278,
        1 => 0x5206_4CAC_8286_75B9,
        2 => 0xAF2A_F2B8_0AF6_F24E,
        3 => 0x5A77_44A6_E804_A291,
        4 => 0xAF39_A475_506A_899E,
        5 => 0xBD8D_794D_96AA_CFB3,
        6 => 0x547E_B47B_7282_EE9C,
        7 => 0x0CB4_A5A3_112A_5112,
        8 => 0x92F3_4D62_616C_E413,
        9 => 0x3A6A_07F8_D510_F86F,
        10 => 0xFAE2_7299_423F_B9C3,
        11 => 0xAA97_E14C_3C26_B886,
        12 => 0x775E_A264_CF55_347D,
        13 => 0x0000_0000_0000_0000,
        14 => 0x0000_0000_0000_0000,
        15 => 0x9990_90B6_5F67_D924,
        16 => 0x69A0_28BB_3DED_71A3,
        17 => 0xE80E_6F48_20CC_9495,
        18 => 0x5EC0_5DCF_F72E_7F8F,
        19 => 0x1458_8F13_BE84_7307,
        20 => 0x8F16_68C8_A86D_A5FA,
        21 => 0x6D95_3E2B_D717_3692,
        22 => 0x4ABD_AF10_1564_F98E,
        23 => 0xBC63_3B39_673C_8CEC,
        24 => 0x0A86_2F80_EC47_00C8,
        25 => 0x6C07_A2C2_6A83_46D1,
        _ => 0,
    };

    /// <summary>One bit for each power of five: whether the product is one too small.</summary>
    private static uint Corrections(int row) => row switch
    {
        0 => 0x0040_5000,
        1 => 0x0244_0800,
        2 => 0x0010_0000,
        3 => 0x06C4_5380,
        4 => 0x0208_0480,
        5 => 0x0013_D246,
        6 => 0x0000_4084,
        7 => 0x0400_0808,
        8 => 0x0000_0000,
        9 => 0x0424_1090,
        10 => 0x0000_0240,
        11 => 0x0608_2132,
        12 => 0x0490_31A4,
        13 => 0x0000_0000,
        14 => 0x0000_0000,
        15 => 0x0000_0000,
        16 => 0x0354_1856,
        17 => 0x0006_5030,
        18 => 0x0050_1104,
        19 => 0x0000_0000,
        20 => 0x0504_C204,
        21 => 0x0400_0000,
        22 => 0x0000_0000,
        23 => 0x0000_0000,
        24 => 0x0000_0000,
        25 => 0x0000_0000,
        _ => 0,
    };

    /// <summary>With the highest bit set.</summary>
    private static ulong PowerOfFive(int exponent) => exponent switch
    {
        0 => 0x8000_0000_0000_0000,
        1 => 0xA000_0000_0000_0000,
        2 => 0xC800_0000_0000_0000,
        3 => 0xFA00_0000_0000_0000,
        4 => 0x9C40_0000_0000_0000,
        5 => 0xC350_0000_0000_0000,
        6 => 0xF424_0000_0000_0000,
        7 => 0x9896_8000_0000_0000,
        8 => 0xBEBC_2000_0000_0000,
        9 => 0xEE6B_2800_0000_0000,
        10 => 0x9502_F900_0000_0000,
        11 => 0xBA43_B740_0000_0000,
        12 => 0xE8D4_A510_0000_0000,
        13 => 0x9184_E72A_0000_0000,
        14 => 0xB5E6_20F4_8000_0000,
        15 => 0xE35F_A931_A000_0000,
        16 => 0x8E1B_C9BF_0400_0000,
        17 => 0xB1A2_BC2E_C500_0000,
        18 => 0xDE0B_6B3A_7640_0000,
        19 => 0x8AC7_2304_89E8_0000,
        20 => 0xAD78_EBC5_AC62_0000,
        21 => 0xD8D7_26B7_177A_8000,
        22 => 0x8786_7832_6EAC_9000,
        23 => 0xA968_163F_0A57_B400,
        24 => 0xD3C2_1BCE_CCED_A100,
        25 => 0x8459_5161_4014_84A0,
        26 => 0xA56F_A5B9_9019_A5C8,
        _ => 0,
    };
}
