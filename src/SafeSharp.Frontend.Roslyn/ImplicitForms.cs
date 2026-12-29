using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// A use of a property or an indexer. For <c>list[^1]</c>, the operation tree has another operation than for <c>list[0]</c>, although both
/// use the same indexer, see ADR-0047.
/// </summary>
internal readonly record struct PropertyUse(IPropertySymbol Property, IOperation? Instance)
{
    public static PropertyUse? Of(IOperation? operation) => operation switch
    {
        IPropertyReferenceOperation reference => new PropertyUse(reference.Property, reference.Instance),
        IImplicitIndexerReferenceOperation { IndexerSymbol: IPropertySymbol property } reference => new PropertyUse(property, reference.Instance),
        _ => null,
    };
}

/// <summary>Positions such as <c>^1</c>, and ranges such as <c>1..^1</c>.</summary>
internal static class Positions
{
    /// <summary>The number in <c>^n</c>, or null for another operation.</summary>
    public static IOperation? FromEnd(IOperation? position) => position is IUnaryOperation { OperatorKind: UnaryOperatorKind.Hat, Operand: var number } ? number : null;

    /// <summary>The number in a position of a range, which C# converts to an <c>Index</c>.</summary>
    public static IOperation NumberOf(IOperation position) =>
        FromEnd(position) ?? (position is IConversionOperation { IsImplicit: true, Type.Name: "Index", Operand: var number } ? number : position);

    /// <summary>The numbers in a position or range, in the order of the source.</summary>
    public static ImmutableArray<IOperation> NumbersOf(IOperation argument) => argument is IRangeOperation range
        ? [.. new[] { range.LeftOperand, range.RightOperand }.OfType<IOperation>().Select(NumberOf)]
        : [NumberOf(argument)];
}

/// <summary>Expressions with <c>?.</c>. Behind each is another operation that stands for the object, see ADR-0047.</summary>
internal static class ConditionalAccess
{
    /// <summary>
    /// Whether <c>a?.B ?? c</c> gives the value of B as soon as there is an <c>a</c>, so that no nullable value is needed between. If B
    /// itself can be null, <c>c</c> is also for that.
    /// </summary>
    public static bool GivesValue(ICoalesceOperation coalesce) =>
        coalesce is { Value: IConditionalAccessOperation access, Type: { IsValueType: true } type } && !SmallTypes.IsNullable(type) && SymbolEqualityComparer.Default.Equals(ResultOf(access).Type, type);

    /// <summary>What a chain of <c>?.</c> gives if nothing in it is null.</summary>
    public static IOperation ResultOf(IConditionalAccessOperation access)
    {
        while (access.WhenNotNull is IConditionalAccessOperation next)
        {
            access = next;
        }

        return access.WhenNotNull;
    }

    /// <summary>The whole chain that contains a link.</summary>
    public static IOperation WholeOf(IConditionalAccessOperation access)
    {
        while (access.Parent is IConditionalAccessOperation outer && outer.WhenNotNull == access)
        {
            access = outer;
        }

        return access;
    }

    /// <summary>The expression before <c>?.</c> for which an operation stands.</summary>
    public static IOperation ObjectOf(IConditionalAccessInstanceOperation instance)
    {
        for (IOperation current = instance; current.Parent is { } parent; current = parent)
        {
            if (parent is IConditionalAccessOperation access && access.WhenNotNull == current)
            {
                return access.Operation;
            }
        }

        throw new InvalidOperationException("Nothing is accessed.");
    }

    /// <summary>The operation that stands for the object of a link.</summary>
    public static IOperation InstanceOf(IConditionalAccessOperation access) =>
        access.WhenNotNull.DescendantsAndSelf().OfType<IConditionalAccessInstanceOperation>().First(i => ObjectOf(i) == access.Operation);
}
