namespace SafeSharp.Library;

/// <summary>Addresses of IPv4, see ADR-0057. SafeSharp.Core has the same source, so both targets understand the same texts.</summary>
internal static class Addresses
{
    /// <summary>
    /// Four numbers from 0 to 255 with points between them, and nothing else. .NET, like the C library, also takes 127.1, 0x7F.0.0.1 and
    /// 0177.0.0.1; a zero in front of a number means octal there, so it is no address here.
    /// </summary>
    /// <param name="address">The first number is in the lowest byte, so that memory has them in the order of the network.</param>
    public static bool TryParse(string text, out int address)
    {
        address = 0;
        int result = 0;
        int next = 0;
        for (int part = 0; part < 4; part++)
        {
            if (part > 0)
            {
                if (next == text.Length || text[next] != '.')
                {
                    return false;
                }

                next++;
            }

            int start = next;
            int number = 0;
            while (next < text.Length && next - start < 3 && text[next] >= '0' && text[next] <= '9')
            {
                number = (number * 10) + (text[next] - '0');
                next++;
            }

            if (next == start || number > 255 || (next - start > 1 && text[start] == '0'))
            {
                return false;
            }

            result |= number << (part * 8);
        }

        if (next < text.Length)
        {
            return false;
        }

        address = result;
        return true;
    }
}
