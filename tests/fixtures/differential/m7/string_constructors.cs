sealed class Buffer
{
    private readonly char[] _items = new char[8];
    private int _count;

    public void Add(char c) => _items[_count++] = c;

    public string Text() => new string(_items, 0, _count);

    public string All => new string(_items);

    public static int Read(in Buffer buffer) => buffer.Text().Length + buffer.All.Length;
}

static class Program
{
    static char[] Make(int n) { var a = new char[n]; for (int i = 0; i < n; i++) { a[i] = (char)('a' + i); } return a; }

    static int Next(ref int n) => n++;

    static int Main()
    {
        char[] letters = { 'x', 'y', 'z' };
        string s = new string(letters);
        letters[1] = '-';
        System.Console.WriteLine(s + new string(letters) + letters.Length);
        System.Console.WriteLine(new string(letters, 1, 2) + "|" + new string(letters, 3, 0) + "|" + new string(letters, 0, 3));
        System.Console.WriteLine(new string(Make(5)) + new string(Make(5), 1, 2) + new string(length: 1, startIndex: 2, value: letters));
        System.Console.WriteLine(new string('=', 20) + new string('a', 0) + new string(count: 3, c: '.'));
        System.Console.WriteLine(new string(new char[0]).Length);
        char[]? none = null;
        System.Console.WriteLine(new string(none).Length);
        char[]? some = Make(3);
        System.Console.WriteLine(new string(some));
        int n = 0;
        System.Console.WriteLine(new string(letters, Next(ref n), Next(ref n)) + n);
        var buffer = new Buffer();
        buffer.Add('b');
        buffer.Add('c');
        System.Console.WriteLine(buffer.Text() + Buffer.Read(in buffer) + buffer.Text());
        string zeros = new string(new char[4]);
        return zeros.Length + (zeros[3] == '\0' ? 1 : 0) + (zeros == new string('\0', 4) ? 2 : 0);
    }
}
