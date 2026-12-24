using System;
using SafeSharp;

// Reads what to do and a folder. Writes files, reads them again and adds up what they have.
internal static class Program
{
    private const int Part = 65_536;

    private static bool Write(string path, long size, ref byte[] buffer)
    {
        using var file = FileWriter.Create(path, out _);
        if (file == null)
        {
            return false;
        }

        for (long written = 0; written < size; written += Part)
        {
            int count = (int)Math.Min(Part, size - written);
            buffer[0] = (byte)written;
            if (!file.Write(in buffer, 0, count, out _))
            {
                return false;
            }
        }

        return true;
    }

    private static long Read(string path, ref byte[] buffer)
    {
        using var file = FileReader.Open(path, out _);
        if (file == null)
        {
            return -1;
        }

        long sum = 0;
        for (int count = file.Read(ref buffer, 0, Part, out _); count > 0; count = file.Read(ref buffer, 0, Part, out _))
        {
            sum += count + buffer[0] + buffer[count - 1];
        }

        return sum;
    }

    private static int Main()
    {
        string kind = Console.ReadLine() ?? "";
        string folder = Console.ReadLine() ?? "";
        var buffer = new byte[Part];
        for (int i = 0; i < buffer.Length; i++)
        {
            buffer[i] = (byte)(i * 7);
        }

        int files = kind == "large" ? 1 : 5_000;
        long size = kind == "large" ? 512L * 1024 * 1024 : 4_000;
        long sum = 0;
        for (int i = 0; i < files; i++)
        {
            if (!Write($"{folder}{i}", size, ref buffer))
            {
                return 1;
            }
        }

        for (int i = 0; i < files; i++)
        {
            sum += Read($"{folder}{i}", ref buffer);
        }

        Console.WriteLine(sum);
        return 42;
    }
}
