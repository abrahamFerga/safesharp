using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// The <c>static readonly</c> fields. Their values only depend on other constants, so each use calculates the value and the program has no
/// global variables, see ADR-0047.
/// </summary>
internal static class ConstantFields
{
    /// <summary>Each use of a field calculates its value again, also inside of other values, which could double at each step.</summary>
    public const int MaxSize = 1_000;

    public static IOperation ValueOf(IFieldSymbol field, Compilation compilation)
    {
        var syntax = SubsetTypes.InitializerOf(field)!;
        return ((ISymbolInitializerOperation)compilation.GetSemanticModel(syntax.SyntaxTree).GetOperation(syntax)!).Value;
    }

    /// <summary>Why a field is not supported, apart from its initializer, or null.</summary>
    public static string? Reject(IFieldSymbol field) =>
        !SubsetTypes.IsDeclaredHere(field) ? $"field '{field.ToDisplayString()}'"
        : !field.IsReadOnly ? $"field '{field.Name}' that is 'static' and can change; pass the value to the methods that need it, or put it into a 'Locked<T>' for several threads"
        : SubsetTypes.IsArray(field.Type) || SubsetTypes.IsOwner(field.Type) ? $"field '{field.Name}' with 'static readonly' of type '{field.Type.ToDisplayString()}', because anyone could change what is in it; use a method that returns a new one, or pass one to the methods that need it"
        : field.ContainingType.IsGenericType ? $"field '{field.Name}' with 'static readonly' in a generic type"
        : !SubsetTypes.IsCopy(field.Type) || SubsetTypes.IsUnion(field.Type) || SubsetTypes.CanBeNull(field.Type) ? $"field '{field.Name}' with 'static readonly' of type '{field.Type.ToDisplayString()}'"
        : SubsetTypes.InitializerOf(field) is null ? $"field '{field.Name}' with 'static readonly' without a value in its declaration"
        : null;

    /// <summary>
    /// A part of an initializer that does more than calculate, that can fail, or that .NET could see before it has its value, with what to
    /// say about it. Null if there is none.
    /// </summary>
    public static (IOperation Part, string Reason)? FindEffect(IFieldSymbol field, Compilation compilation) =>
        FindEffect(ValueOf(field, compilation), field, compilation, new(SymbolEqualityComparer.Default));

    /// <summary>How many operations a value has, counting those of the fields that it uses, up to a little more than <see cref="MaxSize"/>.</summary>
    /// <param name="known">The sizes that were found before.</param>
    public static int SizeOf(IFieldSymbol field, Compilation compilation, Dictionary<ISymbol, int> known)
    {
        if (known.TryGetValue(field, out int size))
        {
            return size;
        }

        known.Add(field, 0); // For a circle, which is an error.
        long sum = 0;
        foreach (var operation in ValueOf(field, compilation).DescendantsAndSelf())
        {
            sum += operation is IFieldReferenceOperation { Instance: null, Field: { IsConst: false } used } && SubsetTypes.IsDeclaredHere(used) && Reject(used) is null ? SizeOf(used, compilation, known) + 1 : 1;
        }

        return known[field] = (int)Math.Min(sum, MaxSize + 1);
    }

    /// <param name="constructors">Those that were looked at, and whether that is still going on.</param>
    private static (IOperation, string)? FindEffect(IOperation code, IFieldSymbol user, Compilation compilation, Dictionary<ISymbol, bool> constructors)
    {
        if (code.ConstantValue.HasValue)
        {
            return null;
        }

        switch (code)
        {
            case IFieldReferenceOperation { Instance: null, Field: var used } when !PlatformMethods.IsEmptyText(used):
                if (Reject(used) is not null)
                {
                    return null; // Reported there.
                }

                if (SymbolEqualityComparer.Default.Equals(used.ContainingType, user.ContainingType) ? !IsBefore(used, user) : DependsOn(used.ContainingType, user.ContainingType, compilation))
                {
                    return (code, $"'{used.ContainingType.Name}.{used.Name}' in the value of '{user.ContainingType.Name}.{user.Name}', because .NET could still have 0 there; declare it before, in the same type");
                }

                break;

            case IBinaryOperation { OperatorKind: BinaryOperatorKind.Divide or BinaryOperatorKind.Remainder, Type: var type } when !SubsetTypes.IsFloating(type):
                return (code, $"a division in the value of '{user.Name}', because it can fail; calculate it in a constant");

            case IBinaryOperation { OperatorMethod: null or { ContainingType.SpecialType: SpecialType.System_String } } binary when !SubsetTypes.IsString(binary.Type):
            case IUnaryOperation { OperatorMethod: null }:
            case IConversionOperation { OperatorMethod: null }:
            case IConditionalOperation or IDefaultValueOperation or IParenthesizedOperation or ILiteralOperation:
            case IFieldReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation or IArgumentOperation:
            case IObjectOrCollectionInitializerOperation or ISimpleAssignmentOperation:
            case IPropertyReferenceOperation { Property: var property } when SubsetTypes.BackingField(property.OriginalDefinition) is not null:
            case IBlockOperation or IExpressionStatementOperation:
            case IReturnOperation { ReturnedValue: null }:
                break;

            case IObjectCreationOperation { Type.IsValueType: true, Constructor: { } constructor }:
                if (constructors.TryGetValue(constructor, out bool isOpen) ? isOpen : !constructor.IsImplicitlyDeclared)
                {
                    constructors[constructor] = true;
                    var syntax = constructor.DeclaringSyntaxReferences[0].GetSyntax();
                    if (isOpen
                        || syntax is TypeDeclarationSyntax
                        || compilation.GetSemanticModel(syntax.SyntaxTree).GetOperation(syntax) is not IConstructorBodyOperation body
                        || (body.BlockBody ?? body.ExpressionBody) is not { } statements
                        || FindEffect(statements, user, compilation, constructors) is not null)
                    {
                        return (code, $"'{code.Syntax}' in the value of '{user.Name}', because the constructor does more than assign its parameters");
                    }

                    constructors[constructor] = false;
                }

                break;

            default:
                return (code, $"'{code.Syntax}' in the value of '{user.Name}'; it can only calculate with constants, fields declared before it and new structs");
        }

        foreach (var child in code.ChildOperations)
        {
            if (FindEffect(child, user, compilation, constructors) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static bool IsBefore(IFieldSymbol used, IFieldSymbol user) => used.Locations[0].SourceSpan.Start < user.Locations[0].SourceSpan.Start;

    /// <summary>Whether the values of a type need another type, directly or through others.</summary>
    private static bool DependsOn(INamedTypeSymbol type, INamedTypeSymbol other, Compilation compilation)
    {
        var visited = new HashSet<INamedTypeSymbol>([type], SymbolEqualityComparer.Default);
        var pending = new Stack<INamedTypeSymbol>([type]);
        while (pending.TryPop(out var current))
        {
            foreach (var used in current.GetMembers().OfType<IFieldSymbol>().Where(f => f is { IsStatic: true, IsConst: false, IsImplicitlyDeclared: false } && Reject(f) is null)
                .SelectMany(f => ValueOf(f, compilation).DescendantsAndSelf())
                .OfType<IFieldReferenceOperation>()
                .Where(r => r is { Instance: null, Field.IsConst: false } && SubsetTypes.IsDeclaredHere(r.Field))
                .Select(r => r.Field.ContainingType))
            {
                if (SymbolEqualityComparer.Default.Equals(used, other))
                {
                    return true;
                }

                if (visited.Add(used))
                {
                    pending.Push(used);
                }
            }
        }

        return false;
    }
}
