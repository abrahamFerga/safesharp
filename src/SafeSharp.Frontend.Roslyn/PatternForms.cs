using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Questions about the form of patterns, see ADR-0039 and ADR-0047.</summary>
internal static class PatternForms
{
    /// <summary>
    /// Whether a pattern is a set of values of what <see cref="TestedValue"/> supports. Such patterns are tested together. All others look
    /// into the value and are tested one after the other.
    /// </summary>
    public static bool IsSet(IOperation pattern, ITypeSymbol? tested) => TestedValue.IsSupported(tested) && IsSet(pattern, isWhole: true, SubsetTypes.IsUnion(tested) || SubsetTypes.IsInterfaceOfObject(tested) ? tested : null);

    private static bool IsSet(IOperation pattern, bool isWhole, ITypeSymbol? withCases)
    {
        // A chain of 'or' can be long, so this does not call itself for its left side.
        while (pattern is IBinaryPatternOperation both)
        {
            if (!IsSet(both.RightPattern, isWhole: false, withCases))
            {
                return false;
            }

            pattern = both.LeftPattern;
            isWhole = false;
        }

        return pattern switch
        {
            INegatedPatternOperation { Pattern: var negated } => IsSet(negated, isWhole, withCases),
            IDeclarationPatternOperation { DeclaredSymbol: var symbol, MatchesNull: false } => IsCase() && (isWhole || symbol is null),
            ITypePatternOperation or IIsTypeOperation => IsCase(),
            IDeclarationPatternOperation or IRecursivePatternOperation or IListPatternOperation or ISlicePatternOperation => false,
            _ => true,
        };

        // An interface can also be tested for itself, which only looks for null.
        bool IsCase() => withCases is not null && !SymbolEqualityComparer.Default.Equals(TypeOf(pattern), withCases);
    }

    /// <summary>The variable that a pattern declares itself, not one of its parts.</summary>
    public static ILocalSymbol? VariableOf(IOperation pattern) => pattern switch
    {
        IDeclarationPatternOperation { DeclaredSymbol: ILocalSymbol local } => local,
        IRecursivePatternOperation { DeclaredSymbol: ILocalSymbol local } => local,
        _ => null,
    };

    /// <summary>The type that a pattern asks for, or null if it asks for none.</summary>
    public static ITypeSymbol? TypeOf(IOperation pattern) => pattern switch
    {
        IDeclarationPatternOperation { MatchesNull: false, MatchedType: var type } => type,
        IRecursivePatternOperation { MatchedType: var type } => type,
        ITypePatternOperation { MatchedType: var type } => type,
        IIsTypeOperation { TypeOperand: var type } => type,
        _ => null,
    };

    /// <summary>The value that a pattern looks at, or a part of which it looks at.</summary>
    public static IOperation? TestedBy(IOperation pattern)
    {
        var current = pattern;
        while (current is not null)
        {
            switch (current)
            {
                case IIsPatternOperation @is:
                    return @is.Value;
                case ISwitchOperation @switch:
                    return @switch.Value;
                case ISwitchExpressionOperation @switch:
                    return @switch.Value;
                default:
                    current = current.Parent;
                    break;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether the variable of a pattern is for the tested value or the case of a union that it is, and not for a part of it. A pattern
    /// between can only negate it.
    /// </summary>
    public static bool IsForWhole(IOperation pattern)
    {
        while (pattern.Parent is INegatedPatternOperation negated)
        {
            pattern = negated;
        }

        return pattern.Parent is IIsPatternOperation or ISwitchExpressionArmOperation or IPatternCaseClauseOperation;
    }

    /// <summary>
    /// Whether the get accessor of a property only calculates a value from what it reads. Then nobody can tell how often a pattern calls it,
    /// which C# leaves open.
    /// </summary>
    public static bool OnlyCalculates(IPropertySymbol property, Compilation compilation, int depth = 0)
    {
        if (SubsetTypes.BackingField(property.OriginalDefinition) is not null || !SubsetTypes.IsDeclaredHere(property))
        {
            return true;
        }

        var syntax = property.OriginalDefinition.GetMethod?.DeclaringSyntaxReferences[0].GetSyntax();
        return syntax is not null && depth < 10 && compilation.GetSemanticModel(syntax.SyntaxTree).GetOperation(syntax) is { } code
            && code.DescendantsAndSelf().All(o => o is IMethodBodyBaseOperation or IBlockOperation or IReturnOperation or ILiteralOperation
                or IFieldReferenceOperation or IInstanceReferenceOperation or IConditionalOperation or IPatternOperation or IIsPatternOperation
                or IPropertySubpatternOperation or IParenthesizedOperation or IArrayElementReferenceOperation
                or IConversionOperation { OperatorMethod: null } or IUnaryOperation { OperatorMethod: null }
                or IBinaryOperation { OperatorMethod: null or { ContainingType.SpecialType: SpecialType.System_String } }
                || o is IPropertyReferenceOperation { Property: var used } && OnlyCalculates(used, compilation, depth + 1));
    }
}
