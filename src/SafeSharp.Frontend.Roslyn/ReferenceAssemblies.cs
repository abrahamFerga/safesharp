using System.Collections.Immutable;
using System.Reflection;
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

    /// <summary>
    /// The runtime version that the SDK which built the compiler bundles; with the SDK of global.json, the version
    /// whose reference pack the managed oracle of the tests compiles against (ADR-0020). Not the newest pack, which
    /// differs with two patch SDKs installed, and not the runtime this runs on, which can be a newer patch installed
    /// without its SDK.
    /// </summary>
    internal static string PackVersion { get; } = typeof(ReferenceAssemblies).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "ReferencePackVersion").Value!;

    private static ImmutableArray<MetadataReference> Load()
    {
        // <root>/shared/Microsoft.NETCore.App/<version>/System.Private.CoreLib.dll
        string runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)
            ?? throw new InvalidOperationException("The .NET runtime directory is unknown.");
        string pack = Path.GetFullPath(Path.Combine(runtime, "..", "..", "..", "packs", "Microsoft.NETCore.App.Ref"));
        string directory = Path.Combine(pack, PackVersion, "ref", TargetFramework);
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException(
                $"The {TargetFramework} reference assemblies of .NET {PackVersion}, against which this compiler was built, " +
                $"were not found at '{directory}'. Install the .NET SDK pinned by global.json, which brings them.");
        }

        return [.. Directory.GetFiles(directory, "*.dll")
            .Order(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path))];
    }
}
