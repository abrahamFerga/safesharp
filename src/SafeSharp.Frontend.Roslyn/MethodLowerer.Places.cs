using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

internal sealed partial class MethodLowerer
{
    /// <summary>
    /// What the expression being lowered still needs: guards, and owners that are not in a variable. Whoever lowers a
    /// place ends them after its last use.
    /// </summary>
    private readonly List<(LocalId Local, bool IsGuard)> _open = [];

    private static bool IsLength(IPropertySymbol property) => property is
    {
        Name: "Length",
        IsIndexer: false,
        ContainingType.SpecialType: SpecialType.System_Array or SpecialType.System_String,
    };

    /// <summary>
    /// Whether accessing the property calls a get or set accessor of the program. Other properties are fields, or return
    /// a reference to a place.
    /// </summary>
    private bool IsComputed(IPropertySymbol property) => property.ContainingType.SpecialType != SpecialType.System_String
        && _effects.FieldOf(property) is null
        && property.RefKind == RefKind.None;

    /// <summary>Whether the expression calls a method, property or indexer that returns a reference, see ADR-0025.</summary>
    private static bool ReturnsReference(IOperation operation) => operation is
        IInvocationOperation { TargetMethod.RefKind: not RefKind.None } or IPropertyReferenceOperation { Property.RefKind: not RefKind.None };

    /// <summary>Whether the expression denotes a variable or a part of one, and not only a value.</summary>
    private bool IsPlace(IOperation operation) => operation switch
    {
        ILocalReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation or IArrayElementReferenceOperation or IConditionalAccessInstanceOperation => true,
        _ when ReturnsReference(operation) || _effects.IsLending(operation) => true,
        IFieldReferenceOperation { Instance: { } container } => container.Type?.TypeKind == TypeKind.Class || IsPlace(container),

        // The value of a property is a copy. Nothing can copy an owner or a struct with one, so using such a property borrows its field.
        IPropertyReferenceOperation { Property: var property } => !IsComputed(property) && _effects.IsMoved(property.Type),
        _ => false,
    };

    /// <summary>
    /// Whether <see cref="LowerPlace"/> finds a string where it is stored, also behind a property without accessor bodies, so that
    /// reading its characters needs no share.
    /// </summary>
    private bool IsTextPlace(IOperation operation) =>
        IsPlace(operation) || operation is IPropertyReferenceOperation { Instance: not null, Property: var property } && !IsComputed(property);

    /// <summary>Whether evaluating an expression changes nothing, so that a string which was loaded before is still in its place.</summary>
    private bool ChangesNothing(IOperation value) => value.DescendantsAndSelf().All(o => o is
        ILiteralOperation or ILocalReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation or IFieldReferenceOperation
        or IConversionOperation { OperatorMethod: null } or IUnaryOperation { OperatorMethod: null } or IBinaryOperation { OperatorMethod: null }
        || o is IPropertyReferenceOperation { Property: var property } && (IsLength(property) || _effects.FieldOf(property) is not null));

    /// <summary>
    /// Evaluates everything that is needed to access a place, but not the access itself. A value that is not in a
    /// variable gets a temporary one.
    /// </summary>
    private Place LowerPlace(IOperation operation)
    {
        switch (operation)
        {
            case { ConstantValue: { HasValue: true, Value: not null } }:
                return LowerCopy(operation); // A constant has a name, but no variable.

            case var _ when SpanTypes.HasForm(operation.Type):
                return LowerSpan(operation);

            case IPropertyReferenceOperation { Instance: { } span, Property: { IsIndexer: true, ContainingType: var container }, Arguments: [var position] } when SpanTypes.HasForm(container):
                return LowerElement(LowerSpan(span), span, position.Value);

            case var _ when _effects.IsLending(operation):
                return LowerLentPlace(operation);

            case IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ImplicitReceiver }:
                return _initialized;

            case var _ when SubsetTypes.IsThis(operation) && _this is { } self:
                return self;

            case IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance }:
                _sink.Unsupported("use of an object in its own constructor, other than of its fields", operation.Syntax.GetLocation());
                return NewTemporary(TypeOf(operation));

            case IFieldReferenceOperation { Instance: { } tuple, Field: var element } when SmallTypes.IsElement(operation):
                return ElementOf(LowerObject(tuple), SmallTypes.IndexOf(element), TypeOf(operation));

