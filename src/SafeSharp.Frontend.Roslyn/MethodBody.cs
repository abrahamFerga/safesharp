using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>The validated code of a method, constructor or accessor of the program, before generic instantiation.</summary>
/// <param name="Body">Null for a constructor that only exists because of field initializers or owners.</param>
/// <param name="Initializers">For constructors: the values of fields, in the order in which C# evaluates them.</param>
internal sealed record MethodBody(
    IMethodSymbol Symbol,
    IBlockOperation? Body,
    ImmutableArray<(IFieldSymbol Field, IOperation Value)> Initializers)
{
    /// <summary>For the constructor of a record: the fields that get its parameters, before the initializers.</summary>
    public ImmutableArray<(IFieldSymbol Field, IParameterSymbol Value)> Positional { get; init; } = [];
}
