sealed partial class Button
{
    public partial event System.Action? Clicked;
}

sealed partial class Button
{
    public partial event System.Action? Clicked { add { } remove { } }
}

static class Program
{
    static int Main()
    {
        Button button = new Button();
        return 5;
    }
}