            case IFieldReferenceOperation { Instance: { } container, Field: var field }:
                return LowerField(container, field.OriginalDefinition);

            case var _ when ReturnsReference(operation):
                return LowerReturnedPlace(operation);

            case IPropertyReferenceOperation { Instance: { } container, Property: { IsIndexer: false } property }
                when !IsLength(property) && _effects.FieldOf(property) is { } field:
                var stored = LowerField(container, field);

                // Null never gets into a case of which the value has no '?', see ADR-0030, section 9. It is still checked.
                return SubsetTypes.IsContentOfCase(property) && TypeOf(stored) is { IsNullable: true } && !TypeOf(operation).IsNullable ? stored.NonNull(isTrusted: true) : stored;

            case IConditionalAccessInstanceOperation:
                return _accessed;

            case IArrayElementReferenceOperation { ArrayReference: var array, Indices: [var index] }:
                return LowerElement(LowerObject(array), array, index);

            case IPropertyReferenceOperation { Instance: { } text, Property: { IsIndexer: true, ContainingType.SpecialType: SpecialType.System_String }, Arguments: [var argument] }:
                return LowerElement(LowerIndexedText(text, [argument.Value]), text, argument.Value);

            case IImplicitIndexerReferenceOperation { Instance: var characters, IndexerSymbol: IPropertySymbol { ContainingType.SpecialType: SpecialType.System_String }, Argument: var position }:
                return LowerElement(LowerIndexedText(characters, Positions.NumbersOf(position)), characters, position);

            case ILocalReferenceOperation { Local: var local }:
                return LowerVariable(local, operation);

            case IParameterReferenceOperation { Parameter: var kept } when CapturedParameters.IsUse(operation):
                return _lambda is not null && _variables.TryGetValue(kept, out var alone) ? Variable(alone) : _this!.Value.Field(_symbols.GetField(kept));

            case IParameterReferenceOperation { Parameter: var parameter }:
                return LowerVariable(parameter, operation);

            default:
                var temporary = LowerCopy(operation);
                if (TypeOf(operation).IsOwner)
                {
                    _open.Add((temporary.Root, IsGuard: false));
                }

