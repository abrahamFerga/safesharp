using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Patterns that look at parts of a value, and conditions with <c>when</c>, see ADR-0047.</summary>
internal sealed partial class MethodLowerer
{
    /// <summary>
    /// What earlier patterns say about the tested value: false if it cannot be null anymore, true if it can only be null. C# knows this as
    /// well, and then there is no way on which no pattern matches.
    /// </summary>
    private (Place Tested, bool IsNull)? _known;

    /// <summary>
    /// Tests one pattern after the other. C# reads each part at most once. Here a part can be read again for a later pattern, but nothing
    /// can have changed it: the parts have no effects, and a loan forbids that a condition changes the value.
    /// </summary>
    private void LowerTestsInOrder(IOperation value, IReadOnlyList<(IOperation Pattern, BlockId Target, IOperation? Guard)> ways, BlockId otherwise)
    {
        int mark = _open.Count;
        var type = TypeOf(value);
        bool isInPlace = IsMoved(type) || (type.IsCounted && value.ConstantValue is not { HasValue: true } && IsTextPlace(value));
        bool isBorrowed = isInPlace || (type.Kind == MirTypeKind.Struct && IsPlace(value) && ways.All(w => w.Guard is null));
        var place = isBorrowed ? LowerPlace(value) : LowerCopy(value);
        if (isBorrowed)
        {
            Check(place.WithoutNonNull(), value);
            EndGuards(mark);
        }

        // Anything that changes the value between two tests would show how often it is read.
        LocalId? loan = null;
        if (isInPlace && ways.SkipLast(1).Any(w => w.Guard is { } guard && !ChangesNothing(guard)))
        {
            var reference = MirType.Reference(type is { IsOwner: true, IsNullable: false } ? MirType.Nullable(type) : type, isExclusive: false, isLent: type.IsOwner);
            loan = NewTemporary(reference).Root;
            Assign(new Place(loan.Value), new MirRvalue.Borrow(place, IsExclusive: false, IsWidened: type is { IsOwner: true } && TypeOf(place) is { IsNullable: false }, IsLent: type.IsOwner), SpanOf(value));
        }

        var temporaries = _open.Skip(mark).Select(o => o.Local).Reverse().ToArray(); // Every way out ends them, or keeps them for a variable.
        _open.RemoveRange(mark, temporaries.Length);
        var known = _known;
        _known = null;
        for (int i = 0; i < ways.Count; i++)
        {
            var (pattern, target, guard) = ways[i];
            var failed = NewBlock();
            LowerPattern(pattern, place, _arguments.Apply(value.Type!), value, place, failed);
            var variable = pattern.DescendantsAndSelf().Select(PatternForms.VariableOf).FirstOrDefault(v => v is not null && _effects.IsMatched(v));
            bool isLent = variable is not null && _effects.IsLentLocal(variable);
            if (guard is not null)
            {
                if (variable is not null && !isLent)
                {
                    _sink.Unsupported($"'when' for a pattern whose variable '{variable.Name}' takes the object, because the condition can still be false; test it inside the section or arm", guard.Syntax.GetLocation());
                }

                var accepted = NewBlock();
                var refused = NewBlock();
                var outside = _known;
                LowerCondition(guard, accepted.Id, refused.Id);
                _known = outside;
                _current = refused;
                if (loan is { } reference && i < ways.Count - 1)
                {
                    LowerUse(new Place(reference).Referent(), value);
                }

                GoTo(failed);
                _current = accepted;
            }

            if (guard is null && PatternForms.IsNull(pattern))
            {
                _known = (place, IsNull: false);
            }
            else if (guard is null && pattern is ITypePatternOperation or IIsTypeOperation or IDeclarationPatternOperation { MatchesNull: false } or IRecursivePatternOperation { PropertySubpatterns.IsEmpty: true, DeconstructionSubpatterns.IsEmpty: true }
                && SymbolEqualityComparer.Default.Equals(PatternForms.TypeOf(pattern), SmallTypes.Underlying(value.Type)))
            {
                _known = (place, IsNull: true);
            }

            Leave(target, isLent && TestedValue.VariableOf(pattern) is not (_, IfMatch: false));
            _current = failed;
            if (i == ways.Count - 1)
            {
                Leave(otherwise, isLent && TestedValue.VariableOf(pattern) is (_, IfMatch: false));
            }
        }

        _known = known;
        if (ways.Count == 0)
        {
            Leave(otherwise, isKept: false);
        }

        void Leave(BlockId target, bool isKept)
        {
            if (isKept)
            {
                // The variable can refer to a part of them.
                _scopes[^1].AddRange(temporaries.AsEnumerable().Reverse().Except(_scopes[^1]).ToArray());
            }
            else
            {
                Array.ForEach(temporaries, End);
            }

            Terminate(new MirTerminator.Goto(target));
        }
    }

