using System;
using System.Numerics;

static class Program
{
    static void Main()
    {
        uint[] small = { 0, 1, 2, 3, 40, 0x80000000, 0xF0F0F0F0, uint.MaxValue };
        foreach (uint n in small)
        {
            ulong w = ((ulong)n << 32) | (n >> 3);
            Console.WriteLine($"{BitOperations.PopCount(n)} {BitOperations.LeadingZeroCount(n)} {BitOperations.TrailingZeroCount(n)} {BitOperations.Log2(n)} {BitOperations.IsPow2(n)} {BitOperations.RotateLeft(n, 5)} {BitOperations.RotateRight(n, -5)} {BitOperations.RoundUpToPowerOf2(n)} {BitOperations.TrailingZeroCount((int)n)} {BitOperations.IsPow2((int)n)}");
            Console.WriteLine($"{BitOperations.PopCount(w)} {BitOperations.LeadingZeroCount(w)} {BitOperations.TrailingZeroCount(w)} {BitOperations.Log2(w)} {BitOperations.IsPow2(w)} {BitOperations.RotateLeft(w, 70)} {BitOperations.RotateRight(w, 1)} {BitOperations.RoundUpToPowerOf2(w)} {BitOperations.TrailingZeroCount((long)w)} {BitOperations.IsPow2((long)w)}");
        }
    }
}
