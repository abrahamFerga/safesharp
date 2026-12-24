using System;
using System.Runtime.CompilerServices;
using System.Text;

/// <summary>The environment of ADR-0031: a console in UTF-8, also on Windows.</summary>
internal static class Utf8Console
{
    [ModuleInitializer]
    internal static void Set()
    {
        if (OperatingSystem.IsWindows())
        {
            Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
        }
    }
}
