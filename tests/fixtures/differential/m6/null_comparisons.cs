using System;

sealed class Box { public Box? Inner; public int[]? Items; }

static class Program
{
    static void Show(bool a, bool b, bool c, bool d, bool e, bool f)
    {
        Console.Write(a);
        Console.Write(' ');
        Console.Write(b);
        Console.Write(' ');
        Console.Write(c);
        Console.Write(' ');
        Console.Write(d);
        Console.Write(' ');
        Console.Write(e);
        Console.Write(' ');
        Console.WriteLine(f);
    }

    static void Compare(in Box? box) =>
        Show(box == null, box != null, null == box, null != box, box is null, box is not null);

    static Box? Make(bool isNull) => isNull ? null : new Box();

    static int Main()
    {
        Box? other = null;
        Compare(in other);
        other = new Box();
        Compare(in other);
        var box = new Box();
        Show(box == null, box != null, null == box, null != box, box is null, box is not null);
        Show(box.Inner == null, box.Inner != null, null == box.Items, null != box.Items, box.Items is null, box.Items is not null);
        box.Items = new int[0];
        box.Inner = new Box();
        Show(box.Inner == null, box.Inner != null, null == box.Items, null != box.Items, box.Items is null, box.Items is not null);
        Show(Make(true) == null, Make(true) != null, null == Make(false), null != Make(false), Make(false) is null, Make(true) is not null);
        bool both = (box.Inner == null) == (box.Items == null);
        Console.WriteLine(both & box.Inner != null | box.Items == null);
        return (box.Inner) == (null) ? 1 : 2;
    }
}
