using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Second allowlist: every class, method signature and bound operation, including compiler-synthesized ones, must have a
/// supported shape and only scalar or owner types. References must borrow a scalar variable, field or element directly.
/// Syntax alone cannot see implicit conversions, the meaning of type names, user-defined operators or overflow contexts.
/// </summary>
internal sealed class SubsetOperationValidator(Compilation compilation, DiagnosticSink sink)
{
    /// <summary>
    /// The official compiler accepts larger programs, but the runtime refuses to load a class with 65,535 fields or to
    /// run a method with 8,193 parameters. These limits are undocumented, so stay far below them.
    /// </summary>
    public const int MaxFields = 1_024;

    /// <inheritdoc cref="MaxFields"/>
    public const int MaxParameters = 1_024;

    /// <summary>Checks a class that is used as an owner type, see ADR-0005.</summary>
    public void Validate(ClassDeclarationSyntax syntax, INamedTypeSymbol type)
    {
        if (!IsOwnerClass(type))
        {
            Unsupported($"this form of class '{type.Name}'", syntax.Identifier.GetLocation());
        }

        CheckLimit($"class '{type.Name}'", type.GetMembers().OfType<IFieldSymbol>().Count(), MaxFields, "fields", syntax.Identifier);
        foreach (var member in type.GetMembers())
        {
            switch (member)
            {
                case IFieldSymbol field when !IsSupported(field):
                    Unsupported($"field '{field.Name}' of type '{field.Type.ToDisplayString()}' in this form", field.Locations[0]);
                    break;
                case IFieldSymbol:
                case IMethodSymbol { MethodKind: MethodKind.Constructor, IsImplicitlyDeclared: true, Parameters.IsEmpty: true }:
                    break;
                default:
                    Unsupported($"member '{member.Name}' of class '{type.Name}'", member.Locations[0]);
                    break;
            }
        }
    }

    public void Validate(MethodDeclarationSyntax syntax, IMethodSymbol method, IOperation body)
    {
        bool supported = method is
        {
            MethodKind: MethodKind.Ordinary,
            IsStatic: true,
            IsAbstract: false,
            IsAsync: false,
            IsExtern: false,
            IsGenericMethod: false,
            IsPartialDefinition: false,
            IsVararg: false,
            RefKind: RefKind.None,
            PartialDefinitionPart: null,
        };
        if (!supported)
        {
            Unsupported($"this form of method '{method.Name}'", syntax.Identifier.GetLocation());
        }

        if (!IsValue(method.ReturnType) && !method.ReturnsVoid)
        {
            Unsupported($"return type '{method.ReturnType.ToDisplayString()}'", syntax.ReturnType.GetLocation());
        }

        CheckLimit($"method '{method.Name}'", method.Parameters.Length, MaxParameters, "parameters", syntax.Identifier);
        foreach (var parameter in method.Parameters)
        {
            if (RejectParameter(parameter) is { } reason)
            {
                Unsupported(reason, parameter.Locations[0]);
            }
        }

        Validate(body);
    }

    private void CheckLimit(string what, int count, int limit, string items, SyntaxToken identifier)
    {
        if (count > limit)
        {
            sink.Error(DiagnosticCodes.ProgramTooComplex, $"{what} has {count} {items}; the limit is {limit}", identifier.GetLocation());
        }
    }

    private void Unsupported(string what, Location location) => sink.Unsupported(what, location);

    private void Validate(IOperation operation)
    {
        if (Reject(operation) is { } reason)
        {
            Unsupported(reason, operation.Syntax.GetLocation());
            return;
        }

        foreach (var child in operation.ChildOperations)
        {
            Validate(child);
        }
    }

    private static bool IsScalar(ITypeSymbol? type) =>
        type?.SpecialType is SpecialType.System_Int32 or SpecialType.System_Boolean;

