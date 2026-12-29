using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Something in a program whose result depends on the culture on .NET, unless the project has InvariantGlobalization, see ADR-0043.
/// </summary>
/// <param name="What">For a message.</param>
public sealed record CultureUse(string What, SourceSpan Span)
{
    /// <summary>
    /// The first one in the order of the files and their text, or null. The texts of integers are left out: only cultures with another
    /// minus sign change them, and nearly every program has one.
    /// </summary>
    internal static CultureUse? FindFirst(SubsetValidation program, IReadOnlyList<SyntaxTree> files, DiagnosticSink sink)
    {
        var order = files.Select((tree, i) => (tree, i)).ToDictionary(f => f.tree, f => f.i);
        return program.Bodies
            .SelectMany(b => b.Initializers.Select(i => i.Value).Append(b.Body).OfType<IOperation>())
            .SelectMany(o => o.DescendantsAndSelf())
            .Select(o => (Operation: o, What: Describe(o)))
            .Where(u => u.What is not null)
            .OrderBy(u => order[u.Operation.Syntax.SyntaxTree]).ThenBy(u => u.Operation.Syntax.SpanStart).ThenBy(u => u.Operation.Syntax.Span.Length)
            .Select(u => new CultureUse(u.What!, sink.ToSpan(u.Operation.Syntax.GetLocation())!))
            .FirstOrDefault();
    }

    private static string? Describe(IOperation operation) => operation switch
    {
        IInvocationOperation { TargetMethod: { ContainingAssembly: not ISourceAssemblySymbol } method } => DependsOnCulture(method) ? $"'{method.ToDisplayString()}'"
            : HasTextToCompare(method) ? $"'{method.ToDisplayString()}'"
            : method.Name is "Write" or "WriteLine" or "Append" ? OfNumber(method.Parameters.FirstOrDefault()?.Type)
            : method.Name == "AppendFormatted" ? OfNumber(method.TypeArguments.FirstOrDefault())
            : null,
        IInvocationOperation { TargetMethod: var method } => HasTextToCompare(method) ? $"'{method.ToDisplayString()}'" : null,
        IObjectCreationOperation { Type: INamedTypeSymbol type, Constructor: { } constructor } =>
            !HasComparer(constructor) && (IsSortedByText(type) || HasTextToCompare(type.TypeParameters, type.TypeArguments)) ? $"'{type.ToDisplayString()}'" : null,
        IFieldReferenceOperation { Field: { ContainingType: { Name: nameof(StringComparison), ContainingAssembly: not ISourceAssemblySymbol }, Name: var name } } =>
            name.Contains("Culture", StringComparison.Ordinal) ? $"'StringComparison.{name}'" : null,
        IMemberReferenceOperation { ConstantValue.HasValue: false, Member: { ContainingAssembly: ISourceAssemblySymbol } member } => HasTextToCompare(member) ? $"'{member.ToDisplayString()}'" : null,
        IInterpolationOperation { Expression.Type: var type } => OfNumber(type),
        _ => TextOperands.Find(operation)?.Select(o => OfNumber(o.Type)).FirstOrDefault(w => w is not null),
    };

    private static bool DependsOnCulture(IMethodSymbol method) => (method.ContainingType.SpecialType, method.Name) switch
    {
        (SpecialType.System_String, "StartsWith" or "EndsWith" or "IndexOf" or "LastIndexOf" or "Compare" or "CompareTo") =>
            SubsetTypes.IsString(method.Parameters[0].Type) && !method.Parameters.Any(p => p.Type.Name == nameof(StringComparison)),
        (SpecialType.System_String or SpecialType.System_Char, "ToUpper" or "ToLower") => true,
        (SpecialType.System_Single or SpecialType.System_Double, "ToString" or "Parse" or "TryParse") => true,
        (SpecialType.System_Array, "Sort") => SubsetTypes.IsString(method.TypeArguments.FirstOrDefault()) && !HasComparer(method),
        (_, "Sort") when SpanTypes.Find(method) is not null => SubsetTypes.IsString(method.TypeArguments.FirstOrDefault()) && (method.ReducedFrom ?? method).Parameters.Length == 1,
        (_, "Sort" or "BinarySearch") =>
            method.ContainingType is { Name: "List", TypeArguments: [var element] } && SubsetTypes.IsString(element) && !HasComparer(method),
        _ => false,
    };

    /// <summary>The only comparer that a program can give is the ordinal one, see ADR-0052.</summary>
    private static bool HasComparer(IMethodSymbol method) => method.Parameters.Any(p => p.Type.Name is "IComparer");

    /// <summary>A collection of .NET that compares strings with each other.</summary>
    private static bool IsSortedByText(INamedTypeSymbol type) => type.ContainingAssembly is not ISourceAssemblySymbol && (type.Name, type.TypeArguments) switch
    {
        ("SortedDictionary" or "SortedSet", [var key, ..]) => SubsetTypes.IsString(key),
        ("PriorityQueue", [_, var priority]) => SubsetTypes.IsString(priority),
        _ => false,
    };

    /// <summary>The same for a member of the program, which can also use the type parameters of its type.</summary>
    private static bool HasTextToCompare(ISymbol member) => HasTextToCompare(member.ContainingType.TypeParameters, member.ContainingType.TypeArguments)
        || (member is IMethodSymbol method && HasTextToCompare(method.TypeParameters, method.TypeArguments));

    /// <summary>Whether generic code of the program gets a string where it may call <c>IComparable&lt;T&gt;.CompareTo</c>.</summary>
    private static bool HasTextToCompare(ImmutableArray<ITypeParameterSymbol> parameters, ImmutableArray<ITypeSymbol> arguments) =>
        parameters.Zip(arguments).Any(p => p.First.ContainingAssembly is ISourceAssemblySymbol && SubsetTypes.IsString(p.Second)
            && p.First.ConstraintTypes.Any(c => c is { Name: "IComparable", ContainingNamespace.Name: "System" }));

    private static string? OfNumber(ITypeSymbol? type) => SubsetTypes.IsFloating(SmallTypes.Underlying(type)) ? $"the text of a '{type!.ToDisplayString()}'" : null;
}
