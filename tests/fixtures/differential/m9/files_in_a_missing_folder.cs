using System;
using SafeSharp;

// Its files never exist, so it does the same everywhere. It is here for the tests that compare the code of whole programs.
internal static class Program
{
    private static int Main()
    {
        Console.WriteLine(Copy("no-such-folder/from.txt", "no-such-folder/to.txt") ? "copied" : "not copied");
        using var target = FileWriter.Create("no-such-folder/to.txt", out var error);
        Console.WriteLine(target == null ? $"not created: {(int)error}" : "created");
        return target == null ? 0 : 1;
    }

    private static bool Copy(string from, string to)
    {
        using var source = FileReader.Open(from, out var error);
        if (source == null)
        {
            Console.WriteLine($"not opened: {(int)error}");
            return false;
        }

        using var target = FileWriter.Create(to, out error);
        if (target == null)
        {
            return false;
        }

        var buffer = new byte[4096];
        int received = source.Read(ref buffer, 0, 4096, out error);
        while (received > 0)
        {
            if (!target.Write(in buffer, 0, received, out error))
            {
                return false;
            }

            received = source.Read(ref buffer, 0, 4096, out error);
        }

        return error == IoError.None;
    }
}
