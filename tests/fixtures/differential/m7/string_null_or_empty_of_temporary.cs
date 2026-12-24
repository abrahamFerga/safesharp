using System;

sealed class Cell
{
    public string? Text;
    public string? Note { get; set; }
}

static class Program
{
    static Cell Make(string? text) { var cell = new Cell(); cell.Text = text; cell.Note = text; return cell; }

    static string?[] Row(string? text) { var row = new string?[2]; row[1] = text; return row; }

    static string? Same(string? text) => text;

    // The object, the array and the string that hold the text end on each of the three ways.
    static int Count(string? text)
    {
        int count = 0;
        if (string.IsNullOrEmpty(Make(text).Text)) { count += 1; }
        if (string.IsNullOrEmpty(Make(text).Note)) { count += 2; }
        if (string.IsNullOrEmpty(Row(text)[1])) { count += 4; }
        if (string.IsNullOrEmpty(Same(text))) { count += 8; }
        if (!string.IsNullOrEmpty(Make(text).Text) || string.IsNullOrEmpty(Make(text).Text)) { count += 16; }
        for (int i = 0; i < 3 && string.IsNullOrEmpty(Make(text).Text); i++) { count += 32; }
        return count;
    }

    static int Main()
    {
        Console.WriteLine(Count(null));
        Console.WriteLine(Count(""));
        Console.WriteLine(Count("made" + 1));
        return Count(null) - 100;
    }
}
