using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

internal sealed partial class MethodLowerer
{
    /// <summary>An access to a property or indexer, for which C# evaluates the object and the arguments only once.</summary>
    /// <param name="Property">With type arguments, not type parameters.</param>
    private readonly record struct PropertyAccess(
        IPropertySymbol Property,
        IOperation Instance,
        Place Object,
        ImmutableArray<MirOperand> Arguments);

    /// <param name="target">A method or constructor of the program, as the operation refers to it.</param>
    /// <param name="keepsTemporaries">
    /// For a method that returns a reference or lends an object: the temporaries stay until whoever uses the place ends
    /// them, because the reference can refer to a part of one of them.
    /// </param>
    /// <param name="lendsExclusively">For a method that lends an object: whether the caller changes it.</param>
    private MirOperand? LowerCall(
        IOperation operation,
        IMethodSymbol target,
        IOperation? instance,
        ImmutableArray<IArgumentOperation> arguments,
        bool keepsTemporaries = false,
        bool lendsExclusively = false)
    {
        int mark = _open.Count;
        if (arguments is [{ Value: IInterpolatedStringHandlerCreationOperation parts }])
        {
            var last = LowerAppend(operation, target, instance!, [.. TextOperands.PartsOf(parts)], lendsExclusively);
            if (!keepsTemporaries)
            {
                EndTemporaries(mark);
            }

            return last;
        }

        arguments = Comparisons.WithoutComparer(arguments);
        var method = Comparisons.WithoutComparer(_arguments.Apply(target));
        ITypeSymbol? type = null;
        if (MethodEffects.IsDeclaration(method))
        {
            type = instance is IInstanceReferenceOperation && _receiver is not null ? _receiver
                : _arguments.Apply(instance?.Type ?? ((IInvocationOperation)operation).ConstrainedToType!).WithNullableAnnotation(NullableAnnotation.None);
            if (instance is not null && Comparisons.IsInterface(method.ContainingType) && !StandardLibrary.IsAnyValue(type)
                && (SubsetTypes.IsScalar(type) || SubsetTypes.IsString(type) || (type is not ITypeParameterSymbol && !Comparisons.HasOwn(type, method.ContainingType.Name))))
            {
                return LowerValueMethod(operation, method, instance, arguments, type);
            }

            method = ProgramSymbols.FindImplementation(method, type);
        }

        bool isExtension = instance is null && arguments is [{ Parameter: var first }, ..] && SubsetTypes.IsReceiver(first);
        if (isExtension)
        {
            type = method.Parameters[0].Type;
            instance = arguments[0].Value;
            arguments = arguments.RemoveAt(0);
        }

        Place? receiver = instance is null ? null : LowerReceiver(instance, method, arguments);
        var values = LowerArguments(arguments, method, out var delegates, skipped: isExtension ? 1 : 0);
        EndGuards(mark);
        if (receiver is { } place)
        {
            values = values.Insert(0, BorrowReceiver(place, method, instance!, lendsExclusively, type));
        }

        var result = Call(operation, method, values, lendsExclusively, type, delegates);
        if (!keepsTemporaries)
        {
            EndTemporaries(mark);
        }

        return result;
    }

    /// <summary>
    /// A member of a string, number, char or bool, which the library implements as a static method, see ADR-0043. C# loads the string before it
    /// evaluates the arguments, but only the address of a number.
    /// </summary>
    private MirOperand LowerMemberOfValue(IInvocationOperation call, IMethodSymbol member)
    {
        int mark = _open.Count;
        var instance = call.Instance!;
        var type = ToMirType(member.Parameters[0].Type);
        Place value;
        if (type.IsText)
        {
            value = LowerIndexedText(instance, call.Arguments.Select(a => a.Value));
            Check(value.WithoutNonNull(), instance);
        }
        else
        {
            value = LowerReceiver(instance, call.TargetMethod, call.Arguments);
        }

        var arguments = LowerArguments(call.Arguments, member, out _, first: 1);
        EndGuards(mark);
        var self = type.IsText ? Fit(Evaluate(MirType.String, new MirRvalue.Share(value), SpanOf(instance)), MirType.String, type, instance) : Evaluate(type, new MirRvalue.Use(new MirOperand.Copy(value)), SpanOf(instance));
        var result = Call(call, member, [self, .. arguments])!;
        EndTemporaries(mark);
        return result;
    }

