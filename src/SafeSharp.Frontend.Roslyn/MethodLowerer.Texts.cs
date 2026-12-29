using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Strings that are created at run time, see ADR-0027.</summary>
internal sealed partial class MethodLowerer
{
    /// <summary>
    /// The operands of a chain of <c>+</c>, or the parts of an interpolated string, also inside each other. C# evaluates them from
    /// left to right and then creates one string.
    /// </summary>
    private static IEnumerable<TextPart> PartsOf(IOperation text)
    {
        // Without recursion, because a chain can be long.
        var pending = new Stack<TextPart>([new TextPart(text)]);
        while (pending.TryPop(out var part))
        {
            var parts = part switch
            {
                { Value.ConstantValue.HasValue: true } or { AlignmentClause: not null } or { FormatClause: not null } => null,
                { Value: IBinaryOperation } => TextOperands.Find(part.Value)?.Select(o => new TextPart(o)),
                { Value: IInterpolatedStringOperation interpolated } => interpolated.Parts.Select(p => p switch
                {
                    IInterpolatedStringTextOperation { Text: var literal } => new TextPart(literal),
                    IInterpolationOperation hole => new TextPart(hole.Expression, hole.Alignment, hole.FormatString),
                    _ => throw Unexpected($"{p.Kind} in an interpolated string"),
                }),
                _ => null,
            };
            if (parts is null)
            {
                yield return part;
            }
            else
            {
                foreach (var next in parts.Reverse())
                {
                    pending.Push(next);
                }
            }
        }
    }

    /// <summary>The values that together are a text. The caller ends the temporaries after it has read them.</summary>
    private MirOperand[] LowerTexts(IOperation text)
    {
        MirOperand[] values = [.. PartsOf(text).Select(part =>
        {
            if (LowerFormatted(part) is { } formatted)
            {
                return KeepText(formatted);
            }

            if (NullTest.IsNull(part.Value))
            {
                return new MirOperand.ConstString("");
            }

            var type = TypeOf(part.Value);
            if (type.IsFloating)
            {
                return KeepText(LowerFloatText(LowerValue(part.Value), part.Value, FloatFormats.Shortest));
            }

            return ConvertTo(LowerForReading(part.Value), type, type == MirType.Char ? type : Promote(type));
        })];
        return values is [] ? [new MirOperand.ConstString("")] : values;
    }

    /// <summary>A new string for a part that has an alignment or a format or is a nullable value, or null for any other, see ADR-0043.</summary>
    private MirOperand? LowerFormatted(TextPart part)
    {
        var value = part.Value;
        bool isOptional = SmallTypes.IsNullable(value.Type) && !NullTest.IsNull(value);
        if (part is { Alignment: 0, Format: null or "" } && !isOptional)
        {
            return null;
        }

        var text = isOptional ? LowerOptional() : SubsetTypes.IsFloating(value.Type) || part.Format is { Length: > 0 } ? TextOf(LowerValue(value)) : LowerJoin(value);
        return part.Alignment == 0 ? text
            : Call(value, StandardLibrary.FindInternal("Pieces", "Align"), [text, MirOperand.ConstInt32(part.Alignment)]);

        // Null is an empty text.
        MirOperand LowerOptional()
        {
            var optional = new Place(ToLocal(LowerValue(value), TypeOf(value)));
            var result = NewTemporary(MirType.String);
            var whenPresent = NewBlock();
            var whenNull = NewBlock();
            var join = NewBlock();
            Terminate(new MirTerminator.CondBranch(new MirOperand.Copy(HasValue(optional)), whenPresent.Id, whenNull.Id));
            _current = whenPresent;
            Assign(result, new MirRvalue.Use(TextOf(new MirOperand.Copy(StoredValue(optional)))));
            GoTo(join);
            _current = whenNull;
            Assign(result, new MirRvalue.Use(new MirOperand.ConstString("")));
            GoTo(join);
            _current = join;
            return Read(result, MirType.String);
        }

        MirOperand TextOf(MirOperand number)
        {
            var type = SmallTypes.Underlying(value.Type)!;
            if (SubsetTypes.IsFloating(type))
            {
                return LowerFloatText(number, value, part.Format is { } digits ? FloatFormats.DigitsOf(digits)!.Value : FloatFormats.Shortest);
            }

            if (part.Format is { Length: > 0 } format)
            {
                return Call(value, StandardLibrary.FindFormatter(type), [number, Fit(new MirOperand.ConstString(format), MirType.String, MirType.Nullable(MirType.String), value)])!;
            }

            var mirType = ToMirType(type);
            return Join(_open.Count, [new MirPiece.Value(ConvertTo(number, mirType, mirType == MirType.Char ? mirType : Promote(mirType)))]);
        }
    }

