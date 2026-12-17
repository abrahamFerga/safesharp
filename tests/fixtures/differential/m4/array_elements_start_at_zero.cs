static class Program
{
    static int[] Make(int length) { return new int[length]; }
    static int[] Fill(int[] a, int value) { int i = 0; while (i < a.Length) { a[i] = value + i; i = i + 1; } return a; }
    static int Total(int[] a) { int t = 0; int i = 0; while (i < a.Length) { t = t + a[i]; i = i + 1; } return t; }
    static int Count(int length) { var a = new int[length]; return a.Length; }
    static void Drop(int[] a) { }
    static int Two(int[] a, int[] b) { return a.Length + b.Length; }
    static void Add(scoped ref int target, int amount) { target = target + amount; }
    static int Read(scoped in int value) { return value; }
    static int Sum(in int a, in int b) { return a + b; }
    static void Swap(ref int a, ref int b) { int t = a; a = b; b = t; }
    static int Bump(ref int value) { value = value + 1; return value; }

    static int Main()
    {
        int[] a = new int[5];
        int bad = 0;
        int i = 0;
        while (i < a.Length)
        {
            if (a[i] != 0) { bad = bad + 1; }
            i = i + 1;
        }
        return i + bad * 100;
    }
}
