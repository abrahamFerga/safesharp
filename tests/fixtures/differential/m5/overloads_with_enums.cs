using System;

enum Color { Red, Green }
enum Size { Small, Large }
struct Box<T> where T : unmanaged { public T Value; }

static class Program
{
    static int F(Color[] a) => 1;
    static int F(Size[] a) => 2;
    static int F(int[] a) => 3;
    static int F(Color a) => 4;
    static int F(Size a) => 5;
    static int F(int a) => 6;
    static int F(in Box<Color> a) => 7;
    static int F(in Box<Size> a) => 8;
    static int G(ref Color[] a) => 9;
    static int G(ref Size[] a) => 10;
    static int G(Box<Size>[] a) => 11;
    static int G(Box<Color>[] a) => 12;
    static int H<T>(T[] a) where T : unmanaged => a.Length;
    static int H(Color[] a) => 20;

    static int Main()
    {
        var colors = new Color[1];
        var sizes = new Size[1];
        var color = new Box<Color>();
        var size = new Box<Size>();
        Console.Write($"{G(ref colors)} {G(ref sizes)} {G(new Box<Size>[1])} {G(new Box<Color>[1])} ");
        Console.Write($"{F(colors)} {F(sizes)} {F(new int[1])} {F(Color.Green)} {F(Size.Large)} {F(1)} ");
        Console.WriteLine($"{F(in color)} {F(in size)} {H(new Size[7])} {H(new Color[7])} {H(new byte[6])}");
        return 0;
    }
}
