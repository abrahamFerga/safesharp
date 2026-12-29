using System.Collections.Immutable;
using System.Runtime.CompilerServices;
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

    /// <summary><c>Shared&lt;T&gt;</c> of SafeSharp.Core: an object with any number of owners, which nothing can change, see ADR-0054.</summary>
    public static bool IsSharedObject(ITypeSymbol? type) => type is INamedTypeSymbol { TypeKind: TypeKind.Class, Name: "Shared" }
        && (StandardLibrary.FindClass(type) ?? type) is INamedTypeSymbol found && StandardLibrary.IsShared(found) && found.TypeArguments.All(a => IsTypeArgument(a) || SmallTypes.KindOf(a) == TupleKind.Text);

    /// <summary>
    /// Whether a type is a <c>Shared&lt;T&gt;</c>, whatever its content is. A struct can have a share of something that has the same struct, so
    /// looking at the content while looking at the struct would never end. The place that names the type checks the content.
    /// </summary>
    private static bool HasFormOfShared(ITypeSymbol? type) => type is INamedTypeSymbol { TypeKind: TypeKind.Class, Name: "Shared" }
        && StandardLibrary.IsShared((StandardLibrary.FindClass(type) ?? type));

    /// <summary>Whether each copy of a value in C# is another share of the same thing: a string or a shared object.</summary>
    public static bool IsCounted(ITypeSymbol? type) => IsString(type) || IsSharedObject(type);

    /// <summary>An enum of the program, or one that members of the library use: that of SafeSharp.Core, or one of .NET for strings.</summary>
    public static bool IsEnum(ITypeSymbol? type) => type is INamedTypeSymbol { TypeKind: TypeKind.Enum }
        && (IsDeclaredHere(type) || type is { Name: "IoError", ContainingAssembly.Name: "SafeSharp.Core" }
            || type is { Name: "StringComparison" or "StringSplitOptions", ContainingAssembly.Name: "System.Runtime", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } });

    /// <summary>
    /// A struct of the program or the library, whether it is copied or moved. <see cref="HasDefault"/> and <see cref="IsCopy"/> are only
    /// true for those that are copied, see <see cref="IsMovedStruct"/>.
    /// </summary>
    public static bool IsStruct(ITypeSymbol? type) => SmallTypes.IsTupleOrNullable(type) ? SmallTypes.IsStruct(type!) :
        type is INamedTypeSymbol
        {
            TypeKind: TypeKind.Struct,
            IsRefLikeType: false,
            IsFileLocal: false,
            ContainingType: null,
        } && HasSupportedInterfaces(type) && (IsDeclaredHere(type) || StandardLibrary.FindStruct(type) is not null) && FindUnsupportedArgument((INamedTypeSymbol)type) is null;

    /// <summary>
    /// A struct with an object or array in a field, at any depth, or a union with one in a case, see ADR-0030. It moves as an object does.
    /// A struct is zero before it has a value, and a union has no value to start with. It is not a part of an array or collection, and no
    /// type argument.
    /// </summary>
    public static bool IsMovedStruct(ITypeSymbol? type) => IsCaseWithObject(type) || ((IsStruct(type) || IsUnion(type)) && HasObjects((INamedTypeSymbol)type!));

    /// <summary>
    /// A case of a result or an option with something that moves, see ADR-0030, section 9. It moves as well, but like one with a string it
    /// has no value to start with. So it can only be a variable, a parameter or a result.
    /// </summary>
    public static bool IsCaseWithObject(ITypeSymbol? type) => SmallTypes.KindOf(type) == TupleKind.Moved ||
        IsCase(type) && type is INamedTypeSymbol { TypeArguments: [var content] } && IsContent(content) && ContainsObject(content);

    /// <summary><c>Ok</c>, <c>Err</c> or <c>Some</c> of the library, with any type argument.</summary>
    public static bool IsCase(ITypeSymbol? type) => type is INamedTypeSymbol { TypeKind: TypeKind.Struct, Name: "Ok" or "Err" or "Some" } && IsOfLibrary(type);

    private static bool IsOfLibrary(ITypeSymbol type) => StandardLibrary.IsDeclaredIn(type) || StandardLibrary.FindStruct(type) is not null;

    /// <summary>
    /// What a result or an option can have besides values with a default and strings: an object, an array, a collection, a struct with an
    /// object, or a union. Results can be nested deeply, so this asks only once about each type inside.
    /// </summary>
    public static bool IsContent(ITypeSymbol? type) => type switch
    {
        ITypeParameterSymbol => IsLibraryParameter(type),
        INamedTypeSymbol { TypeKind: TypeKind.Struct, IsUnion: var isUnion } => isUnion ? IsUnion(type) : !IsCase(type) && (IsStruct(type) || SmallTypes.KindOf(type) == TupleKind.Moved),
        _ => IsOwner(type) && !IsResource(type)
            && !(StandardLibrary.FindClass(type) is { } found && StandardLibrary.IsLock(found)),
    };

    /// <summary>What a result or an option can have. Not what a case of one can have, which would be a type argument of a struct.</summary>
    public static bool CanBeContent(ITypeSymbol? type) => HasDefault(type) || IsCounted(type) || SmallTypes.KindOf(type) == TupleKind.Text || IsContent(type);

    /// <summary>Whether a value of a type is or has an object. Everything that is not known to be a value counts as one.</summary>
    private static bool ContainsObject(ITypeSymbol type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Struct } inner && !IsScalar(type) ? HasObjects(inner) : !IsScalar(type) && !IsCounted(type) && !IsValueParameter(type);

    /// <summary>What <see cref="HasObjects"/> found, by the definition of the struct or union.</summary>
    private static readonly ConditionalWeakTable<INamedTypeSymbol, object> StructsWithObjects = [];

    /// <summary>
    /// Type arguments only make a difference for results, options and their cases: no type argument of another struct has an object.
    /// Everything that is not known to be a value counts as an object, so an unsupported field never makes a struct one that is copied.
    /// </summary>
    private static bool HasObjects(INamedTypeSymbol type)
    {
        return IsCaseOrUnionOfLibrary(type) ? Search(type) : (bool)StructsWithObjects.GetValue(DefinitionOf(type), static d => Search(d));

        static INamedTypeSymbol DefinitionOf(INamedTypeSymbol type) => (StandardLibrary.FindStruct(type) ?? type).OriginalDefinition;

        static bool IsCaseOrUnionOfLibrary(INamedTypeSymbol type) => type.IsUnion ? IsOfLibrary(type) : IsCase(type) || SmallTypes.IsTupleOrNullable(type);

        // Not recursive: for C#, a union can contain a result with the same union.
        static bool Search(INamedTypeSymbol type)
        {
            var pending = new Stack<INamedTypeSymbol>([type]);
            var visited = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
            while (pending.TryPop(out var next))
            {
                bool isOfLibrary = IsCaseOrUnionOfLibrary(next);
                if (!visited.Add(isOfLibrary ? next : next = DefinitionOf(next)))
                {
                    continue;
                }

                foreach (var part in isOfLibrary ? next.TypeArguments : PartsOf(next))
                {
                    if (part is INamedTypeSymbol { TypeKind: TypeKind.Struct } inner && !IsScalar(part))
                    {
                        pending.Push(inner);
                    }
                    else if (part is ITypeParameterSymbol ? isOfLibrary && !IsValueParameter(part) : !IsScalar(part) && !IsString(part) && !HasFormOfShared(part))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>The types of everything that a struct, a union or an object directly contains.</summary>
    public static IEnumerable<ITypeSymbol> PartsOf(INamedTypeSymbol type) =>
        type.IsUnion ? CasesOf(type) : InstanceFields(type).Select(f => f.Type).Concat(CapturedParameters.TypesOf(type));

    /// <summary>
    /// Whether an object of a type can be the value of a union. Of a case with <c>?</c>, Roslyn gives the type without it, so the
    /// declaration must be checked as well.
    /// </summary>
    public static bool IsObjectCase(ITypeSymbol? type) => IsClassOfProgram(type) && !IsResource(type) && type!.NullableAnnotation != NullableAnnotation.Annotated;

    /// <summary>What to add to a message about a type that is not supported because of a moved struct or union in it, or nothing.</summary>
    public static string ReasonOf(ITypeSymbol? type)
    {
        if (SpanTypes.HasForm(type))
        {
            return SpanTypes.ReasonOf(type!);
        }

        if (Delegates.IsDelegate(type))
        {
            return Delegates.Places;
        }

        if (Sequences.IsSequence(type))
        {
            return Sequences.Places;
        }

        var pending = new Stack<ITypeSymbol?>([type]);
        for (int i = 0; i < ProgramSymbols.MaxTypeSize && pending.TryPop(out var next); i++)
        {
            if (SmallTypes.ReasonOf(next) is { } reason)
            {
                return reason;
            }

            if (IsCaseWithObject(next))
            {
                return $", because '{next!.Name}' has an object or array here; it can only be a variable, a parameter or a result, so use the type of its value, or a class with a field for the whole result or option";
            }

            if (IsMovedStruct(next))
            {
                return $", because '{next!.Name}' is a {(IsUnion(next) ? "union" : "struct")} with an object or array; it can only be a variable, a parameter, a result or a field{(IsUnion(next) ? $" of a class, so use a class with a field of type '{next.Name}' here" : ", so use a class here")}";
            }

            foreach (var part in next is IArrayTypeSymbol array ? [array.ElementType] : (next as INamedTypeSymbol)?.TypeArguments ?? [])
            {
                pending.Push(part);
            }
        }

        return "";
    }

    /// <summary>
    /// A KeyValuePair with a string as its key or value, see ADR-0033, or a case of a result or an option with one, see ADR-0030. It is
    /// copied like a struct. It has no value to start with, because a string would be null, so it can be neither a type argument nor a
    /// field nor a part of an array.
    /// </summary>
    public static bool IsLibraryStructWithText(ITypeSymbol? type) => SmallTypes.IsCopiedWithoutDefault(type) ||
        type is INamedTypeSymbol { Name: "KeyValuePair" or "Ok" or "Err" or "Some" } pair && StandardLibrary.FindStruct(type) is not null && !IsStruct(type)
            && pair.TypeArguments.All(a => IsCounted(a) || HasDefault(a) || SmallTypes.KindOf(a) == TupleKind.Text || (IsCase(type) && IsUnion(a) && !HasObjects((INamedTypeSymbol)a)));

    /// <summary>
    /// A union of the program or the library, see ADR-0020. It is copied or moved like a struct, see <see cref="IsMovedStruct"/>, but it has
    /// no value to start with. So it can be neither a type argument nor a part of an array or struct.
    /// </summary>
    public static bool IsUnion(ITypeSymbol? type) =>
        type is INamedTypeSymbol { IsUnion: true, IsRecord: false, IsRefLikeType: false, IsFileLocal: false, ContainingType: null, AllInterfaces: [{ Name: "IUnion" }] } union
            && (IsDeclaredHere(type) || StandardLibrary.FindStruct(type) is not null) && FindUnsupportedArgument(union) is null;

    /// <summary>The different case types of a union in the order of the declaration. The tag of the first one is 1.</summary>
    /// <param name="type">With type arguments, which can make two case types the same.</param>
    public static ImmutableArray<ITypeSymbol> CasesOf(INamedTypeSymbol type) =>
        [.. type.UnionCaseTypes.Distinct<ITypeSymbol>(SymbolEqualityComparer.Default)];

    /// <summary>A class of the program, one of .NET that the library implements, or an interface of the program, see ADR-0051.</summary>
    public static bool IsOwnerClass(ITypeSymbol? type) => (IsClassOfProgram(type) && !IsSharedObject(type)) || IsInterfaceOfObject(type) || (StandardLibrary.FindClass(type) is { } found && !StandardLibrary.IsShared(found) && found.TypeArguments.All(a => IsTypeArgument(a) || SmallTypes.KindOf(a) == TupleKind.Text) && HasSupportedKeys(found));

    /// <summary>
    /// An object that stands for something open of the system, see ADR-0036. <c>using</c> closes it. It is never a part of
    /// something else.
    /// </summary>
    public static bool IsResource(ITypeSymbol? type) => type is INamedTypeSymbol { TypeKind: TypeKind.Class }
        && (StandardLibrary.FindClass(type) ?? type) is var implementation
        && IsDeclaredHere(implementation)
        && implementation.AllInterfaces.Any(IsDisposable);

    /// <summary>Whether <c>using</c> calls a method of the program, see ADR-0058.</summary>
    public static bool IsOwnDisposable(ITypeSymbol? type) => IsResource(type) && StandardLibrary.FindClass(type) is null && !StandardLibrary.IsDeclaredIn((INamedTypeSymbol)type!);

    private static bool IsDisposable(INamedTypeSymbol type) => type.SpecialType == SpecialType.System_IDisposable;

    /// <summary>Whether a type can have an interface after its name. The library says with one that a class is a resource.</summary>
    public static bool CanImplement(INamedTypeSymbol declared, ITypeSymbol? type) =>
        IsInterface(type) || Comparisons.IsInterfaceOf(type, declared) || Sequences.CanImplement(declared, type) || (declared.TypeKind == TypeKind.Class && type is INamedTypeSymbol named && IsDisposable(named));

    /// <summary>Whether a class of the library needs no keys, or has some that can be compared and hashed.</summary>
    public static bool HasSupportedKeys(INamedTypeSymbol type) => type.Name switch
    {
        "Dictionary" or "HashSet" => Comparisons.CanBeKey(type.TypeArguments[0]),
        "SortedDictionary" or "SortedSet" => !CanBeNull(type.TypeArguments[0]) && !SmallTypes.IsNullable(type.TypeArguments[0]) && Comparisons.CanBeSorted(type.TypeArguments[0]),
        "PriorityQueue" => !CanBeNull(type.TypeArguments[1]) && !SmallTypes.IsNullable(type.TypeArguments[1]) && Comparisons.CanBeSorted(type.TypeArguments[1]),
        _ => true,
    };

    /// <summary>
    /// Whether <see cref="Comparisons.CanBeKey"/> is only true because there was too much to look at. That must be an error where the source
    /// names the type: SS103 only follows if the program needs the type, and generic code that nothing calls can have it as well.
    /// </summary>
    public static bool HasTooComplexKeys(INamedTypeSymbol type) => type.Name is "Dictionary" or "HashSet" && !Comparisons.HasOwn(type.TypeArguments[0], Comparisons.Equality) && ConsistsOf(type.TypeArguments[0], IsPartOfKey) is null;

    public static bool IsPartOfKey(ITypeSymbol? type) => (IsScalar(type) && !IsFloating(type)) || IsString(type);

    /// <summary>
    /// Whether a value is of a certain kind, or a struct in which every field is, also in structs inside it. Looks at each type
    /// once, because nested generic structs have far more fields than types. Null if the type arguments exceed a limit of
    /// <see cref="ProgramSymbols"/>, which counts them in the same way: that is SS103 as soon as a value of the struct is needed.
    /// </summary>
    /// <param name="isWhole">Whether a struct can be such a value because of its fields.</param>
    public static bool? ConsistsOf(ITypeSymbol? value, Func<ITypeSymbol?, bool> isPart, Func<ITypeSymbol, bool>? isWhole = null)
    {
        var pending = new Stack<ITypeSymbol?>([value]);
        var visited = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        int instances = 0;
        while (pending.TryPop(out var next))
        {
            if (isPart(next))
            {
                continue;
            }

            if (next is INamedTypeSymbol { TypeArguments: var arguments } && IsLargerThan(arguments, ProgramSymbols.MaxTypeSize))
            {
                return null;
            }

            if ((!IsStruct(next) && SmallTypes.KindOf(next) != TupleKind.Text) || isWhole?.Invoke(next!) == false)
            {
                return false;
            }

            if (visited.Add(next!))
            {
                var type = StandardLibrary.FindStruct(next) ?? (INamedTypeSymbol)next!;
                if (type.IsGenericType && ++instances > ProgramSymbols.MaxInstances)
                {
                    return null;
                }

                foreach (var field in InstanceFields(type))
                {
                    pending.Push(field.Type);
                }
            }
        }

        return true;
    }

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
        } && HasSupportedInterfaces(type) && IsDeclaredHere(type) && FindUnsupportedArgument((INamedTypeSymbol)type) is null;

    /// <summary>
    /// An interface of the program as the type of an object. The object is of one of its classes, see ADR-0051. Those for threads are
    /// only constraints.
    /// </summary>
    public static bool IsInterfaceOfObject(ITypeSymbol? type) => type?.TypeKind == TypeKind.Interface && IsDeclaredHere(type) && IsInterface(type);

    /// <summary>An interface that can be a constraint, see ADR-0034.</summary>
    public static bool IsInterface(ITypeSymbol? type) => HasFormOfInterface(type) && FindUnsupportedArgument((INamedTypeSymbol)type!) is null;

    /// <summary>
    /// Without a look at the type arguments. A type can be one for its own interface, and whether it is supported would depend on
    /// itself. <see cref="IsInterface"/> is checked where the source names the interface.
    /// </summary>
    private static bool HasFormOfInterface(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Interface, IsFileLocal: false, ContainingType: null, AllInterfaces.IsEmpty: true } && (IsDeclaredHere(type) || StandardLibrary.IsInterfaceForThreads(type));

    /// <summary>
    /// Several threads can wait for connections at once. For all other resources, .NET does not promise what happens if two threads use
    /// one, so no thread gets one of another, see ADR-0038.
    /// </summary>
    public static bool CanBeShared(ITypeSymbol? type) => IsTypeArgument(type)
        || (IsShareableResource(type) && type!.NullableAnnotation == NullableAnnotation.NotAnnotated);

    /// <inheritdoc cref="CanBeShared"/>
    public static bool IsShareableResource(ITypeSymbol? type) => type?.Name == "Listener" && IsResource(type) && !IsOwnDisposable(type);

    /// <summary>A union implements the interface <c>IUnion</c>, which has nothing to do with this.</summary>
    private static bool HasSupportedInterfaces(ITypeSymbol type) => type is INamedTypeSymbol { IsUnion: false }
        && type.AllInterfaces.All(i => HasFormOfInterface(i) || Comparisons.IsInterfaceOf(i, type) || Sequences.IsInterface(i) || (IsDisposable(i) && type.TypeKind == TypeKind.Class));

    /// <summary>
    /// Whether a type parameter has no constraint for a type but interfaces of the program. The operation validator checks their type
    /// arguments, which can contain the type parameter.
    /// </summary>
    private static bool HasOnlyInterfaces(ITypeParameterSymbol parameter) => parameter.ConstraintNullableAnnotations.All(a => a != NullableAnnotation.Annotated)
        && parameter.ConstraintTypes.All(c => HasFormOfInterface(c) || Comparisons.IsInterfaceOf(c, parameter));

    /// <summary>
    /// The first type argument that implements an interface with other nulls than the constraint says, as in <c>IMaker&lt;Person?&gt;</c>
    /// for <c>IMaker&lt;Person&gt;</c>, with that constraint. The official compiler only warns, and generic code would get null as an object.
    /// </summary>
    public static (ITypeSymbol Argument, ITypeSymbol Constraint)? FindOtherConstraint(Compilation compilation, ISymbol generic)
    {
        var (arguments, parameters, given) = generic switch
        {
            IMethodSymbol method => (new TypeArguments(compilation, method), method.OriginalDefinition.TypeParameters, method.TypeArguments),
            INamedTypeSymbol type => (new TypeArguments(compilation, type), type.OriginalDefinition.TypeParameters, type.TypeArguments),
            _ => throw new ArgumentException($"'{generic}' is not generic.", nameof(generic)),
        };
        foreach (var (parameter, argument) in parameters.Zip(given))
        {
            var implemented = argument is ITypeParameterSymbol other ? other.ConstraintTypes
                : argument.TypeKind == TypeKind.Interface ? [argument]
                : ImmutableArray<ITypeSymbol>.CastUp(argument.AllInterfaces);
            foreach (var constraint in parameter.ConstraintTypes.Select(arguments.Apply))
            {
                // The two of .NET say 'T?' in their methods, so nulls make no difference there.
                if (!Comparisons.IsInterface(constraint) && !implemented.Contains(constraint, InstanceComparer.Instance))
                {
                    return (argument, constraint);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// The first type argument that can be null although its type parameter has an interface as a constraint, or null. Generic code
    /// calls the methods of the interface on it without a test. The official compiler only warns. Also one that has the interface in .NET
    /// only, such as the order of a tuple.
    /// </summary>
    public static ITypeSymbol? FindNullableArgument(ImmutableArray<ITypeParameterSymbol> parameters, ImmutableArray<ITypeSymbol> arguments) =>
        parameters.Zip(arguments).FirstOrDefault(p => !p.First.ConstraintTypes.IsEmpty && (CanBeNull(p.Second) || !p.First.ConstraintTypes.All(c => Comparisons.CanUse(c, p.Second)))).Second;

    /// <summary>
    /// What a type parameter can stand for: a value, an object, an array, or another type parameter, see ADR-0021. Where C#
    /// infers an object or array without saying whether it can be null, it is one that cannot. A value that can be null does
    /// not fit then (SS212).
    /// </summary>
    public static bool IsTypeArgument(ITypeSymbol? type) =>
        HasDefault(type) || IsOwnerParameter(type) || ((IsOwner(type) || IsCounted(type)) && !IsResource(type));

    /// <summary>
    /// The first type argument that a type cannot have, or null. A struct has values only, like a type parameter with the constraint for
    /// them. Only results and options can have more.
    /// </summary>
    public static ITypeSymbol? FindUnsupportedArgument(INamedTypeSymbol type) => type.TypeParameters.Zip(type.TypeArguments)
        .FirstOrDefault(p => type.Name == "IWork" && StandardLibrary.IsInterfaceForThreads(type) ? !CanBeShared(p.Second) : !(type.IsValueType || IsValueParameter(p.First) ? HasDefault(p.Second) || IsLibraryParameter(p.Second) || (type.IsUnion && IsOwnerParameter(p.First) && CanBeContent(p.Second)) : IsTypeArgument(p.Second)))
        .Second ?? FindNullableArgument(type.TypeParameters, type.TypeArguments);

    /// <summary>An array of values that can be copied, or of objects or arrays, see ADR-0026, or of strings, see ADR-0027.</summary>
    public static bool IsArray(ITypeSymbol? type) =>
        type is IArrayTypeSymbol { IsSZArray: true } array
            && (HasDefault(array.ElementType) || SmallTypes.KindOf(array.ElementType) == TupleKind.Text || IsString(array.ElementType) || IsObjectElement(array.ElementType) || (IsSharedObject(array.ElementType) && CanBeNull(array.ElementType)) || IsLibraryParameter(array.ElementType));

    /// <summary>
    /// The element type of an array of objects or arrays. A new array has null in every element, so it says that it can be
    /// null.
    /// </summary>
    public static bool IsObjectElement(ITypeSymbol? type) => IsNullableOwner(type) && !IsResource(type);

    /// <summary>An array of objects whose element type says that it cannot be null, which a new array contradicts.</summary>
    public static bool LacksQuestionMark(ITypeSymbol? type) =>
        type is IArrayTypeSymbol { IsSZArray: true, ElementType: var element } && element.NullableAnnotation != NullableAnnotation.Annotated && (IsOwner(element) || IsSharedObject(element)) && !IsLibraryParameter(element);

    /// <summary>
    /// An object or an array. A type parameter without a constraint is treated like an object that cannot be null, because
    /// it can stand for one.
    /// </summary>
    public static bool IsOwner(ITypeSymbol? type) => IsOwnerClass(type) || IsArray(type) || IsOwnerParameter(type);

    /// <param name="type">
    /// As a declaration says it. The official compiler gives an expression what its own analysis concludes, and a local
    /// declared with <c>var</c> can always be null.
    /// </param>
    public static bool IsNullableOwner(ITypeSymbol? type) => type?.NullableAnnotation == NullableAnnotation.Annotated && IsOwner(type);

    /// <summary>An object, array or string that can be null, see ADR-0014 and ADR-0027.</summary>
    /// <inheritdoc cref="IsNullableOwner"/>
    public static bool CanBeNull(ITypeSymbol? type) => type?.NullableAnnotation == NullableAnnotation.Annotated && (IsOwner(type) || IsCounted(type));

    /// <summary>
    /// Whether the type can be copied and zero is a value of it. C# gives it to new elements, struct fields and class
    /// fields. For strings it would be null.
    /// </summary>
    public static bool HasDefault(ITypeSymbol? type) => IsScalar(type) || (IsStruct(type) && !HasObjects((INamedTypeSymbol)type!)) || IsValueParameter(type);

    /// <summary>
    /// A type parameter that only stands for values: C# guarantees that the values of an unmanaged type contain no references.
    /// </summary>
    public static bool IsValueParameter(ITypeSymbol? type) => type is ITypeParameterSymbol
    {
        HasUnmanagedTypeConstraint: true,
        HasConstructorConstraint: false,
        Variance: VarianceKind.None,
    } parameter && HasOnlyInterfaces(parameter);

    /// <summary>A struct can only contain values, also in the library if a program uses it.</summary>
    public static bool IsSupportedParameter(ITypeParameterSymbol parameter) => IsValueParameter(parameter)
        || (IsOwnerParameter(parameter) && (parameter.DeclaringType?.TypeKind != TypeKind.Struct || StandardLibrary.IsDeclaredIn(parameter)));

    /// <summary>
    /// Whether a type contains a type parameter that is not supported. The error about its declaration says more than one
    /// about the type.
    /// </summary>
    public static bool HasUnsupportedParameter(ITypeSymbol? type) => type switch
    {
        ITypeParameterSymbol parameter => !IsSupportedParameter(parameter),
        IArrayTypeSymbol array => HasUnsupportedParameter(array.ElementType),
        INamedTypeSymbol named => named.TypeArguments.Any(HasUnsupportedParameter),
        _ => false,
    };

    /// <summary>
    /// Whether types consist of more types than a limit, counting each time that they name one. Looks at no more of them, so any
    /// size is safe.
    /// </summary>
    public static bool IsLargerThan(IEnumerable<ITypeSymbol> types, int limit)
    {
        var pending = new Stack<ITypeSymbol>(types);
        int size = pending.Count;
        while (pending.TryPop(out var type))
        {
            ImmutableArray<ITypeSymbol> parts = type switch
            {
                IArrayTypeSymbol array => [array.ElementType],
                INamedTypeSymbol named => named.TypeArguments,
                _ => [],
            };
            size += parts.Length;
            if (size > limit)
            {
                return true;
            }

            foreach (var part in parts)
            {
                pending.Push(part);
            }
        }

        return false;
    }

    /// <summary>A type parameter that can stand for every supported type, or for every one that implements some interfaces, see ADR-0021 and ADR-0034.</summary>
    public static bool IsOwnerParameter(ITypeSymbol? type) => type is ITypeParameterSymbol
    {
        HasUnmanagedTypeConstraint: false,
        HasReferenceTypeConstraint: false,
        HasValueTypeConstraint: false,
        HasNotNullConstraint: false,
        HasConstructorConstraint: false,
        AllowsRefLikeType: false,
        Variance: VarianceKind.None,
    } parameter && HasOnlyInterfaces(parameter);

    /// <summary>
    /// A type parameter that can stand for objects, in the library. Some of its members are only for values, and C# has no
    /// way to say so. <see cref="StandardLibrary.RejectElements"/> does.
    /// </summary>
    public static bool IsLibraryParameter(ITypeSymbol? type) => IsOwnerParameter(type) && StandardLibrary.IsDeclaredIn(type!);

    /// <summary>Whether an assignment copies a value or shares its strings, and leaves the original as it is.</summary>
    public static bool IsCopy(ITypeSymbol? type) => HasDefault(type) || IsCounted(type) || (IsUnion(type) && !IsMovedStruct(type)) || IsLibraryStructWithText(type);

    /// <summary>Whether a value that is copied is or has a string or a share.</summary>
    public static bool HasCounted(ITypeSymbol? type) => IsCounted(type)
        || (type is INamedTypeSymbol { IsValueType: true, TypeKind: TypeKind.Struct, SpecialType: SpecialType.None } parts
            && (parts.TypeArguments.Any(HasCounted) || (parts.IsUnion ? CasesOf(parts).Any(HasCounted) : InstanceFields(parts).Any(f => HasCounted(f.Type)))));

    /// <summary>A type of by-value variables, return values and expressions.</summary>
    public static bool IsValue(ITypeSymbol? type) => IsCopy(type) || IsMoved(type);

    /// <summary>Whether an assignment moves a value: an object, an array, or a struct or union with one.</summary>
    public static bool IsMoved(ITypeSymbol? type) => IsOwner(type) || IsMovedStruct(type);

    /// <summary>The field behind a property without accessor bodies, or null.</summary>
    public static IFieldSymbol? BackingField(IPropertySymbol property) => property.ContainingType.GetMembers()
        .OfType<IFieldSymbol>()
        .FirstOrDefault(f => SymbolEqualityComparer.Default.Equals(f.AssociatedSymbol, property));

    /// <summary><c>Value</c> or <c>Error</c> of a case of a result or an option, see ADR-0030, section 9.</summary>
    public static bool IsContentOfCase(IPropertySymbol property) => property.Name is "Value" or "Error" && IsCase(property.ContainingType);

    /// <summary>The field of the library in which a case has its value. Other than its property, it can be null.</summary>
    /// <param name="property">One for which <see cref="IsContentOfCase"/> is true.</param>
    public static IFieldSymbol FieldOfContent(IPropertySymbol property) =>
        InstanceFields((StandardLibrary.FindStruct(property.ContainingType) ?? property.ContainingType).OriginalDefinition).Single();

    /// <summary>
    /// The fields of an object in declaration order, with those behind properties. For a union none, because the one that C# generates
    /// has the type <c>object</c>. <see cref="CasesOf"/> says what it can contain. Without those for <see cref="CapturedParameters"/>.
    /// </summary>
    public static IEnumerable<IFieldSymbol> InstanceFields(INamedTypeSymbol type) =>
        type.IsUnion ? [] : type.GetMembers().OfType<IFieldSymbol>().Where(f => !f.IsStatic && !IsOfParameter(f));

    /// <summary>Whether C# generated a field for a parameter of a primary constructor.</summary>
    public static bool IsOfParameter(IFieldSymbol field) => field is { IsImplicitlyDeclared: true, ContainingType.IsTupleType: false, AssociatedSymbol: null, DeclaringSyntaxReferences.IsEmpty: true };

    /// <summary>The initializer in the declaration of a field or property, or null.</summary>
    public static EqualsValueClauseSyntax? InitializerOf(ISymbol member) => member.DeclaringSyntaxReferences[0].GetSyntax() switch
    {
        VariableDeclaratorSyntax declarator => declarator.Initializer,
        PropertyDeclarationSyntax property => property.Initializer,
        ParameterSyntax => null, // The constructor of a record has its value.
        var other => throw new InvalidOperationException($"'{member.Name}' is declared by {other.GetType().Name}."),
    };

    /// <summary>
    /// An operator of a class or struct of the program. Using it is a call, with the operands as arguments. C# applies
    /// the excluded ones in other ways.
    /// </summary>
    public static bool IsOperator(IMethodSymbol? method) => method is { MethodKind: MethodKind.UserDefinedOperator }
        && IsDeclaredHere(method)
        && !SmallTypes.IsGenerated(method)
        && method.Parameters.All(p => p.RefKind == RefKind.None)
        && method.Name is not (WellKnownMemberNames.TrueOperatorName or WellKnownMemberNames.FalseOperatorName
            or WellKnownMemberNames.IncrementOperatorName or WellKnownMemberNames.DecrementOperatorName);

    /// <summary>
    /// Whether a method has an object or struct as <c>this</c>. The official compiler calls a local function without <c>static</c> an
    /// instance method, but none of the subset uses anything of the method around it, see ADR-0047.
    /// </summary>
    public static bool HasThis(IMethodSymbol method) => method is { IsStatic: false, MethodKind: not MethodKind.LocalFunction };

    /// <summary>
    /// Whether a parameter is the object that an extension method is called on. The method borrows it like <c>this</c>, whichever way it
    /// is called, see ADR-0047. A value, a struct or something of a type parameter is an ordinary argument instead.
    /// </summary>
    public static bool IsReceiver(IParameterSymbol? parameter) =>
        parameter is { Ordinal: 0, RefKind: RefKind.None, OriginalDefinition.Type: not ITypeParameterSymbol, ContainingSymbol: IMethodSymbol { IsExtensionMethod: true } } && IsOwner(parameter.Type);

    /// <summary>Whether an expression is the object or struct of the method, also of an extension method.</summary>
    public static bool IsThis(IOperation operation) => operation is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance }
        || operation is IParameterReferenceOperation { Parameter: var parameter } && IsReceiver(parameter);

    /// <summary>The object or struct that a method is called on, also an extension method of an object.</summary>
    public static IOperation? ReceiverOf(IInvocationOperation invocation) => invocation.Instance ?? invocation.Arguments.FirstOrDefault(a => IsReceiver(a.Parameter))?.Value;

    /// <summary>
    /// The type arguments of the type of a method that its code can use. A local function uses none, see ADR-0047.
    /// </summary>
    public static ImmutableArray<ITypeSymbol> TypeArgumentsAround(IMethodSymbol method) =>
        method.MethodKind == MethodKind.LocalFunction ? [] : method.ContainingType.TypeArguments;

    /// <summary>Whether a method, or the type that it belongs to, has type arguments.</summary>
    public static bool IsGeneric(IMethodSymbol method) => method.IsGenericMethod || !TypeArgumentsAround(method).IsEmpty;

    public static bool IsDeclaredHere(ISymbol symbol) => symbol.OriginalDefinition.DeclaringSyntaxReferences.Length == 1;
}
