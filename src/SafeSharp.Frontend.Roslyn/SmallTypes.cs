using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>What the elements of a tuple make of it, see ADR-0048.</summary>
internal enum TupleKind
{
    /// <summary>Not a tuple, or not a supported one.</summary>
    None,

    /// <summary>It is copied, and zero is a value of it.</summary>
    Default,

    /// <summary>It is copied, but a string or shared object in it would start as null.</summary>
    Text,

    /// <summary>It is copied, but a union in it would start without a value.</summary>
    Union,

    /// <summary>It moves, and starts with null for each object.</summary>
    MovedDefault,

    /// <summary>It moves, and has no value to start with.</summary>
    Moved,
}

/// <summary>Tuples, nullable values and record structs. All of them are structs for MIR, see ADR-0048.</summary>
internal static class SmallTypes
{
    /// <summary>.NET puts the other elements into a tuple inside the tuple.</summary>
    public const int MaxElements = 7;

    public static bool IsTuple(ITypeSymbol? type) => type is INamedTypeSymbol { IsTupleType: true } tuple && !IsDefinition(tuple);

    /// <summary><c>T?</c> for a value.</summary>
    public static bool IsNullable(ITypeSymbol? type) => type is INamedTypeSymbol { TypeKind: TypeKind.Struct, Name: "Nullable", TypeArguments.Length: 1 } nullable
        && (nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T || StandardLibrary.IsDeclaredIn(nullable)) && !IsDefinition(nullable);

    /// <summary>In the source of the library, it is a struct like every other one there.</summary>
    private static bool IsDefinition(INamedTypeSymbol type) => StandardLibrary.IsDeclaredIn(type) && SymbolEqualityComparer.Default.Equals(type, type.OriginalDefinition);

    /// <summary>The type of the value of a nullable one, or the type itself.</summary>
    public static ITypeSymbol? Underlying(ITypeSymbol? type) => IsNullable(type) ? ((INamedTypeSymbol)type!).TypeArguments[0] : type;

    public static bool IsTupleOrNullable(ITypeSymbol? type) => IsTuple(type) || IsNullable(type);

    public static bool IsPositional(IPropertySymbol property) => property.ContainingType.IsRecord && SyntaxOf(property) is ParameterSyntax;

    /// <summary>For a tuple or a nullable value: whether it can be where a struct can be.</summary>
    public static bool IsStruct(ITypeSymbol type) => IsNullable(type)
        ? Underlying(type) is var value && !IsNullable(value) && (IsTuple(value) ? KindOf(value) is TupleKind.Default or TupleKind.Text : SubsetTypes.HasDefault(value))
        : KindOf(type) is TupleKind.Default or TupleKind.MovedDefault;

    public static TupleKind KindOf(ITypeSymbol? type)
    {
        if (!IsTuple(type) || ((INamedTypeSymbol)type!).TypeArguments is not { Length: >= 2 and <= MaxElements } elements)
        {
            return TupleKind.None;
        }

        bool lacksText = false;
        bool lacksValue = false;
        bool isMoved = false;
        foreach (var element in elements)
        {
            switch (element)
            {
                case var _ when IsTuple(element): // First, because looking at each level more than once takes too long for a deep one.
                    switch (KindOf(element))
                    {
                        case TupleKind.None:
                            return TupleKind.None;
                        case TupleKind.Default:
                            break;
                        case TupleKind.Text:
                            lacksText = true;
                            break;
                        case TupleKind.Union:
                            lacksValue = true;
                            break;
                        case var inner:
                            isMoved = true;
                            lacksValue |= inner == TupleKind.Moved;
                            break;
                    }

                    break;
                case var _ when SubsetTypes.HasDefault(element) || (SubsetTypes.IsCounted(element) && SubsetTypes.CanBeNull(element)):
                    break;
                case var _ when SubsetTypes.IsCounted(element):
                    lacksText = true;
                    break;
                case var _ when !SubsetTypes.IsContent(element) || element is ITypeParameterSymbol:
                    return TupleKind.None;
                default:
                    isMoved |= SubsetTypes.IsMoved(element);
                    lacksValue |= SubsetTypes.IsUnion(element) || (SubsetTypes.IsOwner(element) && !SubsetTypes.CanBeNull(element));
                    break;
            }
        }

        return isMoved ? lacksText || lacksValue ? TupleKind.Moved : TupleKind.MovedDefault
            : lacksValue ? TupleKind.Union
            : lacksText ? TupleKind.Text
            : TupleKind.Default;
    }

    /// <summary>Whether a value is copied, although there is none to start with.</summary>
    public static bool IsCopiedWithoutDefault(ITypeSymbol? type) => KindOf(type) is TupleKind.Text or TupleKind.Union;

