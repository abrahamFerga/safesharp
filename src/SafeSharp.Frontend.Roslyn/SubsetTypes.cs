using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Which types of C# belong to the subset. Everything else is rejected.</summary>
internal static class SubsetTypes
{
    /// <summary>A number, char, bool, or enum of the program.</summary>
    public static bool IsScalar(ITypeSymbol? type) =>
        type?.SpecialType is SpecialType.System_Boolean || IsNumeric(type) || IsEnum(type);

    /// <summary>Includes char, which converts like a number.</summary>
    public static bool IsNumeric(ITypeSymbol? type) => IsInteger(type) || IsFloating(type);

    public static bool IsInteger(ITypeSymbol? type) => type?.SpecialType is
        SpecialType.System_Char or SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16
        or SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64
        or SpecialType.System_UInt64;

    public static bool IsFloating(ITypeSymbol? type) => type?.SpecialType is SpecialType.System_Single or SpecialType.System_Double;

    public static bool IsString(ITypeSymbol? type) => type?.SpecialType == SpecialType.System_String;

    public static bool IsEnum(ITypeSymbol? type) => type is INamedTypeSymbol { TypeKind: TypeKind.Enum } && IsDeclaredHere(type);

    /// <summary>The validation of its declaration guarantees that its fields can be copied.</summary>
    public static bool IsStruct(ITypeSymbol? type) =>
        type is INamedTypeSymbol
        {
            TypeKind: TypeKind.Struct,
            IsRecord: false,
            IsRefLikeType: false,
            IsFileLocal: false,
            ContainingType: null,
            AllInterfaces.IsEmpty: true,
        } && (IsDeclaredHere(type) || StandardLibrary.FindStruct(type) is not null) && HasSupportedArguments(type);

    /// <summary>A class of the program, or one of .NET that the library implements.</summary>
    public static bool IsOwnerClass(ITypeSymbol? type) => IsClassOfProgram(type) || (StandardLibrary.FindClass(type) is { } found && HasSupportedArguments(found) && HasSupportedKeys(found));

    /// <summary>Whether a class of the library needs no keys, or has some that can be compared and hashed.</summary>
    public static bool HasSupportedKeys(INamedTypeSymbol type) => type.Name is not ("Dictionary" or "HashSet") || CanBeKey(type.TypeArguments[0]);

    /// <summary>
    /// Whether SafeSharp knows how .NET compares two values. Equal structs have equal fields, because structs cannot
    /// define anything else in the subset.
    /// </summary>
    public static bool CanBeCompared(ITypeSymbol? type) => IsScalar(type) || AllFields(type, CanBeCompared);

    /// <summary>As in Rust, floating-point numbers cannot be keys: zero has two representations, and NaN has many.</summary>
    public static bool CanBeKey(ITypeSymbol? type) => (IsScalar(type) && !IsFloating(type)) || AllFields(type, CanBeKey);

    /// <summary>The result of sorting is only unique if equal values cannot be told apart.</summary>
    public static bool CanBeSorted(ITypeSymbol? type) => IsScalar(type) && !IsFloating(type);

    private static bool AllFields(ITypeSymbol? type, Func<ITypeSymbol, bool> condition) =>
        IsStruct(type) && InstanceFields(StandardLibrary.FindStruct(type) ?? (INamedTypeSymbol)type!).All(f => condition(f.Type));

    public static bool IsClassOfProgram(ITypeSymbol? type) =>
        type is INamedTypeSymbol
        {
            TypeKind: TypeKind.Class,
            IsSealed: true,
            IsStatic: false,
            IsAbstract: false,
            IsRecord: false,
            IsFileLocal: false,
            ContainingType: null,
            BaseType.SpecialType: SpecialType.System_Object,
            AllInterfaces.IsEmpty: true,
        } && IsDeclaredHere(type) && HasSupportedArguments(type);

