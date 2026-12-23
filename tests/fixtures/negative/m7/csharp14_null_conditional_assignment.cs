sealed class Cell
{
    public int Value;
}

static class Program
{
    static int Main()
    {
        Cell? cell = new Cell();
        cell?.Value = 9;
        return cell!.Value;
    }
}
