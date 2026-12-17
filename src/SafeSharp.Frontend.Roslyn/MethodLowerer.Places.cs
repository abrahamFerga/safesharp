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

    /// <summary>Whether accessing the property calls a method of the program. Other properties are fields.</summary>
    private static bool IsComputed(IPropertySymbol property) => property.ContainingType.SpecialType != SpecialType.System_String
        && SubsetTypes.BackingField(property.OriginalDefinition) is null;

    /// <summary>Whether the expression denotes a variable or a part of one, and not only a value.</summary>
    private static bool IsPlace(IOperation operation) => operation switch
    {
        ILocalReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation or IArrayElementReferenceOperation => true,
        IFieldReferenceOperation { Instance: { } container } => container.Type?.TypeKind == TypeKind.Class || IsPlace(container),

        // The value of a property is a copy. Nothing can copy an owner, so using such a property borrows its field.
        IPropertyReferenceOperation { Property: var property } => !IsComputed(property) && SubsetTypes.IsOwner(property.Type),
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
            case { ConstantValue.HasValue: true }:
                return LowerCopy(operation); // A constant has a name, but no variable.

            case IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ImplicitReceiver }:
                return _initialized;

            case IInstanceReferenceOperation when _this is { } self:
                return self;

            case IInstanceReferenceOperation:
                _sink.Unsupported("use of an object in its own constructor, other than of its fields", operation.Syntax.GetLocation());
                return NewTemporary(TypeOf(operation));

            case IFieldReferenceOperation { Instance: { } container, Field: var field }:
                return LowerField(container, field.OriginalDefinition);

            case IPropertyReferenceOperation { Instance: { } container, Property: { IsIndexer: false } property }
                when !IsLength(property) && SubsetTypes.BackingField(property.OriginalDefinition) is { } field:
                return LowerField(container, field);

            case IArrayElementReferenceOperation { ArrayReference: var array, Indices: [var index] }:
                return LowerElement(LowerPlace(array), array, index);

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

        return _locals[local.Index].Type.IsReference ? new Place(local).Referent() : new Place(local);
    }

    private Place LowerField(IOperation container, IFieldSymbol field) =>
        _fields is { } fields && container is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance }
            ? new Place(fields[field])
            : LowerPlace(container).Field(_symbols.GetField(field));

    private Place LowerElement(Place elements, IOperation operation, IOperation index)
    {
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

        return new MirRvalue.Borrow(place, isExclusive);
    }

    /// <summary>
    /// C# protects a variable that <c>in</c> refers to, but not the object or array that this refers to in turn.
    /// </summary>
    private void RequireWritable(Place place, IOperation operation)
    {
        if (place.IsReferent && _locals[place.Root.Index] is { Type.Kind: MirTypeKind.SharedReference, Name: { } name })
        {
            Report(
                DiagnosticCodes.SharedMutation,
                $"'{operation.Syntax}' cannot be changed here, because '{name}' is a shared reference; use 'ref' instead of 'in'",
                operation);
        }
    }

    /// <summary>Checks the index of a place now, where C# does so before it evaluates more.</summary>
    private void CheckIndex(Place place, IOperation operation)
    {
        if (place.Indexes.Any())
        {
            _current.Statements.Add(new MirStatement.CheckIndex(place, SpanOf(operation)));
        }
    }

    /// <summary>
    /// C# loads the object or array that contains a place before it evaluates the following expressions. If one of them
    /// replaced this object, MIR would use the new one. A shared loan turns that into an error.
    /// </summary>
    /// <param name="isItself">Whether C# also loads the object that the place itself holds.</param>
    private void Guard(Place place, IOperation operation, bool isItself, params IEnumerable<IOperation?> following)
    {
        if (!following.Any(f => f is not null && _symbols.Effects.MayReplaceOwner(f)))
        {
            return;
        }

        for (int length = isItself ? place.Path.Length : place.Path.Length - 1; length >= 0; length--)
        {
            var container = new Place(place.Root, [.. place.Path.Take(length)]);
            if (TypeOf(container) is { IsOwner: true } type)
            {
                var guard = NewTemporary(MirType.Reference(type, isExclusive: false));
                Assign(guard, new MirRvalue.Borrow(container, IsExclusive: false), SpanOf(operation));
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
