using System;

static class Program
{
    static int Main()
    {
        using var reader = SafeSharp.FileReader.Open("none", out _);
        if (reader == null)
        {
            return 1;
        }

        byte[] buffer = new byte[4];
        ReadOnlySpan<byte> start = buffer.AsSpan(0, 2);
        int count = reader.Read(ref buffer, 2, 2, out _);
        return start[0] + count;
    }
}
