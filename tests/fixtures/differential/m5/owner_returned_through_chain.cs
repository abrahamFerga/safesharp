sealed class Text
{
    public int Length;
    public string Last = "";
}

static class Program
{
    static Text Append(Text text, string part) { text.Length += part.Length; text.Last = part; return text; }
    static Text Create() => Append(Append(new Text(), "ab"), "cde");

    static int Main()
    {
        var text = Create();
        text = Append(text, "fghi");
        var other = text;
        return other.Length * 10 + other.Last.Length;
    }
}
