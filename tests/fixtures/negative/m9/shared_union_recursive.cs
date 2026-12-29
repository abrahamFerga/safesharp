using SafeSharp;

union Tree(Shared<Tree>, int);

static class Program
{
    static int Main()
    {
        Tree tree = 1;
        return tree is int number ? number : 0;
    }
}
