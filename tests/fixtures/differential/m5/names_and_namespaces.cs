using System;
using Shapes;
using Shapes.Flat;

namespace Shapes
{
    namespace Flat
    {
        internal sealed class Square
        {
            internal int Side;
            public int Area() { int @class = Side; return @class * Side; }
        }
    }

    public static class Tools
    {
        public static int Double(int x) => x * 2;
        internal static int Double(long x) => (int)x * 3;
        internal static int Größe(int x) => x + 1;
    }
}

namespace App
{
    internal static class Program
    {
        private static int Double(byte x) => x;

        private static int Main()
        {
            var square = new Square { Side = Tools.Double(2) };
            Console.WriteLine(square.Area());
            Console.WriteLine(Tools.Double(5L));
            Console.WriteLine(Shapes.Tools.Größe(App.Program.Double(6)));
            int Main = 3, main = 4;
            return Main * main;
        }
    }
}
