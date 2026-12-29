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
        : Delegates.IsDelegate(field.Type) ? $"field '{field.Name}' with 'static readonly' of type '{field.Type.ToDisplayString()}'; write a static method, and use its name as the delegate"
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

    /// <summary>
    /// How many operations a value has, counting those of the fields and constructors that it uses, up to a little more than
    /// <see cref="MaxSize"/>.
    /// </summary>
    /// <param name="known">The sizes that were found before.</param>
    public static int SizeOf(IFieldSymbol field, Compilation compilation, Dictionary<ISymbol, int> known) => SizeOf(field, [ValueOf(field, compilation)], compilation, known);

    private static int SizeOf(ISymbol member, IEnumerable<IOperation> codes, Compilation compilation, Dictionary<ISymbol, int> known)
    {
        if (known.TryGetValue(member, out int size))
        {
            return size;
        }

        known.Add(member, 0); // For a circle, which is an error.
        long sum = 0;
        foreach (var operation in codes.SelectMany(MethodBody.OperationsIn))
        {
            sum += 1 + operation switch
            {
                IFieldReferenceOperation { Instance: null, Field: { IsConst: false } used } when Reject(used) is null => SizeOf(used, compilation, known),
                IObjectCreationOperation { Type.IsValueType: true, Constructor: { } constructor } => SizeOf(constructor, CodeOf(constructor, compilation) ?? [], compilation, known),
                IInvocationOperation { TargetMethod: { MethodKind: MethodKind.Constructor } constructor } => SizeOf(constructor, CodeOf(constructor, compilation) ?? [], compilation, known),
                _ => 0,
            };
        }

        return known[member] = (int)Math.Min(sum, MaxSize + 1);
    }

    /// <summary>
    /// Everything that a constructor of a struct runs: the values in the declarations of its fields and properties, the call of another
    /// constructor and its own statements. Null if it is not in the source.
    /// </summary>
    private static IOperation[]? CodeOf(IMethodSymbol constructor, Compilation compilation)
    {
        constructor = constructor.OriginalDefinition;
        if (constructor.IsImplicitlyDeclared)
        {
            return []; // Every field is zero: a struct with values in its declaration must declare a constructor.
        }

        if (!SubsetTypes.IsDeclaredHere(constructor))
        {
            return null;
        }

        var codes = SubsetTypes.InstanceFields(constructor.ContainingType)
            .Select(f => SubsetTypes.InitializerOf(f.AssociatedSymbol ?? f))
            .OfType<EqualsValueClauseSyntax>()
            .Select(s => compilation.GetSemanticModel(s.SyntaxTree).GetOperation(s))
            .ToList();
        var syntax = constructor.DeclaringSyntaxReferences[0].GetSyntax();
        if (syntax is not TypeDeclarationSyntax)
        {
            codes.Add(compilation.GetSemanticModel(syntax.SyntaxTree).GetOperation(syntax));
        }

        return codes.Contains(null) ? null : [.. codes.OfType<IOperation>()];
    }

    /// <param name="constructors">Those that were looked at, and whether that is still going on.</param>
    /// <param name="isInConstructor">Whether the code belongs to a constructor. That can run for other values as well, so it reads no static field at all.</param>
    private static (IOperation, string)? FindEffect(
        IOperation code, IFieldSymbol user, Compilation compilation, Dictionary<ISymbol, bool> constructors, bool isInConstructor = false)
    {
        if (code.ConstantValue.HasValue)
        {
            return null;
        }

        switch (code)
        {
            case IFieldReferenceOperation { Instance: null, Field: var used } when !PlatformMethods.IsEmptyText(used):
                if (isInConstructor)
                {
                    return (code, $"'{code.Syntax}' in a constructor or a field that '{user.Name}' uses, because .NET could still have 0 there; pass it as an argument");
                }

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

            case IConversionOperation { Operand.Type: var from, Type: var to } when SmallTypes.IsNullable(from) && !SmallTypes.IsNullable(to):
                return (code, $"'{code.Syntax}' in the value of '{user.Name}', because it can fail");

            case IBinaryOperation { IsChecked: false, OperatorMethod: null or { ContainingType.SpecialType: SpecialType.System_String } } binary when !SubsetTypes.IsString(binary.Type):
            case IUnaryOperation { IsChecked: false, OperatorMethod: null }:
            case IConversionOperation { IsChecked: false, OperatorMethod: null }:
            case IConditionalOperation or IDefaultValueOperation or IParenthesizedOperation or ILiteralOperation or ITupleOperation:
            case IFieldReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation or IArgumentOperation:
            case IObjectOrCollectionInitializerOperation or ISimpleAssignmentOperation or ISymbolInitializerOperation:
            case IPropertyReferenceOperation { Instance: not null, Property: var property } when SubsetTypes.IsDeclaredHere(property) && SubsetTypes.BackingField(property.OriginalDefinition) is not null:
            case IConstructorBodyOperation or IBlockOperation or IExpressionStatementOperation:
            case IReturnOperation { ReturnedValue: null }:
                break;

            case IObjectCreationOperation { Type.IsValueType: true, Constructor: { } constructor }:
                if (FindEffectOf(constructor) is { } effect)
                {
                    return isInConstructor ? effect : (code, effect.Item2);
                }

                break;

            case IInvocationOperation { TargetMethod: { MethodKind: MethodKind.Constructor } constructor }:
                if (FindEffectOf(constructor) is { } other)
                {
                    return other;
                }

                break;

            default:
                return (code, isInConstructor
                    ? $"'{code.Syntax}' in a constructor or a field that '{user.Name}' uses; the constructor can only calculate with its parameters and constants"
                    : $"'{code.Syntax}' in the value of '{user.Name}'; it can only calculate with constants, fields declared before it and new structs");
        }

        foreach (var child in code.ChildOperations)
        {
            if (FindEffect(child, user, compilation, constructors, isInConstructor) is { } found)
            {
                return found;
            }
        }

        return null;

        (IOperation, string)? FindEffectOf(IMethodSymbol constructor)
        {
            constructor = constructor.OriginalDefinition;
            if (constructors.TryGetValue(constructor, out bool isOpen))
            {
                return isOpen ? (code, $"'{code.Syntax}' in the value of '{user.Name}', because it creates itself again") : null;
            }

            if (CodeOf(constructor, compilation) is not { } codes)
            {
                return (code, $"'{code.Syntax}' in the value of '{user.Name}'; it can only create structs of the program");
            }

            constructors.Add(constructor, true);
            foreach (var part in codes)
            {
                if (FindEffect(part, user, compilation, constructors, isInConstructor: true) is { } found)
                {
                    return found;
                }
            }

            constructors[constructor] = false;
            return null;
        }
    }

    private static bool IsBefore(IFieldSymbol used, IFieldSymbol user) => used.Locations[0].SourceSpan.Start < user.Locations[0].SourceSpan.Start;

    /// <summary>
    /// Whether the values of a type need another type, directly or through others. .NET gives a type its values before another reads one,
    /// except in a circle. Constructors do not matter: those that are allowed read no static fields.
    /// </summary>
    private static bool DependsOn(INamedTypeSymbol type, INamedTypeSymbol other, Compilation compilation)
    {
        var visited = new HashSet<INamedTypeSymbol>([type], SymbolEqualityComparer.Default);
        var pending = new Stack<INamedTypeSymbol>([type]);
        while (pending.TryPop(out var current))
        {
            foreach (var used in current.GetMembers().OfType<IFieldSymbol>().Where(f => f is { IsStatic: true, IsConst: false, IsImplicitlyDeclared: false } && Reject(f) is null)
                .SelectMany(f => MethodBody.OperationsIn(ValueOf(f, compilation)))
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