    /// <summary>
    /// A method of .NET that uses an array or list only during the call. Each is only borrowed at the call, so that the other arguments
    /// can still use it. C# has loaded it before them, so a guard ensures that they do not replace it.
    /// </summary>
    private MirOperand? LowerLendingCall(IInvocationOperation call, LendingMember lending)
    {
        int mark = _open.Count;
        var arguments = Comparisons.WithoutComparer(call.Arguments);
        IOperation[] lent = [.. arguments.Where(a => LendingMember.KindOf(a) != RefKind.None).OrderBy(a => a.Parameter!.Ordinal).Select(LendingMember.LentBy)];
        bool isWithin = lending.IsCopy && LendingMember.IsSame(lent[0], lent[1]);
        var method = lending.ImplementationFor(_arguments.Apply(lent[^1].Type!), isWithin);
        int skipped = isWithin ? 1 : 0; // The source is the first parameter.
        var values = new MirOperand[arguments.Length - skipped];
        var places = new List<(int Position, Place Place, IOperation Operation)>();
        for (int i = 0; i < arguments.Length; i++)
        {
            var argument = arguments[i];
            int position = argument.Parameter!.Ordinal - skipped;
            if (LendingMember.KindOf(argument) == RefKind.None)
            {
                values[position] = LowerValue(argument.Value, ToMirType(method.Parameters[position].Type));
                continue;
            }

            var array = LendingMember.LentBy(argument);
            var place = LowerObject(array);
            Check(place.WithoutNonNull(), array);
            Guard(place, array, isItself: true, arguments.Skip(i + 1).Select(a => a.Value));
            if (position >= 0)
            {
                places.Add((position, place, array));
            }
        }

        EndGuards(mark);
        foreach (var (position, place, array) in places)
        {
            bool isExclusive = method.Parameters[position].RefKind == RefKind.Ref;
            if (isExclusive)
            {
                RequireWritable(place, array);
            }

            var reference = ToMirType(method.Parameters[position].Type, method.Parameters[position].RefKind);
            values[position] = Evaluate(reference, new MirRvalue.Borrow(place, isExclusive), SpanOf(array));
        }

        var result = Call(call, method, [.. values]);
        EndTemporaries(mark);
        return result;
    }

    /// <summary>
    /// The place that a method, property or indexer returns a reference to, or of the object that it lends. The caller ends
    /// the temporaries.
    /// </summary>
    /// <param name="lendsExclusively">For a method that lends an object: whether the caller changes it.</param>
    private Place LowerReturnedPlace(IOperation operation, bool lendsExclusively = false)
    {
        var result = operation switch
        {
            IInvocationOperation invocation =>
                LowerCall(invocation, invocation.TargetMethod, invocation.Instance, invocation.Arguments, keepsTemporaries: true, lendsExclusively),
            _ when PropertyUse.Of(operation) is not null => CallGetter(operation),
            _ => throw Unexpected($"a reference returned by {operation.Kind}"),
        };
        if (result is not MirOperand.Move { Source: var returned })
        {
            throw Unexpected($"no reference returned by {operation.Kind}");
        }

        if (_locals[returned.Index].Type.Kind == MirTypeKind.SharedReference)
        {
            _sharedResults[returned] = operation;
        }

        return new Place(returned).Referent();

        MirOperand? CallGetter(IOperation reference)
        {
            int mark = _open.Count;
            var access = PrepareAccess(reference, value: null);
            EndGuards(mark);
            var getter = access.Property.GetMethod!;
            return Call(access.Instance, getter, [BorrowReceiver(access.Object, getter, access.Instance, lendsExclusively), .. access.Arguments], lendsExclusively);
        }
    }

    /// <summary>
    /// The object that a method, property or indexer lends, where its owner keeps it, see ADR-0025. Whether the loan is
    /// exclusive depends on what the code does with the object.
    /// </summary>
    private Place LowerLentPlace(IOperation operation)
    {
        var lender = operation switch
        {
            IInvocationOperation invocation => invocation.TargetMethod,
            _ when PropertyUse.Of(operation) is { Property.GetMethod: { } getter } => getter,
            _ => throw Unexpected($"an object lent by {operation.Kind}"),
        };
        bool isExclusive = _effects.IsChangedThrough(operation, _exclusiveLentLocals.Contains, _lendsExclusively);
        bool isReported = false;
        if (isExclusive && _symbols.Effects.LendsOnlyShared(_arguments.Apply(lender)))
        {
            string pure = operation.Parent is IInvocationOperation { TargetMethod: { ContainingType: var contract } called } call && call.Instance == operation
                && MethodEffects.LacksPure(called) && !StandardLibrary.IsInterfaceForThreads(contract)
                    ? $"; if '{contract.Name}.{called.Name}' changes nothing, declare it in the interface with '[Pure]' of System.Diagnostics.Contracts"
                    : "";
            Report(
                DiagnosticCodes.SharedMutation,
                SubsetTypes.IsSharedObject(lender.ContainingType)
                    ? $"'{operation.Syntax}' cannot be changed or moved here, because others can have the same Shared; only read it, or share a 'Locked<T>' to change its content{pure}"
                    : $"'{operation.Syntax}' cannot be changed here, because '{lender.OriginalDefinition.ToDisplayString()}' only has shared access to what it lends",
                operation);
            isExclusive = false;
            isReported = true;
        }

        var place = LowerReturnedPlace(operation, isExclusive);
        if (isReported)
        {
            _reportedResults.Add(place.Root);
        }

        return place;
    }