    /// <summary>An array of values that can be copied, or of objects of a class of the program, see ADR-0026.</summary>
    public static bool IsArray(ITypeSymbol? type) =>
        type is IArrayTypeSymbol { IsSZArray: true } array && (HasDefault(array.ElementType) || IsObjectElement(array.ElementType));

    /// <summary>
    /// The element type of an array of objects. A new array has null in every element, so it says that it can be null. The
    /// library and arrays of arrays are not supported yet.
    /// </summary>
    public static bool IsObjectElement(ITypeSymbol? type) => type?.NullableAnnotation == NullableAnnotation.Annotated && IsObject(type);

    /// <summary>An array of objects whose element type says that it cannot be null, which a new array contradicts.</summary>
    public static bool LacksQuestionMark(ITypeSymbol? type) =>
        type is IArrayTypeSymbol { IsSZArray: true, ElementType: var element } && element.NullableAnnotation != NullableAnnotation.Annotated && IsObject(element);

    /// <summary>
    /// An object of a class of the program, or a value of a type parameter that can stand for one. Generic code treats such
    /// a value as an owner, see ADR-0021. An instance in which it is a number or struct copies it instead, so whoever asks
    /// about one instance asks <see cref="BodyEffects"/>.
    /// </summary>
    private static bool IsObject(ITypeSymbol type) => IsClassOfProgram(type) || IsOwnerParameter(type);

    /// <summary>A type parameter without a constraint, for which a program can pass a value or an owner, see ADR-0021.</summary>
    public static bool IsOwnerParameter(ITypeSymbol? type) => type is ITypeParameterSymbol parameter && IsUnconstrained(parameter);

    public static bool IsUnconstrained(ITypeParameterSymbol parameter) => parameter is
    {
        HasUnmanagedTypeConstraint: false,
        HasValueTypeConstraint: false,
        HasReferenceTypeConstraint: false,
        HasNotNullConstraint: false,
        HasConstructorConstraint: false,
        AllowsRefLikeType: false,
        ConstraintTypes.IsEmpty: true,
        Variance: VarianceKind.None,
    };

    /// <summary>
    /// An element of an array of objects, or a part of the object in one. It stays where it is, so reading it borrows it,
    /// see ADR-0026.
    /// </summary>
    /// <param name="isObjectElement"><see cref="IsObjectElement"/>, for the instance in question.</param>
    public static bool IsInObjectArray(IOperation place, Func<ITypeSymbol, bool> isObjectElement) => place switch
    {
        IArrayElementReferenceOperation { ArrayReference.Type: IArrayTypeSymbol array } => isObjectElement(array.ElementType),
        IFieldReferenceOperation { Instance: { } container } => IsInObjectArray(container, isObjectElement),
        IPropertyReferenceOperation { Instance: { } container, Property: var property } =>
            BackingField(property.OriginalDefinition) is not null && IsInObjectArray(container, isObjectElement),
        IConversionOperation { IsImplicit: true, Operand: var operand } => IsInObjectArray(operand, isObjectElement),
        IParenthesizedOperation { Operand: var operand } => IsInObjectArray(operand, isObjectElement),
        _ => false,
    };

    public static bool IsOwner(ITypeSymbol? type) => IsOwnerClass(type) || IsArray(type) || IsOwnerParameter(type);

    /// <param name="type">
    /// As a declaration says it. The official compiler gives an expression what its own analysis concludes, and a local
    /// declared with <c>var</c> can always be null.
    /// </param>
    public static bool IsNullableOwner(ITypeSymbol? type) => type?.NullableAnnotation == NullableAnnotation.Annotated && IsOwner(type);

    /// <summary>
    /// Whether the type can be copied and zero is a value of it. C# gives it to new elements, struct fields and class
    /// fields. For strings it would be null.
    /// </summary>
    public static bool HasDefault(ITypeSymbol? type) => IsScalar(type) || IsStruct(type) || IsTypeParameter(type);

