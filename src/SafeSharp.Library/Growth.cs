namespace SafeSharp.Library;

internal static class Growth
{
    private const int First = 4;

    /// <summary>Array.MaxLength</summary>
    private const int Max = 0x7FFF_FFC7;

    /// <summary>The length of the next array of a collection that needs a larger one.</summary>
    public static int Next(int length, int needed)
    {
        int larger = length == 0 ? First : 2 * length;
        if ((uint)larger > Max)
        {
            larger = Max;
        }

        return larger < needed ? needed : larger;
    }
}
