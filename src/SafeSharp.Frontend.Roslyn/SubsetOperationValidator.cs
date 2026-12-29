using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Second allowlist: every type, signature and bound operation, including compiler-synthesized ones, must have a
/// supported shape and only types of <see cref="SubsetTypes"/>. Syntax alone cannot see implicit conversions, the meaning
/// of type names, user-defined operators or overflow contexts. What depends on the place an operation refers to is
/// checked while lowering.
/// </summary>
internal sealed partial class SubsetOperationValidator(Compilation compilation, DiagnosticSink sink)
{
    /// <summary>
    /// The official compiler accepts larger programs, but the runtime refuses to load a class with 65,535 fields or to
    /// run a method with 8,193 parameters. These limits are undocumented, so stay far below them.
    /// </summary>
    public const int MaxFields = 1_024;

    /// <inheritdoc cref="MaxFields"/>
    public const int MaxParameters = 1_024;

    /// <summary>
    /// The effects of the methods of such a type are inferred for each set of type parameters that stand for objects, see
    /// <see cref="ProgramEffects"/>.
    /// </summary>
    public const int MaxObjectParameters = 6;

    /// <summary>
    /// The types and methods with a type parameter that is not supported. That is an error, and the code that uses the type parameter
    /// would only repeat it, so nothing else in them is checked.
    /// </summary>
    private readonly HashSet<ISymbol> _withoutChecks = new(SymbolEqualityComparer.Default);

