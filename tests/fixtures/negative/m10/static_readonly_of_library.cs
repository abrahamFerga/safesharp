static class Program
{
    static readonly bool Little = System.BitConverter.IsLittleEndian;

    static int Main() => Little == System.BitConverter.IsLittleEndian ? 0 : 1;
}
