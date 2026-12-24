namespace Shapes;

internal sealed class Shape
{
    public readonly string Name;
    public int Sides;

    public Shape(string name, int sides)
    {
        Name = name;
        Sides = sides;
    }
}
