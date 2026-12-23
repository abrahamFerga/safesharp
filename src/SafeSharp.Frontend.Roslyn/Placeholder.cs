using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// The class with which generic code is checked in place of a type parameter that can stand for an owner, see ADR-0021. It
/// has no members, and a name that no program can write.
/// </summary>
internal static class Placeholder
{
    public const string Name = "<any type>";

    private static readonly Lazy<INamedTypeSymbol> Created = new(Create);

    /// <summary>Excludes null, as generic code has to assume that its type parameter does.</summary>
    public static ITypeSymbol Type => Created.Value.WithNullableAnnotation(NullableAnnotation.NotAnnotated);

    private static INamedTypeSymbol Create()
    {
        MemberDeclarationSyntax declaration = SyntaxFactory.ClassDeclaration(SyntaxFactory.Identifier(Name))
            .AddModifiers(SyntaxFactory.Token(SyntaxKind.InternalKeyword), SyntaxFactory.Token(SyntaxKind.SealedKeyword));
        var tree = SyntaxFactory.SyntaxTree(
            SyntaxFactory.CompilationUnit().AddMembers(declaration).NormalizeWhitespace(),
            new CSharpParseOptions(RoslynFrontend.SourceLanguageVersion));
        return CSharpProgram.Create(tree).Assembly.GlobalNamespace.GetTypeMembers().Single();
    }
}
