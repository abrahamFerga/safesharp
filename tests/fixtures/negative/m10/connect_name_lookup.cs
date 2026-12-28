using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var addresses = System.Net.Dns.GetHostAddresses("localhost");
        return 0;
    }
}
