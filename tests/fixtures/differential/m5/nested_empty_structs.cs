using System;

struct Empty { }
struct Pair<T> where T : unmanaged { public T A; public T B; public int N; }

static class Program
{
    static Empty Same(Empty e) => e;
    static int Main()
    {
        var pair = new Pair<Pair<Empty>>();
        pair.A.N = 3;
        pair.B.A = Same(pair.A.B);
        var copy = pair;
        copy.N = copy.A.N + 1;
        var many = new Empty[3];
        many[1] = pair.A.A;
        var pairs = new Pair<Empty>[2];
        pairs[1].N = 5;
        return copy.N * 10 + pairs[1].N + many.Length;
    }
}
