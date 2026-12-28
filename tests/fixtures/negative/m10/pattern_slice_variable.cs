static class Program
{
    static int Main() => "abc" is ['a', .. var rest] ? rest.Length : 0;
}
