using System.Text;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>The goal of v0.1: the JSON tool of <c>examples/v01</c>, unchanged, with all its cases on .NET and natively.</summary>
public class FlagshipTests
{
    /// <summary>The deepest input that the tool allows. A case has one level more.</summary>
    private const int Levels = 512;

    [Fact]
    public void Every_case_of_the_json_tool_gives_the_expected_output_on_dotnet_and_natively()
    {
        using var directory = new TempDirectory();
        string example = Path.Combine(AppContext.BaseDirectory, "examples", "v01");
        string source = Path.Combine(example, "JsonFormat");
        string assembly = directory.PathOf("json.dll");
        var compilation = ManagedOracle.Compile(source, assembly);
        Assert.True(compilation.Succeeded, compilation.AllOutput);
        string[] programs = [.. new[] { 0, 3 }.Select(l => SafeSharpCli.Build(source, directory.PathOf($"json{l}.exe"), l))];

        var cases = Cases(example).ToArray();
        Assert.True(cases.Length >= 83, $"only {cases.Length} cases");
        var differences = new StringBuilder();
        foreach (var (name, input, expected, status) in cases)
        {
            Check("dotnet", ManagedOracle.ExecuteInHost(assembly, input));
            foreach (string program in programs)
            {
                Check(Path.GetFileName(program), NativeProgram.RequireFinished(program, NativeProgram.Run(program, [], NativeProgram.TimeLimit, input: input)));
            }

            void Check(string side, ProcessResult result)
            {
                if ((result.ExitCode, result.StandardError, result.StandardOutput.ReplaceLineEndings("\n")) != (status, "", expected))
                {
                    differences.Append($"{name}, {side}: status {result.ExitCode}, {result.StandardError}{result.StandardOutput}\n");
                }
            }
        }

        Assert.Equal("", differences.ToString());
    }

    internal static IEnumerable<(string Name, byte[] Input, string Expected, int Status)> Cases(string example)
    {
        foreach (string folder in new[] { "valid", "invalid" })
        {
            foreach (string path in Directory.GetFiles(Path.Combine(example, "cases", folder), "*.json").Order(StringComparer.Ordinal))
            {
                string name = $"{folder}/{Path.GetFileName(path)}";
                string expected = File.ReadAllText(Path.ChangeExtension(path, ".expected")).ReplaceLineEndings("\n");
                yield return (name, File.ReadAllBytes(path), expected, folder == "valid" ? 0 : 1);
                if (folder == "valid")
                {
                    yield return ($"{name} (again)", Encoding.UTF8.GetBytes(expected), expected, 0);
                }
            }
        }

        var deep = new StringBuilder();
        for (int i = 0; i < Levels - 1; i++)
        {
            deep.Append(' ', 2 * i).Append("[\n");
        }

        deep.Append(' ', 2 * (Levels - 1)).Append("[]\n");
        for (int i = Levels - 2; i >= 0; i--)
        {
            deep.Append(' ', 2 * i).Append("]\n");
        }

        yield return ($"{Levels} levels", Encoding.ASCII.GetBytes(new string('[', Levels) + new string(']', Levels)), deep.ToString(), 0);
    }
}
