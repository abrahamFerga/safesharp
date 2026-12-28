namespace SafeSharp.Library;

/// <summary>A table of characters is a string with rows: the first and the last character, and the distance between those that it means.</summary>
internal static class Ranges
{
    /// <summary>Where the row that has a character starts, or -1.</summary>
    /// <param name="width">The length of a row, which can have more than those three.</param>
    public static int Find(string table, char value, int width)
    {
        int low = 0;
        int high = table.Length / width - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            int row = middle * width;
            if (value < table[row])
            {
                high = middle - 1;
            }
            else if (value > table[row + 1])
            {
                low = middle + 1;
            }
            else
            {
                return (value - table[row]) % table[row + 2] == 0 ? row : -1;
            }
        }

        return -1;
    }

    public static bool Has(string table, char value) => Find(table, value, 3) >= 0;
}
