using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Loads the .NET 11 reference assemblies from the SDK targeting pack. The whole pack is referenced so that valid C#
/// binds exactly as it does under dotnet build; the allowlist, not a missing reference, is what rejects BCL usage.
/// </summary>
internal static class ReferenceAssemblies
{
    private const string TargetFramework = "net11.0";

    private static readonly Lazy<ImmutableArray<MetadataReference>> Cached = new(Load);

    public static ImmutableArray<MetadataReference> Net110 => Cached.Value;

    private static ImmutableArray<MetadataReference> Load()
    {
        // <root>/shared/Microsoft.NETCore.App/<version>/System.Private.CoreLib.dll
        string runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)
            ?? throw new InvalidOperationException("The .NET runtime directory is unknown.");
        string version = Path.GetFileName(runtime);
        string pack = Path.GetFullPath(Path.Combine(runtime, "..", "..", "..", "packs", "Microsoft.NETCore.App.Ref"));

        // The pack of the runtime this runs on, which is the runtime that the pinned SDK bundles, not the newest pack:
        // the managed oracle compiles against that one too (ADR-0020). With two patch SDKs installed, the newest pack
        // would differ from it.
        string directory = Path.Combine(pack, version, "ref", TargetFramework);
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException(
                $"The {TargetFramework} reference assemblies of the .NET runtime {version} were not found at '{directory}'. " +
                "Install the .NET SDK pinned by global.json, which brings this runtime and its targeting pack.");
        }

        return [.. Directory.GetFiles(directory, "*.dll")
            .Order(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path))];
    }
}
