using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Loads the .NET 10 reference assemblies from the SDK targeting pack. The whole pack is referenced so that valid C#
/// binds exactly as it does under dotnet build; the allowlist, not a missing reference, is what rejects BCL usage.
/// </summary>
internal static class ReferenceAssemblies
{
    private const string TargetFramework = "net10.0";

    private static readonly Lazy<ImmutableArray<MetadataReference>> Cached = new(Load);

    public static ImmutableArray<MetadataReference> Net100 => Cached.Value;

    private static ImmutableArray<MetadataReference> Load()
    {
        // <root>/shared/Microsoft.NETCore.App/<version>/System.Private.CoreLib.dll
        string runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)
            ?? throw new InvalidOperationException("The .NET runtime directory is unknown.");
        string pack = Path.GetFullPath(Path.Combine(runtime, "..", "..", "..", "packs", "Microsoft.NETCore.App.Ref"));
        if (!Directory.Exists(pack))
        {
            throw new DirectoryNotFoundException($"The .NET targeting pack was not found at '{pack}'. Install the .NET 10 SDK.");
        }

        string directory = Directory.GetDirectories(pack)
            .Where(d => Version.TryParse(Path.GetFileName(d), out _))
            .OrderByDescending(d => Version.Parse(Path.GetFileName(d)))
            .Select(d => Path.Combine(d, "ref", TargetFramework))
            .FirstOrDefault(Directory.Exists)
            ?? throw new DirectoryNotFoundException($"No {TargetFramework} reference assemblies exist under '{pack}'.");

        return [.. Directory.GetFiles(directory, "*.dll")
            .Order(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path))];
    }
}