    /// <summary>Only types declared in the program have declaring syntax.</summary>
    private static bool IsOwnerClass(ITypeSymbol? type) =>
        type is INamedTypeSymbol
        {
            TypeKind: TypeKind.Class,
            IsSealed: true,
            IsStatic: false,
            IsAbstract: false,
            IsRecord: false,
            IsGenericType: false,
            IsFileLocal: false,
            ContainingType: null,
            BaseType.SpecialType: SpecialType.System_Object,
            AllInterfaces.IsEmpty: true,
            DeclaringSyntaxReferences.Length: 1,
        };

    private static bool IsArray(ITypeSymbol? type) =>
        type is IArrayTypeSymbol { IsSZArray: true, ElementType.SpecialType: SpecialType.System_Int32 };

    private static bool IsOwner(ITypeSymbol? type) => IsOwnerClass(type) || IsArray(type);

    public static bool IsArrayLength(ISymbol? member) =>
        member is IPropertySymbol { Name: "Length", IsIndexer: false, ContainingType.SpecialType: SpecialType.System_Array };

    private static bool IsVariable(IOperation operation) => operation is ILocalReferenceOperation or IParameterReferenceOperation;

    /// <summary>A type of locals, parameters, return values and expressions.</summary>
    private static bool IsValue(ITypeSymbol? type) => IsScalar(type) || IsOwner(type);

    private static bool IsSupported(IFieldSymbol field) =>
        field is
        {
            IsStatic: false,
            IsConst: false,
            IsReadOnly: false,
            IsVolatile: false,
            IsRequired: false,
            IsFixedSizeBuffer: false,
            IsImplicitlyDeclared: false,
            RefKind: RefKind.None,
        } && IsScalar(field.Type) && IsOwnerClass(field.ContainingType);

    private static bool IsInt(IOperation operation) => operation.Type?.SpecialType == SpecialType.System_Int32;

    private static bool IsBool(IOperation operation) => operation.Type?.SpecialType == SpecialType.System_Boolean;

    /// <summary>Returns why the operation itself is unsupported, or null. Children are validated separately.</summary>
    private string? Reject(IOperation operation)
    {
        if (operation.Type is { } type && !IsValue(type) && type.SpecialType != SpecialType.System_Void)
        {
            return $"type '{type.ToDisplayString()}'";
        }

        switch (operation)
        {
            case IMethodBodyOperation { ExpressionBody: null, BlockBody: not null }:
            case IBlockOperation:
            case IExpressionStatementOperation { Operation: IInvocationOperation or ISimpleAssignmentOperation or IObjectCreationOperation }:
            case IVariableDeclarationGroupOperation:
            case IVariableDeclarationOperation { IgnoredDimensions.IsEmpty: true, Initializer: null }:
            case IVariableInitializerOperation:
            case IReturnOperation { Kind: OperationKind.Return }:
                return null;

            case IVariableDeclaratorOperation { IgnoredArguments.IsEmpty: true } declarator:
                return RejectLocal(declarator.Symbol)
                    ?? (declarator.Symbol.RefKind == RefKind.None ? null : RejectBorrow(declarator.Initializer?.Value));

            case ILiteralOperation { ConstantValue: { HasValue: true, Value: int or bool } }:
                return null;

            case ILocalReferenceOperation { IsDeclaration: false } local:
                return RejectLocal(local.Local);

            case IParameterReferenceOperation parameter:
                return RejectParameter(parameter.Parameter);

            case IObjectCreationOperation creation:
                return creation is { Initializer: null, Arguments.IsEmpty: true, Constructor: { IsImplicitlyDeclared: true, Parameters.IsEmpty: true } }
                    && IsOwnerClass(creation.Type)
                        ? null
                        : $"this form of creating '{creation.Type?.ToDisplayString()}'";

            case IArrayCreationOperation creation:
                return creation is not { Initializer: null, DimensionSizes: [var length] } || !IsArray(creation.Type)
                    ? $"this form of creating '{creation.Type?.ToDisplayString()}'"
                    : IsInt(length) ? null : $"array length of type '{length.Type?.ToDisplayString()}'";

            case IArrayElementReferenceOperation element:
                return element is not { Indices: [var index] } || !IsVariable(element.ArrayReference)
                    ? "element access on anything other than a local or parameter"
                    : IsInt(index) ? null : $"array index of type '{index.Type?.ToDisplayString()}'";

            case IPropertyReferenceOperation property:
                return IsArrayLength(property.Property) && property is { Arguments.IsEmpty: true, Instance: { } array } && IsVariable(array)
                    ? null
                    : $"property '{property.Property.ToDisplayString()}'";

            case IFieldReferenceOperation field:
                if (field is not { IsDeclaration: false, Instance: { } instance } || !IsSupported(field.Field))
                {
                    return $"field '{field.Field.ToDisplayString()}'";
                }

                return IsVariable(instance)
                    ? null
                    : "field access on anything other than a local or parameter";

            case ISimpleAssignmentOperation assignment:
                return RejectAssignment(assignment);

            case IConditionalOperation conditional:
                return conditional is { Type: null, IsRef: false } ? null : "conditional expressions";

            case IWhileLoopOperation loop:
                return loop is { ConditionIsTop: true, ConditionIsUntil: false, IgnoredCondition: null, Condition: not null }
                    ? null
                    : "this loop form";

            case IBinaryOperation binary:
                return RejectBinary(binary);

            case IUnaryOperation unary:
                return RejectUnary(unary);

            case IInvocationOperation invocation:
                return RejectInvocation(invocation);

            case IArgumentOperation argument:
                return argument is { ArgumentKind: ArgumentKind.Explicit, Parameter: { } parameterSymbol }
                    && argument.InConversion.IsIdentity
                    && argument.OutConversion.IsIdentity
                        ? RejectParameter(parameterSymbol) ?? RejectPassing(parameterSymbol, argument)
                        : "implicit, converted or expanded arguments";

            case IConversionOperation conversion:
                return $"conversion from '{conversion.Operand.Type?.ToDisplayString() ?? "null"}' to '{conversion.Type?.ToDisplayString()}'";

            default:
                return $"operation '{operation.Kind}'";
        }
    }