    private MirOperand LowerPropertyRead(IOperation reference)
    {
        int mark = _open.Count;
        var access = PrepareAccess(reference, value: null);
        EndGuards(mark);
        var value = CallAccessor(access, access.Property.GetMethod!)!;
        EndTemporaries(mark);
        return value;
    }

    /// <param name="value">The assigned expression, which is evaluated after this.</param>
    private PropertyAccess PrepareAccess(IOperation reference, IOperation? value)
    {
        var (used, container) = PropertyUse.Of(reference)!.Value;
        var property = _arguments.Apply(used);
        var instance = container ?? throw Unexpected("a static property");
        var accessor = (value is null ? property.GetMethod : property.SetMethod) ?? property.SetMethod!;
        var arguments = (reference as IPropertyReferenceOperation)?.Arguments ?? [];
        var fromEnd = Positions.FromEnd((reference as IImplicitIndexerReferenceOperation)?.Argument);
        IEnumerable<IOperation> following = [.. arguments, .. fromEnd is null ? Array.Empty<IOperation>() : [fromEnd], .. value is null ? Array.Empty<IOperation>() : [value]];
        var place = LowerReceiver(instance, accessor, following);
        if (fromEnd is not null)
        {
            // The collection says how long it is after C# has evaluated the number.
            var number = LowerValue(fromEnd);
            var length = _arguments.Apply((IPropertySymbol)((IImplicitIndexerReferenceOperation)reference).LengthSymbol).GetMethod!;
            var count = Call(instance, length, [BorrowReceiver(place, length, instance)])!;
            return new PropertyAccess(property, instance, place, [Evaluate(MirType.Int32, new MirRvalue.Binary(MirBinaryOperator.Subtract, count, number), SpanOf(reference))]);
        }

        return new PropertyAccess(property, instance, place, LowerArguments(arguments, accessor, out _));
    }

    /// <param name="assigned">For a set accessor, the new value.</param>
    private MirOperand? CallAccessor(PropertyAccess access, IMethodSymbol accessor, params ReadOnlySpan<MirOperand> assigned) =>
        Call(access.Instance, accessor, [BorrowReceiver(access.Object, accessor, access.Instance), .. access.Arguments, .. assigned]);

    /// <param name="lendsExclusively">For a method that lends an object: whether the caller changes it.</param>
    /// <param name="receiver">For a method of an interface: the type of the object or struct.</param>
    private MirOperand? Call(IOperation operation, IMethodSymbol method, ImmutableArray<MirOperand> arguments, bool lendsExclusively = false, ITypeSymbol? receiver = null, ImmutableArray<DelegateShape> delegates = default)
    {
        _symbols.StartCall(operation);
        return Call(
            operation,
            MethodEffects.IsDeclaration(method) ? _symbols.GetDeclaration(method, receiver!) : _symbols.GetMethod(method, lendsExclusively, delegates),
            ReturnTypeOf(_symbols, method, lendsExclusively),
            arguments);
    }

    private MirOperand? Call(IOperation operation, MethodId id, MirType returnType, ImmutableArray<MirOperand> arguments)
    {
        Place? destination = returnType == MirType.Void ? null : NewTemporary(returnType);
        var next = NewBlock();
        Terminate(new MirTerminator.Call(id, arguments, destination, next.Id, SpanOf(operation)));
        _current = next;
        return destination is { } place ? Read(place, returnType) : null;
    }

    /// <summary>
    /// Evaluates the object that a method is called on. It is only borrowed at the call, so the arguments can still use
    /// it, as in Rust.
    /// </summary>
    private Place LowerReceiver(IOperation instance, IMethodSymbol method, IEnumerable<IOperation> following)
    {
        var type = TypeOf(instance);
        if (_symbols.IsMovedStruct(type))
        {
            return LowerMovedReceiver(instance, method, following);
        }

        if (type.IsCopy && (!IsPlace(instance) || (IsReadOnly(instance)
            && (_symbols.Effects.IsExclusive(method) || ((IsOfProperty(instance) || !method.IsReadOnly) && !ChangeNothing(following))))))
        {
            // C# also copies a struct in a read-only variable, unless the method promises that it does not change it, and the value of a
            // property. The copy only makes a difference if the method or its arguments change something.
            return LowerCopy(instance);
        }

        var place = LowerObject(instance);
        if (following.Any())
        {
            Check(place.WithoutNonNull(), instance);
        }

        Guard(place, instance, isItself: true, following);
        return place;
    }

