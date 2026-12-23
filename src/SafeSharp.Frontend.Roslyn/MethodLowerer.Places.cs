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
    private static bool IsComputed(IPropertySymbol property) => property.ContainingType.SpecialType != SpecialType.System_String
        && SubsetTypes.BackingField(property.OriginalDefinition) is null
        && property.RefKind == RefKind.None;

    /// <summary>Whether the expression calls a method, property or indexer that returns a reference, see ADR-0025.</summary>
    private static bool ReturnsReference(IOperation operation) => operation is
        IInvocationOperation { TargetMethod.RefKind: not RefKind.None } or IPropertyReferenceOperation { Property.RefKind: not RefKind.None };

    /// <summary>Whether the expression denotes a variable or a part of one, and not only a value.</summary>
    private bool IsPlace(IOperation operation) => operation switch
    {
        ILocalReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation or IArrayElementReferenceOperation => true,
        _ when ReturnsReference(operation) || _effects.IsLending(operation) => true,
        IFieldReferenceOperation { Instance: { } container } => container.Type?.TypeKind == TypeKind.Class || IsPlace(container),

        // The value of a property is a copy. Nothing can copy an owner, so using such a property borrows its field.
        IPropertyReferenceOperation { Property: var property } => !IsComputed(property) && _effects.IsOwner(property.Type),
        _ => false,
    };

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

            case var _ when _effects.IsLending(operation):
                return LowerLentPlace(operation);

            case IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ImplicitReceiver }:
                return _initialized;

            case IInstanceReferenceOperation when _this is { } self:
                return self;

            case IInstanceReferenceOperation:
                _sink.Unsupported("use of an object in its own constructor, other than of its fields", operation.Syntax.GetLocation());
                return NewTemporary(TypeOf(operation));

            case IFieldReferenceOperation { Instance: { } container, Field: var field }:
                return LowerField(container, field.OriginalDefinition);

            case var _ when ReturnsReference(operation):
                return LowerReturnedPlace(operation);

            case IPropertyReferenceOperation { Instance: { } container, Property: { IsIndexer: false } property }
                when !IsLength(property) && SubsetTypes.BackingField(property.OriginalDefinition) is { } field:
                return LowerField(container, field);

            case IArrayElementReferenceOperation { ArrayReference: var array, Indices: [var index] }:
                return LowerElement(LowerObject(array), array, index);

            case IPropertyReferenceOperation { Instance: { } text, Property: { IsIndexer: true, ContainingType.SpecialType: SpecialType.System_String }, Arguments: [var argument] }:
                return LowerElement(LowerCopy(text), text, argument.Value);

            case ILocalReferenceOperation { Local: var local }:
                return LowerVariable(local, operation);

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

        return Variable(local);
    }

    /// <summary>The place that the name of a variable stands for.</summary>
    private Place Variable(LocalId local) => _locals[local.Index].Type.IsReference ? new Place(local).Referent() : new Place(local);

    /// <summary>A place of which the expression uses a part or a method. An owner must have an object for that.</summary>
    private Place LowerObject(IOperation operation)
    {
        var place = LowerPlace(operation);
        return TypeOf(place) is { IsNullable: true } ? place.NonNull(NullTest.IsAsserted(operation)) : place;
    }

    private Place LowerField(IOperation container, IFieldSymbol field) =>
        _fields is { } fields && container is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance }
            ? new Place(fields[field])
            : LowerObject(container).Field(ProgramSymbols.GetField(field));

    private Place LowerElement(Place elements, IOperation operation, IOperation index)
    {
        Check(elements.WithoutNonNull(), operation);
        Guard(elements, operation, isItself: true, index);
        return elements.Element(ToLocal(LowerValue(index), MirType.Int32));
    }

    /// <summary>The value of an expression in a local that nothing else changes.</summary>
    private Place LowerCopy(IOperation operation) => new(ToLocal(LowerValue(operation), TypeOf(operation)));

    /// <param name="value">A result of <see cref="LowerValue"/>.</param>
    private LocalId ToLocal(MirOperand value, MirType type)
    {
        switch (value)
        {
            case MirOperand.Copy { Place: { IsLocal: true } temporary }:
                return temporary.Root;
            case MirOperand.Move owner:
                return owner.Source;
            default:
                var constant = NewTemporary(type);
                Assign(constant, new MirRvalue.Use(value));
                return constant.Root;
        }
    }

    /// <summary>The caller ends the temporaries of the place after the last use of the reference.</summary>
    private MirRvalue LowerBorrow(IOperation operation, MirType reference)
    {
        var place = LowerPlace(operation);
        bool isExclusive = reference.Kind == MirTypeKind.ExclusiveReference;
        if (isExclusive)
        {
            RequireWritable(place, operation);
        }

        RequireSameArguments(TypeOf(place), reference.Referent, operation);

        // Nothing can store anything through a lent reference to the whole object.
        bool isWidened = reference.Referent.IsNullable && TypeOf(place) is { IsNullable: false };
        if (isWidened && isExclusive && !reference.IsLent)
        {
            Report(
                DiagnosticCodes.MayBeNull,
                $"'{operation.Syntax}' cannot be null, but null could be stored in it through this reference",
                operation);
        }

        return new MirRvalue.Borrow(ToReferent(place, reference), isExclusive, isWidened, reference.IsLent);
    }

    /// <summary>
    /// Reports an object whose type arguments include null where others exclude it, or the reverse. C# only warns, and then
    /// null could get to a place that excludes it, see ADR-0021. Whether the object itself can be null is checked elsewhere.
    /// </summary>
    /// <param name="actual">Null after a reported error.</param>
    private void RequireSameArguments(MirType? actual, MirType needed, IOperation operation)
    {
        if (actual is null || WithoutNull(actual) == WithoutNull(needed))
        {
            return;
        }

        Report(
            DiagnosticCodes.MayBeNull,
            $"'{operation.Syntax}' has the type '{Show(actual)}' where '{Show(needed)}' is needed; the '?' of a type argument cannot change, "
                + "because null could then be stored where the other type excludes it",
            operation);

        static MirType WithoutNull(MirType type) => type.IsNullable ? type.Element! : type;

        string Show(MirType type) => type switch
        {
            { IsNullable: true } => Show(type.Element!) + "?",
            { Kind: MirTypeKind.Array } => Show(type.Element!) + "[]",
            { Kind: MirTypeKind.Owner or MirTypeKind.Struct } => _symbols.Classes[type.Class.Index].Name,
            _ => type.ToString(),
        };
    }

    /// <summary>
    /// Whether a place is an object that something else owns, which the method can neither give away nor replace, see
    /// ADR-0025.
    /// </summary>
    private bool IsLentObject(Place place) =>
        place.Path is [MirProjection.Referent] or [MirProjection.Referent, MirProjection.NonNull] && _locals[place.Root.Index].Type.IsLent;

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
        RequireSameArguments(TypeOf(place), type.Referent, assignment.Value);
        if (type.Referent.IsNullable != TypeOf(place) is { IsNullable: true })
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

        static bool IsPartOf(IOperation value, ILocalSymbol local) => value switch
        {
            IConversionOperation { IsImplicit: true, Operand: var operand } => IsPartOf(operand, local),
            IFieldReferenceOperation { Instance: { } container } => IsItselfOrPart(container, local),
            IPropertyReferenceOperation { Instance: { } container, Property: var property }
                when SubsetTypes.BackingField(property.OriginalDefinition) is not null => IsItselfOrPart(container, local),
            _ => false,
        };

        static bool IsItselfOrPart(IOperation value, ILocalSymbol local) =>
            value is ILocalReferenceOperation { Local: var variable } && SymbolEqualityComparer.Default.Equals(variable, local) || IsPartOf(value, local);
    }

    /// <summary>
    /// The place as a reference of this type sees it. C# does not check for null here, so a claim in the source is not
    /// enough.
    /// </summary>
    private Place ToReferent(Place place, MirType reference) =>
        !reference.Referent.IsNullable && TypeOf(place) is { IsNullable: true } ? place.NonNull(isReferenced: true) : place;

    /// <summary>Lets a reference move on to a part of what it refers to. Validation checked where the new place starts.</summary>
    private void LowerRebind(ISimpleAssignmentOperation assignment)
    {
        int mark = _open.Count;
        var reference = LowerPlace(assignment.Target).Root;
        var type = _locals[reference.Index].Type;
        var place = LowerPlace(assignment.Value);
        RequireSameArguments(TypeOf(place), type.Referent, assignment.Value);
        if (type.Referent.IsNullable && TypeOf(place) is { IsNullable: false })
        {
            _sink.Unsupported("assignment of a reference to a place that cannot be null to one that can", assignment.Syntax.GetLocation());
        }

        _current.Statements.Add(new MirStatement.Rebind(reference, ToReferent(place, type), SpanOf(assignment.Value)));
        EndTemporaries(mark);
    }

    /// <summary>
    /// C# protects a variable that <c>in</c> or <c>ref readonly</c> refers to, but not the object or array that this
    /// refers to in turn. SafeSharp protects them as well, see ADR-0009.
    /// </summary>
    /// <returns>Whether the place can be changed. If not, an error is reported, here or before.</returns>
    private bool RequireWritable(Place place, IOperation operation, string change = "changed")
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

        string reason = (root.Name, _sharedResults.GetValueOrDefault(place.Root)) switch
        {
            ({ } name, _) => $"'{name}' is a shared reference; use 'ref' instead of 'in' or 'ref readonly'",
            (_, { } call) when !root.Type.IsLent => $"'{call.Syntax}' returns a shared reference; use 'ref' instead of 'ref readonly'"
                + (HasSharedParameter(call) ? ", and instead of 'in' for its parameters" : ""),
            (_, { } call) => $"'{call.Syntax}' lends its object here only for reading",
            _ => "it is reached through a shared reference",
        };
        Report(DiagnosticCodes.SharedMutation, $"'{operation.Syntax}' cannot be {change} here, because {reason}", operation);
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
    private void Guard(Place place, IOperation operation, bool isItself, params IEnumerable<IOperation?> following)
    {
        if (!following.Any(f => f is not null && _effects.MayReplaceOwner(f)))
        {
            return;
        }

        for (int length = isItself ? place.Path.Length : place.Path.Length - 1; length >= 0; length--)
        {
            var container = place.Prefix(length);
            if (TypeOf(container) is { IsOwner: true } && container.WithoutNonNull() == container)
            {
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