    /// <summary>What to add to a message about a type because of a tuple or a nullable value, or null if that is not the reason.</summary>
    public static string? ReasonOf(ITypeSymbol? type)
    {
        if (IsNullable(type))
        {
            var value = Underlying(type)!;
            return IsStruct(type!) ? null
                : SubsetTypes.IsUnion(value) && !SubsetTypes.IsMoved(value) ? $", because '{ProgramSymbols.NameOf(value)}' is a union; add a case for 'nothing' to it"
                : null;
        }

        if (!IsTuple(type))
        {
            return null;
        }

        var elements = ((INamedTypeSymbol)type!).TypeArguments;
        return KindOf(type) switch
        {
            TupleKind.None when elements.Length > MaxElements => $"; a tuple can have at most {MaxElements} elements, so use a struct",
            TupleKind.None => elements.FirstOrDefault(e => !IsElement(e)) is not { } wrong ? ""
                : ReasonOf(wrong) is { Length: > 0 } inner ? inner
                : $", because of its element of type '{wrong.ToDisplayString()}'"
                    + (SubsetTypes.IsOwnerParameter(wrong) ? "; a type parameter needs the constraint 'unmanaged' there" : ""),
            TupleKind.Text => $", because a {WithoutValue(type).What} in this tuple would start as null; declare it as '{WithoutValue(type).Type}?' in the tuple",
            TupleKind.Union => ", because this tuple has a union, which has no value to start with; it can only be a variable, a parameter or a result",
            TupleKind.MovedDefault => ", because this tuple has an object or array; it can only be a variable, a parameter, a result or a field, so use a class here",
            TupleKind.Moved => ", because this tuple has an object, an array or a union with one that cannot be null; it can only be a variable, a parameter or a result, so use a class here",
            _ => null,
        };

        static bool IsElement(ITypeSymbol element) => IsTuple(element) ? KindOf(element) != TupleKind.None : SubsetTypes.CanBeContent(element) && element is not ITypeParameterSymbol { HasUnmanagedTypeConstraint: false };
    }

    /// <summary>What would start as null in a tuple with <see cref="TupleKind.Text"/>, for messages.</summary>
    public static (string What, string Type) WithoutValue(ITypeSymbol? tuple) => ElementsOf(tuple).Any(e => SubsetTypes.IsString(e) && !SubsetTypes.CanBeNull(e)) ? ("string", "string") : ("shared object", "Shared<T>");

    /// <summary>With those of the tuples in it.</summary>
    private static IEnumerable<ITypeSymbol> ElementsOf(ITypeSymbol? tuple) => IsTuple(tuple) ? ((INamedTypeSymbol)tuple!).TypeArguments.SelectMany(e => IsTuple(e) ? ElementsOf(e) : [e]) : [];

    /// <summary>The position of an element, from zero.</summary>
    public static int IndexOf(IFieldSymbol element) =>
        int.Parse((element.CorrespondingTupleField ?? element).Name["Item".Length..], System.Globalization.CultureInfo.InvariantCulture) - 1;

    public static bool IsElement(IOperation place) => place is IFieldReferenceOperation { Field.ContainingType: var container } && IsTuple(container);

    /// <summary>The methods that C# generates for a record. None of them has code to look at.</summary>
    public static bool HasParts(IMethodSymbol deconstruct) => IsGenerated(deconstruct) || IsOfPair(deconstruct);

    /// <summary>The <c>Deconstruct</c> of a <c>KeyValuePair</c>, which has two fields like a tuple.</summary>
    public static bool IsOfPair(IMethodSymbol deconstruct) => StandardLibrary.FindStruct(deconstruct.ContainingType) is { Name: "KeyValuePair" };

    public static bool IsGenerated(IMethodSymbol method) => method is { IsImplicitlyDeclared: true, ContainingType.IsRecord: true, MethodKind: MethodKind.Ordinary or MethodKind.UserDefinedOperator };

    /// <summary>The operands of <c>==</c>, <c>!=</c> or <c>Equals</c> that C# generates for a record.</summary>
    public static (IOperation Left, IOperation Right, bool IsEqual)? FindEquality(IOperation operation) => operation switch
    {
        IBinaryOperation { OperatorMethod: { } method, IsLifted: false } binary when IsGenerated(method) =>
            (binary.LeftOperand, binary.RightOperand, method.Name == WellKnownMemberNames.EqualityOperatorName),
        IInvocationOperation { TargetMethod: { Name: "Equals", Parameters: [{ Type: var compared }] } method, Instance: { } instance, Arguments: [{ Value: var other }] }
            when IsGenerated(method) && SymbolEqualityComparer.Default.Equals(compared, method.ContainingType) => (instance, other, true),
        _ => null,
    };

    /// <summary>What the constructor of a record stores in the fields behind its positional members.</summary>
    public static ImmutableArray<(IFieldSymbol Field, IParameterSymbol Value)> PositionalOf(IMethodSymbol constructor) =>
        [.. constructor.Parameters.Select(p => (Field: PositionalField(constructor.ContainingType, p.Name), Value: p)).Where(p => p.Field is not null).Select(p => (p.Field!, p.Value))];

    /// <summary>The field behind a positional member, or null if the program declares the member itself.</summary>
    public static IFieldSymbol? PositionalField(INamedTypeSymbol record, string name) =>
        record.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault(IsPositional) is { } property ? SubsetTypes.BackingField(property) : null;

    /// <summary>The constructor of a record with its positional members, whose declaration is that of the record.</summary>
    public static bool IsPrimaryConstructor(IMethodSymbol method) => method is { MethodKind: MethodKind.Constructor, IsImplicitlyDeclared: false, ContainingType.IsRecord: true } && SyntaxOf(method) is RecordDeclarationSyntax;

    private static Microsoft.CodeAnalysis.SyntaxNode? SyntaxOf(ISymbol symbol) => symbol.DeclaringSyntaxReferences is [var reference, ..] ? reference.GetSyntax() : null;
}
