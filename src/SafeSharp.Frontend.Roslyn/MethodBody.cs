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

    /// <summary>
    /// An operation and everything in it that runs with it. The code of a local function is a method of its own, see ADR-0047, and nothing
    /// evaluates what <c>nameof</c> names.
    /// </summary>
    public static IEnumerable<IOperation> OperationsIn(IOperation root)
    {
        var pending = new Stack<IOperation>([root]);
        while (pending.TryPop(out var operation))
        {
            yield return operation;
            if (operation is not (ILocalFunctionOperation or INameOfOperation))
            {
                foreach (var child in operation.ChildOperations.Reverse())
                {
                    pending.Push(child);
                }
            }
        }
    }
}
