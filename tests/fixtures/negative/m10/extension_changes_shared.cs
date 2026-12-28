using System.Collections.Generic;

static class Program
{
    static void Fill(this List<int> list) => list.Add(1);

    static void Use(in List<int> list) => list.Fill();

    static void Main()
    {
        var list = new List<int>();
        Use(in list);
    }
}
