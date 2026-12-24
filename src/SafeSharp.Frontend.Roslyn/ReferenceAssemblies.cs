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

    /// <summary>
    /// The runtime version that the SDK which built the compiler bundles; with the SDK of global.json, the version
    /// whose reference pack the managed oracle of the tests compiles against (ADR-0020). Not the newest pack, which
    /// differs with two patch SDKs installed, and not the runtime this runs on, which can be a newer patch installed
    /// without its SDK.
    /// </summary>
    internal static string PackVersion { get; } = typeof(ReferenceAssemblies).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "ReferencePackVersion").Value!;

    // After PackVersion, which it reads.
    private static readonly Lazy<ImmutableArray<MetadataReference>> Cached = new(() => Load(RuntimeDirectory(), PackVersion));

    public static ImmutableArray<MetadataReference> Net110 => Cached.Value;

    /// <summary>The types that .NET lacks, such as <c>Result</c>, see ADR-0028. The library implements them for a native program.</summary>
    public static MetadataReference Core { get; } = MetadataReference.CreateFromFile(typeof(SafeSharp.None).Assembly.Location);

    /// <summary>
    /// The folder of the reference assemblies of <paramref name="packVersion"/> in the .NET root of
    /// <paramref name="runtimeDirectory"/>, <c>&lt;root&gt;/shared/Microsoft.NETCore.App/&lt;version&gt;</c>. The version
    /// of that folder plays no part: the runtime can be a newer patch than the pack.
    /// </summary>
    internal static string PackDirectory(string runtimeDirectory, string packVersion) =>
        Path.Combine(
            Path.GetFullPath(Path.Combine(runtimeDirectory, "..", "..", "..", "packs", "Microsoft.NETCore.App.Ref")),
            packVersion,
            "ref",
            TargetFramework);

    // <root>/shared/Microsoft.NETCore.App/<version>, the folder of the runtime this runs on.
    private static string RuntimeDirectory() =>
        Path.GetDirectoryName(typeof(object).Assembly.Location)
            ?? throw new InvalidOperationException("The .NET runtime directory is unknown.");

    /// <summary>
    /// Every reference assembly of <paramref name="packVersion"/> in the .NET root of <paramref name="runtimeDirectory"/>,
    /// or an exception that names the folder it expected.
    /// </summary>
    internal static ImmutableArray<MetadataReference> Load(string runtimeDirectory, string packVersion)
    {
        string directory = PackDirectory(runtimeDirectory, packVersion);
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException(
                $"The {TargetFramework} reference assemblies of .NET {packVersion}, against which this compiler was built, " +
                $"were not found at '{directory}'. Install the .NET SDK pinned by global.json, which brings them.");
        }

        return [.. Directory.GetFiles(directory, "*.dll")
            .Order(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path))];
    }
}
