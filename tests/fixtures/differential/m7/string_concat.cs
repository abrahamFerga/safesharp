sealed class Person
{
    public string Name;
    public Person(string name) { Name = name; }
    public string Title { get; set; } = "Dr";
    public string Computed { get => Name + "/" + Title; set => Name = value + "!"; }
}

static class Program
{
    static string Twice(string s) => s + s;

    static int Main()
    {
        char c = 'x';
        bool yes = true, no = false;
        sbyte a = sbyte.MinValue; byte b = byte.MaxValue; short d = short.MinValue; ushort e = ushort.MaxValue;
        int f = int.MinValue; uint g = uint.MaxValue; long h = long.MinValue; ulong i = ulong.MaxValue;
        string s = "s";
        System.Console.WriteLine(s + c + yes + no);
        string numbers = s + a + "," + b + "," + d + "," + e + "," + f + "," + g + "," + h + "," + i + "," + 0;
        System.Console.WriteLine(numbers);
        System.Console.WriteLine(numbers.Length);
        string left = c + s + (c + 1) + 'y' + s;
        System.Console.WriteLine(left);
        int one = 1, two = 2;
        string sum = one + two + "a" + one + two;
        System.Console.WriteLine(sum);
        string empty = s.Substring(1) + "" + s.Substring(1);
        System.Console.WriteLine(empty.Length);
        System.Console.WriteLine(Twice(Twice(sum)));

        s += c;
        s += 12;
        s += s;
        s += yes;
        s += "end" + one;
        System.Console.WriteLine(s);

        var person = new Person("Ada" + one);
        person.Name += two;
        person.Title += '.';
        person.Computed += person.Computed;
        System.Console.WriteLine(person.Name);
        System.Console.WriteLine(person.Title);
        System.Console.WriteLine(person.Computed);
        string text = "";
        for (int n = 0; n < 300; n++)
        {
            text += n % 10;
        }

        System.Console.WriteLine(text);
        const string Constant = "con" + "stant";
        System.Console.WriteLine(Constant + (s == Constant) + $"{Constant}");
        System.Console.WriteLine((one + (s + (two + s))) + (yes ? "a" + one : "b" + two));
        return (text.Length + s.Length) % 100;
    }
}
