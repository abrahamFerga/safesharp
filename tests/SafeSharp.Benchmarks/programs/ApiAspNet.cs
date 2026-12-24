// The API of examples/v02 as a C# programmer would write it: ASP.NET Core minimal API and System.Text.Json.
using System;
using System.Buffers;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

int port = int.Parse(Console.ReadLine()!);
int threads = int.Parse(Console.ReadLine()!);
ThreadPool.SetMinThreads(threads, threads);

var builder = WebApplication.CreateSlimBuilder();
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(o =>
{
    o.Listen(System.Net.IPAddress.Loopback, port);
    o.Limits.MaxRequestBodySize = 1024 * 1024;
});
var app = builder.Build();
var items = new byte[]?[1000];
var writing = new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, NewLine = "\n" };

app.MapGet("/health", () => Results.Text("ok\n"));
app.MapPost("/format", async (HttpRequest request) => Answer(await Format(request)));
app.MapGet("/items/{id:int:range(0,999)}", (int id) => Volatile.Read(ref items[id]) is { } item ? Answer(item) : Results.NotFound());
app.MapPut("/items/{id:int:range(0,999)}", async (int id, HttpRequest request) =>
{
    if (request.ContentLength > 4 * 1024)
    {
        return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
    }

    var text = await Format(request);
    if (text != null)
    {
        Volatile.Write(ref items[id], text);
    }

    return Answer(text);
});
app.MapPost("/stop", (IHostApplicationLifetime lifetime) =>
{
    lifetime.StopApplication();
    return Results.Text("stopping\n");
});
app.Lifetime.ApplicationStarted.Register(() => Console.WriteLine($"listening on {string.Join("", app.Urls).Replace("http://", "")}"));
app.Run();

static IResult Answer(byte[]? text) => text == null ? Results.BadRequest() : Results.Bytes(text, "text/plain; charset=utf-8");

async Task<byte[]?> Format(HttpRequest request)
{
    try
    {
        using var document = await JsonDocument.ParseAsync(request.Body);
        var output = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(output, writing))
        {
            document.WriteTo(writer);
        }

        output.Write("\n"u8);
        return output.WrittenSpan.ToArray();
    }
    catch (JsonException)
    {
        return null;
    }
}