    /// <summary>Reads something of a place, so that a loan of it lasts until here.</summary>
    private void LowerUse(Place place, IOperation operation)
    {
        while (TypeOf(place) is { Kind: MirTypeKind.Struct } type && _symbols.IsMovedStruct(type))
        {
            place = place.Field(new FieldId(0));
        }

        Evaluate(
            TypeOf(place) is { IsNullable: true } or { IsSharedObject: true } ? MirType.Bool : TypeOf(place)!.IsText ? MirType.Int32 : TypeOf(place)!,
            TypeOf(place) is { IsNullable: true } ? new MirRvalue.IsNull(place)
                : TypeOf(place)!.IsText ? new MirRvalue.LengthOf(place)
                : TypeOf(place)!.IsSharedObject ? new MirRvalue.Binary(MirBinaryOperator.Equal, new MirOperand.Copy(place), new MirOperand.Copy(place))
                : new MirRvalue.Use(new MirOperand.Copy(place)),
            SpanOf(operation));
    }

    /// <summary>Goes on in the current block if a pattern matches.</summary>
    /// <param name="place">What the pattern looks at. Nothing moves it, except for a variable of the whole value.</param>
    /// <param name="input">The type of the place.</param>
    /// <param name="value">The value that the whole pattern looks at.</param>
    /// <param name="whole">The place of that value.</param>
    /// <param name="failed">Where to go if it does not match.</param>
    private void LowerPattern(IOperation pattern, Place place, ITypeSymbol input, IOperation value, Place whole, BlockBuilder failed)
    {
        bool? isKnownNull = _known is { } known && known.Tested == place ? known.IsNull : null;
        if (isKnownNull is not null && PatternForms.IsNull(pattern))
        {
            if (!isKnownNull.Value)
            {
                GoTo(failed);
                _current = NewBlock();
            }

            return;
        }

        if (PatternForms.IsSet(pattern, input) && PatternForms.VariableOf(WithoutNegations(pattern)) is null)
        {
            LowerSetPattern(pattern, place, input, failed);
            return;
        }

        switch (pattern)
        {
            case IDiscardPatternOperation:
                return;

            case INegatedPatternOperation { Pattern: var negated }:
                var other = NewBlock();
                LowerPattern(negated, place, input, value, whole, other);
                GoTo(failed);
                _current = other;
                return;

            case IBinaryPatternOperation { OperatorKind: BinaryOperatorKind.And } both:
                LowerPattern(both.LeftPattern, place, input, value, whole, failed);
                var (narrowed, narrowedType) = Narrow(both.RightPattern);
                LowerPattern(both.RightPattern, narrowed, narrowedType, value, whole, failed);
                return;

            case IRelationalPatternOperation { OperatorKind: var kind, Value.ConstantValue.Value: { } bound } when SubsetTypes.IsFloating(input):
                Branch(new MirRvalue.Binary(ToRelation(kind), new MirOperand.Copy(place), Constant(bound, TypeOf(place)!))); // False for NaN.
                return;

            case IBinaryPatternOperation:
                var alternatives = new Stack<IOperation>();
                var next = pattern;
                while (next is IBinaryPatternOperation { OperatorKind: BinaryOperatorKind.Or } either)
                {
                    alternatives.Push(either.RightPattern);
                    next = either.LeftPattern;
                }

                alternatives.Push(next);
                var matched = NewBlock();
                foreach (var alternative in alternatives)
                {
                    var rest = NewBlock();
                    LowerPattern(alternative, place, input, value, whole, rest);
                    GoTo(matched);
                    _current = rest;
                }

                GoTo(failed);
                _current = matched;
                return;

            case var _ when PatternForms.IsNull(pattern) && SmallTypes.IsNullable(input):
                var isMissing = NewBlock();
                Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, new MirRvalue.Use(new MirOperand.Copy(HasValue(place))), SpanOf(pattern)), failed.Id, isMissing.Id));
                _current = isMissing;
                return;

            case var _ when PatternForms.IsNull(pattern):
                var isNull = NewBlock();
                Terminate(TypeOf(place) is { IsNullable: true }
                    ? new MirTerminator.CondBranch(Evaluate(MirType.Bool, new MirRvalue.IsNull(place), SpanOf(pattern)), isNull.Id, failed.Id)
                    : new MirTerminator.Goto(failed.Id));
                _current = isNull;
                return;
        }

        if (SmallTypes.IsNullable(input) && pattern is not IDeclarationPatternOperation { MatchesNull: true })
        {
            // Everything else looks at the value, which must be there.
            if (isKnownNull != false)
            {
                Branch(new MirRvalue.Use(new MirOperand.Copy(HasValue(place))));
            }

            LowerPattern(pattern, StoredValue(place), SmallTypes.Underlying(input)!, value, whole, failed);
            return;
        }

        // A type, parts, a variable, or several of them.
        var content = place;
        var type = input;
        if (SubsetTypes.IsUnion(input) && PatternForms.TypeOf(pattern) is { } @case)
        {
            type = _arguments.Apply(@case);
            int tag = TestedValue.TagOf(SubsetTypes.CasesOf((INamedTypeSymbol)input), type);
            Branch(new MirRvalue.Binary(MirBinaryOperator.Equal, new MirOperand.Copy(place.Field(new FieldId(0))), MirOperand.ConstInt32(tag)));
            content = place.Field(new FieldId(tag));
        }
        else if (TypeOf(place) is { IsNullable: true } && isKnownNull != false && pattern is not IDeclarationPatternOperation { MatchesNull: true })
        {
            var present = NewBlock();
            Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, new MirRvalue.IsNull(place), SpanOf(pattern)), failed.Id, present.Id));
            _current = present;
        }

        if (SubsetTypes.IsInterfaceOfObject(input) && PatternForms.TypeOf(pattern) is { } @class && !SymbolEqualityComparer.Default.Equals(@class, input))
        {
            type = _arguments.Apply(@class);
            AddTestedClass(input, pattern, type);
            Branch(new MirRvalue.IsClass(place, ToMirType(type).Class));
            content = AsClass(place, type);
        }

        if (pattern is IRecursivePatternOperation recursive)
        {
            var container = TypeOf(content) is { IsNullable: true } ? content.NonNull(isTrusted: SubsetTypes.IsUnion(input)) : content;
            if (!recursive.DeconstructionSubpatterns.IsEmpty)
            {
                var positions = LowerPositions(recursive, container);
                foreach (var (part, position) in recursive.DeconstructionSubpatterns.Zip(positions))
                {
                    LowerPattern(part, position, _arguments.Apply(part.InputType), value, whole, failed);
                }
            }

            foreach (var part in recursive.PropertySubpatterns)
            {
                LowerPattern(part.Pattern, LowerMember(container, part.Member), _arguments.Apply(part.Pattern.InputType), value, whole, failed);
            }
        }
        else if (pattern is IListPatternOperation { Patterns: var elements })
        {
            LowerElements(elements, content, value, whole, failed, SpanOf(pattern));
        }

        if (PatternForms.VariableOf(pattern) is not { } symbol)
        {
            return;
        }

        if (_effects.IsMatched(symbol))
        {
            // 'var' also matches null, so its variable can be null where the place can be.
            LowerMatched(symbol, pattern, value, whole, content, pattern is IDeclarationPatternOperation { MatchesNull: true } ? TypeOf(content)! : WithoutNull(ToMirType(type)));
            return;
        }

        var read = TypeOf(content) is { IsNullable: true } && pattern is not IDeclarationPatternOperation { MatchesNull: true } ? content.NonNull() : content;
        var variableType = TypeOf(read)!;
        var variable = new Place(DeclarePatternVariable(symbol, variableType));
        Assign(variable, _symbols.IsShared(variableType) ? new MirRvalue.Share(read) : new MirRvalue.Use(new MirOperand.Copy(read)), SpanOf(pattern));

        void Branch(MirRvalue condition)
        {
            var next = NewBlock();
            Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, condition, SpanOf(pattern)), next.Id, failed.Id));
            _current = next;
        }

        // What 'and' found on its left says what its right side looks at: the value of a nullable value or of a union.
        (Place Place, ITypeSymbol Type) Narrow(IPatternOperation right)
        {
            var found = _arguments.Apply(right.InputType);
            if (SmallTypes.IsNullable(input) && !SmallTypes.IsNullable(found))
            {
                return (StoredValue(place), found);
            }

            if (SubsetTypes.IsUnion(input) && !SymbolEqualityComparer.Default.Equals(found, input) && (SubsetTypes.IsCopy(found) || SubsetTypes.IsString(found)))
            {
                var stored = place.Field(new FieldId(TestedValue.TagOf(SubsetTypes.CasesOf((INamedTypeSymbol)input), found)));
                return (TypeOf(stored) is { IsNullable: true } ? stored.NonNull(isTrusted: true) : stored, found);
            }

            return (place, input);
        }

        static MirBinaryOperator ToRelation(BinaryOperatorKind kind) => kind switch
        {
            BinaryOperatorKind.LessThan => MirBinaryOperator.LessThan,
            BinaryOperatorKind.LessThanOrEqual => MirBinaryOperator.LessThanOrEqual,
            BinaryOperatorKind.GreaterThan => MirBinaryOperator.GreaterThan,
            BinaryOperatorKind.GreaterThanOrEqual => MirBinaryOperator.GreaterThanOrEqual,
            _ => throw Unexpected($"the relation {kind} as a pattern"),
        };

        static IOperation WithoutNegations(IOperation pattern)
        {
            while (pattern is INegatedPatternOperation { Pattern: var negated })
            {
                pattern = negated;
            }

            return pattern;
        }
    }

    /// <summary>The type of a variable that a pattern declares, before the pattern is lowered.</summary>
    private MirType TypeOfVariable(IOperation pattern) =>
        pattern is IDeclarationPatternOperation { MatchesNull: true } ? InputOf(pattern) : ContentOf(pattern);

    /// <summary>The type of the place that a pattern looks at.</summary>
    private MirType InputOf(IOperation pattern)
    {
        switch (pattern.Parent)
        {
            case IIsPatternOperation { Value: var value }:
                return TypeOf(value);

            case ISwitchExpressionArmOperation { Parent: ISwitchExpressionOperation { Value: var value } }:
                return TypeOf(value);

            case IPatternCaseClauseOperation { Parent.Parent: ISwitchOperation { Value: var value } }:
                return TypeOf(value);

            case INegatedPatternOperation outer:
                return InputOf(outer);

            case IBinaryPatternOperation outer:
                var type = InputOf(outer);
                var found = _arguments.Apply(((IPatternOperation)pattern).InputType);
                return IsNullable(type) && !SmallTypes.IsNullable(found) ? ElementType(type, 0)
                    : outer.OperatorKind == BinaryOperatorKind.And && SubsetTypes.IsUnion(outer.InputType) && !SubsetTypes.IsUnion(found) ? WithoutNull(ToMirType(found))
                    : type;

            case IPropertySubpatternOperation { Member: IFieldReferenceOperation { Field: var element } member, Parent: { } container } when SmallTypes.IsElement(member):
                return ElementType(ContentOf(container), SmallTypes.IndexOf(element));

            case IPropertySubpatternOperation { Member: var member }:
                return TypeOf(member);

            case IListPatternOperation list:
                return ContentOf(list) is { IsText: false } array ? array.Element! : MirType.Char;

            case IRecursivePatternOperation recursive:
                int index = recursive.DeconstructionSubpatterns.IndexOf((IPatternOperation)pattern);
                return recursive.DeconstructSymbol is IMethodSymbol method ? ToMirType(_arguments.Apply(method).Parameters[index].Type) : ElementType(ContentOf(recursive), index);

            default:
                throw Unexpected($"a pattern in {pattern.Parent?.Kind}");
        }
    }

    /// <summary>The type of what a pattern that asks for a type or for parts finds. It is never null.</summary>
    private MirType ContentOf(IOperation pattern)
    {
        var type = InputOf(pattern);
        var asked = PatternForms.TypeOf(pattern);
        return IsNullable(type) ? ElementType(type, 0)
            : asked is not null && !SymbolEqualityComparer.Default.Equals(_arguments.Apply(asked), _arguments.Apply(((IPatternOperation)pattern).InputType)) ? WithoutNull(ToMirType(asked))
            : WithoutNull(type);
    }

    private static MirType WithoutNull(MirType type) => type.IsNullable ? type.Element! : type;

    private void LowerSetPattern(IOperation pattern, Place place, ITypeSymbol input, BlockBuilder failed)
    {
        var tested = new TestedValue(input, [pattern], _arguments.Apply);
        var match = tested.Match(pattern);
        if (tested.All.Except(match).IsEmpty)
        {
            return;
        }

        var matched = NewBlock();
        if (match.IsEmpty)
        {
            GoTo(failed);
        }
        else
        {
            var type = TypeOf(place)!;
            foreach (var part in SubsetTypes.IsInterfaceOfObject(input) ? pattern.DescendantsAndSelf() : [])
            {
                if (TestedValue.ClassOf(part) is { } @class)
                {
                    AddTestedClass(input, part, _arguments.Apply(@class));
                }
            }

            var number = type.IsText || type.IsOwner || IsConstant(place) ? new MirOperand.Copy(place)
                : Evaluate(SubsetTypes.IsUnion(input) ? MirType.Int32 : type, new MirRvalue.Use(new MirOperand.Copy(SubsetTypes.IsUnion(input) ? place.Field(new FieldId(0)) : place)), SpanOf(pattern));
            LowerTest(input, SubsetTypes.IsUnion(input) ? MirType.Int32 : type, SpanOf(pattern), number, tested, match, matched, failed);
        }

        _current = matched;

        bool IsConstant(Place tested) => tested.IsLocal && _locals[tested.Root.Index].Kind == MirLocalKind.Temporary && !SubsetTypes.IsUnion(input);
    }

    /// <summary>The parts of a value that a pattern with positions looks at.</summary>
    private Place[] LowerPositions(IRecursivePatternOperation pattern, Place container)
    {
        if (pattern.DeconstructSymbol is not IMethodSymbol method)
        {
            return [.. pattern.DeconstructionSubpatterns.Select((_, i) => ElementOf(container, i, ElementType(TypeOf(container)!, i)))];
        }

        if (!SmallTypes.HasParts(method))
        {
            Place[] results = LowerDeconstruct(_arguments.Apply(method), container, pattern);
            return [.. results.Select(r => new Place(ToLocal(Read(r, TypeOf(r)!), TypeOf(r)!)))];
        }

        return [.. method.Parameters.Select((_, i) => PartOf(container, method, i))];
    }

    /// <summary>A part of a value that a pattern looks at.</summary>
    private Place LowerMember(Place container, IOperation member)
    {
        switch (member)
        {
            case IFieldReferenceOperation { Field: var element } when SmallTypes.IsElement(member):
                return ElementOf(container, SmallTypes.IndexOf(element), ElementType(TypeOf(container)!, SmallTypes.IndexOf(element)));

            case IFieldReferenceOperation { Field: var field }:
                return container.Field(ProgramSymbols.GetField(field.OriginalDefinition));

            case IPropertyReferenceOperation { Property.ContainingType: var shared } when SubsetTypes.IsSharedObject(shared):
                return container.Field(new FieldId(0)); // It has only its content.

            case IPropertyReferenceOperation { Property: var property } when IsLength(property):
                return new Place(ToLocal(Evaluate(MirType.Int32, new MirRvalue.LengthOf(container), SpanOf(member)), MirType.Int32));

            case IPropertyReferenceOperation { Property: var property } when _effects.FieldOf(property) is { } field:
                var stored = container.Field(ProgramSymbols.GetField(field));
                return SubsetTypes.IsContentOfCase(property) && TypeOf(stored) is { IsNullable: true } && !SubsetTypes.CanBeNull(_arguments.Apply(property.Type)) ? stored.NonNull(isTrusted: true) : stored;

            case IPropertyReferenceOperation { Property: var property }:
                var getter = _arguments.Apply(property).GetMethod!;
                var result = Call(member, getter, [BorrowReceiver(container, getter, member)])!;
                return new Place(ToLocal(result, ReturnTypeOf(_symbols, getter, lendsExclusively: false)));

            default:
                throw Unexpected($"a pattern for {member.Kind}");
        }
    }

    /// <summary>The patterns of a list pattern for an array or string. At most one of them stands for any number of elements.</summary>
    private void LowerElements(IReadOnlyList<IPatternOperation> patterns, Place elements, IOperation value, Place whole, BlockBuilder failed, SourceSpan? span)
    {
        var container = TypeOf(elements) is { IsNullable: true } ? elements.NonNull() : elements;
        var length = new Place(ToLocal(Evaluate(MirType.Int32, new MirRvalue.LengthOf(container), span), MirType.Int32));
        int slice = patterns.ToList().FindIndex(p => p is ISlicePatternOperation);
        int count = slice < 0 ? patterns.Count : patterns.Count - 1;
        var hasLength = NewBlock();
        Terminate(new MirTerminator.CondBranch(
            Evaluate(MirType.Bool, new MirRvalue.Binary(slice < 0 ? MirBinaryOperator.Equal : MirBinaryOperator.GreaterThanOrEqual, new MirOperand.Copy(length), MirOperand.ConstInt32(count))),
            hasLength.Id,
            failed.Id));
        _current = hasLength;
        for (int i = 0; i < patterns.Count; i++)
        {
            if (i == slice || patterns[i] is IDiscardPatternOperation)
            {
                continue;
            }

            var index = slice >= 0 && i > slice
                ? Evaluate(MirType.Int32, new MirRvalue.Binary(MirBinaryOperator.Subtract, new MirOperand.Copy(length), MirOperand.ConstInt32(patterns.Count - i)))
                : MirOperand.ConstInt32(i);
            LowerPattern(patterns[i], container.Element(ToLocal(index, MirType.Int32)), _arguments.Apply(patterns[i].InputType), value, whole, failed);
        }
    }
}
