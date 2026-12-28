using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>What an assignment or a loop does with the parts of a value, see ADR-0048.</summary>
/// <param name="Target">A place, a new variable or a discard. For more parts, the whole left side.</param>
/// <param name="Value">The expression for this part, if the value is a tuple expression. Null if it is a part of another value.</param>
/// <param name="ValueType">The type of the part, if the program can see it.</param>
/// <param name="Method">What gives the parts, or null for a tuple.</param>
/// <param name="Parts">Empty for a target that gets a value.</param>
internal sealed record Deconstruction(IOperation Target, IOperation? Value, ITypeSymbol? ValueType, IMethodSymbol? Method, bool HasUserConversion, ImmutableArray<Deconstruction> Parts)
{
    public static Deconstruction Of(IDeconstructionAssignmentOperation operation) =>
        Of(operation.Target, operation.Value, operation.Value.Type, operation.SemanticModel!.GetDeconstructionInfo((AssignmentExpressionSyntax)operation.Syntax));

    /// <param name="element">The type of what the loop goes through.</param>
    /// <returns>Null if the loop has one variable.</returns>
    public static Deconstruction? Of(IForEachLoopOperation loop, ITypeSymbol? element) =>
        loop.LoopControlVariable is var target && WithoutDeclaration(target) is ITupleOperation && loop.Syntax is ForEachVariableStatementSyntax syntax
            ? Of(target, value: null, element, loop.SemanticModel!.GetDeconstructionInfo(syntax))
            : null;

    private static Deconstruction Of(IOperation target, IOperation? value, ITypeSymbol? type, DeconstructionInfo info)
    {
        target = WithoutDeclaration(target);
        if (target is not ITupleOperation { Elements: var targets })
        {
            return new Deconstruction(target, value, type, Method: null, info.Conversion is { IsUserDefined: true }, []);
        }

        var values = value is null ? null : TupleOf(value);
        ImmutableArray<ITypeSymbol> types = values is null ? TypesOf(type, info.Method) : [];
        return new Deconstruction(
            target,
            value,
            type,
            info.Method,
            HasUserConversion: false,
            [.. targets.Select((t, i) => Of(t, values?.Elements[i], values is not null ? values.Elements[i].Type : i < types.Length ? types[i] : null, i < info.Nested.Length ? info.Nested[i] : default))]);
    }

    private static ImmutableArray<ITypeSymbol> TypesOf(ITypeSymbol? type, IMethodSymbol? method) =>
        method is not null ? [.. method.Parameters.Select(p => p.Type)] : SmallTypes.IsTuple(type) ? ((INamedTypeSymbol)type!).TypeArguments : [];

    /// <summary>The tuple expression that a value is, also if it only gets another type.</summary>
    public static ITupleOperation? TupleOf(IOperation value)
    {
        while (value is IConversionOperation { OperatorMethod: null, Operand: var operand } && !SmallTypes.IsNullable(value.Type))
        {
            value = operand;
        }

        return value as ITupleOperation;
    }

    /// <summary>The targets that get a value, from left to right.</summary>
    public IEnumerable<Deconstruction> Leaves() => Parts.IsEmpty ? [this] : Parts.SelectMany(p => p.Leaves());

    public IEnumerable<IMethodSymbol> Methods() => Parts.SelectMany(p => p.Methods()).Concat(Method is null || SmallTypes.HasParts(Method) ? [] : [Method]);

    private static IOperation WithoutDeclaration(IOperation target) => target is IDeclarationExpressionOperation { Expression: var declared } ? declared : target;

    /// <summary>Whether an expression is a place that a deconstruction assigns. The variables of a loop are new, and those over a dictionary borrow.</summary>
    public static bool IsTarget(IOperation operation) => operation is not ITupleOperation && FindOwner(operation) is IDeconstructionAssignmentOperation;

    /// <summary>Whether an expression is a target of a deconstruction or of a loop, or a group of them.</summary>
    public static bool IsPartOfTargets(IOperation operation) => FindOwner(operation) is not null;

    /// <summary>The deconstruction or loop of which an expression is a target, or null.</summary>
    private static IOperation? FindOwner(IOperation operation)
    {
        var child = operation;
        bool isInTuple = operation is ITupleOperation;
        while (child.Parent is ITupleOperation or IDeclarationExpressionOperation)
        {
            child = child.Parent;
            isInTuple |= child is ITupleOperation;
        }

        return child.Parent switch
        {
            IDeconstructionAssignmentOperation deconstruction when isInTuple && deconstruction.Target == child => deconstruction,
            IForEachLoopOperation loop when isInTuple && loop.LoopControlVariable == child => loop,
            _ => null,
        };
    }
}
