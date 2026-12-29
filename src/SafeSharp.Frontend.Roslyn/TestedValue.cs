using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// The value that patterns look at, as an integer: a number, char, bool or enum itself, the tag of a union, or the number of a
/// string or class among those that the patterns name. A pattern is then a set of integers, see ADR-0039.
/// </summary>
internal sealed class TestedValue
{
    private readonly ITypeSymbol _type;
    private readonly Func<ITypeSymbol, ITypeSymbol> _apply;
    private readonly ImmutableArray<ITypeSymbol> _cases = [];

    /// <param name="value">Validation checks that its type is supported.</param>
    /// <param name="patterns">Everything that the value is compared with.</param>
    /// <param name="apply">Inserts type arguments.</param>
    public TestedValue(IOperation value, IEnumerable<IOperation> patterns, Func<ITypeSymbol, ITypeSymbol>? apply = null)
        : this(value.Type!, patterns, apply)
    {
        Possible = value.ConstantValue is { HasValue: true, Value: var known } ? At(ToNumber(known)) : All;
    }

    /// <param name="type">Of the value, which can be any.</param>
    /// <param name="patterns">Everything that the value is compared with.</param>
    /// <param name="apply">Inserts type arguments.</param>
    public TestedValue(ITypeSymbol type, IEnumerable<IOperation> patterns, Func<ITypeSymbol, ITypeSymbol>? apply = null)
    {
        _apply = apply ?? (t => t);
        _type = _apply(type);
        if (_type is INamedTypeSymbol { IsUnion: true } union)
        {
            _cases = SubsetTypes.CasesOf(union);
            All = ValueRanges.Of(0, _cases.Length);
        }
        else if (SubsetTypes.IsInterfaceOfObject(_type))
        {
            Classes = [.. patterns.SelectMany(p => p.DescendantsAndSelf()).Select(ClassOf).OfType<ITypeSymbol>().Select(_apply).Distinct<ITypeSymbol>(SymbolEqualityComparer.Default)];
            _cases = Classes;
            All = ValueRanges.Of(0, Classes.Length + 1);
        }
        else if (SubsetTypes.IsString(_type))
        {
            Texts = [.. patterns.SelectMany(p => p.DescendantsAndSelf()).Select(p => p.ConstantValue is { HasValue: true, Value: string text } ? text : null)
                .OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
            All = ValueRanges.Of(0, Texts.Length + 1);
        }
        else
        {
            All = RangeOf(_type);
        }

        Possible = All;
    }

    /// <summary>The strings that the patterns name. The first one is 1, and null is 0.</summary>
    public ImmutableArray<string> Texts { get; } = [];

    /// <summary>
    /// For an object behind an interface: the classes that the patterns look for, see ADR-0051. The first one is 1, null is 0, and the
    /// last number is for every other class.
    /// </summary>
    public ImmutableArray<ITypeSymbol> Classes { get; } = [];

    /// <summary>The type that a part of a pattern looks for, or null.</summary>
    public static ITypeSymbol? ClassOf(IOperation pattern) => pattern switch
    {
        ITypePatternOperation { MatchedType: var type } => type,
        IDeclarationPatternOperation { MatchedType: { } type } => type,
        IIsTypeOperation { TypeOperand: var type } => type,
        _ => null,
    };

    /// <summary>Every value of the type.</summary>
    public ValueRanges All { get; }

    /// <summary>The values that the expression can have. Only one, if it is a constant.</summary>
    public ValueRanges Possible { get; }

    /// <summary>Which values of a type patterns can look at. Not floating-point numbers, for which a pattern is not an <c>==</c>.</summary>
    public static bool IsSupported(ITypeSymbol? type) =>
        (SubsetTypes.IsScalar(type) && !SubsetTypes.IsFloating(type)) || SubsetTypes.IsString(type) || SubsetTypes.IsUnion(type) || SubsetTypes.IsInterfaceOfObject(type);

    /// <summary>The values that match a pattern, or the constant of a <c>case</c>.</summary>
    public ValueRanges Match(IOperation pattern) => pattern switch
    {
        IDiscardPatternOperation => All,
        IConstantPatternOperation { Value: var constant } => At(ToNumber(constant.ConstantValue.Value)),
        IRelationalPatternOperation { Value: var bound, OperatorKind: var kind } => Compare(kind, ToNumber(bound.ConstantValue.Value)),
        INegatedPatternOperation { Pattern: var negated } => All.Except(Match(negated)),
        IBinaryPatternOperation { OperatorKind: BinaryOperatorKind.And } both => Match(both.LeftPattern).And(Match(both.RightPattern)),
        IBinaryPatternOperation { OperatorKind: BinaryOperatorKind.Or } => MatchAny(pattern),
        ITypePatternOperation { MatchedType: var type } => At(TagOf(type)),
        IDeclarationPatternOperation { MatchedType: { } type } => At(TagOf(type)),
        IIsTypeOperation { TypeOperand: var type } => At(TagOf(type)),
        { ConstantValue: { HasValue: true, Value: var constant } } => At(ToNumber(constant)),
        _ => throw new InvalidOperationException($"Validation should have rejected pattern {pattern.Kind}."),
    };

    /// <summary>The tag of a union that contains a value of a type.</summary>
    public int TagOf(ITypeSymbol type) => TagOf(_cases, _apply(type));

    /// <inheritdoc cref="TagOf(ITypeSymbol)"/>
    public static int TagOf(ImmutableArray<ITypeSymbol> cases, ITypeSymbol type) =>
        cases.Select((c, i) => SymbolEqualityComparer.Default.Equals(c, type) ? i + 1 : 0).FirstOrDefault(i => i > 0) is > 0 and var tag
            ? tag
            : throw new InvalidOperationException($"'{type.ToDisplayString()}' is not a case type.");

    /// <summary>
    /// The variable that a pattern declares, if any, and whether it has a value if the pattern matches. Otherwise it has one if the
    /// pattern does not.
    /// </summary>
    public static (IOperation Pattern, bool IfMatch)? VariableOf(IOperation pattern)
    {
        bool ifMatch = true;
        while (pattern is INegatedPatternOperation { Pattern: var negated })
        {
            pattern = negated;
            ifMatch = !ifMatch;
        }

        return PatternForms.VariableOf(pattern) is not null ? (pattern, ifMatch) : null;
    }

    /// <summary>A chain of <c>or</c> can be long, so this does not call itself for its left side.</summary>
    private ValueRanges MatchAny(IOperation pattern)
    {
        var matched = ValueRanges.Empty;
        while (pattern is IBinaryPatternOperation { OperatorKind: BinaryOperatorKind.Or } either)
        {
            matched = matched.Or(Match(either.RightPattern));
            pattern = either.LeftPattern;
        }

        return matched.Or(Match(pattern));
    }

    private ValueRanges At(Int128 number) => All.And(ValueRanges.Of(number, number));

    private ValueRanges Compare(BinaryOperatorKind kind, Int128 bound)
    {
        var (first, last) = (All.Ranges[0].First, All.Ranges[^1].Last);
        return kind switch
        {
            BinaryOperatorKind.LessThan => ValueRanges.Of(first, bound - 1),
            BinaryOperatorKind.LessThanOrEqual => ValueRanges.Of(first, bound),
            BinaryOperatorKind.GreaterThan => ValueRanges.Of(bound + 1, last),
            BinaryOperatorKind.GreaterThanOrEqual => ValueRanges.Of(bound, last),
            _ => throw new InvalidOperationException($"Unknown relational pattern {kind}."),
        };
    }

    private Int128 ToNumber(object? constant) => constant switch
    {
        null => 0,
        string text => Texts.BinarySearch(text, StringComparer.Ordinal) is >= 0 and var index ? index + 1 : Texts.Length + 1,
        bool value => value ? 1 : 0,
        char value => value,
        ulong value => value,
        _ => Convert.ToInt64(constant, null),
    };

    private static ValueRanges RangeOf(ITypeSymbol type) => (type is INamedTypeSymbol { EnumUnderlyingType: { } underlying } ? underlying : type).SpecialType switch
    {
        SpecialType.System_Boolean => ValueRanges.Of(0, 1),
        SpecialType.System_Char => ValueRanges.Of(char.MinValue, char.MaxValue),
        SpecialType.System_SByte => ValueRanges.Of(sbyte.MinValue, sbyte.MaxValue),
        SpecialType.System_Byte => ValueRanges.Of(byte.MinValue, byte.MaxValue),
        SpecialType.System_Int16 => ValueRanges.Of(short.MinValue, short.MaxValue),
        SpecialType.System_UInt16 => ValueRanges.Of(ushort.MinValue, ushort.MaxValue),
        SpecialType.System_Int32 => ValueRanges.Of(int.MinValue, int.MaxValue),
        SpecialType.System_UInt32 => ValueRanges.Of(uint.MinValue, uint.MaxValue),
        SpecialType.System_Int64 => ValueRanges.Of(long.MinValue, long.MaxValue),
        SpecialType.System_UInt64 => ValueRanges.Of(ulong.MinValue, ulong.MaxValue),
        _ => throw new InvalidOperationException($"Patterns cannot look at '{type.ToDisplayString()}'."),
    };
}