    /// <summary>C# guarantees that the values of an unmanaged type contain no references.</summary>
    public static bool IsTypeParameter(ITypeSymbol? type) => type is ITypeParameterSymbol parameter && IsSupported(parameter);

    public static bool IsSupported(ITypeParameterSymbol parameter) =>
        parameter is { HasUnmanagedTypeConstraint: true, ConstraintTypes.IsEmpty: true, HasConstructorConstraint: false, Variance: VarianceKind.None };

    public static bool IsCopy(ITypeSymbol? type) => HasDefault(type) || IsString(type);

    /// <summary>A type of by-value variables, return values and expressions.</summary>
    public static bool IsValue(ITypeSymbol? type) => IsCopy(type) || IsOwner(type);

    /// <summary>The field behind a property without accessor bodies, or null.</summary>
    public static IFieldSymbol? BackingField(IPropertySymbol property) => property.ContainingType.GetMembers()
        .OfType<IFieldSymbol>()
        .FirstOrDefault(f => SymbolEqualityComparer.Default.Equals(f.AssociatedSymbol, property));

    /// <summary>The fields of an object in declaration order, with those behind properties.</summary>
    public static IEnumerable<IFieldSymbol> InstanceFields(INamedTypeSymbol type) =>
        type.GetMembers().OfType<IFieldSymbol>().Where(f => !f.IsStatic);

    /// <summary>The initializer in the declaration of a field or property, or null.</summary>
    public static EqualsValueClauseSyntax? InitializerOf(ISymbol member) => member.DeclaringSyntaxReferences[0].GetSyntax() switch
    {
        VariableDeclaratorSyntax declarator => declarator.Initializer,
        PropertyDeclarationSyntax property => property.Initializer,
        var other => throw new InvalidOperationException($"'{member.Name}' is declared by {other.GetType().Name}."),
    };

    /// <summary>
    /// An operator of a class or struct of the program. Using it is a call, with the operands as arguments. C# applies
    /// the excluded ones in other ways.
    /// </summary>
    public static bool IsOperator(IMethodSymbol? method) => method is { MethodKind: MethodKind.UserDefinedOperator }
        && IsDeclaredHere(method)
        && method.Parameters.All(p => p.RefKind == RefKind.None)
        && method.Name is not (WellKnownMemberNames.TrueOperatorName or WellKnownMemberNames.FalseOperatorName
            or WellKnownMemberNames.IncrementOperatorName or WellKnownMemberNames.DecrementOperatorName);

    public static bool IsDeclaredHere(ISymbol symbol) => symbol.OriginalDefinition.DeclaringSyntaxReferences.Length == 1;

    /// <summary>
    /// Whether a type can be the argument for a type parameter: a value, or for a parameter without a constraint also an
    /// object of a class of the program, see ADR-0021. Without nullable annotations, nobody knows whether null is included.
    /// </summary>
    public static bool IsArgumentFor(ITypeParameterSymbol parameter, ITypeSymbol argument) => HasDefault(argument)
        || (IsUnconstrained(parameter)
            && (IsOwnerParameter(argument) || (IsClassOfProgram(argument) && argument.NullableAnnotation != NullableAnnotation.None)));

    /// <summary>The first type argument that is not supported, of a type or method of the program or library, or null.</summary>
    public static ITypeSymbol? FindUnsupported(IEnumerable<ITypeParameterSymbol> parameters, IEnumerable<ITypeSymbol> arguments) =>
        parameters.Zip(arguments).FirstOrDefault(p => !IsArgumentFor(p.First, p.Second)).Second;

    /// <summary>The library decides about its types: those of .NET have no constraints.</summary>
    private static bool HasSupportedArguments(ITypeSymbol type)
    {
        var known = StandardLibrary.FindClass(type) ?? StandardLibrary.FindStruct(type) ?? (INamedTypeSymbol)type;
        return FindUnsupported(known.TypeParameters, known.TypeArguments) is null;
    }
}
