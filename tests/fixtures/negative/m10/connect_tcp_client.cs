using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var client = new System.Net.Sockets.TcpClient("127.0.0.1", 80);
        return 0;
    }
}
