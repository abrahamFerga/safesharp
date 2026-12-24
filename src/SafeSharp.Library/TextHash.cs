namespace SafeSharp.Library;

/// <summary>
/// The hash of a string: SipHash-1-3 with a random key, so that nobody can choose many strings with the same hash. No program can see
/// it, because the order of a loop does not depend on hashes. See ADR-0033.
/// </summary>
internal static class TextHash
{
    /// <summary>A random number that stays the same while the program runs. The compiler replaces calls of this method.</summary>
    public static ulong Seed() => 0;

    public static ulong Of(string? text)
    {
        if (text == null)
        {
            return 0;
        }

        ulong key = Seed();
        ulong a = key ^ 0x736F_6D65_7073_6575;
        ulong b = ~key ^ 0x646F_7261_6E64_6F6D;
        ulong c = key ^ 0x6C79_6765_6E65_7261;
        ulong d = ~key ^ 0x7465_6462_7974_6573;
        ulong word = 0;
        int used = 0;
        for (int i = 0; i < text.Length; i++)
        {
            word |= (ulong)text[i] << used;
            used += 16;
            if (used == 64)
            {
                d ^= word;
                Round(ref a, ref b, ref c, ref d);
                a ^= word;
                word = 0;
                used = 0;
            }
        }

        word |= (ulong)(uint)text.Length << 57; // The lowest byte of the number of bytes.
        d ^= word;
        Round(ref a, ref b, ref c, ref d);
        a ^= word;
        c ^= 0xFF;
        Round(ref a, ref b, ref c, ref d);
        Round(ref a, ref b, ref c, ref d);
        Round(ref a, ref b, ref c, ref d);
        return a ^ b ^ c ^ d;
    }

    private static void Round(ref ulong a, ref ulong b, ref ulong c, ref ulong d)
    {
        a += b;
        c += d;
        b = (b << 13) | (b >> 51);
        d = (d << 16) | (d >> 48);
        b ^= a;
        d ^= c;
        a = (a << 32) | (a >> 32);
        c += b;
        a += d;
        b = (b << 17) | (b >> 47);
        d = (d << 21) | (d >> 43);
        b ^= c;
        d ^= a;
        c = (c << 32) | (c >> 32);
    }
}