    /// <summary>The text of a floating-point number, which the library creates, see ADR-0044.</summary>
    /// <param name="operation">Where the number comes from. It can be nullable.</param>
    private MirOperand LowerFloatText(MirOperand number, IOperation operation, int digits) => digits == FloatFormats.Shortest
        ? Call(operation, StandardLibrary.FloatText(SmallTypes.Underlying(operation.Type)!), [number])!
        : Call(operation, StandardLibrary.FixedFloatText, [ConvertTo(number, UnderlyingType(TypeOf(operation)), MirType.Double), MirOperand.ConstInt32(digits)])!;

    /// <summary>Keeps a new string in a temporary, which the caller ends.</summary>
    private MirOperand KeepText(MirOperand text)
    {
        var local = ToLocal(text, MirType.String);
        _open.Add((local, IsGuard: false));
        return new MirOperand.Copy(new Place(local));
    }

    private IEnumerable<MirPiece> LowerPieces(IOperation text) => LowerTexts(text).Select(v => new MirPiece.Value(v));

    private MirOperand LowerJoin(IOperation text)
    {
        int mark = _open.Count;
        return Join(mark, LowerPieces(text));
    }

    /// <summary>Creates a string and ends the temporaries since a mark.</summary>
    private MirOperand Join(int mark, IEnumerable<MirPiece> pieces, SourceSpan? span = null)
    {
        var text = Evaluate(MirType.String, new MirRvalue.Join([.. pieces]), span);
        EndTemporaries(mark);
        return text;
    }

