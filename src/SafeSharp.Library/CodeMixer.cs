namespace SafeSharp.Library;

/// <summary>What <see cref="System.HashCode"/> does with the <c>GetHashCode()</c> of each value. The compiler also uses it for tuples, as .NET does.</summary>
internal static class CodeMixer
{
    /// <summary>The order of the values makes a difference. A new <c>HashCode</c> is zero, so the random number comes in here.</summary>
    public static ulong Add(ulong hash, int code)
    {
        ulong mixed = (hash ^ TextHash.Seed() ^ (uint)code) * 0xFF51_AFD7_ED55_8CCD;
        return mixed ^ (mixed >> 32);
    }

    public static int End(ulong hash)
    {
        ulong mixed = hash ^ TextHash.Seed();
        return (int)(mixed ^ (mixed >> 32));
    }
}
