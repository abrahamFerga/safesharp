struct A
{
    public int V = 1;
    public A(int k) { }
}

struct B
{
    public A V = new A(1), W = new A(1), X = new A(1), Y = new A(1), Z = new A(1), U = new A(1);
    public B(int k) { }
}

struct C
{
    public B V = new B(1), W = new B(1), X = new B(1), Y = new B(1), Z = new B(1), U = new B(1);
    public C(int k) { }
}

struct D
{
    public C V = new C(1), W = new C(1), X = new C(1), Y = new C(1), Z = new C(1), U = new C(1);
    public D(int k) { }
}

static class Program
{
    static readonly D Large = new D(1);

    static int Main() => Large.V.W.X.V;
}