    /// <summary>Checks a class, struct or enum, except for the bodies of its members.</summary>
    public void Validate(BaseTypeDeclarationSyntax syntax, INamedTypeSymbol type)
    {
        if (!CheckTypeParameters(type.TypeParameters))
        {
            _withoutChecks.Add(type);
            return;
        }

        if (type.IsUnion)
        {
            ValidateCases((UnionDeclarationSyntax)syntax, type);
        }

        bool supported = type.TypeKind == TypeKind.Enum || SubsetTypes.IsInterface(type) || SubsetTypes.IsStruct(type) || SubsetTypes.IsUnion(type) || SubsetTypes.IsClassOfProgram(type)
            || (type is { IsStatic: true, TypeKind: TypeKind.Class, IsFileLocal: false } && SubsetTypes.IsDeclaredHere(type));
        if (!supported)
        {
            Unsupported($"this form of type '{type.Name}'", syntax.Identifier.GetLocation());
            return;
        }

        CheckLimit($"type '{type.Name}'", SubsetTypes.InstanceFields(type).Count(), MaxFields, "fields", syntax.Identifier);
        if (type.TypeKind == TypeKind.Enum)
        {
            return;
        }

        if (!type.AllInterfaces.IsEmpty)
        {
            CheckLimit(
                $"type '{type.Name}', which implements an interface,",
                type.TypeParameters.Count(SubsetTypes.IsOwnerParameter),
                MaxObjectParameters,
                "type parameters without 'unmanaged'",
                syntax.Identifier);
        }

        // What C# generates for a union is only used by the operations on it.
        foreach (var member in type.GetMembers().Where(m => !((type.IsUnion || type.IsRecord) && m.IsImplicitlyDeclared) && !Sequences.IsUnused(m)))
        {
            var inStruct = type.TypeKind != TypeKind.Struct ? null : member switch
            {
                IFieldSymbol { IsConst: false, IsStatic: false, IsImplicitlyDeclared: false } stored => stored.Type,
                IPropertySymbol { IsStatic: false } property when SubsetTypes.BackingField(property) is not null => property.Type,
                _ => null,
            };
            if ((SubsetTypes.IsCounted(inStruct) || (SubsetTypes.IsOwner(inStruct) && inStruct is not ITypeParameterSymbol && !IsForbiddenInStruct(inStruct))) && !SubsetTypes.CanBeNull(inStruct))
            {
                sink.Error(
                    DiagnosticCodes.MayBeNull,
                    $"a struct can be created without a constructor, and then '{member.Name}' is null; declare it as '{inStruct!.ToDisplayString()}?'",
                    member.Locations[0]);
                continue;
            }

            string? reason = member switch
            {
                IMethodSymbol { MethodKind: not MethodKind.UserDefinedOperator } when type.TypeKind == TypeKind.Interface => null, // An accessor counts as its property.
                _ when type.TypeKind == TypeKind.Interface => $"member '{member.Name}' of an interface; it can only have methods",
                IFieldSymbol { AssociatedSymbol: IPropertySymbol } => null, // Checked as a property.
                IFieldSymbol field => RejectField(field),
                IPropertySymbol property => RejectProperty(property),
                IMethodSymbol { IsImplicitlyDeclared: true, MethodKind: MethodKind.Constructor, Parameters.IsEmpty: true } => null,
                IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator } method when !SubsetTypes.IsOperator(method) =>
                    "operators with this name or with operands by reference",
                IMethodSymbol { ContainingType.IsRecord: true, Name: "Equals" or "PrintMembers" } => $"'{member.Name}' in a record struct, which replaces the generated one; give it another name",
                IMethodSymbol { MethodKind: MethodKind.Ordinary or MethodKind.Constructor or MethodKind.UserDefinedOperator or MethodKind.PropertyGet or MethodKind.PropertySet } => null,
                _ => $"member '{member.Name}' of type '{type.Name}'",
            };
            if (reason is not null)
            {
                Unsupported(reason, member.Locations[0]);
            }
        }
    }

    /// <summary>A case is a value with a default, a struct with an object, or an object, and not a union itself, see ADR-0020 and ADR-0030.</summary>
    private void ValidateCases(UnionDeclarationSyntax syntax, INamedTypeSymbol type)
    {
        var cases = type.UnionCaseTypes;
        for (int i = 0; i < cases.Length; i++)
        {
            var parameter = syntax.ParameterList!.Parameters[i];
            bool isSupported = SubsetTypes.HasDefault(cases[i])
                || (SubsetTypes.IsMovedStruct(cases[i]) && !SubsetTypes.IsUnion(cases[i]) && (!SubsetTypes.IsCaseWithObject(cases[i]) || StandardLibrary.IsDeclaredIn(type)))
                || (SubsetTypes.IsObjectCase(cases[i]) && parameter.Type is not NullableTypeSyntax);
            if (!isSupported && !SubsetTypes.HasUnsupportedParameter(cases[i]))
            {
                Unsupported(
                    $"case type '{parameter.Type}' of a union; it must be a number, bool, char, enum, struct or a sealed class of the program without '?'{WayOut(cases[i])}",
                    parameter.GetLocation());
            }
        }

        CheckLimit($"union '{type.Name}'", cases.Length + 1, MaxFields, "case types", syntax.Identifier);

        // Each of them works only for the types that it is for.
        static string WayOut(ITypeSymbol type) =>
            SubsetTypes.IsLibraryStructWithText(type) || SubsetTypes.IsCaseWithObject(type) ? "; this struct has no value to start with"
            : SubsetTypes.IsCounted(type) || SubsetTypes.IsArray(type) || SubsetTypes.LacksQuestionMark(type) || IsCollection(type) ? "; put it into a struct, in a field with '?'"
            : SubsetTypes.IsObjectCase(type) ? "; null would make an empty union, so add a case of its own for 'nothing'"
            : "";

        static bool IsCollection(ITypeSymbol type) => SubsetTypes.IsOwnerClass(type) && !SubsetTypes.IsClassOfProgram(type) && !IsForbiddenInStruct(type);
    }

    public void Validate(DelegateDeclarationSyntax syntax, INamedTypeSymbol type)
    {
        if (CheckTypeParameters(type.TypeParameters) && !Delegates.IsSupported(type))
        {
            Unsupported(type.DelegateInvokeMethod!.Parameters.Where(p => !Delegates.IsDelegate(p.Type)).Select(RejectParameter).FirstOrDefault(r => r is not null)
                ?? $"this form of delegate '{type.Name}'; its parameters and its result must be possible for a method, and none can be a delegate{Delegates.ReasonOf(type)}", syntax.Identifier.GetLocation());
        }
    }

    /// <summary>Checks a method, constructor or accessor, except for its body.</summary>
    /// <returns>Whether to check its body as well. If not, an error is reported.</returns>
    public bool Validate(IMethodSymbol method)
    {
        if (_withoutChecks.Contains(method.ContainingType))
        {
            return false;
        }

        var location = method.Locations[0];
        bool isDeclaration = method.ContainingType.TypeKind == TypeKind.Interface;
        if (isDeclaration && method.MethodKind != MethodKind.Ordinary)
        {
            return true; // Reported for the property.
        }

        if (isDeclaration && method is not { IsAbstract: true, IsStatic: false, IsGenericMethod: false, RefKind: RefKind.None })
        {
            Unsupported($"method '{method.Name}' of an interface in this form; it cannot be static or generic, have a body or return a reference", location);
        }
        else if (method is not
            {
                IsVirtual: false,
                IsAsync: false,
                IsExtern: false,
                IsPartialDefinition: false,
                IsVararg: false,
                RefKind: RefKind.None or RefKind.Ref or RefKind.RefReadOnly,
                PartialDefinitionPart: null,
            }
            || (method.IsAbstract && !isDeclaration)
            || (method.IsOverride && !StandardLibrary.IsTextOf(method) && !Comparisons.CanReplace(method))
            || (method.MethodKind == MethodKind.Constructor && method.IsStatic)
            || (method.RefKind != RefKind.None && method.MethodKind is not (MethodKind.Ordinary or MethodKind.PropertyGet)))
        {
            Unsupported($"this form of method '{method.Name}'", location);
        }

        if (!CheckTypeParameters(method.TypeParameters))
        {
            return false;
        }

        if (Sequences.IsInterface(method.ReturnType))
        {
            if (Sequences.RejectResult(method) is { } result)
            {
                Unsupported(result, location);
            }
        }
        else if (!SubsetTypes.IsValue(method.ReturnType) && !method.ReturnsVoid && !(method.RefKind == RefKind.None && SpanTypes.IsSpan(method.ReturnType)))
        {
            Unsupported($"return type '{method.ReturnType.ToDisplayString()}'{(Delegates.IsDelegate(method.ReturnType) ? Delegates.Places : "")}", location);
        }

        CheckLimit($"method '{method.Name}'", method.Parameters.Length, MaxParameters, "parameters", location);
        foreach (var parameter in method.Parameters)
        {
            if ((Delegates.IsShaped(parameter.Type) ? RejectDelegate(parameter) : RejectParameter(parameter)) is { } reason)
            {
                Unsupported(reason, parameter.Locations[0]);
            }
        }

        return true;
    }

    /// <summary>Checks an operation and everything in it.</summary>
    public void Validate(IOperation operation)
    {
        if (operation.ConstantValue is { HasValue: true, Value: var constant } && operation is not IDeclarationExpressionOperation)
        {
            // Constants have no effects, so it does not matter how they are written.
            if (constant is null ? !SmallTypes.IsNullable(operation.Type) && !SubsetTypes.IsOwner(operation.Type) && !SubsetTypes.IsCounted(operation.Type) : !SubsetTypes.IsCopy(operation.Type))
            {
                string what = constant is null ? "null" : "a constant";
                Unsupported(operation.Type is { } type ? $"{what} of type '{type.ToDisplayString()}'" : what, operation.Syntax.GetLocation());
            }

            return;
        }

        if (FindUnverified(operation) is { } member)
        {
            sink.UnverifiedCall(member, operation.Syntax.GetLocation());
            return;
        }

        if (Reject(operation) is { } reason)
        {
            Unsupported(reason, operation.Syntax.GetLocation());
            return;
        }

        foreach (var child in Children(operation))
        {
            Validate(child);
        }
    }

    /// <summary>A member that the library does not have, of a class that it has.</summary>
    private static ISymbol? FindUnverified(IOperation operation) => operation switch
    {
        IObjectCreationOperation { Constructor: { } constructor } when IsInLibrary(constructor.ContainingType) =>
            StandardLibrary.FindMethod(constructor) is null ? constructor : null,
        IObjectCreationOperation { Constructor: { } constructor } when SubsetTypes.IsString(constructor.ContainingType) =>
            PlatformMethods.IsVerified(constructor) ? null : constructor,
        IPropertyReferenceOperation { Property: var property } when !PlatformMethods.IsLineEnd(property) && PlatformMethods.FindValue(property) is null && IsInLibrary(property.ContainingType) =>
            StandardLibrary.FindProperty(property) is null ? property : null,
        _ => null,
    };

    private static bool IsInLibrary(INamedTypeSymbol type) => (StandardLibrary.FindClass(type) ?? StandardLibrary.FindStruct(type)) is not null;

    private void CheckLimit(string what, int count, int limit, string items, SyntaxToken identifier) =>
        CheckLimit(what, count, limit, items, identifier.GetLocation());

    private void CheckLimit(string what, int count, int limit, string items, Location location)
    {
        if (count > limit)
        {
            sink.Error(DiagnosticCodes.ProgramTooComplex, $"{what} has {count} {items}; the limit is {limit}", location);
        }
    }

    private bool CheckTypeParameters(IEnumerable<ITypeParameterSymbol> parameters)
    {
        ITypeParameterSymbol[] unsupported = [.. parameters.Where(p => !SubsetTypes.IsSupportedParameter(p))];
        foreach (var parameter in unsupported)
        {
            Unsupported(
                parameter.DeclaringType?.TypeKind == TypeKind.Struct
                    ? $"type parameter '{parameter.Name}' of a struct without the constraint 'unmanaged', or with one other than interfaces of the program, 'IComparable<{parameter.Name}>' and 'IEquatable<{parameter.Name}>'"
                    : $"type parameter '{parameter.Name}' with a constraint other than 'unmanaged', interfaces of the program, 'IComparable<{parameter.Name}>' and 'IEquatable<{parameter.Name}>'",
                parameter.Locations[0]);
        }

        // An interface with its type arguments, which can be type parameters that are declared later.
        bool isValid = unsupported.Length == 0;
        foreach (var parameter in parameters.Except(unsupported))
        {
            foreach (var constraint in parameter.ConstraintTypes.Where(c => !SubsetTypes.IsInterface(c) && !Comparisons.IsInterfaceOf(c, parameter)))
            {
                Unsupported($"constraint '{constraint.ToDisplayString()}'", parameter.Locations[0]);
                isValid = false;
            }
        }

        return isValid;
    }

    private void Unsupported(string what, Location location) => sink.Unsupported(what, location);

    private static string PartOf(ISymbol member) => $"'{member.Name}' as a part of an object, because {ResourceReason}";

    private const string ResourceReason = "a resource can only be in a variable of the method that closes it";

    private static string? RejectField(IFieldSymbol field)
    {
        if (SubsetTypes.IsResource(field.Type))
        {
            return PartOf(field);
        }

        if ((RejectCase(field, field.Type) ?? RejectPartOfStruct(field, field.Type)) is { } reason)
        {
            return reason;
        }

        bool supported = field is
        {
            IsVolatile: false,
            IsRequired: false,
            IsFixedSizeBuffer: false,
            IsImplicitlyDeclared: false,
            RefKind: RefKind.None,
        } && (field.IsConst ? SubsetTypes.IsCopy(field.Type) : !field.IsStatic && IsFieldType(field.ContainingType, field.Type));
        return supported ? RejectUnion(field, field.Type) : $"field '{field.Name}' of type '{field.Type.ToDisplayString()}'{(Delegates.IsDelegate(field.Type) ? Delegates.Places : " in this form")}";
    }

    private static string? RejectProperty(IPropertySymbol property)
    {
        if (SpanOperations.IsSupportedProperty(property))
        {
            return null;
        }

        if (SubsetTypes.IsResource(property.Type) && SubsetTypes.BackingField(property) is not null)
        {
            return PartOf(property);
        }

        if (SubsetTypes.BackingField(property) is not null && (RejectCase(property, property.Type) ?? RejectPartOfStruct(property, property.Type)) is { } reason)
        {
            return reason;
        }

        if (SubsetTypes.BackingField(property) is null && property is { RefKind: RefKind.None, GetMethod: not null, SetMethod: not null } && SubsetTypes.IsMovedStruct(property.Type))
        {
            return $"property '{property.Name}' of type '{property.Type.ToDisplayString()}' with a body and a set accessor, because reading it would copy an object; use two methods, or a property without a body";
        }

        if (property is { IsAbstract: false, GetMethod: null } && SubsetTypes.IsMovedStruct(property.Type))
        {
            return $"property '{property.Name}' of type '{property.Type.ToDisplayString()}' without a get accessor; use a method";
        }

        if (Sequences.IsInterface(property.Type) && property is { SetMethod: null, GetMethod: { } getter, IsIndexer: false, IsStatic: false })
        {
            return Sequences.RejectResult(getter);
        }

        bool isSupported = property is
        {
            IsStatic: false,
            IsAbstract: false,
            IsVirtual: false,
            IsOverride: false,
            IsExtern: false,
            IsRequired: false,
            IsPartialDefinition: false,
            RefKind: RefKind.None or RefKind.Ref or RefKind.RefReadOnly,
            ExplicitInterfaceImplementations.IsEmpty: true,
        };

        // A property that returns a reference lends a place, so it can also lend an owner. One without a set accessor
        // that returns an object or array lends it or gives it away, see ADR-0025.
        bool hasSupportedType = SubsetTypes.BackingField(property) is null
            ? property.RefKind == RefKind.None && property.SetMethod is not null ? SubsetTypes.IsCopy(property.Type) || SubsetTypes.IsLibraryParameter(property.Type) : SubsetTypes.IsValue(property.Type)
            : IsFieldType(property.ContainingType, property.Type) && HasNoBodies(property);
        return isSupported && hasSupportedType ? (SubsetTypes.BackingField(property) is null ? null : RejectUnion(property, property.Type)) : $"property '{property.Name}' of type '{property.Type.ToDisplayString()}'{(Delegates.IsDelegate(property.Type) ? Delegates.Places : " in this form")}";
    }

    /// <summary>What a class can contain but no struct, see ADR-0030.</summary>
    private static bool IsForbiddenInStruct(ITypeSymbol? type) => SubsetTypes.IsResource(type) || SubsetTypes.IsUnion(type) || SubsetTypes.IsLibraryStructWithText(type)
        || (StandardLibrary.FindClass(type) is { } found && StandardLibrary.IsLock(found));

    /// <summary>No analysis checks that such a field has a value, as for a struct of the library with a string.</summary>
    private static string? RejectCase(ISymbol member, ITypeSymbol type) =>
        SubsetTypes.IsCaseWithObject(type) || SmallTypes.KindOf(type) == TupleKind.Union ? $"'{member.Name}' of type '{type.ToDisplayString()}' as a field{SubsetTypes.ReasonOf(type)}" : null;

    private static string? RejectPartOfStruct(ISymbol member, ITypeSymbol type) =>
        member.ContainingType.TypeKind == TypeKind.Struct && !member.IsStatic && IsForbiddenInStruct(type)
            ? $"'{member.Name}' of type '{type.ToDisplayString()}' in a struct{(SmallTypes.IsTuple(type) ? SubsetTypes.ReasonOf(type) : $"; use a class for '{member.ContainingType.Name}'")}"
            : null;

    /// <summary>
    /// A union has no value to start with. An initializer comes before all code that could read the field. Only a union with an object needs
    /// none, because the analysis of what is moved finds a constructor that reads or leaves the field without a value.
    /// </summary>
    private static string? RejectUnion(ISymbol member, ITypeSymbol type) => SmallTypes.KindOf(type) == TupleKind.Text && !member.IsStatic && SubsetTypes.InitializerOf(member) is null
            && member.ContainingType.InstanceConstructors.Any(c => c.IsImplicitlyDeclared)
        ? $"'{member.Name}' without an initializer, because a {SmallTypes.WithoutValue(type).What} in the tuple would start as null; give it a value in its declaration, or declare the {SmallTypes.WithoutValue(type).What} as '{SmallTypes.WithoutValue(type).Type}?' in the tuple"
        : SubsetTypes.IsUnion(type) && !SubsetTypes.IsMovedStruct(type) && SubsetTypes.InitializerOf(member) is null
        ? $"'{member.Name}' without an initializer; it would start as an empty union, so give it a value in its declaration"
        : null;

    private static bool HasNoBodies(IPropertySymbol property) =>
        SmallTypes.IsPositional(property) || property.DeclaringSyntaxReferences[0].GetSyntax() is PropertyDeclarationSyntax { ExpressionBody: null, AccessorList: { } accessors }
            && accessors.Accessors.All(a => a is { Body: null, ExpressionBody: null });

    /// <summary>
    /// Strings and owners would start as null. Ownership analysis checks that the constructors of a class assign them
    /// unless they can be null, but a struct can always be created without calling a constructor, so they must be nullable there. A pair
    /// would start with null as its string, and no analysis checks that, see ADR-0033.
    /// </summary>
    private static bool IsFieldType(INamedTypeSymbol container, ITypeSymbol type) =>
        SubsetTypes.HasDefault(type) || SubsetTypes.IsMovedStruct(type) || (SubsetTypes.CanBeNull(type) && !SubsetTypes.IsResource(type) && type is not ITypeParameterSymbol) || SubsetTypes.IsLibraryParameter(type) || (container.TypeKind == TypeKind.Class && SubsetTypes.IsValue(type) && (!SubsetTypes.IsLibraryStructWithText(type) || SmallTypes.KindOf(type) == TupleKind.Text));

    /// <summary>The children to validate. Skips conversions that only exist in the operation tree.</summary>
    private static IEnumerable<IOperation> Children(IOperation operation) => operation switch
    {
        ITupleOperation tuple => tuple.Elements.Where(e => e.Type is not null || !NullTest.IsNull(e)),
        IForEachLoopOperation loop => [LoopSource.Of(loop).Collection, loop.Body],
        IConversionOperation conversion when Sequences.CollectionOf(conversion) is var (given, _) => [given],
        IThrowOperation @throw => ThrownException.Of(@throw)?.Arguments.Select(a => a.Value).Where(v => !NullTest.IsNull(v)) ?? [],
        IInvocationOperation invocation when PlatformMethods.IsOnStream(invocation) => invocation.Arguments,
        _ when TextOperands.Find(operation) is { } operands => operands.Where(o => !NullTest.IsNull(o)),
        IInterpolationOperation { Expression: var value } when NullTest.IsNull(value) => [],
        IArgumentOperation { Value: IInterpolatedStringHandlerCreationOperation parts } => TextOperands.PartsOf(parts).Select(p => p.Value).Where(p => !NullTest.IsNull(p)),
        IArgumentOperation argument when SpanOperations.IsMissingComparer(argument) => [],
        IArgumentOperation lent when LendingMember.KindOf(lent) != RefKind.None => [LendingMember.LentBy(lent)],
        _ when NullTest.Find(operation) is { Owner: var owner } => [owner],
        _ when SharedComparison.Find(operation) is { } comparison => [comparison.Left, comparison.Right],
        _ => operation.ChildOperations,
    };

    private static bool IsInt(IOperation operation) => operation.Type?.SpecialType == SpecialType.System_Int32;

    private static bool IsBool(IOperation operation) => operation.Type?.SpecialType == SpecialType.System_Boolean;

    /// <summary>Returns why the operation itself is unsupported, or null. Children are validated separately.</summary>
    private string? Reject(IOperation operation)
    {
        if (SpanOperations.Decide(operation, out string? reasonOfSpan))
        {
            return reasonOfSpan;
        }

        if (Comparisons.IsOrdinal(operation))
        {
            return null;
        }

        if (operation is IAnonymousFunctionOperation lambda)
        {
            return RejectLambda(lambda);
        }

        if (operation is IMethodReferenceOperation reference)
        {
            return RejectMethodName(reference);
        }

        if (operation is IBinaryOperation { LeftOperand: var left, RightOperand: var right } && (Delegates.IsDelegate(left.Type) || Delegates.IsDelegate(right.Type)))
        {
            return "comparison of delegates; one is never null, and two are only equal if they are the same method";
        }

        if (Delegates.IsDelegate(operation.Type))
        {
            return RejectDelegate(operation);
        }

        if (Sequences.IsSequence(operation.Type))
        {
            return Sequences.Reject(operation) ?? operation switch
            {
                IInvocationOperation call => RejectInvocation(call),
                IPropertyReferenceOperation read => RejectPropertyReference(read),
                _ => null,
            };
        }

        // For the declaration of a variable, C# sometimes does not say whether objects inside its type can be null.
        var variable = (operation is IDeclarationExpressionOperation { Expression: var expression } ? expression : operation) as ILocalReferenceOperation;
        if ((variable?.Local.Type ?? operation.Type) is { } type && !SubsetTypes.IsValue(type) && !SpanTypes.IsSpan(type) && type.SpecialType != SpecialType.System_Void)
        {
            return (operation is IInvocationOperation { TargetMethod: var called } ? StandardLibrary.RejectElements(called) : null) ?? $"type '{type.ToDisplayString()}'{SubsetTypes.ReasonOf(type)}";
        }

        if (RejectSmall(operation) is (true, var small))
        {
            return small;
        }

        switch (operation)
        {
            case IReturnOperation { Kind: OperationKind.Return, ReturnedValue: { Syntax.Parent: RefExpressionSyntax } returned }:
                return RejectBorrow(returned);

            case ISwitchOperation { Value.Type: var tested } when SubsetTypes.IsOwner(tested) && !SubsetTypes.IsInterfaceOfObject(tested):
                return $"'switch' on an object of type '{ProgramSymbols.NameOf(tested!)}'; use 'if' to compare it with null";

            case IThrowOperation @throw:
                return ThrownException.Reject(@throw);

            case IExpressionStatementOperation { Operation: IThrowOperation }:
            case IConversionOperation { IsImplicit: true, Operand: IThrowOperation }:
            case IBlockOperation or IEmptyOperation:
            case IExpressionStatementOperation
            {
                Operation: IInvocationOperation or ISimpleAssignmentOperation or ICompoundAssignmentOperation
                    or IIncrementOrDecrementOperation or IObjectCreationOperation,
            }:
            case IVariableDeclarationGroupOperation:
            case IUsingDeclarationOperation { IsAsynchronous: false } or IUsingOperation { IsAsynchronous: false, Resources: IVariableDeclarationGroupOperation }:
            case IVariableDeclarationOperation { IgnoredDimensions.IsEmpty: true, Initializer: null }:
            case IVariableInitializerOperation:
            case IReturnOperation { Kind: OperationKind.Return or OperationKind.YieldReturn or OperationKind.YieldBreak }:
            case IBranchOperation { BranchKind: BranchKind.Break or BranchKind.Continue }:
            case ISwitchOperation or ISwitchCaseOperation or IDefaultCaseClauseOperation:
            case IForLoopOperation:
                return null;

            case ISingleValueCaseClauseOperation clause:
                return clause.Value.ConstantValue.HasValue ? null : "this form of switch case";

            // The official compiler compares a floating-point number with a constant as a pattern.
            case ICaseClauseOperation { CaseKind: CaseKind.Pattern, Parent.Parent: ISwitchOperation { Value.Type: var tested } } when SubsetTypes.IsFloating(tested):
                return "'switch' on a floating-point number; use 'if'";

            case IPatternCaseClauseOperation { Guard: null, Pattern: var pattern, Parent.Parent: ISwitchOperation { Value.Type: var tested } }:
                return RejectTested(tested) ?? RejectVariable(pattern);

            case ISwitchExpressionOperation @switch:
                return RejectTested(@switch.Value.Type) ?? RejectSwitch(@switch);

            case ISwitchExpressionArmOperation arm:
                return arm.Guard is null ? RejectVariable(arm.Pattern) : "a condition of an arm";

            case IPatternOperation pattern:
                return RejectPattern(pattern);

            case IVariableDeclaratorOperation { Symbol: { } held } holder when Delegates.IsDelegate(held.Type):
                return !Delegates.IsSupported(held.Type) || held is not { RefKind: RefKind.None, IsUsing: false } ? $"local '{held.Name}' of type '{held.Type.ToDisplayString()}'{Delegates.ReasonOf(held.Type)}"
                    : holder.Initializer is null ? $"the delegate '{held.Name}' without a value in its declaration{Delegates.Places}"
                    : null;

            case IVariableDeclaratorOperation { Symbol: { } held } holder when Sequences.IsSequence(held.Type):
                return !Sequences.IsSupported(held.Type) || held is not { RefKind: RefKind.None, IsUsing: false } ? $"local '{held.Name}' of type '{held.Type.ToDisplayString()}' in this form"
                    : holder.Initializer is null ? $"the sequence '{held.Name}' without a value in its declaration{Sequences.Places}"
                    : null;

            case IVariableDeclaratorOperation { IgnoredArguments.IsEmpty: true } declarator:
                return RejectLocal(declarator.Symbol)
                    ?? (declarator.Symbol.RefKind == RefKind.None ? null : RejectBorrow(declarator.Initializer?.Value));

            case ILocalReferenceOperation { IsDeclaration: false } local:
                return RejectLocal(local.Local);

            case IDeclarationExpressionOperation { Expression: ILocalReferenceOperation { IsDeclaration: true } declared, Parent: IArgumentOperation { Parameter.RefKind: RefKind.Out } }:
                return RejectLocal(declared.Local);

            case ILocalReferenceOperation { IsDeclaration: true, Parent: IDeclarationExpressionOperation }:
                return null;

            case IParameterReferenceOperation parameter:
                return RejectParameter(parameter.Parameter);

            case IDiscardOperation:
                return null;

            case IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance or InstanceReferenceKind.ImplicitReceiver }:
                return null;

            case IDefaultValueOperation:
                return SubsetTypes.IsCaseWithObject(operation.Type) ? $"the default value of type '{operation.Type!.ToDisplayString()}'; give it a value"
                    : SubsetTypes.HasDefault(operation.Type) || (SubsetTypes.IsMovedStruct(operation.Type) && !SubsetTypes.IsUnion(operation.Type)) || SubsetTypes.IsOwnerParameter(operation.Type) ? null
                    : $"the default value of type '{operation.Type?.ToDisplayString()}'{(SubsetTypes.IsUnion(operation.Type) ? "; give it a value of one of its case types" : "")}";

            case IObjectCreationOperation creation when SubsetTypes.IsUnion(creation.Type):
                return creation is { Arguments: [_], Initializer: null } ? null : "an empty union; give it a value of one of its case types";

            case IObjectCreationOperation creation when SubsetTypes.IsCaseWithObject(creation.Type):
                return !creation.Arguments.IsEmpty ? null : $"this form of creating '{creation.Type!.ToDisplayString()}'; give it a value";

            case IObjectCreationOperation creation:
                return creation.Constructor is { } constructor
                    && (SubsetTypes.IsDeclaredHere(constructor.ContainingType) || StandardLibrary.FindMethod(constructor) is not null)
                    && (SubsetTypes.IsOwnerClass(creation.Type) || SubsetTypes.IsSharedObject(creation.Type) || SubsetTypes.IsStruct(creation.Type) || (SubsetTypes.IsLibraryStructWithText(creation.Type) && !creation.Arguments.IsEmpty))
                    || PlatformMethods.IsVerified(creation.Constructor!)
                        ? null
                        : $"this form of creating '{creation.Type?.ToDisplayString()}'";

            case IObjectOrCollectionInitializerOperation initializer:
                return initializer.Initializers.All(i => i is IInvocationOperation
                    or ISimpleAssignmentOperation { Target: IFieldReferenceOperation or IPropertyReferenceOperation })
                    ? null
                    : "this form of initializer";

            case IArrayCreationOperation creation:
                return creation is not { DimensionSizes: [var length] } || !SubsetTypes.IsArray(creation.Type)
                    ? $"this form of creating '{creation.Type?.ToDisplayString()}'"
                    : IsInt(length) ? null : $"array length of type '{length.Type?.ToDisplayString()}'";

            case IArrayInitializerOperation { Parent: IArrayCreationOperation }:
                return null;

            case IArrayElementReferenceOperation element:
                return element is not { Indices: [var index] } ? "this form of element access"
                    : IsInt(index) ? null : $"array index of type '{index.Type?.ToDisplayString()}'";

            case IPropertyReferenceOperation property:
                return RejectPropertyReference(property);

            case IFieldReferenceOperation field:
                return field is { IsDeclaration: false, Instance: not null } && SubsetTypes.IsDeclaredHere(field.Field) || PlatformMethods.IsEmptyText(field.Field) || PlatformMethods.FindValue(field.Field) is not null
                    ? null
                    : $"field '{field.Field.ToDisplayString()}'";

            case ISimpleAssignmentOperation assignment:
                return RejectAssignment(assignment);

            case ICompoundAssignmentOperation { Target: IPropertyReferenceOperation target } when !CanRepeatArguments(target):
            case IIncrementOrDecrementOperation { Target: IPropertyReferenceOperation changed } when !CanRepeatArguments(changed):
                return "compound assignment, increment or decrement of an indexer with an argument that is an object, an array or a reference";

            case ICompoundAssignmentOperation or IBinaryOperation when TextOperands.Find(operation) is { } operands:
                return operands.FirstOrDefault(o => !IsText(o)) is { } other
                    ? $"a value of type '{other.Type?.ToDisplayString() ?? "null"}' as an operand of '+' for strings{UseOfFields(other.Type)}"
                    : null;

            case ICompoundAssignmentOperation assignment:
                return assignment is { IsLifted: false }
                    && IsNumeric(assignment.GetInConversion())
                    && IsNumeric(assignment.GetOutConversion())
                    && (assignment.OperatorMethod is { } method
                        ? SubsetTypes.IsOperator(method) && SubsetTypes.IsCopy(assignment.Target.Type)
                        : AreOperands(assignment.OperatorKind, assignment.Target.Type, assignment.Value.Type, isCompound: true))
                        ? null
                        : $"compound assignment '{assignment.OperatorKind}' in this form{UseOfEnum(assignment.OperatorKind, assignment.Target.Type, assignment.Value.Type)}{(SubsetTypes.IsMovedStruct(assignment.Target.Type) ? $"; use 'a = a + b', which moves the {(SubsetTypes.IsUnion(assignment.Target.Type) ? "union" : "struct")}" : "")}";

            case IIncrementOrDecrementOperation increment:
                return increment is { IsLifted: false, OperatorMethod: null } && SubsetTypes.IsNumeric(increment.Target.Type)
                    ? null
                    : $"increment or decrement in this form{UseOfEnum(BinaryOperatorKind.Add, increment.Target.Type)}";

            case IConditionalOperation conditional:
                return conditional.IsRef ? "conditional references" : null;

            case ICoalesceOperation coalesce:
                return coalesce.ValueConversion.IsIdentity
                    && ((SubsetTypes.IsCounted(coalesce.Value.Type) && SubsetTypes.IsCounted(coalesce.Type)) || (SubsetTypes.IsOwner(coalesce.Type) && ThrownException.IsThrow(coalesce.WhenNull)))
                        ? null
                        : "'??' for anything but strings and shared objects, or objects with a 'throw' behind it";

            case IWhileLoopOperation loop:
                return loop is { ConditionIsUntil: false, IgnoredCondition: null, Condition: not null } ? null : "this loop form";

            case IForEachLoopOperation loop:
                return RejectForEach(loop);

            case IBinaryOperation when SharedComparison.Find(operation) is not null:
            case IBinaryOperation or IIsPatternOperation when NullTest.Find(operation) is not null:
                return null;

            case IIsPatternOperation @is:
                return RejectTested(@is.Value.Type) ?? RejectVariable(@is.Pattern);

            case IIsTypeOperation { ValueOperand.Type: var tested, IsNegated: false }:
                return SubsetTypes.IsUnion(tested) ? null
                    : SubsetTypes.IsInterfaceOfObject(tested) ? RejectClass(((IIsTypeOperation)operation).TypeOperand, tested!)
                    : "'is' with a type for anything but a union or an interface of the program";

            case IBinaryOperation binary:
                return RejectBinary(binary);

            case IUnaryOperation unary:
                return RejectUnary(unary);

            case var _ when InterfaceObjects.FindUpcast(operation) is not null:
                return null;

            case IConversionOperation conversion when KeepsValue(conversion):
                return null;

            // C# generates one constructor for each case type.
            case IConversionOperation { OperatorMethod: { Parameters: [{ Type: var content }] } } conversion when conversion.GetConversion().IsUnion:
                return SubsetTypes.IsUnion(conversion.Type) && SymbolEqualityComparer.Default.Equals(content, conversion.Operand.Type)
                    ? null
                    : $"conversion from '{conversion.Operand.Type?.ToDisplayString() ?? "null"}' to '{conversion.Type?.ToDisplayString()}'";

            // Its values already have the type.
            case IConversionOperation { Operand: ISwitchExpressionOperation or IConditionalOperation } conversion
                when (conversion.GetConversion() is var kind && (kind.IsSwitchExpression || (kind.IsConditionalExpression && SubsetTypes.IsUnion(conversion.Type))))
                    && SymbolEqualityComparer.Default.Equals(conversion.Type, conversion.Operand.Type):
                return null;

            case IConversionOperation { Operand: IConditionalOperation } conversion when conversion.GetConversion().IsConditionalExpression:
                return $"a conditional expression that gets its type '{conversion.Type?.ToDisplayString()}' from where it is used; give the type in one of its values";

            case IConversionOperation conversion:
                return conversion is { IsTryCast: false } && IsNumeric(conversion.GetConversion())
                    && IsConvertible(conversion.Operand.Type) && IsConvertible(conversion.Type)
                        ? null
                    : !conversion.IsImplicit && conversion.OperatorMethod is null && SymbolEqualityComparer.Default.Equals(conversion.Operand.Type, conversion.Type)
                        ? "a cast to the type that the value already has; remove it"
                        : $"conversion from '{conversion.Operand.Type?.ToDisplayString() ?? "null"}' to '{conversion.Type?.ToDisplayString()}'{InterfaceObjects.WayOut(conversion.Operand.Type, conversion.Type)}";

            case IInvocationOperation call when Delegates.IsCall(call):
                return Delegates.VariableOf(call.Instance!) is null ? "a call of a delegate that is in no variable" : null;

            case IInvocationOperation invocation:
                return RejectInvocation(invocation);

            case IArgumentOperation { Value: IInterpolatedStringHandlerCreationOperation parts, Parent: IInvocationOperation { TargetMethod: var appending } }
                when StandardLibrary.IsAppendOfParts(appending) || PlatformMethods.Find(appending) == PlatformMethod.Assert:
                return TextOperands.PartsOf(parts).Select(p => p.Reject()).FirstOrDefault(r => r is not null);

            case IArgumentOperation argument when LendingMember.KindOf(argument) != RefKind.None:
                return null; // The call was checked.

            case IArgumentOperation argument:
                return argument is { ArgumentKind: ArgumentKind.Explicit or ArgumentKind.DefaultValue, Parameter: { } parameterSymbol }
                    && argument.InConversion.IsIdentity
                    && argument.OutConversion.IsIdentity
                        ? (Delegates.IsShaped(parameterSymbol.Type) ? RejectDelegate(parameterSymbol) : RejectParameter(ImplementationOf(parameterSymbol))) ?? RejectPassing(parameterSymbol, argument)
                        : "implicit, converted or expanded arguments";

            case IInterpolatedStringOperation when SubsetTypes.IsString(operation.Type):
            case IInterpolatedStringTextOperation:
                return null;

            case IInterpolationOperation interpolation:
                return new TextPart(interpolation.Expression, interpolation.Alignment, interpolation.FormatString).Reject() is { } rejected
                    ? $"{rejected}{UseOfFields(interpolation.Expression.Type)}"
                    : null;

            default:
                return $"operation '{operation.Kind}'";
        }
    }

    /// <summary>A parameter whose type is a delegate.</summary>
    private static string? RejectDelegate(IParameterSymbol parameter) =>
        !(Delegates.IsSupported(parameter.Type) || Sequences.IsSupported(parameter.Type)) || parameter is not { RefKind: RefKind.None, IsParams: false, HasExplicitDefaultValue: false }
            ? $"parameter '{parameter.Name}' of type '{parameter.Type.ToDisplayString()}'{(Delegates.ReasonOf(parameter.Type) is { Length: > 0 } reason ? reason : " in this form")}"
        : parameter.ContainingSymbol is not IMethodSymbol { MethodKind: MethodKind.Ordinary or MethodKind.Constructor, ContainingType.TypeKind: not TypeKind.Interface }
            ? $"parameter '{parameter.Name}' of type '{parameter.Type.ToDisplayString()}'; only a method or constructor with code can have a {(Delegates.IsDelegate(parameter.Type) ? "delegate" : "sequence")} as a parameter"
        : null;

    /// <summary>An expression whose value is a delegate.</summary>
    private static string? RejectDelegate(IOperation value)
    {
        string type = value.Type!.ToDisplayString();
        bool isPlace = value.Parent is IVariableInitializerOperation { Parent: IVariableDeclaratorOperation }
            || value.Parent is IArgumentOperation { Parameter.Type: var expected } && Delegates.IsDelegate(expected)
            || value.Parent is IInvocationOperation call && Delegates.IsCall(call) && call.Instance == value;
        return !Delegates.IsSupported(value.Type) ? $"type '{type}'{Delegates.ReasonOf(value.Type)}"
            : value is not (IDelegateCreationOperation { Target: IAnonymousFunctionOperation or IMethodReferenceOperation } or ILocalReferenceOperation or IParameterReferenceOperation) || !isPlace
                ? $"{(value is IAssignmentOperation ? "assignment of a delegate" : $"a '{type}' here")}{Delegates.Places}"
            : null;
    }

    private static string? RejectLambda(IAnonymousFunctionOperation lambda) => lambda.Symbol switch
    {
        { IsAsync: true } => "an 'async' lambda",
        { RefKind: not RefKind.None } => "a lambda that returns a reference",
        { Parameters: var parameters } => parameters.Select(p => p.HasExplicitDefaultValue || Delegates.IsShaped(p.Type) ? $"parameter '{p.Name}' of a lambda in this form" : RejectParameter(p)).FirstOrDefault(r => r is not null),
    };

    private string? RejectMethodName(IMethodReferenceOperation reference)
    {
        var method = reference.Method;
        if (SubsetTypes.FindOtherConstraint(compilation, method) is { } different)
        {
            sink.OtherConstraint(different, reference.Syntax.GetLocation());
            return null;
        }

        string name = $"'{method.ToDisplayString()}' as a delegate";
        return method.MethodKind != MethodKind.Ordinary || method.RefKind != RefKind.None || method.ContainingType.TypeKind == TypeKind.Interface
                || reference.Instance?.Type is ITypeParameterSymbol || !(SubsetTypes.IsDeclaredHere(method) || StandardLibrary.FindMethod(method) is not null)
                ? $"{name}; write a lambda that calls it"
            : method is { IsStatic: false, ContainingType.IsValueType: true } ? $"{name}, because C# would copy the struct; write a lambda that calls it"
            : Delegates.ParametersOf(method).Any() ? $"{name}, because it has a delegate or a sequence as a parameter"
            : method.TypeArguments.FirstOrDefault(a => !SubsetTypes.IsTypeArgument(a)) is { } argument ? $"type argument '{argument.ToDisplayString()}'"
            : SubsetTypes.FindNullableArgument(method.TypeParameters, method.TypeArguments) is { } nullable ? $"type argument '{nullable.ToDisplayString()}'"
            : StandardLibrary.RejectElements(method);
    }

    private static string? RejectTested(ITypeSymbol? type) => TestedValue.IsSupported(type) ? null
        : $"a pattern for a value of type '{type?.ToDisplayString()}'; {(type is ITypeParameterSymbol ? "compare it with null with '== null' or '!= null'" : "it must be an integer, char, bool, enum, string, union or interface of the program")}";

    /// <summary>The type of the tested value is already checked.</summary>
    private static string? RejectPattern(IPatternOperation pattern) => pattern switch
    {
        IDiscardPatternOperation or INegatedPatternOperation or IBinaryPatternOperation => null,
        IConstantPatternOperation { Value.ConstantValue.HasValue: true } or IRelationalPatternOperation { Value.ConstantValue.HasValue: true } =>
            SubsetTypes.IsUnion(WholeOf(pattern).InputType) ? "a constant as a pattern for a union; use a case type"
            : SymbolEqualityComparer.Default.Equals(pattern.InputType, pattern.NarrowedType) ? null
            : "this form of pattern",
        ITypePatternOperation { MatchedType: var type } => RejectCase(pattern, type),
        IDeclarationPatternOperation { MatchedType: { } type, MatchesNull: false, DeclaredSymbol: null or ILocalSymbol } => RejectCase(pattern, type),
        _ => "this form of pattern",
    };

    private static string? RejectCase(IPatternOperation pattern, ITypeSymbol type) =>
        WholeOf(pattern).InputType is { TypeKind: TypeKind.Interface } @interface ? RejectClass(type, @interface) :
        WholeOf(pattern).InputType is INamedTypeSymbol union && SubsetTypes.IsUnion(union) && union.UnionCaseTypes.Contains(type, SymbolEqualityComparer.Default)
            ? null
            : "a type as a pattern for anything but a case of a union";

    private static string? RejectClass(ITypeSymbol type, ITypeSymbol @interface) => InterfaceObjects.CanBeBehind(type, @interface) ? null
        : $"'{type.ToDisplayString()}' as a pattern for '{@interface.ToDisplayString()}'; it must be a sealed class of the program that implements the interface{(SubsetTypes.IsOwnDisposable(type) ? " and not 'IDisposable'" : "")}";

    /// <summary>Its input is the tested value. That of a part can be narrowed, for example from a union to a case type behind <c>and</c>.</summary>
    private static IPatternOperation WholeOf(IPatternOperation pattern)
    {
        while (pattern.Parent is IPatternOperation whole)
        {
            pattern = whole;
        }

        return pattern;
    }

    /// <summary>It must be clear on which way out of the test a variable has a value.</summary>
    private static string? RejectVariable(IPatternOperation pattern) =>
        pattern.DescendantsAndSelf().OfType<IDeclarationPatternOperation>().Any(d => d.DeclaredSymbol is not null) && TestedValue.VariableOf(pattern) is null
            ? "a variable in a part of a pattern"
            : null;

    private string? RejectSwitch(ISwitchExpressionOperation @switch)
    {
        if (!SubsetTypes.IsCopy(@switch.Type))
        {
            return $"a 'switch' expression that gives a value of type '{@switch.Type?.ToDisplayString()}'; use 'if' or a 'switch' statement";
        }

        if (@switch.Arms.Any(a => a.Guard is not null || a.Pattern.DescendantsAndSelf().OfType<IPatternOperation>().Any(p => RejectPattern(p) is not null)))
        {
            return null; // Reported for the arm.
        }

        var tested = new TestedValue(@switch.Value, @switch.Arms.Select(a => a.Pattern));
        var rest = @switch.Arms.Aggregate(tested.Possible, (rest, arm) => rest.Except(tested.Match(arm.Pattern)));
        string? missing = null;
        if (@switch.Value.Type is INamedTypeSymbol { IsUnion: true } union)
        {
            string[] cases = [.. SubsetTypes.CasesOf(union).Where((_, i) => rest.Contains(i + 1)).Select(c => $"'{ProgramSymbols.NameOf(c)}'")];
            missing = cases.Length == 0 ? null : $"has no arm for {string.Join(", ", cases)}; add one, or one with '_'";
        }
        else if (!rest.IsEmpty)
        {
            missing = "does not cover every value; add an arm with '_'";
        }

        if (missing is not null)
        {
            sink.Error(DiagnosticCodes.IncompleteSwitch, $"this 'switch' expression {missing}", ((SwitchExpressionSyntax)@switch.Syntax).SwitchKeyword.GetLocation());
        }

        return null;
    }

    private static string UseOfFields(ITypeSymbol? type) => SubsetTypes.IsMovedStruct(type) && !SubsetTypes.IsUnion(type) ? "; use its fields" : "";

    /// <summary>Null is an empty text there, whatever its type is.</summary>
    private static bool IsText(IOperation operand) => PlatformMethods.CanBeText(operand.Type) || NullTest.IsNull(operand);

    /// <summary>
    /// Whether the conversion only gives <c>new(…)</c> or <c>default</c> its type, or leaves a copy as it is. A cast of an
    /// owner to its own type is not supported, because it would look like an access without a move.
    /// </summary>
    private static bool KeepsValue(IConversionOperation conversion) =>
        conversion is { IsTryCast: false, OperatorMethod: null }
        && SymbolEqualityComparer.Default.Equals(conversion.Type, conversion.Operand.Type)
        && conversion.GetConversion() is { Exists: true, IsUserDefined: false } kind
        && (kind.IsObjectCreation || kind.IsDefaultLiteral || (kind.IsIdentity && SubsetTypes.IsCopy(conversion.Type)));

    private static bool IsConvertible(ITypeSymbol? type) => SubsetTypes.IsNumeric(type) || SubsetTypes.IsEnum(type);

    private static bool IsNumeric(Conversion conversion) =>
        conversion is { Exists: true, IsUserDefined: false } && (conversion.IsIdentity || conversion.IsNumeric || conversion.IsEnumeration);

    /// <summary>
    /// The value of an owner assignment would be a second reference to the object. Without it, an owner, or a struct with one, is only
    /// assigned by a whole statement.
    /// </summary>
    private static string? RejectAssignment(ISimpleAssignmentOperation assignment)
    {
        if (assignment.IsRef)
        {
            // The loan of the variable covers everything that it can reach, but nothing else.
            return Variable(assignment.Target) is { } target && SymbolEqualityComparer.Default.Equals(target, Variable(Root(assignment.Value)))
                ? null
                : "assignment of a reference to anything other than a part of what the same variable refers to";
        }

        return assignment.Parent is IExpressionStatementOperation or IObjectOrCollectionInitializerOperation ? null
            : SubsetTypes.IsOwner(assignment.Type) ? "use of an owner assignment as a value"
            : SubsetTypes.IsMovedStruct(assignment.Type) ? $"the assignment of a '{assignment.Type!.Name}' as a value, because C# would copy the object in it; use a statement for each assignment"
            : null;
    }

    private static ISymbol? Variable(IOperation operation) => operation switch
    {
        ILocalReferenceOperation local => local.Local,
        IParameterReferenceOperation parameter => parameter.Parameter,
        _ => null,
    };

    private static IOperation Root(IOperation place)
    {
        while ((place is IFieldReferenceOperation field ? field.Instance : (place as IArrayElementReferenceOperation)?.ArrayReference) is { } container)
        {
            place = container;
        }

        return place;
    }

    private static string? RejectPropertyReference(IPropertyReferenceOperation reference)
    {
        var property = reference.Property;
        bool supported = PlatformMethods.IsLineEnd(property) || PlatformMethods.FindValue(property) is not null || reference.Instance is not null && (property switch
        {
            { Name: "Length", IsIndexer: false, ContainingType.SpecialType: SpecialType.System_Array or SpecialType.System_String } => true,
            { IsIndexer: true, ContainingType.SpecialType: SpecialType.System_String } => reference.Arguments is [{ Value: var index }] && IsInt(index),
            _ => SubsetTypes.IsDeclaredHere(property) || StandardLibrary.FindProperty(property) is not null,
        });
        return supported ? null : $"property '{property.ToDisplayString()}'";
    }

    /// <summary>Reading and then assigning a property passes the arguments twice, which moves an owner twice.</summary>
    private static bool CanRepeatArguments(IPropertyReferenceOperation reference) =>
        reference.Property.Parameters.All(p => p.RefKind == RefKind.None && SubsetTypes.IsCopy(p.Type));

    /// <summary>A loop over a sequence, or over an object of the program, see ADR-0053.</summary>
    private static string? RejectSequenceLoop(IForEachLoopOperation loop, LoopSource source, ITypeSymbol element)
    {
        var own = Sequences.FindOwn(source.Collection.Type);
        if (loop.IsAsynchronous || (own is not null && !Sequences.IsAsInCSharp(loop, own)))
        {
            return "this form of foreach; C# would call other methods than the public 'GetEnumerator()' of the type, and 'MoveNext()', 'Current' and 'Dispose()' of its enumerator";
        }

        if (own is { IsIterator: false } && (SubsetTypes.IsNullableOwner(own.Enumerator) || !SubsetTypes.IsValue(own.Enumerator)))
        {
            return $"an enumerator of type '{own.Enumerator.ToDisplayString()}'";
        }

        if (SpanTypes.HasForm(element))
        {
            return $"foreach over elements of type '{element.ToDisplayString()}'; call 'MoveNext()' in a 'while' loop, and use 'Current' there";
        }

        if (!SubsetTypes.IsValue(element) || SubsetTypes.IsMovedStruct(element) || SubsetTypes.IsResource(element))
        {
            return $"foreach over elements of type '{element.ToDisplayString()}'{SubsetTypes.ReasonOf(element)}";
        }

        if (source.Variables is not [var variable])
        {
            return "this form of foreach; it needs one variable, or one for each part of a tuple or record struct";
        }

        if (source.Parts is { } parts)
        {
            return parts.Calls().Select(c => c.Method).FirstOrDefault() is { } method ? $"a loop that calls '{method.Name}' for each element; use one variable, and deconstruct it in the loop"
                : RejectValue(parts) ?? parts.Leaves().Select(p => p.Target).OfType<ILocalReferenceOperation>().Select(l => RejectLocal(l.Local)).FirstOrDefault(r => r is not null);
        }

        if (variable is null)
        {
            return "this form of foreach";
        }

        if (variable.RefKind != RefKind.None && own?.CurrentOrNull is not { RefKind: not RefKind.None })
        {
            return $"foreach with a reference as the variable '{variable.Name}', because 'Current' does not return one";
        }

        return InstanceComparer.AreSame(StandardLibrary.FindStruct(variable.Type) ?? variable.Type, StandardLibrary.FindStruct(element) ?? element) ? null
            : $"a foreach variable of type '{variable.Type.ToDisplayString()}' for elements of type '{element.ToDisplayString()}'; C# would convert each element";
    }

    private string? RejectForEach(IForEachLoopOperation loop)
    {
        var source = LoopSource.Of(loop);
        var (collection, variables, members) = source;
        if (Sequences.ElementOf(collection.Type) is { } given)
        {
            return RejectSequenceLoop(loop, source, given);
        }

        ITypeSymbol[] elements = collection.Type switch
        {
            IArrayTypeSymbol array when SubsetTypes.IsArray(array) => [array.ElementType],
            { SpecialType: SpecialType.System_String } => [compilation.GetSpecialType(SpecialType.System_Char)],
            { } type when SubsetTypes.IsOwner(type) && members is not null => [.. members.ItemsAt.Select(m => m.ReturnType)],
            _ => [],
        };
        if (loop.IsAsynchronous || elements.Length == 0)
        {
            return $"foreach over anything other than the elements of an array or collection or the characters of a string{SubsetTypes.ReasonOf(collection.Type)}";
        }

        if (elements.Length != variables.Length || variables.Any(v => v?.RefKind is not (null or RefKind.None)))
        {
            return "this form of foreach; it needs one variable, or 'var (key, value)' for a dictionary, or a variable for each part of a tuple or record struct";
        }

        if (members?.ItemsAt.Select(m => StandardLibrary.RejectElements(m.ContainingType, m)).FirstOrDefault(r => r is not null) is { } reason)
        {
            return reason;
        }

        if (source.Parts is { } parts)
        {
            return RejectLoopParts(parts);
        }

        return variables.Zip(elements).FirstOrDefault(p => p.First is not null && !HasType(p.First, p.Second)) is ({ } variable, { } element)
            ? $"a foreach variable of type '{variable.Type.ToDisplayString()}' for elements of type '{element.ToDisplayString()}'; C# would convert each element"
            : null;

        // A struct of .NET is another symbol than its implementation.
        static bool HasType(ILocalSymbol variable, ITypeSymbol type) =>
            SymbolEqualityComparer.Default.Equals(StandardLibrary.FindStruct(variable.Type) ?? variable.Type, StandardLibrary.FindStruct(type) ?? type);
    }

    internal static string? RejectLoopParts(Deconstruction parts) =>
        parts.Calls().Select(c => c.Method).FirstOrDefault() is { } method ? $"a loop that calls '{method.Name}' for each element; use one variable, and deconstruct it in the loop"
        : RejectValue(parts) ?? parts.Leaves().Select(p => p.Target).OfType<ILocalReferenceOperation>().Select(l => RejectLocal(l.Local)).FirstOrDefault(r => r is not null);

    private static string? RejectUnary(IUnaryOperation unary)
    {
        bool isPlain = unary is { IsLifted: false };
        bool supported = isPlain && unary.OperatorKind switch
        {
            UnaryOperatorKind.True or UnaryOperatorKind.False => false,
            _ when unary.OperatorMethod is { } method => SubsetTypes.IsOperator(method),
            _ when !SymbolEqualityComparer.Default.Equals(unary.Type, unary.Operand.Type) => false,
            UnaryOperatorKind.Minus or UnaryOperatorKind.Plus => SubsetTypes.IsNumeric(unary.Type),
            UnaryOperatorKind.BitwiseNegation => SubsetTypes.IsInteger(unary.Type) || SubsetTypes.IsEnum(unary.Type),
            UnaryOperatorKind.Not => IsBool(unary),
            _ => false,
        };
        return supported ? null : $"unary operator '{unary.OperatorKind}' in this form";
    }

    private static string? RejectBinary(IBinaryOperation binary)
    {
        bool strings = SubsetTypes.IsString(binary.LeftOperand.Type) && SubsetTypes.IsString(binary.RightOperand.Type)
            && binary.OperatorKind is BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals
            && binary.OperatorMethod is null or { ContainingType.SpecialType: SpecialType.System_String };
        bool calls = SubsetTypes.IsOperator(binary.OperatorMethod)
            && binary.OperatorKind is not (BinaryOperatorKind.ConditionalAnd or BinaryOperatorKind.ConditionalOr);
        bool supported = binary is { IsLifted: false, IsCompareText: false }
            && (strings || calls || (binary.OperatorMethod is null && AreOperands(binary.OperatorKind, binary.LeftOperand.Type, binary.RightOperand.Type, isCompound: false)));
        return supported ? null : $"binary operator '{binary.OperatorKind}' in this form{UseOfEnum(binary.OperatorKind, binary.LeftOperand.Type, binary.RightOperand.Type)}";
    }

    /// <summary>What to do instead of adding to an enum or subtracting from it. Empty for anything else.</summary>
    private static string UseOfEnum(BinaryOperatorKind kind, params ReadOnlySpan<ITypeSymbol?> operands)
    {
        foreach (var type in operands)
        {
            if (kind is BinaryOperatorKind.Add or BinaryOperatorKind.Subtract && SubsetTypes.IsEnum(type))
            {
                string number = ((INamedTypeSymbol)type!).EnumUnderlyingType!.ToDisplayString();
                return $" for the enum '{type.Name}'; enums can be compared and combined with '&', '|' and '^', but not added to or subtracted from, so cast to the number and back: '({type.Name})(({number})value + 1)'";
            }
        }

        return "";
    }

    /// <param name="isCompound">The target of a compound assignment is only converted to the type of the value later.</param>
    private static bool AreOperands(BinaryOperatorKind kind, ITypeSymbol? left, ITypeSymbol? right, bool isCompound)
    {
        bool sameType = isCompound || SymbolEqualityComparer.Default.Equals(left, right);
        bool numbers = SubsetTypes.IsNumeric(left) && SubsetTypes.IsNumeric(right) && sameType;
        bool integers = SubsetTypes.IsInteger(left) && SubsetTypes.IsInteger(right);
        bool enums = SubsetTypes.IsEnum(left) && SymbolEqualityComparer.Default.Equals(left, right);
        bool bools = left?.SpecialType == SpecialType.System_Boolean && right?.SpecialType == SpecialType.System_Boolean;
        return kind switch
        {
            BinaryOperatorKind.Add or BinaryOperatorKind.Subtract or BinaryOperatorKind.Multiply
                or BinaryOperatorKind.Divide or BinaryOperatorKind.Remainder => numbers,
            BinaryOperatorKind.LeftShift or BinaryOperatorKind.RightShift or BinaryOperatorKind.UnsignedRightShift =>
                integers && right?.SpecialType == SpecialType.System_Int32,
            BinaryOperatorKind.And or BinaryOperatorKind.Or or BinaryOperatorKind.ExclusiveOr => (integers && sameType) || enums || bools,
            BinaryOperatorKind.LessThan or BinaryOperatorKind.LessThanOrEqual
                or BinaryOperatorKind.GreaterThan or BinaryOperatorKind.GreaterThanOrEqual => numbers || enums,
            BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals => numbers || enums || bools,
            BinaryOperatorKind.ConditionalAnd or BinaryOperatorKind.ConditionalOr => bools,
            _ => false,
        };
    }

    private string? RejectInvocation(IInvocationOperation invocation)
    {
        var method = invocation.TargetMethod;
        if (method is { Name: nameof(IDisposable.Dispose), Parameters.IsEmpty: true } && SubsetTypes.IsOwnDisposable(method.ContainingType))
        {
            return $"a call of '{method.ToDisplayString()}'; only 'using' disposes an object, so that nothing can use it afterwards";
        }

        if (PlatformMethods.StreamOf(method) is { } stream && !PlatformMethods.IsOnStream(invocation))
        {
            return $"'{method.Name}' on '{invocation.Instance?.Syntax}'; it must be directly on 'Console.{stream}'{(stream == "Error" ? ", or on 'Console' for the standard output" : "")}";
        }

        if (method.Parameters.Length > 0 && SymbolEqualityComparer.Default.Equals(method, compilation.GetEntryPoint(CancellationToken.None)))
        {
            return "a call of the entry point with arguments; put its code into another method";
        }

        if (FloatFormats.IsFormatting(method))
        {
            return FloatFormats.Reject(method.ContainingType, invocation.Arguments[0].Value);
        }

        bool isOfInterface = ((SubsetTypes.IsInterface(method.ContainingType) || Comparisons.IsInterface(method.ContainingType)) && invocation.Instance?.Type is ITypeParameterSymbol) || SubsetTypes.IsInterfaceOfObject(invocation.Instance?.Type);
        if (LendingMember.Find(method) is { } lending)
        {
            return lending.Reject(invocation);
        }

        if (method is { Name: "ToString", Parameters: [{ Type.SpecialType: SpecialType.System_String }] } && StandardLibrary.FindMemberOfValue(method) is not null)
        {
            return IntegerFormat.Reject(method.ContainingType, invocation.Arguments[0].Value);
        }

        bool supported = (invocation is { IsVirtual: false } || isOfInterface || Comparisons.IsHash(method) || PlatformMethods.Find(method) == PlatformMethod.ToText || PlatformMethods.StreamOf(method) is not null || StandardLibrary.FindMethod(method) is not null) && invocation.ConstrainedToType is null
            && method.MethodKind == MethodKind.Ordinary
            && (method.RefKind == RefKind.None || SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, compilation.Assembly))
            && (PlatformMethods.IsVerified(method) || StandardLibrary.FindMethod(method) is not null || isOfInterface || SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, compilation.Assembly))
            && invocation.Arguments.Length == method.Parameters.Length;
        var argument = method.TypeArguments.FirstOrDefault(a => !(StandardLibrary.FindMethod(method) is { Name: "Run", ContainingType.Name: "Threads" } ? SubsetTypes.CanBeShared(a) : SubsetTypes.IsTypeArgument(a)))
            ?? SubsetTypes.FindNullableArgument(method.TypeParameters, method.TypeArguments)
            ?? (SubsetTypes.IsDeclaredHere(method) ? SubsetTypes.FindUnsupportedArgument(method.ContainingType) : null);
        if (supported && argument is null && SubsetTypes.FindOtherConstraint(compilation, method) is { } different)
        {
            sink.OtherConstraint(different, invocation.Syntax.GetLocation());
            return null;
        }

        return supported && argument is not null ? $"type argument '{argument.ToDisplayString()}'{SubsetTypes.ReasonOf(argument)}{(method.TypeParameters.Zip(method.TypeArguments).Any(p => SymbolEqualityComparer.Default.Equals(p.Second, argument) && !p.First.ConstraintTypes.All(c => Comparisons.CanUse(c, argument))) ? "; generic code cannot compare it, so compare its parts" : "")}"
            : supported ? StandardLibrary.RejectElements(method) : $"this form of call to '{method.ToDisplayString()}'";
    }

    /// <summary>
    /// The official compiler also accepts an <c>in</c> argument without the keyword, and then may pass a hidden copy.
    /// </summary>
    private static string? RejectPassing(IParameterSymbol parameter, IArgumentOperation argument)
    {
        if (argument.ArgumentKind == ArgumentKind.DefaultValue)
        {
            return parameter.RefKind == RefKind.None && (argument.Value.ConstantValue.HasValue || argument.Value is IDefaultValueOperation || (SmallTypes.IsNullable(argument.Value.Type) && argument.Value is IConversionOperation { Operand.ConstantValue.HasValue: true }))
                ? null
                : $"the default value of parameter '{parameter.Name}'";
        }

        var node = argument.Syntax;
        while (node is ExpressionSyntax && node.Parent is ParenthesizedExpressionSyntax or PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression })
        {
            node = node.Parent;
        }

        if ((node as ArgumentSyntax ?? node.Parent as ArgumentSyntax) is not { } syntax)
        {
            // The value of a property setter.
            return parameter.RefKind == RefKind.None ? null : $"this argument for parameter '{parameter.Name}'";
        }

        return (parameter.RefKind, syntax.RefKindKeyword.Kind()) switch
        {
            (RefKind.None, SyntaxKind.None) when Comparisons.IsLent(parameter) && SubsetTypes.IsResource(parameter.Type) && argument.Value is not IInstanceReferenceOperation && RejectBorrow(argument.Value) is not null =>
                NullTest.IsNull(argument.Value) ? $"'null' as the argument for '{parameter.Name}' of type '{parameter.Type.ToDisplayString()}', because an object with 'Dispose' has to be in a variable"
                : $"a value of type '{parameter.Type.ToDisplayString()}' that is not a variable as the argument for '{parameter.Name}', because nothing would close it; declare a variable for it with 'using var'",
            (RefKind.None, SyntaxKind.None) => null,
            (RefKind.Ref, SyntaxKind.RefKeyword) or (RefKind.In, SyntaxKind.InKeyword) => RejectBorrow(argument.Value),
            (RefKind.Out, SyntaxKind.OutKeyword) => argument.Value is IDeclarationExpressionOperation or IDiscardOperation ? null
                : SubsetTypes.IsOwner(argument.Value.Type) && argument.Value is not (ILocalReferenceOperation { Local.RefKind: RefKind.None } or IParameterReferenceOperation { Parameter.RefKind: RefKind.None })
                    ? "an 'out' argument for an object that is a field, an element or a reference; pass a new variable, and move the object from there"
                : RejectBorrow(argument.Value),
            (RefKind.In, SyntaxKind.None) when InterfaceObjects.IsLentArgument(argument.Value) => null,
            (RefKind.In, SyntaxKind.None) when InterfaceObjects.FindUpcast(argument.Value) is not null =>
                "this argument for an 'in' parameter with an interface as its type; put the object into a variable and pass that",
            (RefKind.In, SyntaxKind.None) when argument.Value is IConversionOperation { Operand.Type: var from, Type: var to } && SubsetTypes.IsOwnDisposable(from) =>
                $"this argument for parameter '{parameter.Name}'{InterfaceObjects.WayOut(from, to)}",
            (RefKind.In, SyntaxKind.None) => "an argument for an 'in' parameter without 'in'",
            var (_, keyword) => $"a '{SyntaxFacts.GetText(keyword)}' argument for an '{SyntaxFacts.GetText(RefKeyword(parameter.RefKind))}' parameter",
        };
    }

    private static SyntaxKind RefKeyword(RefKind kind) => kind == RefKind.In ? SyntaxKind.InKeyword : SyntaxKind.RefKeyword;

    /// <summary>The place itself is validated like every other operation.</summary>
    private static string? RejectBorrow(IOperation? place) => place switch
    {
        ILocalReferenceOperation or IParameterReferenceOperation or IFieldReferenceOperation or IArrayElementReferenceOperation => null,
        IInvocationOperation { TargetMethod.RefKind: not RefKind.None } or IPropertyReferenceOperation { Property.RefKind: not RefKind.None } => null,
        _ => "borrowing anything other than a local, parameter, field, element or a reference that a method returns",
    };

    private static string? RejectLocal(ILocalSymbol local)
    {
        if (local.IsUsing && !SubsetTypes.IsResource(local.Type))
        {
            return $"'using' for '{local.Name}' of type '{local.Type.ToDisplayString()}', which has nothing that must be closed";
        }

        bool supported = local is { IsFixed: false }
            && (local.IsConst
                ? SubsetTypes.IsCopy(local.Type)
                : IsVariable(local.Type, local.RefKind, local.ScopedKind));
        return supported ? null : $"local '{local.Name}' of type '{local.Type.ToDisplayString()}'{(SubsetTypes.ReasonOf(local.Type) is { Length: > 0 } reason ? reason : " in this form")}";
    }

    private static bool IsVariable(ITypeSymbol type, RefKind kind, ScopedKind scope) => kind switch
    {
        RefKind.None => (scope == ScopedKind.None && SubsetTypes.IsValue(type)) || SpanTypes.IsSpan(type),
        RefKind.Ref or RefKind.In => scope is ScopedKind.None or ScopedKind.ScopedRef && SubsetTypes.IsValue(type),
        RefKind.Out => SubsetTypes.IsCopy(type) || SubsetTypes.IsMovedStruct(type) || SubsetTypes.IsNullableOwner(type),
        _ => false,
    };

    /// <summary>.NET declares parameters of some methods as <c>out T</c>, although they can give null.</summary>
    private static IParameterSymbol ImplementationOf(IParameterSymbol parameter) =>
        parameter is { RefKind: RefKind.Out, ContainingSymbol: IMethodSymbol method } && StandardLibrary.FindMethod(method) is { } implementation
            ? implementation.Parameters[parameter.Ordinal]
            : parameter;

    internal static string? RejectParameter(IParameterSymbol parameter) =>
        parameter.RefKind is RefKind.None or RefKind.Out && SubsetTypes.IsResource(parameter.Type) && !Comparisons.IsLent(parameter)
            ? $"parameter '{parameter.Name}' without 'in' or 'ref', because {ResourceReason}" :
        parameter is { RefKind: RefKind.Out, Type: var type } && (SubsetTypes.IsOwner(type) || SubsetTypes.IsSharedObject(type)) && !SubsetTypes.CanBeNull(type)
            ? $"an 'out' parameter of type '{type.ToDisplayString()}'; an object needs a type with '?' there, because the variable of the caller has none before the call" :
        parameter is { IsParams: false }
            && IsVariable(parameter.Type, parameter.RefKind, parameter.ScopedKind)
                ? null
                : $"parameter '{parameter.Name}' of type '{parameter.Type.ToDisplayString()}'{(SpanTypes.HasForm(parameter.Type) ? SpanTypes.ReasonOf(parameter.Type) : " in this form")}";
}
