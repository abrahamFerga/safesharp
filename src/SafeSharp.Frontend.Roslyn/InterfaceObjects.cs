using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Conversions from a class to an interface, and tests of the class behind one, see ADR-0051.</summary>
internal static class InterfaceObjects
{
    /// <summary>The conversion of an object to an interface that its class implements, or null. Never a constant such as null.</summary>
    public static IConversionOperation? FindUpcast(IOperation? operation) =>
        operation is IConversionOperation { IsTryCast: false, IsChecked: false, OperatorMethod: null, ConstantValue.HasValue: false } conversion
        && SubsetTypes.IsInterfaceOfObject(conversion.Type)
        && SubsetTypes.IsClassOfProgram(conversion.Operand.Type)
        && !SubsetTypes.IsResource(conversion.Operand.Type) // Nothing would call its Dispose, see ADR-0058.
        && conversion.GetConversion() is { IsReference: true }
        && FindInterface(conversion.Operand.Type!, conversion.Type!) is not null
            ? conversion
            : null;

    /// <summary>The interface as the class implements it, which can differ in the <c>?</c> of type arguments, or null.</summary>
    public static INamedTypeSymbol? FindInterface(ITypeSymbol type, ITypeSymbol @interface) =>
        type.AllInterfaces.FirstOrDefault(i => SymbolEqualityComparer.Default.Equals(i, @interface));

    /// <summary>
    /// Whether an argument for an <c>in</c> parameter lends the object behind an interface. C# allows no <c>in</c> before it, because it
    /// passes a hidden variable with the converted reference.
    /// </summary>
    public static bool IsLentArgument(IOperation value) => FindUpcast(value) is { IsImplicit: true, Operand: var operand }
        && operand is ILocalReferenceOperation or IParameterReferenceOperation or IFieldReferenceOperation or IArrayElementReferenceOperation or IInstanceReferenceOperation
            or IObjectCreationOperation or IInvocationOperation { TargetMethod.RefKind: not RefKind.None } or IPropertyReferenceOperation { Property.RefKind: not RefKind.None };

    /// <summary>Whether a pattern can look for a class behind an interface.</summary>
    public static bool CanBeBehind(ITypeSymbol? type, ITypeSymbol @interface) => SubsetTypes.IsClassOfProgram(type) && !SubsetTypes.IsResource(type) && FindInterface(type!, @interface) is not null;

    /// <summary>What to do instead of a conversion that has to do with an interface and is not supported. Can be empty.</summary>
    public static string WayOut(ITypeSymbol? from, ITypeSymbol? to) => (from, to) switch
    {
        (_, { TypeKind: TypeKind.Interface }) when SubsetTypes.IsOwnDisposable(from) => $", because 'using' only disposes an object in a variable of its class; use '{ProgramSymbols.NameOf(from!)}' as the type",
        ({ TypeKind: TypeKind.Interface }, _) when SubsetTypes.IsClassOfProgram(to) => $"; use a pattern, such as 'if (value is {ProgramSymbols.NameOf(to!)} found)'",
        ({ TypeKind: TypeKind.Interface }, { TypeKind: TypeKind.Interface }) => "; an object keeps the interface that it got first, so put it behind the other one where it is created",
        ({ IsValueType: true } and not ITypeParameterSymbol, { TypeKind: TypeKind.Interface }) => $", because C# would copy the struct into a new object; make '{ProgramSymbols.NameOf(from)}' a sealed class",
        (ITypeParameterSymbol, { TypeKind: TypeKind.Interface }) => $", because '{from.Name}' can stand for a struct; use '{ProgramSymbols.NameOf(to)}' instead of the type parameter",
        (INamedTypeSymbol { IsTupleType: true, TypeArguments: var parts }, INamedTypeSymbol { IsTupleType: true, TypeArguments: var wanted })
            when parts.Zip(wanted).Any(p => SubsetTypes.IsClassOfProgram(p.First) && SubsetTypes.IsInterfaceOfObject(p.Second)) => "; take the tuple apart, and make a new one of its elements",
        _ => "",
    };
}
