using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// What lambdas do with the variables around them, see ADR-0049. The code of a lambda belongs to the method that contains it for
/// everything else that is inferred: creating a delegate is what lets something change <c>this</c>.
/// </summary>
internal sealed partial class MethodEffects
{
    /// <summary>
    /// Whether the operation is a <c>return</c> of the method itself. One in a lambda gives its value to whoever calls the delegate.
    /// </summary>
    private static bool IsReturn(IOperation? operation)
    {
        return operation is IReturnOperation && LambdaOf(operation) is null;

        static IOperation? LambdaOf(IOperation operation)
        {
            var current = operation.Parent;
            while (current is not (null or IAnonymousFunctionOperation))
            {
                current = current.Parent;
            }

            return current;
        }
    }

    /// <summary>
    /// The uses of each variable around a lambda in its code and in the lambdas in it, in the order of the first use. The key is null for
    /// <c>this</c>. A constant is no variable.
    /// </summary>
    public static ImmutableArray<(ISymbol? Variable, ImmutableArray<IOperation> Uses)> CapturedBy(IAnonymousFunctionOperation lambda)
    {
        var uses = new List<(ISymbol? Variable, IOperation Use)>();
        foreach (var operation in lambda.Body.Descendants())
        {
            switch (operation)
            {
                case { ConstantValue.HasValue: true }:
                    break;
                case IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance }:
                    uses.Add((null, operation));
                    break;
                case ILocalReferenceOperation { Local: var local } when !IsInside(local):
                    uses.Add((local, operation));
                    break;
                case IParameterReferenceOperation { Parameter: var parameter } when !IsInside(parameter):
                    uses.Add((parameter, operation));
                    break;
            }
        }

        return [.. uses.GroupBy(u => u.Variable, u => u.Use, SymbolEqualityComparer.Default).Select(g => (g.Key, g.ToImmutableArray()))];

        bool IsInside(ISymbol variable) => variable.DeclaringSyntaxReferences is [var declaration]
            && declaration.SyntaxTree == lambda.Syntax.SyntaxTree
            && lambda.Syntax.Span.Contains(declaration.Span);
    }

    /// <summary>
    /// Whether one of these uses of a captured variable changes it or something reached through it. If not, the lambda only shares it.
    /// Lowering checks every use again, so a mistake here is an error for the program and never unsafe.
    /// </summary>
    /// <param name="isExclusive">Which variables with lent objects need exclusive access.</param>
    public bool IsChangedBy(IEnumerable<IOperation> uses, Func<ILocalSymbol, bool> isExclusive) => uses.Any(use =>
        (use.Parent is { } user && Changed(user) == use) || IsMoved(use) || IsChangedThrough(use, isExclusive, returnsExclusive: false));

    /// <summary>
    /// Whether a variable with a lent object moves on to another one. A delegate would still see the first object, and in C# it sees the
    /// variable.
    /// </summary>
    public bool MovesOn(ILocalSymbol local) => IsLentLocal(local) && _operations.OfType<ISimpleAssignmentOperation>()
        .Any(a => a.Target is ILocalReferenceOperation { Local: var target } && SymbolEqualityComparer.Default.Equals(target, local));
}
