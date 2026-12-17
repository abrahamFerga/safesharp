sealed class Cell<T> { public int Value; }
static class Program { static int Main() { return new Cell<int>().Value; } }
