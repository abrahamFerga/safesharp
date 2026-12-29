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
    /// Whether the operation is a <c>return</c> of the method itself, and no <c>yield</c>. One in a lambda gives its value to whoever calls the delegate.
    /// </summary>
    private static bool IsReturn(IOperation? operation)
    {
        return operation is IReturnOperation { Kind: OperationKind.Return } && LambdaOf(operation) is null;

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
    /// <c>this</c>, which is always the first, as in every method. A lambda that only names fields of <c>this</c> uses each of them on its
    /// own, as in Rust, so that <c>_items.RemoveAll(i =&gt; i.Age &lt; _limit)</c> is possible. A parameter of a primary constructor that the
    /// class keeps is a field as well. A constant is no variable.
    /// </summary>
    public ImmutableArray<(ISymbol? Variable, ImmutableArray<IOperation> Uses)> CapturedBy(IAnonymousFunctionOperation lambda)
    {
        var uses = new List<(ISymbol? Variable, IOperation Use)>();
        foreach (var operation in MethodBody.OperationsIn(lambda.Body))
        {
            switch (operation)
            {
                case { ConstantValue.HasValue: true }:
                    break;
                case var _ when SubsetTypes.IsThis(operation) || CapturedParameters.IsUse(operation):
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

        if (uses.All(u => u.Variable is not null || NamedField(u.Use) is not null))
        {
            uses = [.. uses.Select(u => u.Variable is null ? (NamedField(u.Use), CapturedParameters.IsUse(u.Use) ? u.Use : u.Use.Parent!) : u)];
        }

        return [.. uses.GroupBy(u => u.Variable, u => u.Use, SymbolEqualityComparer.Default).OrderBy(g => g.Key is not null).Select(g => (g.Key, g.ToImmutableArray()))];

        ISymbol? NamedField(IOperation self) => self.Parent switch
        {
            _ when CapturedParameters.IsUse(self) => ((IParameterReferenceOperation)self).Parameter,
            IFieldReferenceOperation { Field.IsConst: false } field => field.Field.OriginalDefinition,
            IPropertyReferenceOperation { Property: { IsIndexer: false } property } => FieldOf(property),
            _ => null,
        };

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
        (use.Parent is { } user && Changed(user) == use) || Deconstruction.IsTarget(use) || IsMoved(use) || IsChangedThrough(use, isExclusive, returnsExclusive: false));

    /// <summary>
    /// Whether a variable with a lent object moves on to another one. A delegate would still see the first object, and in C# it sees the
    /// variable.
    /// </summary>
    public bool MovesOn(ILocalSymbol local) => IsLentLocal(local) && _operations.OfType<ILocalReferenceOperation>()
        .Any(l => SymbolEqualityComparer.Default.Equals(l.Local, local) && !l.IsDeclaration
            && (l.Parent is ISimpleAssignmentOperation assignment && assignment.Target == l || Deconstruction.IsTarget(l)));
}