                return temporary;
        }
    }

    private Place LowerVariable(ISymbol variable, IOperation operation)
    {
        if (!_variables.TryGetValue(variable, out var local))
        {
            _sink.Unsupported($"use of '{variable.Name}', which another section of the switch declares", operation.Syntax.GetLocation());
            return NewTemporary(TypeOf(operation));
        }

        AddUseOfMatched(variable, operation);
        return Variable(local);
    }

    /// <summary>The place that the name of a variable stands for.</summary>
    private Place Variable(LocalId local) => _locals[local.Index].Type.IsReference ? new Place(local).Referent() : new Place(local);

    /// <summary>A place of which the expression uses a part or a method. An owner must have an object for that.</summary>
    private Place LowerObject(IOperation operation)
    {
        return AsObject(LowerPlace(operation), operation);
    }

    /// <param name="operation">The expression that <paramref name="place"/> comes from.</param>
    private Place AsObject(Place place, IOperation operation)
    {
        return TypeOf(place) is { IsNullable: true } ? place.NonNull(isAsserted: !_isOfLibrary && NullTest.IsAsserted(operation), isTrusted: IsTrusted(operation)) : place;
    }

    private Place LowerField(IOperation container, IFieldSymbol field) =>
        !SubsetTypes.IsThis(container) ? LowerObject(container).Field(ProgramSymbols.GetField(field)) // Also of an object that an initializer fills.
            : _fields is { } fields ? new Place(fields[field])
            : _lambda is not null && _variables.TryGetValue(field, out var captured) ? Variable(captured)
            : LowerObject(container).Field(ProgramSymbols.GetField(field));

    private Place LowerElement(Place elements, IOperation operation, IOperation index)
    {
        Check(elements.WithoutNonNull(), operation);
        if (Positions.FromEnd(index) is not { } fromEnd)
        {
            Guard(elements, operation, isItself: true, index);
            return elements.Element(ToLocal(LowerValue(index), MirType.Int32));
        }

        // C# reads the length of an array first, which fails for null. For a string or a collection it is a call after the number.
        Guard(elements, operation, isItself: true, fromEnd);
        var early = TypeOf(elements)!.IsText ? null : LengthOf();
        var number = LowerValue(fromEnd);
        var length = early ?? LengthOf();
        return elements.Element(ToLocal(Evaluate(MirType.Int32, new MirRvalue.Binary(MirBinaryOperator.Subtract, length, number)), MirType.Int32));

        MirOperand LengthOf() => Evaluate(MirType.Int32, new MirRvalue.LengthOf(elements), SpanOf(operation));
    }

    /// <summary>
    /// The value of an expression in a local that nothing else changes. The caller ends the temporary of a string, or of a struct with one
    /// or with an object.
    /// </summary>
    private Place LowerCopy(IOperation operation)
    {
        var type = TypeOf(operation);
        var local = ToLocal(LowerValue(operation), type, SpanOf(operation));
        if (_symbols.IsShared(type) || _symbols.IsMovedStruct(type))
        {
            _open.Add((local, IsGuard: false));
        }

        return new Place(local);
    }

    /// <param name="value">A result of <see cref="LowerValue"/>.</param>
    private LocalId ToLocal(MirOperand value, MirType type, SourceSpan? span = null)
    {
        switch (value)
        {
            case MirOperand.Copy { Place: { IsLocal: true } temporary }:
                return temporary.Root;
            case MirOperand.Move owner:
                return owner.Source;
            default:
                var constant = NewTemporary(type);
                Assign(constant, new MirRvalue.Use(value), span);
                return constant.Root;
        }
    }

    /// <summary>The caller ends the temporaries of the place after the last use of the reference.</summary>
    private MirRvalue LowerBorrow(IOperation operation, MirType reference)
    {
        var upcast = InterfaceObjects.FindUpcast(operation);
        var place = LowerPlace(upcast?.Operand ?? operation);
        ClassId? behind = upcast is null ? null : AddImplementer(upcast);
        bool isExclusive = reference.Kind == MirTypeKind.ExclusiveReference;
        if (isExclusive)
        {
            RequireWritable(place, operation);
        }

        if (!KeepsTypeArguments(behind is { } known ? MirType.Owner(known) : TypeOf(place), reference.Referent, operation))
        {
            return new MirRvalue.Borrow(NewTemporary(reference.Referent), isExclusive, IsLent: reference.IsLent);
        }

        // Nothing can store anything through a lent reference to the whole object.
        bool isWidened = reference.Referent.IsNullable && TypeOf(place) is { IsNullable: false };
        if (isWidened && isExclusive && !reference.IsLent)
        {
            Report(
                DiagnosticCodes.MayBeNull,
                $"'{operation.Syntax}' cannot be null, but null could be stored in it through this reference",
                operation);
        }

        return new MirRvalue.Borrow(ToReferent(place, reference, operation), isExclusive, isWidened, reference.IsLent, behind);
    }

    /// <summary>
    /// Whether a place is an object that something else owns, which the method can neither give away nor replace, see
    /// ADR-0025.
    /// </summary>
    private bool IsLentObject(Place place) =>
        place.WithoutNonNull().Path is [MirProjection.Referent] && _locals[place.Root.Index].Type.IsLent;

    private void ReportLentVariable(ILocalSymbol local, string restriction, IOperation operation) =>
        Report(DiagnosticCodes.MoveOutOfBorrow, $"'{local.Name}' refers to a lent object, so {restriction}", operation);

    /// <summary>Lets a variable with a lent object move on to a part of that object, see ADR-0025.</summary>
    private void LowerMoveOn(ISimpleAssignmentOperation assignment, ILocalSymbol local)
    {
        // Also in the object of which a part is taken: n = (b ? n : m)!.Next.
        if (assignment.Value.DescendantsAndSelf().FirstOrDefault(o => o is IConditionalOperation or ICoalesceOperation
                && _effects.IsOwner(o.Type) && _effects.Classify(o) is Handover.Lends or Handover.LendsShared) is { } conditional)
        {
            _sink.Unsupported("a conditional expression that lends an object", conditional.Syntax.GetLocation());
            return;
        }

        if (!IsPartOf(assignment.Value, local))
        {
            ReportLentVariable(local, "it can only move on to a part of that object", assignment.Value);
            return;
        }

        int mark = _open.Count;
        var reference = _variables[local];
        var type = _locals[reference.Index].Type;
        var place = LowerPlace(assignment.Value);
        if (!KeepsTypeArguments(TypeOf(place), type.Referent, assignment.Value))
        {
            // Reported.
        }
        else if (type.Referent.IsNullable != TypeOf(place) is { IsNullable: true })
        {
            _sink.Unsupported(
                $"moving '{local.Name}' on to a part that {(type.Referent.IsNullable ? "cannot" : "can")} be null; declare it with the type of that part",
                assignment.Syntax.GetLocation());
        }
        else
        {
            _current.Statements.Add(new MirStatement.Rebind(reference, place, SpanOf(assignment.Value)));
        }

        EndTemporaries(mark);

        bool IsPartOf(IOperation value, ILocalSymbol local) => value switch
        {
            IConversionOperation { IsImplicit: true, Operand: var operand } => IsPartOf(operand, local),
            IFieldReferenceOperation { Instance: { } container } => IsItselfOrPart(container, local),
            IPropertyReferenceOperation { Instance: { } container, Property: var property }
                when _effects.FieldOf(property) is not null => IsItselfOrPart(container, local),
            _ => false,
        };

        bool IsItselfOrPart(IOperation value, ILocalSymbol local) =>
            value is ILocalReferenceOperation { Local: var variable } && SymbolEqualityComparer.Default.Equals(variable, local) || IsPartOf(value, local);
    }

    /// <summary>
    /// The place as a reference of this type sees it. C# does not check for null here, so a claim in the source is not
    /// enough.
    /// </summary>
    private Place ToReferent(Place place, MirType reference, IOperation operation) =>
        !reference.Referent.IsNullable && TypeOf(place) is { IsNullable: true } ? place.NonNull(isReferenced: true, isTrusted: IsTrusted(operation)) : place;

    /// <summary>
    /// Whether the library says with <c>!</c> that an expression has an object. There this is a proof, because the library
    /// keeps track of the slots that have an element. The native program still checks it, see ADR-0021.
    /// </summary>
    private bool IsTrusted(IOperation operation) => _isOfLibrary && NullTest.IsAsserted(operation);

    /// <summary>Lets a reference move on to a part of what it refers to. Validation checked where the new place starts.</summary>
    private void LowerRebind(ISimpleAssignmentOperation assignment)
    {
        int mark = _open.Count;
        var reference = LowerPlace(assignment.Target).Root;
        var type = _locals[reference.Index].Type;
        var place = LowerPlace(assignment.Value);
        if (type.Referent.IsNullable && TypeOf(place) is { IsNullable: false })
        {
            _sink.Unsupported("assignment of a reference to a place that cannot be null to one that can", assignment.Syntax.GetLocation());
        }

        if (KeepsTypeArguments(TypeOf(place), type.Referent, assignment.Value))
        {
            _current.Statements.Add(new MirStatement.Rebind(reference, ToReferent(place, type, assignment.Value), SpanOf(assignment.Value)));
        }

        EndTemporaries(mark);
    }

    /// <summary>
    /// C# protects a variable that <c>in</c> or <c>ref readonly</c> refers to, but not the object or array that this
    /// refers to in turn. SafeSharp protects them as well, see ADR-0009.
    /// </summary>
    /// <param name="note">What to add to the message.</param>
    /// <param name="called">The method that would change it, if that is the reason.</param>
    /// <returns>Whether the place can be changed. If not, an error is reported, here or before.</returns>
    private bool RequireWritable(Place place, IOperation operation, string change = "changed", string note = "", IMethodSymbol? called = null)
    {
        var root = _locals[place.Root.Index];
        if (!place.IsReferent || root.Type.Kind != MirTypeKind.SharedReference)
        {
            return true;
        }

        if (_reportedAsShared.Any(v => _variables.TryGetValue(v, out var variable) && variable == place.Root) || _reportedResults.Contains(place.Root))
        {
            return false;
        }

        // The declaration of an interface of the program can promise that a method changes nothing, see ADR-0034.
        string? contract = called is not null && MethodEffects.LacksPure(called) && !StandardLibrary.IsInterfaceForThreads(called.ContainingType)
            ? $"'{called.ContainingType.Name}.{called.Name}'"
            : null;
        string reason = (root.Name, _sharedResults.GetValueOrDefault(place.Root)) switch
        {
            ({ } name, _) when contract is not null => $"'{name}' is a shared reference, and {contract} can change its object; if it does not, declare it in the interface with '[Pure]' of System.Diagnostics.Contracts, otherwise use 'ref' instead of 'in' or 'ref readonly'",
            ({ } name, _) when root.Type.IsLent && IsLentToLambda(place) => $"'{name}' is a parameter of a '{_lambda!.Type.Name}', which only looks at its objects",
            ({ } name, _) when Sequences.IsIterator(_method) && _method.Parameters.Any(p => p.Name == name) =>
                $"an iterator only borrows its objects, so its caller still has '{name}'; change the object before or after the loop, or make the iterator a method of its class",
            ({ } name, _) when root.Kind == MirLocalKind.Parameter && _method.Parameters.Any(p => p.Name == name && IsLentParameter(p)) => $"'{name}' is only lent for the comparison",
            ({ } name, _) => $"'{name}' is a shared reference; use 'ref' instead of 'in' or 'ref readonly'",
            (_, { } call) when !root.Type.IsLent && change == "moved from" => $"'{call.Syntax}' returns a shared reference; use the value in place, or through a 'ref readonly' variable",
            (_, { } call) when !root.Type.IsLent => $"'{call.Syntax}' returns a shared reference; use 'ref' instead of 'ref readonly'"
                + (HasSharedParameter(call) ? ", and instead of 'in' for its parameters" : ""),
            (_, { } call) => $"'{call.Syntax}' lends its object here only for reading",
            _ => "it is reached through a shared reference",
        };
        if (contract is not null && root.Name is null)
        {
            note += $"; if {contract} changes nothing, declare it in the interface with '[Pure]' of System.Diagnostics.Contracts";
        }

        Report(DiagnosticCodes.SharedMutation, $"'{operation.Syntax}' cannot be {change} here, because {reason}{note}", operation);
        return false;

        // C# does not let a method return a reference that allows changes to what it can only read.
        static bool HasSharedParameter(IOperation call) =>
            (call switch
            {
                IInvocationOperation invocation => invocation.TargetMethod.Parameters,
                IPropertyReferenceOperation reference => reference.Property.Parameters,
                _ => [],
            }).Any(p => p.RefKind is RefKind.In or RefKind.RefReadOnlyParameter);
    }

    /// <summary>
    /// Checks indexes and owners now, where C# does so before it evaluates more. C# loads the last object on the way to a
    /// place early, but only looks into it when it accesses the place. So it notices null later there, and the caller
    /// passes the place of the owner instead.
    /// </summary>
    private void Check(Place place, IOperation operation)
    {
        if (place.IsChecked)
        {
            _current.Statements.Add(new MirStatement.Check(place, SpanOf(operation)));
        }
    }

    /// <summary>
    /// C# loads the object or array that contains a place before it evaluates the following expressions. If one of them
    /// replaced this object, MIR would use the new one. A shared loan turns that into an error.
    /// </summary>
    /// <param name="isItself">Whether C# also loads the object that the place itself holds.</param>
    private void Guard(Place place, IOperation operation, bool isItself, params IEnumerable<IOperation?> following) =>
        Guard(place, operation, isItself, owner => following.Any(f => f is not null && _effects.MayReplaceOwner(f, t => _symbols.CanContain(_arguments.Apply(t), owner))));

    /// <param name="isNeeded">Whether something can replace an object of a type before the last use of the place.</param>
    private void Guard(Place place, IOperation operation, bool isItself, Func<MirType, bool> isNeeded)
    {
        for (int length = isItself ? place.Path.Length : place.Path.Length - 1; length >= 0; length--)
        {
            var container = place.Prefix(length);
            if (TypeOf(container) is { IsOwner: true } owner && container.WithoutNonNull() == container)
            {
                if (!isNeeded(owner))
                {
                    return;
                }

                var guard = NewTemporary(MirType.Hold);
                Assign(guard, new MirRvalue.Hold(container), SpanOf(operation));
                _open.Add((guard.Root, IsGuard: true));
                return;
            }
        }
    }

    private void EndGuards(int mark)
    {
        for (int i = _open.Count - 1; i >= mark; i--)
        {
            if (_open[i].IsGuard)
            {
                End(_open[i].Local);
                _open.RemoveAt(i);
            }
        }
    }

    private void EndTemporaries(int mark)
    {
        for (int i = _open.Count - 1; i >= mark; i--)
        {
            End(_open[i].Local);
        }

        _open.RemoveRange(mark, _open.Count - mark);
    }

    /// <summary>Extends the temporaries of an expression to the end of the current scope.</summary>
    private void KeepTemporaries(int mark)
    {
        _scopes[^1].AddRange(_open.Skip(mark).Select(o => o.Local));
        _open.RemoveRange(mark, _open.Count - mark);
    }
}
