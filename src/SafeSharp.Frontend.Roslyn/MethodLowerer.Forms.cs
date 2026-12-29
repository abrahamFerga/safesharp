using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Short forms of C# for what other code also says, see ADR-0047.</summary>
internal sealed partial class MethodLowerer
{
    /// <summary>The object before the innermost <c>?.</c> that is being lowered. It is not null.</summary>
    private Place _accessed;

    /// <summary>Evaluates each object of a chain of <c>?.</c> once, and what follows only if none of them is null.</summary>
    /// <param name="whenNull">Where to go if one is.</param>
    /// <param name="lowerResult">Lowers the last expression of the chain.</param>
    private void LowerAccess(IConditionalAccessOperation access, BlockId whenNull, Action<IOperation> lowerResult)
    {
        int mark = _open.Count;
        var outer = _accessed;
        while (true)
        {
            var place = LowerPlace(access.Operation);
            if (TypeOf(place) is { IsNullable: true })
            {
                var missing = NewBlock();
                var present = NewBlock();
                Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, new MirRvalue.IsNull(place), SpanOf(access.Operation)), missing.Id, present.Id));
                _current = missing;
                foreach (var (temporary, _) in _open.Skip(mark).Reverse())
                {
                    End(temporary);
                }

                Terminate(new MirTerminator.Goto(whenNull));
                _current = present;
                place = place.NonNull();
            }
            else if (SmallTypes.IsNullable(access.Operation.Type))
            {
                var missing = NewBlock();
                var present = NewBlock();
                Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, new MirRvalue.Use(new MirOperand.Copy(HasValue(place))), SpanOf(access.Operation)), present.Id, missing.Id));
                _current = missing;
                foreach (var (temporary, _) in _open.Skip(mark).Reverse())
                {
                    End(temporary);
                }

                Terminate(new MirTerminator.Goto(whenNull));
                _current = present;

                // C# goes on with a copy of the value.
                var type = ElementType(TypeOf(place)!, 0);
                place = new Place(ToLocal(Duplicate(StoredValue(place), type), type));
                if (_symbols.IsReleased(type))
                {
                    _open.Add((place.Root, IsGuard: false));
                }
            }
            else
            {
                Check(place, access.Operation);
            }

            _accessed = place;
            if (access.WhenNotNull is not IConditionalAccessOperation next)
            {
                break;
            }

            access = next;
        }

        lowerResult(access.WhenNotNull);
        EndTemporaries(mark);
        _accessed = outer;
    }

    private MirOperand LowerAccess(IConditionalAccessOperation access, MirType type, Func<MirType, MirOperand> lowerWhenNull)
    {
        var result = NewTemporary(type);
        var missing = NewBlock();
        var join = NewBlock();
        LowerAccess(access, missing.Id, value => Assign(
            result,
            new MirRvalue.Use(IsNullable(type) ? Adapt(LowerValue(value), TypeOf(value), type, value) : LowerValue(value, type)),
            SpanOf(value)));
        GoTo(join);
        _current = missing;
        Assign(result, new MirRvalue.Use(lowerWhenNull(type)), SpanOf(access));
        GoTo(join);
        _current = join;
        return Read(result, type);
    }

    /// <summary>The place is evaluated once, and the value only if there is null.</summary>
    private void LowerCoalesceAssignment(ICoalesceAssignmentOperation assignment)
    {
        if (assignment.Target is ILocalReferenceOperation { Local: var local } && _effects.IsLentLocal(local))
        {
            ReportLentVariable(local, "it cannot get an object of its own", assignment);
            return;
        }

        int mark = _open.Count;
        var target = LowerPlace(assignment.Target);
        RequireWritable(target, assignment.Target);
        if (TypeOf(target) is not { IsNullable: true })
        {
            _sink.Unsupported($"'??=' for '{assignment.Target.Syntax}', which cannot be null", assignment.Syntax.GetLocation());
            EndTemporaries(mark);
            return;
        }

        Guard(target, assignment.Target, isItself: false, assignment.Value);
        var missing = NewBlock();
        var present = NewBlock();
        var join = NewBlock();
        Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, new MirRvalue.IsNull(target), SpanOf(assignment.Target)), missing.Id, present.Id));

        _current = present;
        foreach (var (temporary, isGuard) in _open.Skip(mark).Reverse())
        {
            if (isGuard)
            {
                End(temporary);
            }
        }

        GoTo(join);
        _current = missing;
        var value = LowerValue(assignment.Value, TypeOf(target)!);
        EndGuards(mark);
        Store(target, value, SpanOf(assignment.Target));
        GoTo(join);
        _current = join;
        EndTemporaries(mark);
    }

    /// <summary>A new array, or a new list that has room for exactly these elements, as in .NET.</summary>
    private MirOperand LowerCollection(ICollectionExpressionOperation collection)
    {
        var type = TypeOf(collection);
        if (type.Kind == MirTypeKind.Array)
        {
            return type.Element == MirType.String ? LowerTextArray(type, collection.Elements, collection)
                : LowerArray(type, MirOperand.ConstInt32(collection.Elements.Length), collection.Elements, collection);
        }

        if (StandardLibrary.CreatorsOf((INamedTypeSymbol)_arguments.Apply(collection.Type!)) is not [var constructor, var add])
        {
            throw Unexpected($"a collection expression of type '{collection.Type}'");
        }

        var list = new Place(ToLocal(Call(collection, constructor, [MirOperand.ConstInt32(collection.Elements.Length)])!, type));
        foreach (var element in collection.Elements)
        {
            var value = LowerValue(element, ToMirType(add.Parameters[0].Type));
            Call(element, add, [BorrowReceiver(list, add, collection), value]);
        }

        return Read(list, type);
    }

    /// <summary>
    /// <c>text[a..b]</c>. C# evaluates the string and the numbers before the length. If the start is outside of the string, the slice is as
    /// well, whatever the subtraction gives.
    /// </summary>
    private MirOperand LowerTextRange(IImplicitIndexerReferenceOperation slice, IRangeOperation range)
    {
        int mark = _open.Count;
        var span = SpanOf(slice);
        var source = LowerIndexedText(slice.Instance, Positions.NumbersOf(range));
        Check(source.WithoutNonNull(), slice.Instance);
        var first = range.LeftOperand is { } left ? LowerValue(Positions.NumberOf(left)) : MirOperand.ConstInt32(0);
        var last = range.RightOperand is { } right ? LowerValue(Positions.NumberOf(right)) : null;
        var length = Evaluate(MirType.Int32, new MirRvalue.LengthOf(source), span);
        var start = FromEnd(range.LeftOperand, first);
        var end = last is null ? length : FromEnd(range.RightOperand, last);
        return Join(mark, [new MirPiece.Slice(source, start, Subtract(end, start))], span);

        MirOperand FromEnd(IOperation? position, MirOperand number) => Positions.FromEnd(position) is null ? number : Subtract(length, number);

        MirOperand Subtract(MirOperand from, MirOperand number) => Evaluate(MirType.Int32, new MirRvalue.Binary(MirBinaryOperator.Subtract, from, number));
    }

    /// <summary>The value of a <c>static readonly</c> field, calculated here. Validation checks that nothing can tell when.</summary>
    private MirOperand LowerConstantField(IFieldSymbol field) =>
        LowerValue(ConstantFields.ValueOf(field, _symbols.Effects.Compilation), ToMirType(field.Type));
}
