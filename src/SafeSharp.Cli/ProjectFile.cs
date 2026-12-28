using System.Xml;
using System.Xml.Linq;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.Cli;

/// <summary>
/// Whether the managed build of a program has the invariant culture, which a native program always has, see ADR-0043. This only reads
/// the XML of the project file and does not evaluate it as MSBuild does, so it can be wrong for unusual projects. It only leads to a
/// warning.
/// </summary>
internal static class ProjectFile
{
    private const string Property = "InvariantGlobalization";

    /// <summary>More characters than a project file has.</summary>
    private const int MaxLength = 10_000_000;

    /// <summary>A warning if the program uses the culture and its project is known not to set the property.</summary>
    /// <param name="mainFile">The source file with the entry point. Its folder or one above it has the project.</param>
    public static CompilerDiagnostic? Check(CultureUse? use, string mainFile)
    {
        try
        {
            return use is not null && FindWithoutProperty(Path.GetDirectoryName(Path.GetFullPath(mainFile))) is { } project
                ? new CompilerDiagnostic(
                    DiagnosticCodes.CultureOfMachine,
                    DiagnosticSeverity.Warning,
                    $"on .NET, {use.What} depends on the culture of the machine, but a native program always has the invariant culture; "
                        + $"add '<{Property}>true</{Property}>' to a 'PropertyGroup' of '{Path.GetFileName(project)}', so that both give the same",
                    use.Span)
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or XmlException or ArgumentException or NotSupportedException)
        {
            return null; // Nothing is known about the project.
        }
    }

    private static string? FindWithoutProperty(string? folder)
    {
        while (folder is not null)
        {
            string[] projects = [.. Directory.EnumerateFiles(folder).Where(f => f.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal)];
            if (projects is [var first, ..])
            {
                // With several, the source does not say which one is meant.
                return projects.Any(p => IsSet(Read(p)) ?? false) || (projects.Any(p => IsSet(Read(p)) is null) && IsSetAbove(folder)) ? null : first;
            }

            folder = Path.GetDirectoryName(folder);
        }

        return null;
    }

    /// <summary>MSBuild takes only the nearest Directory.Build.props, which can import the next one.</summary>
    private static bool IsSetAbove(string? folder)
    {
        for (; folder is not null; folder = Path.GetDirectoryName(folder))
        {
            string file = Path.Join(folder, "Directory.Build.props");
            if (!File.Exists(file))
            {
                continue;
            }

            var properties = Read(file);
            if (IsSet(properties) is { } isSet)
            {
                return isSet;
            }

            if (!properties.Descendants().Any(e => e.Name.LocalName == "Import"))
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>Null if the file does not have the property. The last one counts, and one that has to be evaluated counts as set.</summary>
    private static bool? IsSet(XDocument project) =>
        project.Descendants().LastOrDefault(e => e.Name.LocalName.Equals(Property, StringComparison.OrdinalIgnoreCase) && e.Parent?.Name.LocalName == "PropertyGroup") is { } property
            ? property.Value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase) || property.Value.Contains('$')
            : null;

    private static XDocument Read(string path)
    {
        OutputPath.Check(path, []); // Opening a FIFO would wait for ever.
        using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxLength });
        return XDocument.Load(reader);
    }
}