    private MirOperand LowerTextMethod(PlatformMethod method, IInvocationOperation call)
    {
        int mark = _open.Count;
        switch (method)
        {
            case PlatformMethod.ToText:
                return TypeOf(call.Instance!) switch
                {
                    { IsText: true } => LowerPresentText(call.Instance!),
                    { IsFloating: true } => LowerFloatText(LowerValue(call.Instance!), call.Instance!, FloatFormats.Shortest),
                    _ => LowerJoin(call.Instance!),
                };
            case PlatformMethod.ToFormattedText:
                return LowerFloatText(LowerValue(call.Instance!), call.Instance!, FloatFormats.DigitsOf((string)call.Arguments[0].Value.ConstantValue.Value!)!.Value);

            case PlatformMethod.AreTextsEqual:
                if (call.Instance is { } nullable && TypeOf(nullable).IsNullable)
                {
                    // C# checks for null after it has evaluated the argument.
                    var argument = call.Arguments[0].Value;
                    var checkedText = LowerIndexedText(nullable, [argument]);
                    Check(checkedText.WithoutNonNull(), nullable);
                    var other = LowerForReading(argument, isReadNext: true);
                    if (other is MirOperand.Copy { Place: var otherPlace })
                    {
                        Check(otherPlace, argument);
                    }

                    var areEqual = Evaluate(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.Equal, new MirOperand.Copy(checkedText), other), SpanOf(nullable));
                    EndTemporaries(mark);
                    return areEqual;
                }

                // In the order of the source. It makes no difference which one is compared with the other.
                IOperation[] compared = [.. (call.Instance is { } instance ? [instance] : Array.Empty<IOperation>()), .. call.Arguments.Select(a => a.Value)];
                return LowerTextComparison(MirBinaryOperator.Equal, compared[0], compared[1]);

            case PlatformMethod.Concat:
                var parts = new MirPiece[call.Arguments.Length];
                foreach (var argument in call.Arguments)
                {
                    parts[argument.Parameter!.Ordinal] = new MirPiece.Value(LowerForReading(argument.Value));
                }

                return Join(mark, parts);

            case PlatformMethod.Substring:
                var source = LowerIndexedText(call.Instance!, call.Arguments.Select(a => a.Value));
                Check(source.WithoutNonNull(), call.Instance!); // C# loads the string before it evaluates the arguments, which can fail.
                var numbers = LowerByPosition(call.Arguments);
                var span = SpanOf(call.Instance!);

                // If the start is outside of the string, then so is the slice, whatever this subtraction gives.
                var length = numbers is [_, var given] ? given
                    : Evaluate(MirType.Int32, new MirRvalue.Binary(MirBinaryOperator.Subtract, Evaluate(MirType.Int32, new MirRvalue.LengthOf(source), span), numbers[0]));
                return Join(mark, [new MirPiece.Slice(source, numbers[0], length)], span);

            default:
                throw Unexpected($"text method {method}");
        }
    }

    /// <summary>
    /// C# appends each part of the interpolated string before it evaluates the next one, which can see that. The object is
    /// evaluated once, and no part can replace it: something holds it while each of them is evaluated, and lets it go for the
    /// call that appends. The caller ends the temporaries of the object.
    /// </summary>
    /// <returns>What the last call returns, which is what C# returns.</returns>
    private MirOperand? LowerAppend(IOperation operation, IMethodSymbol target, IOperation instance, TextPart[] parts, bool lendsExclusively)
    {
        int mark = _open.Count;
        var builder = LowerObject(instance);
        Check(builder.WithoutNonNull(), instance);
        bool endsLine = target.Name == "AppendLine";
        MirOperand? result = null;
        for (int i = 0; i < parts.Length; i++)
        {
            int start = _open.Count;
            var part = parts[i].Value;
            Guard(builder, instance, isItself: true, part);
            var formatted = LowerFormatted(parts[i]);
            bool isText = formatted is not null || NullTest.IsNull(part);
            var append = StandardLibrary.FindAppend(isText ? SpecialType.System_String : part.Type!.SpecialType);
            var value = formatted ?? (isText ? new MirOperand.ConstString("") : LowerValue(part));
            value = Fit(value, isText ? MirType.String : TypeOf(part), ToMirType(append.Parameters[0].Type), part);

            // Those of the object are ended before the first call, also if they are in front of the others.
            start -= _open.Take(start).Skip(mark).Count(o => o.IsGuard);
            EndGuards(mark);
            result = Append(append, [value], isLast: !endsLine && i == parts.Length - 1);
            EndTemporaries(start);
        }

        return endsLine ? Append(StandardLibrary.FindAppend(SpecialType.None, target.Name), [], isLast: true)
            : result ?? throw Unexpected("an interpolated string without parts");

        MirOperand? Append(IMethodSymbol method, ImmutableArray<MirOperand> arguments, bool isLast)
        {
            bool isExclusive = isLast && lendsExclusively;
            return Call(operation, method, [BorrowReceiver(builder, method, instance, isExclusive), .. arguments], isExclusive);
        }
    }

    private MirOperand LowerTextCreation(PlatformMethod method, IObjectCreationOperation creation)
    {
        int mark = _open.Count;
        if (method == PlatformMethod.RepeatCharacter)
        {
            var values = LowerByPosition(creation.Arguments);
            return Evaluate(MirType.String, new MirRvalue.Repeat(values[0], values[1]), SpanOf(creation));
        }

        if (creation.Arguments is [{ Value: var single }])
        {
            // No array is no text, as in .NET.
            return NullTest.IsNull(single) ? new MirOperand.ConstString("") : Join(mark, [new MirPiece.Elements(LowerPlace(single))], SpanOf(single));
        }

        // The array is only lent, but the arguments after it cannot replace it, because C# has already loaded it.
        Place? array = null;
        var numbers = new MirOperand[creation.Arguments.Length];
        for (int i = 0; i < creation.Arguments.Length; i++)
        {
            var argument = creation.Arguments[i];
            if (argument.Parameter!.Ordinal > 0)
            {
                numbers[argument.Parameter.Ordinal] = LowerValue(argument.Value);
                continue;
            }

            var place = LowerObject(argument.Value);
            Check(place.WithoutNonNull(), argument.Value);
            Guard(place, argument.Value, isItself: true, creation.Arguments.Skip(i + 1).Select(a => a.Value));
            array = place;
        }

        EndGuards(mark);
        return Join(mark, [new MirPiece.Slice(array!.Value, numbers[1], numbers[2])], SpanOf(creation));
    }

    /// <summary>Evaluates arguments in the order of the source, and returns them in the order of the parameters.</summary>
    private MirOperand[] LowerByPosition(IEnumerable<IArgumentOperation> arguments) =>
        [.. arguments.Select(a => (a.Parameter!.Ordinal, Value: LowerValue(a.Value))).ToArray().OrderBy(a => a.Ordinal).Select(a => a.Value)];

    /// <summary>
    /// A string of which something is read after other expressions. C# has loaded the string before, so it needs a share if one of
    /// them could replace it.
    /// </summary>
    private Place LowerIndexedText(IOperation text, IEnumerable<IOperation> following) =>
        AsObject(IsTextPlace(text) && following.All(ChangesNothing) ? LowerPlace(text) : LowerCopy(text), text);

    /// <summary>A share of a string of which something is used, so it must not be null.</summary>
    private MirOperand LowerPresentText(IOperation text)
    {
        if (!TypeOf(text).IsNullable)
        {
            return LowerValue(text);
        }

        int mark = _open.Count;
        var share = Evaluate(MirType.String, new MirRvalue.Share(LowerObject(text)), SpanOf(text));
        EndTemporaries(mark);
        return share;
    }

    /// <summary>A condition, so that the way for false is one on which the string is there.</summary>
    /// <param name="isWhiteSpace">Whether white space counts as empty.</param>
    private void LowerIsNullOrEmpty(IInvocationOperation call, bool isWhiteSpace, BlockId whenTrue, BlockId whenFalse)
    {
        int mark = _open.Count;
        var argument = call.Arguments[0].Value;
        var text = LowerPlace(argument);
        if (TypeOf(text) is { IsNullable: true })
        {
            var missing = NewBlock();
            var present = NewBlock();
            Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, new MirRvalue.IsNull(text), SpanOf(argument)), missing.Id, present.Id));
            _current = missing;
            foreach (var (temporary, _) in _open.Skip(mark).Reverse())
            {
                End(temporary);
            }

            Terminate(new MirTerminator.Goto(whenTrue));
            _current = present;
            text = text.NonNull();
        }

        var isEmpty = isWhiteSpace
            ? Call(call, StandardLibrary.FindInternal("Pieces", "IsWhiteSpace"), [Evaluate(MirType.String, new MirRvalue.Share(text), SpanOf(argument))])!
            : Evaluate(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.Equal, Evaluate(MirType.Int32, new MirRvalue.LengthOf(text), SpanOf(argument)), MirOperand.ConstInt32(0)));
        EndTemporaries(mark);
        Terminate(new MirTerminator.CondBranch(isEmpty, whenTrue, whenFalse));
    }
}
