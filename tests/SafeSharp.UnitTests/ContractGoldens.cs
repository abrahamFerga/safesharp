using System.Text;
using SafeSharp.Frontend.Roslyn;

namespace SafeSharp.UnitTests;

/// <summary>
/// The printed contracts of the examples and of the library, in tests/contracts. A change of a body that changes what
/// callers may do changes one of these files, so a review sees it. To write them again, see docs/contracts.md.
/// </summary>
internal static class ContractGoldens
{
    public const string Library = "library";
    public const string UpdateVariable = "SAFESHARP_UPDATE_CONTRACTS";

    /// <summary>With no files of the examples, the golden files could not be compared, so the names come from both folders.</summary>
    public static string[] Examples =>
    [
        .. Files("contracts/examples", ".txt")
            .Concat(IsUpdate ? Files("examples", ".cs").Where(e => Print(e) is not null) : [])
            .Distinct()
            .Order(StringComparer.Ordinal),
    ];

    private static bool IsUpdate => Environment.GetEnvironmentVariable(UpdateVariable) == "1";

    /// <summary>A folder that the build copies next to the tests.</summary>
    public static string SourceFolder(string name) => Path.Combine(AppContext.BaseDirectory, name);

    /// <param name="name"><see cref="Library"/>, or the path of an example with <c>/</c>.</param>
    /// <returns>Null if the example is rejected.</returns>
    public static string? Print(string name) => name == Library
        ? ProgramContracts.OfLibrary().Print()
        : RoslynFrontend.Compile(name, File.ReadAllBytes(SourceFolder(name))).Contracts?.Print();

    /// <summary>Fails with the lines that differ. An update writes the file and fails as well, so that no run with it passes for a test.</summary>
    public static void Check(string name, string actual)
    {
        string relative = $"contracts/{Path.ChangeExtension(name, ".txt")}";
        string file = SourceFolder(relative);
        string expected = File.Exists(file) ? File.ReadAllText(file).ReplaceLineEndings("\n") : "";
        if (expected == actual)
        {
            return;
        }

        if (IsUpdate)
        {
            string source = Path.Combine(Repository(), "tests", relative);
            Directory.CreateDirectory(Path.GetDirectoryName(source)!);
            File.WriteAllText(source, actual, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            Assert.Fail($"tests/{relative} was written. Review the change, and run the tests again without {UpdateVariable}.");
        }

        Assert.Fail($"The contracts of {name} are not the ones of tests/{relative} (-), but these (+):\n\n{Difference(expected, actual)}\n"
            + $"If callers may see this change, write the file again with {UpdateVariable}=1, see docs/contracts.md.");
    }

    /// <summary>
    /// The lines that are only in one of the texts, each under the type, member and condition that it belongs to, which are
    /// the lines above it that are indented less.
    /// </summary>
    public static string Difference(string expected, string actual)
    {
        string[] old = expected.Split('\n');
        string[] now = actual.Split('\n');

        // The length of the longest common part of what is left from each pair of lines on.
        var common = new int[old.Length + 1, now.Length + 1];
        for (int i = old.Length - 1; i >= 0; i--)
        {
            for (int j = now.Length - 1; j >= 0; j--)
            {
                common[i, j] = old[i] == now[j] ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);
            }
        }

        var difference = new StringBuilder();
        var shown = new List<string>();
        for (int i = 0, j = 0; i < old.Length || j < now.Length;)
        {
            if (i < old.Length && j < now.Length && old[i] == now[j])
            {
                i++;
                j++;
            }
            else if (j == now.Length || (i < old.Length && common[i + 1, j] >= common[i, j + 1]))
            {
                Add('-', old, i++);
            }
            else
            {
                Add('+', now, j++);
            }
        }

        return difference.ToString();

        void Add(char sign, string[] lines, int index)
        {
            if (lines[index].Length == 0)
            {
                return;
            }

            string[] headers = [.. Headers(lines, index)];
            foreach (string header in headers.Where((h, level) => level >= shown.Count || shown[level] != h))
            {
                difference.Append(header).Append('\n');
            }

            shown = [.. headers, lines[index]];
            difference.Append(sign).Append(' ').Append(lines[index]).Append('\n');
        }
    }

    private static IEnumerable<string> Headers(string[] lines, int index)
    {
        var headers = new Stack<string>();
        int indent = Indent(lines[index]);
        for (int i = index - 1; i >= 0 && indent > 0; i--)
        {
            if (lines[i].Length > 0 && Indent(lines[i]) < indent)
            {
                indent = Indent(lines[i]);
                headers.Push(lines[i]);
            }
        }

        return headers;
    }

    private static int Indent(string line) => line.Length - line.TrimStart(' ').Length;

    /// <summary>Without extension-specific names: each path as that of the example, with <c>/</c>.</summary>
    private static IEnumerable<string> Files(string folder, string extension) => Directory.Exists(SourceFolder(folder))
        ? Directory.GetFiles(SourceFolder(folder), $"*{extension}", SearchOption.AllDirectories)
            .Select(f => $"examples/{Path.ChangeExtension(Path.GetRelativePath(SourceFolder(folder), f), ".cs").Replace('\\', '/')}")
        : [];

    private static string Repository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "SafeSharp.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("The tests are not inside the repository.");
        }

        return folder.FullName;
    }
}
