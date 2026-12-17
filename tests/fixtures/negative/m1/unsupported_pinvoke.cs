static class Program
{
    [System.Runtime.InteropServices.DllImport("kernel32")] static extern int GetLastError();
    static int Main()
    {
        return 0;
    }
}
