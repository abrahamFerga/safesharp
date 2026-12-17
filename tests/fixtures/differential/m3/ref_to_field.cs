sealed class Box { public int Value; public int Other; public bool Flag; }

static class Program
{
    static void Add(scoped ref int target, int amount) { target = target + amount; }
    static int AddTo(int amount, ref int target) { target = target + amount; return target; }
    static void Accumulate(ref int target, in int source) { target = target + source; }
    static int Read(scoped in int value) { return value; }
    static int Sum(in int a, in int b) { return a + b; }
    static void Swap(ref int a, ref int b) { int t = a; a = b; b = t; }
    static int Bump(ref int value) { value = value + 1; return value; }
    static bool Flip(ref bool flag) { flag = !flag; return flag; }
    static int Take(Box box) { return box.Value; }
    static Box Make(int value) { var box = new Box(); box.Value = value; return box; }

    static int Main()
    {
        var box = Make(5);
        {
            ref int value = ref box.Value;
            value = value + 1;
        }
        Add(ref box.Value, 4);
        box.Value = box.Value + Read(in box.Other) + 2;
        return Take(box);
    }
}