    /// <summary>
    /// The value of an owner assignment would be a second reference to the object. Without it, an owner is only assigned
    /// by a whole statement, so no expression can replace the object of a variable that it has already evaluated.
    /// </summary>
    private static string? RejectAssignment(ISimpleAssignmentOperation assignment)
    {
        bool isVariable = IsVariable(assignment.Target);
        if (assignment.IsRef || !(isVariable || assignment.Target is IFieldReferenceOperation or IArrayElementReferenceOperation))
        {
            return "assignment to anything other than a local, parameter, field or element";
        }

        if (IsOwner(assignment.Type))
        {
            return !isVariable
                ? "assignment of an owner to a field"
                : assignment.Parent is IExpressionStatementOperation ? null : "use of an owner assignment as a value";
        }

        return null;
    }

    private static string? RejectUnary(IUnaryOperation unary)
    {
        bool plain = unary is { IsChecked: false, IsLifted: false, OperatorMethod: null };
        bool supported = plain && unary.OperatorKind switch
        {
            UnaryOperatorKind.Minus => IsInt(unary) && IsInt(unary.Operand),
            UnaryOperatorKind.Not => IsBool(unary) && IsBool(unary.Operand),
            _ => false,
        };
        return supported ? null : $"unary operator '{unary.OperatorKind}' in this form";
    }

    private static string? RejectBinary(IBinaryOperation binary)
    {
        bool plain = binary is { IsChecked: false, IsLifted: false, IsCompareText: false, OperatorMethod: null };
        bool ints = IsInt(binary.LeftOperand) && IsInt(binary.RightOperand);
        bool bools = IsBool(binary.LeftOperand) && IsBool(binary.RightOperand);
        bool supported = plain && binary.OperatorKind switch
        {
            BinaryOperatorKind.Add or BinaryOperatorKind.Subtract or BinaryOperatorKind.Multiply => ints && IsInt(binary),
            BinaryOperatorKind.LessThan or BinaryOperatorKind.LessThanOrEqual
                or BinaryOperatorKind.GreaterThan or BinaryOperatorKind.GreaterThanOrEqual => ints && IsBool(binary),
            BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals => (ints || bools) && IsBool(binary),
            BinaryOperatorKind.ConditionalAnd or BinaryOperatorKind.ConditionalOr => bools && IsBool(binary),
            _ => false,
        };
        return supported ? null : $"binary operator '{binary.OperatorKind}' in this form";
    }

