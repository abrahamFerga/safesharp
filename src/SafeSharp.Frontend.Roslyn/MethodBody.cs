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
    /// <summary>An operation and everything in it, without the code of local functions, which are methods of their own, see ADR-0047.</summary>
    public static IEnumerable<IOperation> OperationsIn(IOperation root)
    {
        var pending = new Stack<IOperation>([root]);
        while (pending.TryPop(out var operation))
        {
            yield return operation;
            if (operation is not ILocalFunctionOperation)
            {
                foreach (var child in operation.ChildOperations.Reverse())
                {
                    pending.Push(child);
                }
            }
        }
    }
}