    /// <summary>
    /// Nothing can copy a struct with an object. Where C# calls the method on a copy of a place, this uses the place itself, and rejects
    /// what would show the difference, see ADR-0030. The result of a method is in a temporary, which is not a copy of anything.
    /// </summary>
    /// <param name="isCopied">Whether C# also copies a place that is not read-only.</param>
    /// <param name="isChanged">Whether something else than the following expressions can change the struct before the call.</param>
    private Place LowerMovedReceiver(IOperation instance, IMethodSymbol method, IEnumerable<IOperation> following, bool isCopied = false, bool isChanged = false)
    {
        bool isDeconstructed = isCopied;
        isCopied = IsPlace(instance) && (isCopied || IsReadOnly(instance));
        bool isOfProperty = isCopied && IsOfProperty(instance);
        bool changesArguments = isCopied && (isChanged || !ChangeNothing(following));
        var place = LowerObject(instance);
        string? reason = isCopied && _symbols.Effects.IsExclusive(method) && !method.IsReadOnly
                ? $"it changes the struct or an object in it, and C# calls it on a hidden copy, because {(isOfProperty ? "a property gives a copy; use a field instead, or a property that returns with 'ref'" : isDeconstructed ? "a deconstruction takes a copy; declare the method 'readonly', or call it" : "the struct is read-only here")}"
            : isOfProperty && changesArguments
                ? $"C# copies the value of the property before it evaluates {(isDeconstructed ? "the other parts" : "the arguments")}; evaluate them before, into variables"
            : null;
        if (reason is not null)
        {
            string name = instance is IInstanceReferenceOperation ? "this" : instance.Syntax.ToString();
            _sink.Unsupported($"'{(method.AssociatedSymbol ?? method).Name}' on '{name}'; {reason}", instance.Syntax.GetLocation());
            return NewTemporary(TypeOf(instance));
        }

        if (changesArguments)
        {
            // C# has its copy before it evaluates the arguments. A loan ensures that they do not change the struct.
            var reference = MirType.Reference(TypeOf(instance), isExclusive: false);
            return new Place(ToLocal(Evaluate(reference, new MirRvalue.Borrow(place, IsExclusive: false), SpanOf(instance)), reference)).Referent();
        }

        if (following.Any())
        {
            Check(place, instance);
        }

        Guard(place, instance, isItself: false, following);
        return place;
    }

    private bool ChangeNothing(IEnumerable<IOperation> arguments) =>
        arguments.All(a => ChangesNothing(a is IArgumentOperation argument ? argument.Value : a));

    /// <summary>Whether a place is a property that returns its value, or a part of a struct in one. For C#, that is a copy.</summary>
    private static bool IsOfProperty(IOperation place) => place is IPropertyReferenceOperation { Property.RefKind: RefKind.None }
        || (place is IFieldReferenceOperation { Instance: { Type.IsValueType: true } container } && IsOfProperty(container));

    /// <param name="lendsExclusively">For a method that lends an object: whether the caller changes it.</param>
    /// <param name="type">For a method of an interface or an extension method: the type of the object or struct.</param>
    private MirOperand BorrowReceiver(Place receiver, IMethodSymbol method, IOperation instance, bool lendsExclusively = false, ITypeSymbol? type = null)
    {
        bool isExclusive = _symbols.Effects.IsExclusive(method) || _symbols.LendsExclusively(method, lendsExclusively);
        if (isExclusive)
        {
            RequireWritable(receiver, instance, called: method);
        }

        var reference = TypeOfThis(_symbols, type ?? method.ContainingType, isExclusive);
        return Evaluate(reference, new MirRvalue.Borrow(receiver, isExclusive, IsLent: reference.IsLent), SpanOf(instance));
    }