    private string? RejectInvocation(IInvocationOperation invocation)
    {
        var method = invocation.TargetMethod;
        bool supported = invocation is { Instance: null, IsVirtual: false, ConstrainedToType: null }
            && method is { IsStatic: true, MethodKind: MethodKind.Ordinary, IsGenericMethod: false, RefKind: RefKind.None }
            && SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, compilation.Assembly)
            && invocation.Arguments.Length == method.Parameters.Length
            && invocation.Arguments.Select((a, i) => a.Parameter?.Ordinal == i).All(inOrder => inOrder);
        return supported ? null : $"this form of call to '{method.ToDisplayString()}'";
    }

    /// <summary>
    /// The official compiler also accepts an <c>in</c> argument without the keyword, and then may pass a hidden copy.
    /// </summary>
    private static string? RejectPassing(IParameterSymbol parameter, IArgumentOperation argument)
    {
        // If the value is in parentheses, the operation refers to the expression inside them.
        var syntax = argument.Syntax.FirstAncestorOrSelf<ArgumentSyntax>()
            ?? throw new InvalidOperationException($"No syntax for an argument of '{parameter.ContainingSymbol.ToDisplayString()}'.");
        return (parameter.RefKind, syntax.RefKindKeyword.Kind()) switch
        {
            (RefKind.None, SyntaxKind.None) => null,
            (RefKind.Ref, SyntaxKind.RefKeyword) or (RefKind.In, SyntaxKind.InKeyword) => RejectBorrow(argument.Value),
            (RefKind.In, SyntaxKind.None) => "an argument for an 'in' parameter without 'in'",
            var (_, keyword) => $"a '{SyntaxFacts.GetText(keyword)}' argument for an '{SyntaxFacts.GetText(RefKeyword(parameter.RefKind))}' parameter",
        };
    }

    private static SyntaxKind RefKeyword(RefKind kind) => kind == RefKind.In ? SyntaxKind.InKeyword : SyntaxKind.RefKeyword;

    /// <summary>The place itself is validated like every other operation.</summary>
    private static string? RejectBorrow(IOperation? place) => place switch
    {
        ILocalReferenceOperation { Local.RefKind: not RefKind.None }
            or IParameterReferenceOperation { Parameter.RefKind: not RefKind.None } => "borrowing through another reference",
        ILocalReferenceOperation or IParameterReferenceOperation or IFieldReferenceOperation or IArrayElementReferenceOperation => null,
        _ => "borrowing anything other than a local, parameter, field or element",
    };

    private static string? RejectLocal(ILocalSymbol local) =>
        local is { IsConst: false, IsFixed: false, IsUsing: false, IsForEach: false }
            && IsVariable(local.Type, local.RefKind, local.ScopedKind)
                ? null
                : $"local '{local.Name}' of type '{local.Type.ToDisplayString()}' in this form";

    private static bool IsVariable(ITypeSymbol type, RefKind kind, ScopedKind scope) => kind switch
    {
        RefKind.None => scope == ScopedKind.None && IsValue(type),
        RefKind.Ref or RefKind.In => scope is ScopedKind.None or ScopedKind.ScopedRef && IsScalar(type),
        _ => false,
    };

    private static string? RejectParameter(IParameterSymbol parameter) =>
        parameter is { IsParams: false, IsOptional: false }
            && IsVariable(parameter.Type, parameter.RefKind, parameter.ScopedKind)
                ? null
                : $"parameter '{parameter.Name}' of type '{parameter.Type.ToDisplayString()}' in this form";
}
