using System.Text;
using SafeSharp.Cli;

// Redirected output is always UTF-8: JSON requires it, and the console code page cannot represent every identifier.
using var output = Console.IsOutputRedirected ? Utf8(Console.OpenStandardOutput()) : Console.Out;
using var error = Console.IsErrorRedirected ? Utf8(Console.OpenStandardError()) : Console.Error;
return CliApplication.Run(args, output, error);

static StreamWriter Utf8(Stream stream) => new(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