    /// <summary>
    /// Whether the official compiler protects a place from the methods that are called on it. For the variable of a
    /// foreach loop, it only protects the fields, not the variable itself.
    /// </summary>
    private bool IsReadOnly(IOperation place) => place switch
    {
        ILocalReferenceOperation { Local: var local } => local.RefKind == RefKind.In,
        IParameterReferenceOperation { Parameter: var parameter } => parameter.RefKind == RefKind.In || IsLentParameter(parameter),
        IInvocationOperation { TargetMethod.RefKind: var kind } => kind == RefKind.RefReadOnly,
        IPropertyReferenceOperation { Property.RefKind: RefKind.RefReadOnly } => true,

        // Only matters for a struct with an object, which is used in its place. For C# it is a copy, as the value of every property.
        IPropertyReferenceOperation { Property.RefKind: RefKind.None } => true,
        IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance } => _method is { IsReadOnly: true, ContainingType.TypeKind: TypeKind.Struct },
        IFieldReferenceOperation { Instance: { } container, Field: var field } =>
            (field.IsReadOnly && !IsInitialized(container))
                || (container.Type?.TypeKind == TypeKind.Struct
                    && (IsReadOnly(container) || container is ILocalReferenceOperation { Local.IsForEach: true })),
        _ => false,
    };

    /// <summary>Whether this is the object whose readonly fields the code can still change. A lambda in a constructor cannot.</summary>
    private bool IsInitialized(IOperation container) => _lambda is null
        && _method is { MethodKind: MethodKind.Constructor } or { IsInitOnly: true }
        && container is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance };

    /// <summary>Whether a parameter without 'in' is a shared reference, see <see cref="Comparisons.KindOf"/>. No parameter of a lambda is.</summary>
    private bool IsLentParameter(IParameterSymbol parameter) => parameter.ContainingSymbol is not IMethodSymbol { MethodKind: MethodKind.AnonymousFunction }
        && Comparisons.IsLent(_method.Parameters[parameter.Ordinal]);

    /// <summary>Evaluates arguments in the order of the source, and returns them in the order of the parameters.</summary>
    /// <param name="method">With type arguments, not type parameters.</param>
    /// <param name="delegates">What the method calls through its parameters. In MIR, each of them is any number of references.</param>
    /// <param name="skipped">How many parameters before these have their arguments already.</param>
    /// <param name="first">The position of the first of them in the method, if it gets something else before that the source does not count.</param>
    private ImmutableArray<MirOperand> LowerArguments(ImmutableArray<IArgumentOperation> arguments, IMethodSymbol method, out ImmutableArray<DelegateShape> delegates, int skipped = 0, int first = 0)
    {
        var values = new MirOperand[arguments.Length][];
        var shapes = new DelegateShape?[arguments.Length];
        var later = new List<(int Position, ImmutableArray<Loan> Loans, IOperation Value)>();
        foreach (var argument in arguments)
        {
            int position = (argument.Parameter ?? throw Unexpected("an argument without a parameter")).Ordinal - skipped;
            var parameter = method.Parameters[first + skipped + position];
            if (Delegates.IsShaped(parameter.Type))
            {
                (shapes[position], var loans) = LowerDelegate(argument.Value, parameter.Type);
                if (argument.Value is IDelegateCreationOperation { Target: IMethodReferenceOperation })
                {
                    values[position] = [.. Evaluate(loans, argument.Value)]; // C# takes the object now, whatever the next arguments assign.
                }
                else
                {
                    later.Add((position, loans, argument.Value));
                }

                continue;
            }

            values[position] =
            [
                parameter.RefKind == RefKind.Out
                    ? LowerOutArgument(argument.Value, OutTypeOf(argument))
                    : LowerArgument(argument.Value, ToMirType(parameter.Type, Comparisons.KindOf(parameter))),
            ];
        }

        // Creating a lambda or passing a delegate on has no effect, so an argument after it can still use what it captured, as in 'F(f, f(1))'.
        foreach (var (position, loans, value) in later)
        {
            values[position] = [.. Evaluate(loans, value)];
        }

        delegates = [.. shapes.OfType<DelegateShape>()];
        return [.. values.SelectMany(v => v)];
    }

    private MirOperand LowerArgument(IOperation value, MirType type)
    {
        if (!type.IsReference)
        {
            return LowerValue(value, type);
        }

        if (type.IsSpan)
        {
            return LowerSpanArgument(value, type);
        }

        if (type.Kind == MirTypeKind.ExclusiveReference && value is ILocalReferenceOperation { Local: var lent } && _effects.IsLentLocal(lent))
        {
            // C# would replace the variable, and not the object at its owner.
            ReportLentVariable(lent, "it cannot be passed with 'ref' or 'out'", value);
            return Evaluate(type, new MirRvalue.Borrow(NewTemporary(type.Referent), IsExclusive: true), SpanOf(value));
        }

        return Evaluate(type, LowerBorrow(value, type), SpanOf(value));
    }

    /// <summary>
    /// C# does not allow reading the variable before the call assigns it, but the method needs a valid place. For an
    /// object it contains null, so an old object is freed here. C# loses it when the method assigns another one, and no
    /// program can tell the difference. See ADR-0021.
    /// </summary>
    /// <param name="type">See <see cref="OutTypeOf"/>.</param>
    private MirOperand LowerOutArgument(IOperation value, MirType type)
    {
        Place variable;
        switch (value)
        {
            case IDeclarationExpressionOperation { Expression: ILocalReferenceOperation { Local: var local } } declaration:
                var declared = DeclaredTypeOf(declaration, local, type);
                variable = new Place(DeclareVariable(local, declared, MirLocalKind.User, isForMethod: !StartsWithoutValue(declared)));
                if (!StartsWithoutValue(declared))
                {
                    // This call may not run, as in b && F(out var x), and another one or an assignment to a field can use the
                    // variable then. So it gets its first value at the start of the method, and has one until its end. C# does
                    // not let anything read it.
                    _blocks[0].Statements.Insert(0, new MirStatement.Assign(variable, new MirRvalue.Use(InitialValue(declared)), SpanOf(value)));
                    if (!KeepsTypeArguments(declared, type.Referent, value))
                    {
                        variable = NewTemporary(type.Referent);
                        break;
                    }

                    if (_symbols.IsMovedStruct(declared))
                    {
                        break; // It can have been moved since then.
                    }

                    if (declared.IsText && declared != type.Referent)
                    {
                        if (!CanTakeNull(declared, local.Name))
                        {
                            variable = NewTemporary(type.Referent);
                            _open.Add((variable.Root, IsGuard: false));
                        }

                        break;
                    }

                    return Evaluate(type, new MirRvalue.Borrow(variable, IsExclusive: true), SpanOf(value));
                }

                if (!KeepsTypeArguments(declared, type.Referent, value) || !CanTakeNull(declared, local.Name))
                {
                    variable = NewTemporary(type.Referent);
                }

                break;

            case IDiscardOperation:
                variable = NewTemporary(type.Referent);
                if (_symbols.IsReleased(type.Referent))
                {
                    _open.Add((variable.Root, IsGuard: false)); // Freed after the call.
                }

                break;

            // The method gets an empty string, because the variable can have null. Nothing reads its old value.
            case var _ when type.Referent == MirType.String && TypeOf(value).IsNullable:
                variable = LowerPlace(value);
                RequireWritable(variable, value);
                break;

            case var _ when _symbols.IsMovedStruct(type.Referent):
                // The value there can have been moved, and C# does not let anything read it before the method assigns it.
                variable = LowerPlace(value);
                if (!KeepsTypeArguments(TypeOf(variable), type.Referent, value))
                {
                    variable = NewTemporary(type.Referent);
                    break;
                }

                RequireWritable(variable, value);
                Store(variable, InitialValue(type.Referent), SpanOf(value));
                return Evaluate(type, new MirRvalue.Borrow(variable, IsExclusive: true), SpanOf(value));

            case var _ when !StartsWithoutValue(type.Referent) || value is ILocalReferenceOperation { Local: var lent } && _effects.IsLentLocal(lent):
                return LowerArgument(value, type);

            default:
                variable = LowerPlace(value);
                if (!KeepsTypeArguments(TypeOf(variable), type.Referent, value) || !CanTakeNull(TypeOf(variable)!, $"{value.Syntax}"))
                {
                    variable = NewTemporary(type.Referent);
                }
                else if (type.Referent.IsSharedObject)
                {
                    // Something there can have a share, which this gives up.
                    RequireWritable(variable, value);
                    Store(variable, InitialValue(type.Referent), SpanOf(value));
                    return Evaluate(type, new MirRvalue.Borrow(variable, IsExclusive: true), SpanOf(value));
                }

                break;
        }

        if (type.Referent == MirType.String && TypeOf(variable) is { IsNullable: true } nullable)
        {
            Store(variable, Fit(InitialValue(MirType.String), MirType.String, nullable, value), SpanOf(value));
            return Evaluate(type, new MirRvalue.Borrow(variable.NonNull(), IsExclusive: true), SpanOf(value));
        }

        Store(variable, InitialValue(type.Referent), SpanOf(value)); // Not always a local: a lambda only has a reference to what it captured.
        return Evaluate(type, new MirRvalue.Borrow(variable, IsExclusive: true), SpanOf(value));

        bool CanTakeNull(MirType declared, string name)
        {
            if (declared.IsNullable || !type.Referent.IsNullable)
            {
                return true;
            }

            Report(
                DiagnosticCodes.MayBeNull,
                $"'{name}' cannot be null, but the method can leave null in it; an 'out' variable for {(declared.IsText ? "a string" : "an object")} needs a type with '?'",
                value);
            return false;
        }
    }

    /// <summary>
    /// The type of an <c>out</c> parameter where it is implemented. .NET declares some as <c>out T</c>, although they can
    /// give null.
    /// </summary>
    private MirType OutTypeOf(IArgumentOperation argument)
    {
        var parameter = argument.Parameter ?? throw Unexpected("an argument without a parameter");
        return ToMirType(ProgramSymbols.Implementation((IMethodSymbol)parameter.ContainingSymbol).Parameters[parameter.Ordinal].Type, RefKind.Out);
    }

    /// <summary>The type of a variable that an <c>out</c> argument declares.</summary>
    private MirType DeclaredTypeOf(IDeclarationExpressionOperation declaration, ILocalSymbol local, MirType parameter) =>
        declaration.Syntax is DeclarationExpressionSyntax { Type.IsVar: true } ? parameter.Referent : ToMirType(local.Type);

    private MirOperand? LowerPlatformCall(PlatformMethod method, IInvocationOperation invocation)
    {
        switch (method)
        {
            case PlatformMethod.Write or PlatformMethod.WriteLine or PlatformMethod.WriteError or PlatformMethod.WriteErrorLine:
                bool isError = method is PlatformMethod.WriteError or PlatformMethod.WriteErrorLine;
                // C# builds the whole text before it writes any of it.
                int mark = _open.Count;
                if (invocation.Arguments is [var written])
                {
                    var texts = LowerTexts(written.Value); // Can end the block, with a call.
                    _current.Statements.Add(new MirStatement.Write([.. texts]) { IsError = isError });
                }

                EndTemporaries(mark);

                if (method is PlatformMethod.WriteLine or PlatformMethod.WriteErrorLine)
                {
                    _current.Statements.Add(new MirStatement.WriteLineEnd { IsError = isError });
                }

                return null;

            case PlatformMethod.Read when !_isOfLibrary: // The library locks the input itself, for a whole line.
                Evaluate(MirType.Int64, new MirRvalue.SystemCall(MirSystemFunction.LockInput, []));
                var read = Evaluate(MirType.Int32, new MirRvalue.ReadInput(IsPeek: false));
                Evaluate(MirType.Int64, new MirRvalue.SystemCall(MirSystemFunction.UnlockInput, []));
                return read;

            case PlatformMethod.Read or PlatformMethod.Peek:
                return Evaluate(MirType.Int32, new MirRvalue.ReadInput(IsPeek: method == PlatformMethod.Peek));

            case PlatformMethod.LockInput or PlatformMethod.UnlockInput:
                Evaluate(MirType.Int64, new MirRvalue.SystemCall(Enum.Parse<MirSystemFunction>($"{method}"), []));
                return null;

            case PlatformMethod.Fail:
                Terminate(new MirTerminator.Fail(StandardLibrary.FindFailure(invocation.TargetMethod)!.Value) { Span = SpanOf(invocation) });
                _current = NewBlock(); // Unreachable.
                return null;

            case PlatformMethod.FindVariable:
                return Call(invocation, StandardLibrary.FindVariable, [LowerValue(invocation.Arguments[0].Value, MirType.String)]);

            case PlatformMethod.ReadToEnd:
                return Call(invocation, StandardLibrary.ReadToEnd, []);

            case PlatformMethod.Exit:
                Evaluate(MirType.Int64, new MirRvalue.SystemCall(MirSystemFunction.Exit, [LowerValue(invocation.Arguments[0].Value)]));
                return null;

            case PlatformMethod.Assert:
                return null; // Without its arguments, as the official compiler does.

            case PlatformMethod.Seed:
                return Evaluate(MirType.UInt64, new MirRvalue.RandomSeed());

            case PlatformMethod.OpenFile when LowerValue(invocation.Arguments[1].Value) is MirOperand.ConstBool { Value: var isNew }:
                return Evaluate(MirType.Int64, new MirRvalue.OpenFile(LowerElements(invocation.Arguments[0].Value), isNew));

            case PlatformMethod.ArgumentCount or PlatformMethod.ArgumentUnit or PlatformMethod.VariableUnit or PlatformMethod.AreUnitsEqual
                or PlatformMethod.Timestamp or PlatformMethod.TimestampFrequency:
            case PlatformMethod.Listen or PlatformMethod.LocalPort or PlatformMethod.Accept or PlatformMethod.Connect or PlatformMethod.FinishWriting:
                return Evaluate(MirType.Int64, new MirRvalue.SystemCall(
                    Enum.Parse<MirSystemFunction>($"{method}"),
                    [.. invocation.Arguments.Select(a => LowerValue(a.Value))]));

            case PlatformMethod.ReadFile or PlatformMethod.WriteFile:
                var handle = LowerValue(invocation.Arguments[0].Value);
                var buffer = LowerElements(invocation.Arguments[1].Value);
                return Evaluate(MirType.Int32, new MirRvalue.Transfer(
                    handle,
                    buffer,
                    LowerValue(invocation.Arguments[2].Value),
                    LowerValue(invocation.Arguments[3].Value),
                    IsWrite: method == PlatformMethod.WriteFile), SpanOf(invocation));

            case PlatformMethod.IsOwner:
                return new MirOperand.ConstBool(_symbols.IsReleased(ToMirType(invocation.TargetMethod.TypeArguments[0])));

            case PlatformMethod.AreEqual or PlatformMethod.Hash or PlatformMethod.Compare or PlatformMethod.IsNull or PlatformMethod.IsNotANumber or PlatformMethod.HasOwnHash or PlatformMethod.CodeOf or PlatformMethod.IsNullableValue:
                return LowerValues(method, invocation);

            case PlatformMethod.SquareRoot:
                return Evaluate(MirType.Double, new MirRvalue.Unary(MirUnaryOperator.SquareRoot, LowerValue(invocation.Arguments[0].Value)));

            case PlatformMethod.ToText or PlatformMethod.ToFormattedText or PlatformMethod.AreTextsEqual or PlatformMethod.Concat or PlatformMethod.Substring:
                return LowerTextMethod(method, invocation);

            default:
                throw Unexpected($"platform method {method}");
        }
    }

    /// <summary>An array that the library passes on. Null analysis proves that it is there.</summary>
    private Place LowerElements(IOperation array)
    {
        var place = LowerPlace(array);
        return TypeOf(place)!.IsNullable ? place.NonNull() : place;
    }

    /// <summary>As EqualityComparer&lt;T&gt;.Default of .NET. Structs of the subset have equal fields.</summary>
    /// <param name="span">Names the line if reaching a place can fail.</param>
    private MirOperand AreEqual(Place left, Place right, MirType type, SourceSpan? span = null)
    {
        if (type.Kind == MirTypeKind.Struct)
        {
            MirOperand result = new MirOperand.ConstBool(true);
            foreach (var (field, fieldType) in FieldsOf(type))
            {
                result = Combine(MirBinaryOperator.And, result, AreEqual(left.Field(field), right.Field(field), fieldType, span));
            }

            return result;
        }

        var areEqual = Compare(MirBinaryOperator.Equal, left, right, span);
        return type.IsFloating
            ? Combine(MirBinaryOperator.Or, areEqual, Combine(MirBinaryOperator.And, Compare(MirBinaryOperator.NotEqual, left, left, span), Compare(MirBinaryOperator.NotEqual, right, right, span)))
            : areEqual;

        MirOperand Combine(MirBinaryOperator @operator, MirOperand a, MirOperand b) => Evaluate(MirType.Bool, new MirRvalue.Binary(@operator, a, b));
    }

    private MirOperand Compare(MirBinaryOperator @operator, Place left, Place right, SourceSpan? span = null) =>
        Evaluate(MirType.Bool, new MirRvalue.Binary(@operator, new MirOperand.Copy(left), new MirOperand.Copy(right)), span);

    /// <summary>As a text that can be null. The place of <c>x!</c> has the type of <c>x</c>.</summary>
    private MirOperand ShareText(Place text, SourceSpan? span = null)
    {
        var type = TypeOf(text) ?? throw Unexpected("a text without a type");
        var share = Evaluate(type, new MirRvalue.Share(text), span);
        return type.IsNullable ? share : Evaluate(MirType.Nullable(type), new MirRvalue.Wrap(ToLocal(share, type)));
    }

    /// <summary>Adds a value to the hash of those before it. The upper bits of a product depend on all bits of the factors.</summary>
    private MirOperand Hash(IOperation operation, MirOperand hash, Place value, MirType type)
    {
        if (type.Kind == MirTypeKind.Struct)
        {
            return FieldsOf(type).Aggregate(hash, (h, f) => Hash(operation, h, value.Field(f.Field), f.Type));
        }

        if (type.IsFloating)
        {
            throw Unexpected("the hash of a floating-point number");
        }

        var number = type.IsText ? Call(operation, StandardLibrary.TextHash, [ShareText(value)])!
            : type == MirType.Bool ? new MirOperand.Copy(AsNumber(value)) : ConvertTo(new MirOperand.Copy(value), type, MirType.UInt64);
        return Mix(hash, number);
    }

    private MirOperand Mix(MirOperand hash, MirOperand number)
    {
        // The finalizer of MurmurHash3: products carry bits upward, shifts carry them down.
        var mixed = Combine(MirBinaryOperator.Xor, hash, number);
        foreach (ulong factor in (ulong[])[0xFF51_AFD7_ED55_8CCD, 0xC4CE_B9FE_1A85_EC53])
        {
            mixed = Combine(MirBinaryOperator.Xor, mixed, Combine(MirBinaryOperator.ShiftRight, mixed, MirOperand.ConstInt32(33)));
            mixed = Combine(MirBinaryOperator.Multiply, mixed, new MirOperand.ConstInteger(MirType.UInt64, unchecked((long)factor)));
        }

        return Combine(MirBinaryOperator.Xor, mixed, Combine(MirBinaryOperator.ShiftRight, mixed, MirOperand.ConstInt32(33)));

        MirOperand Combine(MirBinaryOperator @operator, MirOperand a, MirOperand b) => Evaluate(MirType.UInt64, new MirRvalue.Binary(@operator, a, b));
    }

    /// <summary>C# has no conversion from bool.</summary>
    private Place AsNumber(Place value)
    {
        var number = NewTemporary(MirType.UInt64);
        var whenTrue = NewBlock();
        var exit = NewBlock();
        Assign(number, new MirRvalue.Use(MirOperand.DefaultOf(MirType.UInt64)));
        Terminate(new MirTerminator.CondBranch(new MirOperand.Copy(value), whenTrue.Id, exit.Id));
        _current = whenTrue;
        Assign(number, new MirRvalue.Use(new MirOperand.ConstInteger(MirType.UInt64, 1)));
        GoTo(exit);
        _current = exit;
        return number;
    }

    private IEnumerable<(FieldId Field, MirType Type)> FieldsOf(MirType type) =>
        _symbols.Classes[type.Class.Index].Fields.Select((f, i) => (new FieldId(i), f.Type));
}
