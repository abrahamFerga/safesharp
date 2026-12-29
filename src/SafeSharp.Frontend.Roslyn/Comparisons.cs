using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// <c>IComparable&lt;T&gt;</c>, <c>IEquatable&lt;T&gt;</c> and <c>GetHashCode</c> of types of the program, and what .NET compares without
/// them, see ADR-0052.
/// </summary>
internal static class Comparisons
{
    public const string Order = "IComparable";
    public const string Equality = "IEquatable";

    /// <summary>
    /// The members of collections that only look for something. They keep nothing of their first parameter, so an object is lent to them. C#
    /// cannot say so in the declaration.
    /// </summary>
    private static bool OnlyLooks(string type, string method) => (type, method) switch
    {
        ("List", "Contains" or "IndexOf" or "LastIndexOf" or "BinarySearch" or "Remove") or ("Stack" or "Queue", "Contains")
            or ("HashSet" or "SortedSet", "Contains" or "Remove")
            or ("Dictionary" or "SortedDictionary", "get_Item" or "ContainsKey" or "TryGetValue" or "Remove") => true,
        _ => false,
    };

    /// <summary>Whether a type is one of the two interfaces of .NET, with any type argument.</summary>
    public static bool IsInterface(ITypeSymbol? type) => type is INamedTypeSymbol
    {
        TypeKind: TypeKind.Interface,
        Name: Order or Equality,
        Arity: 1,
        ContainingType: null,
        ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true },
        ContainingAssembly: { Name: "System.Runtime" } and not ISourceAssemblySymbol,
    };

    /// <summary>Whether a type is one of the two interfaces for a certain type, which is the only use that is supported.</summary>
    public static bool IsInterfaceOf(ITypeSymbol? type, ITypeSymbol self) =>
        IsInterface(type) && SymbolEqualityComparer.Default.Equals(((INamedTypeSymbol)type!).TypeArguments[0], self);

    /// <summary>Their methods. No code of a program declares them, but it can implement and call them.</summary>
    public static IEnumerable<IMethodSymbol> Declarations(Compilation compilation) => new[] { Order, Equality }
        .Select(n => compilation.GetTypeByMetadataName($"System.{n}`1"))
        .Where(IsInterface)
        .SelectMany(t => t!.GetMembers().OfType<IMethodSymbol>());

    /// <summary>
    /// Whether a type of the program or a type parameter has one of the interfaces for itself. Built-in values and strings do not count,
    /// because SafeSharp compares them itself. Neither do tuples and nullable values, nor the <c>Equals</c> that C# generates for a record: all
    /// of them compare each field, as SafeSharp does for every struct.
    /// </summary>
    public static bool HasOwn(ITypeSymbol? type, string name) => type switch
    {
        ITypeParameterSymbol parameter => parameter.ConstraintTypes.Any(c => c.Name == name && IsInterfaceOf(c, parameter)),
        INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } named when !SubsetTypes.IsScalar(type) && !SubsetTypes.IsString(type) =>
            !SmallTypes.IsTupleOrNullable(type) && !(name == Equality && named.IsRecord) && named.AllInterfaces.Any(i => i.Name == name && IsInterfaceOf(i, named)),
        _ => false,
    };

    /// <summary>The method of <c>IComparable&lt;T&gt;</c> or <c>IEquatable&lt;T&gt;</c> with the type as its type argument.</summary>
    /// <param name="type">One for which <see cref="HasOwn"/> is true.</param>
    public static IMethodSymbol DeclarationFor(ITypeSymbol type, string name) =>
        (type is ITypeParameterSymbol parameter ? parameter.ConstraintTypes.OfType<INamedTypeSymbol>() : type.AllInterfaces)
            .First(i => i.Name == name && IsInterfaceOf(i, type))
            .GetMembers().OfType<IMethodSymbol>().Single();

    /// <summary>The <c>GetHashCode()</c> that a type of the program declares, or null.</summary>
    public static IMethodSymbol? OwnHash(ITypeSymbol? type) => type is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct }
        ? type.GetMembers(nameof(GetHashCode)).OfType<IMethodSymbol>().FirstOrDefault(IsHash)
        : null;

    /// <summary>Whether a type of the program replaces a method with which .NET compares or hashes objects.</summary>
    private static bool ReplacesAny(ITypeSymbol type) => type.GetMembers().OfType<IMethodSymbol>().Any(m => IsHash(m) || IsUnusedEquals(m));

    /// <summary>Whether a method is the <c>override int GetHashCode()</c> of a class or struct of the program.</summary>
    public static bool IsHash(IMethodSymbol method) =>
        method is { Name: nameof(GetHashCode), IsOverride: true, IsImplicitlyDeclared: false, Parameters.IsEmpty: true, IsGenericMethod: false } && SubsetTypes.IsDeclaredHere(method);

    /// <summary>
    /// Whether a method is <c>override bool Equals(object)</c>. Nothing calls it, because no value has the type <c>object</c>, so nothing
    /// looks at its code.
    /// </summary>
    public static bool IsUnusedEquals(IMethodSymbol method) =>
        method is { Name: nameof(Equals), IsOverride: true, IsImplicitlyDeclared: false, IsGenericMethod: false, Parameters: [{ RefKind: RefKind.None, Type.SpecialType: SpecialType.System_Object }] } && SubsetTypes.IsDeclaredHere(method);

    /// <summary>Whether a type can have one of these overrides.</summary>
    public static bool CanReplace(IMethodSymbol method) => (IsHash(method) || IsUnusedEquals(method)) && HasOwn(method.ContainingType, Equality);

    /// <summary>
    /// How a method gets an argument: as it is declared, but an object that is only compared or looked for is lent, as with <c>in</c>.
    /// Nobody can tell the difference, because the method can neither change it nor keep it.
    /// </summary>
    /// <param name="parameter">Of a method with type arguments, or of the declaration of a generic one.</param>
    public static RefKind KindOf(IParameterSymbol parameter) => IsLent(parameter) ? RefKind.In : parameter.RefKind;

    /// <summary>Whether <see cref="KindOf"/> says something else than the declaration.</summary>
    public static bool IsLent(IParameterSymbol parameter)
    {
        if (parameter is { RefKind: RefKind.None, ContainingSymbol: IMethodSymbol iterator } && SubsetTypes.IsMoved(parameter.Type) && Sequences.IsIterator(iterator))
        {
            return true; // Its caller keeps the object, see ADR-0053.
        }

        if (parameter is not { RefKind: RefKind.None, Ordinal: 0 })
        {
            return false;
        }

        var method = parameter.ContainingSymbol as IMethodSymbol ?? (parameter.ContainingSymbol as IPropertySymbol)?.GetMethod;
        return method is not null && IsForLooking(method, parameter) && SubsetTypes.IsMoved(parameter.Type);
    }

    /// <summary>
    /// Whether an argument is lent although its parameter does not say so. For the argument of an indexer, it depends on what happens to the
    /// element: storing one can also store the key.
    /// </summary>
    public static bool IsLent(IArgumentOperation argument) => argument.Parameter is { } parameter && IsLent(parameter)
        && !(argument.Parent is IPropertyReferenceOperation { Parent: ISimpleAssignmentOperation assignment } element && assignment.Target == element);

    private static bool IsForLooking(IMethodSymbol method, IParameterSymbol parameter)
    {
        var type = method.ContainingType;
        if (method.Name is "CompareTo" or "Equals")
        {
            return method.Parameters.Length == 1 && (IsInterface(type)
                || (type.AllInterfaces.FirstOrDefault(i => i.Name == (method.Name == "Equals" ? Equality : Order) && IsInterfaceOf(i, type)) is not null
                    && SymbolEqualityComparer.Default.Equals(parameter.Type, type)));
        }

        return OnlyLooks(type.Name, method.Name)
            && parameter.OriginalDefinition.Type is ITypeParameterSymbol { Ordinal: 0, TypeParameterKind: TypeParameterKind.Type }
            && (StandardLibrary.IsDeclaredIn(method) || StandardLibrary.FindClass(type) is not null);
    }

    /// <summary>
    /// The same member without its last parameter, if that is a comparer of strings. The only one is <c>StringComparer.Ordinal</c>, which is
    /// how SafeSharp compares strings anyway.
    /// </summary>
    public static IMethodSymbol WithoutComparer(IMethodSymbol method) =>
        method.Parameters is [.. var others, { } last] && IsComparer(last)
            && method.ContainingType.GetMembers(method.Name).OfType<IMethodSymbol>().FirstOrDefault(m => m.IsStatic == method.IsStatic && !m.IsGenericMethod
                && m.Parameters.Select(p => p.Type).SequenceEqual(others.Select(p => p.Type), SymbolEqualityComparer.Default)) is { } without
            ? without
            : method;

    /// <inheritdoc cref="WithoutComparer(IMethodSymbol)"/>
    public static ImmutableArray<IArgumentOperation> WithoutComparer(ImmutableArray<IArgumentOperation> arguments) => arguments.Any(IsOrdinal) ? arguments.RemoveAll(IsOrdinal) : arguments;

    /// <summary>Whether an argument, or a part of it, is <c>StringComparer.Ordinal</c> for a parameter that takes a comparer of strings.</summary>
    public static bool IsOrdinal(IOperation? operation) => operation switch
    {
        IArgumentOperation { Parameter: { } parameter, Value: IConversionOperation { Operand: var value } } => IsComparer(parameter) && IsOrdinalComparer(value),
        IConversionOperation { Parent: IArgumentOperation argument } => IsOrdinal(argument),
        IPropertyReferenceOperation { Parent: IConversionOperation conversion } => IsOrdinal(conversion),
        _ => false,
    };

    private static bool IsOrdinalComparer(IOperation value) =>
        value is IPropertyReferenceOperation { Property: { Name: nameof(StringComparer.Ordinal), IsStatic: true, ContainingType: { Name: nameof(StringComparer), ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } } };

    private static bool IsComparer(IParameterSymbol parameter) =>
        parameter.Type is INamedTypeSymbol { Name: "IComparer" or "IEqualityComparer", TypeArguments: [{ SpecialType: SpecialType.System_String }] }
            && (parameter.ContainingType.SpecialType == SpecialType.System_Array || StandardLibrary.FindClass(parameter.ContainingType) is not null);

    /// <summary>
    /// Whether SafeSharp knows how .NET compares two values: with their own <c>Equals</c>, or field by field. .NET calls
    /// <c>Equals(object)</c> of a struct inside one without <c>IEquatable&lt;T&gt;</c>, so such a struct has none.
    /// </summary>
    public static bool CanBeCompared(ITypeSymbol? type) => HasOwn(type, Equality) || (SubsetTypes.ConsistsOf(type, t => SubsetTypes.IsScalar(t) || SubsetTypes.IsString(t), IsPlain) ?? true);

    /// <summary>As in Rust, floating-point numbers cannot be keys: zero has two representations, and NaN has many.</summary>
    public static bool CanBeKey(ITypeSymbol? type) => !SubsetTypes.CanBeNull(type) && !SmallTypes.IsNullable(type) && (HasOwn(type, Equality) ? OwnHash(type) is not null
        : SubsetTypes.ConsistsOf(type, SubsetTypes.IsPartOfKey, IsPlain) ?? true);

    /// <summary>
    /// Whether SafeSharp knows what the <c>GetHashCode()</c> of a value returns on .NET, except for the numbers that differ in each run. The one
    /// of a struct without its own depends on how .NET stores its fields, and can leave some of them out.
    /// </summary>
    public static bool HasKnownCode(ITypeSymbol? type) => SubsetTypes.IsPartOfKey(type) || (SmallTypes.IsNullable(type) ? HasKnownCode(SmallTypes.Underlying(type))
        : CanBeKey(type) && !SubsetTypes.IsOwner(type) && (HasOwn(type, Equality)
            || (SmallTypes.IsTuple(type) ? ((INamedTypeSymbol)type!).TypeArguments.All(HasKnownCode) : type is INamedTypeSymbol { IsRecord: true } record && SubsetTypes.InstanceFields(record).Select(f => f.Type).ToArray() is { Length: > 0 } fields && fields.All(HasKnownCode))));

    private static bool IsPlain(ITypeSymbol type) => !ReplacesAny(type) && !HasOwn(type, Equality);

    /// <summary>Null comes first, and the elements of a tuple decide from left to right.</summary>
    public static bool CanBeSorted(ITypeSymbol? type) => SubsetTypes.IsScalar(type) || SubsetTypes.IsString(type) || HasOwn(type, Order)
        || (SmallTypes.IsNullable(type) ? CanBeSorted(SmallTypes.Underlying(type)) : SmallTypes.KindOf(type) != TupleKind.None && ((INamedTypeSymbol)type!).TypeArguments.All(CanBeSorted));

    /// <summary>Whether a method is <c>CompareTo</c> or <c>Equals</c> of a tuple with another one.</summary>
    public static bool IsOfTuple(IMethodSymbol method) => method is { IsStatic: false, Name: "CompareTo" or "Equals", ContainingType: var type, Parameters: [{ Type: var compared }] }
        && SmallTypes.IsTuple(type) && InstanceComparer.AreSame(type, compared);

    /// <summary>Whether generic code can compare values of a type with the method of one of the two interfaces.</summary>
    public static bool CanUse(ITypeSymbol constraint, ITypeSymbol type) =>
        !IsInterface(constraint) || (constraint.Name == Order ? CanBeSorted(type) : CanBeCompared(type));

    /// <summary>What to do about a type that <see cref="CanBeKey"/> rejects.</summary>
    public static string WayOutForKey(ITypeSymbol type) => type is ITypeParameterSymbol ? "the keys must be integers, bools, chars, enums, strings, or a type of the program with 'IEquatable<T>' and 'GetHashCode()', and a type parameter can stand for others"
        : SubsetTypes.IsSharedObject(type) ? "a 'Shared<T>' has no equality but its identity; put it into a struct or class of the program with 'IEquatable<T>' and 'GetHashCode()'"
        : HasOwn(type, Equality) && !SubsetTypes.CanBeNull(type) ? $"'{type.Name}' has 'Equals', so it also needs 'public override int GetHashCode()'"
        : type is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } && SubsetTypes.IsDeclaredHere(type) ? $"a key must be an integer, bool, char, enum, string, a struct of these, or have 'IEquatable<{type.Name}>' and 'GetHashCode()'"
        : "the keys must be integers, bools, chars, enums, strings or structs of these";
}
