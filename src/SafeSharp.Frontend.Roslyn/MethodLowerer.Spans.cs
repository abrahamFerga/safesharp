using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Spans, see ADR-0050. An expression with a span is lowered to the place of the slice that it refers to. Whoever needs the span itself
/// borrows that place again, so a span is never copied or moved, except into a call.
/// </summary>
internal sealed partial class MethodLowerer
{
    /// <summary>
    /// The slice that the value of an expression refers to. The caller ends the temporaries after the last use of it, or keeps them if
    /// the span stays.
    /// </summary>
    private Place LowerSpan(IOperation operation)
    {
        switch (operation)
        {
            case ILocalReferenceOperation { Local: var local }:
                return LowerVariable(local, operation);

            case IParameterReferenceOperation { Parameter: var parameter }:
                return LowerVariable(parameter, operation);

            case IConversionOperation { Operand: var operand } when SpanTypes.HasForm(operand.Type):
                return LowerSpan(operand);

            case IConversionOperation { Operand: var source }:
                return LowerRange(source, [], SpanTypes.NeedsExclusive(operation), operation);

            case IInvocationOperation { TargetMethod: var method } call when SpanTypes.Find(method) is SpanMethod.AsSpan or SpanMethod.Slice:
                IOperation[] operands = [.. call.Instance is { } instance ? [instance] : Array.Empty<IOperation>(), .. call.Arguments.Select(a => a.Value)];
                return LowerRange(operands[0], operands[1..], SpanTypes.NeedsExclusive(call), operation);

            case IObjectCreationOperation { Arguments: [{ Value: var array }, .. var bounds] }:
                return LowerRange(array, [.. bounds.Select(b => b.Value)], SpanTypes.NeedsExclusive(operation), operation);

            case IObjectCreationOperation or IDefaultValueOperation:
            case IPropertyReferenceOperation { Property: { Name: "Empty", ContainingType: var container } } when SpanTypes.HasForm(container):
                return ConstantSpan(ToMirType(SpanTypes.ElementOf(operation.Type!)), [], SpanTypes.IsExclusive(operation.Type!), operation);

            case IUtf8StringOperation { Value: var text }:
                return ConstantSpan(MirType.Byte, [.. Encoding.UTF8.GetBytes(text).Select(b => new MirOperand.ConstInteger(MirType.Byte, b))], isExclusive: false, operation);

            case ICollectionExpressionOperation { Elements: var elements, Type: { } type }:
                return LowerNewElements([.. elements], length: null, type, operation);

            case var _ when SpanTypes.IsStackAllocation(operation):
                return LowerNewElements([.. operation.ChildOperations.Skip(1)], (int)operation.ChildOperations.First().ConstantValue.Value!, operation.Type!, operation);

            case IConditionalOperation { WhenFalse: { } whenFalse } conditional:
                return LowerConditionalSpan(conditional, whenFalse, MirType.Span(ToMirType(SpanTypes.ElementOf(conditional.Type!)), SpanTypes.NeedsExclusive(conditional)));

            case IPropertyReferenceOperation { Property: { IsStatic: true, GetMethod: { } getter } }:
                return Result(Call(operation, getter, []));

            case IInvocationOperation or IPropertyReferenceOperation:
                return LowerReturnedPlace(operation);

            default:
                throw Unexpected($"a span from {operation.Kind}");
        }

        static Place Result(MirOperand? returned) =>
            returned is MirOperand.Move { Source: var span } ? new Place(span).Referent() : throw Unexpected("a property without a span");
    }

    /// <summary>A range of an array, a string or a span.</summary>
    /// <param name="bounds">The start and the length, as far as the source gives them.</param>
    /// <param name="operation">The expression that makes the span.</param>
    private Place LowerRange(IOperation source, IOperation[] bounds, bool isExclusive, IOperation operation)
    {
        int mark = _open.Count;
        Place place;
        if (SpanTypes.HasForm(source.Type))
        {
            place = LowerSpan(source);
        }
        else if (source is IConditionalOperation { WhenFalse: { } other } conditional)
        {
            // Each way can be constant, or lend a variable.
            var chosen = TypeOf(source);
            var element = chosen.IsText ? MirType.Char : (chosen.IsNullable ? chosen.Element! : chosen).Element!;
            place = LowerConditionalSpan(conditional, other, MirType.Span(element, isExclusive));
            if (bounds.Length == 0)
            {
                return place;
            }
        }
        else if (!isExclusive && ConstantsOf(source) is var (element, constants))
        {
            place = ConstantSpan(element, constants, isExclusive: false, operation);
        }
        else
        {
            // C# has loaded the array or string before it evaluates the bounds. A string that they could change needs a share.
            bool isText = TypeOf(source).IsText;
            place = isText && !(IsTextPlace(source) && bounds.All(_effects.ChangesNoText)) ? LowerCopy(source) : LowerPlace(source);
            Check(place, source);
            Guard(place, source, isItself: true, bounds);
            if (TypeOf(place) is { IsNullable: true })
            {
                // .NET gives an empty span, and the native program would end, so this needs a proof.
                place = place.NonNull(isReferenced: true, isTrusted: IsTrusted(source));
            }

            if (isText && !bounds.All(ChangesNothing))
            {
                // This loan starts where C# loads the string, so that a wrong answer of ChangesNoText would be an error.
                var loaded = NewTemporary(MirType.Reference(MirType.String, isExclusive: false));
                Assign(loaded, new MirRvalue.Borrow(place, IsExclusive: false), SpanOf(source));
                place = loaded.Referent();
            }
        }

        MirOperand[] values = [.. bounds.Select(LowerValue)];
        EndGuards(mark);
        if (isExclusive)
        {
            RequireWritable(place, source);
        }

        var elements = TypeOf(place)!;
        var span = NewTemporary(MirType.Span(elements == MirType.String ? MirType.Char : elements.Element!, isExclusive));
        Assign(span, new MirRvalue.BorrowRange(place, values.ElementAtOrDefault(0), values.ElementAtOrDefault(1), isExclusive), SpanOf(operation));
        return span.Referent();
    }

    /// <summary>The elements of an expression that are all constant, so that they can be data of the program. Otherwise null.</summary>
    private (MirType Element, ImmutableArray<MirOperand> Elements)? ConstantsOf(IOperation source)
    {
        if (source.ConstantValue is { HasValue: true, Value: string text })
        {
            return (MirType.Char, [.. text.Select(c => new MirOperand.ConstInteger(MirType.Char, c))]);
        }

        return source is IArrayCreationOperation { Initializer.ElementValues: var values, Type: IArrayTypeSymbol { ElementType: var type } } ? ConstantsOf(values, ToMirType(type)) : null;
    }

    private static (MirType Element, ImmutableArray<MirOperand> Elements)? ConstantsOf(IEnumerable<IOperation> elements, MirType type) =>
        type.Kind is not (MirTypeKind.Struct or MirTypeKind.Nullable) && elements.All(e => e.ConstantValue is { HasValue: true, Value: not null })
            ? (type, [.. elements.Select(e => Constant(e.ConstantValue.Value!, type))])
            : null;

    private Place ConstantSpan(MirType element, ImmutableArray<MirOperand> elements, bool isExclusive, IOperation operation)
    {
        var span = NewTemporary(MirType.Span(element, isExclusive));
        Assign(span, new MirRvalue.ConstSlice(element, elements, isExclusive), SpanOf(operation));
        return span.Referent();
    }

    /// <summary>
    /// A span of new elements: constant ones, or those of an array that a temporary owns as long as the caller keeps it.
    /// </summary>
    /// <param name="length">For <c>stackalloc</c>. Without values, all elements are zero.</param>
    private Place LowerNewElements(IOperation[] values, int? length, ITypeSymbol type, IOperation operation)
    {
        var element = ToMirType(SpanTypes.ElementOf(type));
        bool isExclusive = SpanTypes.IsExclusive(type);
        if (length is null && (values.Length == 0 || !isExclusive) && ConstantsOf(values, element) is var (_, constants))
        {
            return ConstantSpan(element, constants, isExclusive, operation);
        }

        var array = NewTemporary(MirType.Array(element));
        if (element == MirType.String)
        {
            LocalId[] texts = [.. values.Select(v => ToLocal(LowerValue(v, element), element))];
            Assign(array, new MirRvalue.NewArray(element, [.. texts.Select(t => new MirOperand.Move(t))]), SpanOf(operation));
        }
        else
        {
            Assign(array, new MirRvalue.AllocateArray(element, MirOperand.ConstInt32(length ?? values.Length)), SpanOf(operation));
            for (int i = 0; i < values.Length; i++)
            {
                var value = LowerValue(values[i], element);
                var index = NewTemporary(MirType.Int32);
                Assign(index, new MirRvalue.Use(MirOperand.ConstInt32(i)));
                Store(array.Element(index.Root), value, SpanOf(values[i]));
            }
        }

        _open.Add((array.Root, IsGuard: false));
        var span = NewTemporary(MirType.Span(element, isExclusive));
        Assign(span, new MirRvalue.BorrowRange(array, null, null, isExclusive), SpanOf(operation));
        return span.Referent();
    }

    /// <summary>
    /// Both ways bind the same temporary, which then has the loans of both. What only one way creates has to exist after the other one
    /// too, because no code decides at run time whether something is freed. So the other way creates an empty one.
    /// </summary>
    /// <param name="conditional">Of spans, or of arrays or strings that become one.</param>
    private Place LowerConditionalSpan(IConditionalOperation conditional, IOperation whenFalse, MirType type)
    {
        var result = NewTemporary(type);
        var first = NewBlock();
        var second = NewBlock();
        var join = NewBlock();
        LowerCondition(conditional.Condition, first.Id, second.Id);
        var onlyFirst = LowerWay(first, conditional.WhenTrue);
        var endOfFirst = _current;
        var onlySecond = LowerWay(second, whenFalse);
        CreateEmpty(onlyFirst, whenFalse);
        GoTo(join);
        _current = endOfFirst;
        CreateEmpty(onlySecond, conditional.WhenTrue);
        GoTo(join);
        _current = join;
        return result.Referent();

        LocalId[] LowerWay(BlockBuilder block, IOperation value)
        {
            int start = _open.Count;
            _current = block;
            Bind(result.Root, LowerSpanWay(value), value);
            EndGuards(start);
            return [.. _open.Skip(start).Select(o => o.Local)];
        }

        Place LowerSpanWay(IOperation value) => value switch
        {
            _ when SpanTypes.HasForm(value.Type) => LowerSpan(value),
            _ when NullTest.IsNull(value) => ConstantSpan(type.Element!.Element!, [], type.Kind == MirTypeKind.ExclusiveReference, value), // Also 'default', which has the type of the other way.
            IConditionalOperation { WhenFalse: { } other } inner => LowerConditionalSpan(inner, other, type),
            _ => LowerRange(value, [], type.Kind == MirTypeKind.ExclusiveReference, value),
        };

        void CreateEmpty(LocalId[] owners, IOperation way)
        {
            foreach (var owner in owners)
            {
                var type = _locals[owner.Index].Type;
                MirRvalue? empty = type.Kind switch
                {
                    MirTypeKind.Array when _symbols.IsReleased(type.Element!) => new MirRvalue.NewArray(type.Element!, []),
                    MirTypeKind.Array => new MirRvalue.AllocateArray(type.Element!, MirOperand.ConstInt32(0)),
                    MirTypeKind.String => new MirRvalue.Use(new MirOperand.ConstString("")),
                    MirTypeKind.Nullable => new MirRvalue.Use(new MirOperand.ConstNull(type)),
                    _ => null,
                };
                if (empty is null)
                {
                    _sink.Unsupported("a conditional span of something in a new object; put the object into a variable first", conditional.Syntax.GetLocation());
                    continue;
                }

                Assign(new Place(owner), empty, SpanOf(way));
            }
        }
    }

    /// <summary>Lets a local refer to a slice, by borrowing it again.</summary>
    private void Bind(LocalId span, Place slice, IOperation operation) =>
        Assign(new Place(span), BorrowSlice(slice, _locals[span.Index].Type, operation), SpanOf(operation));

    private MirRvalue BorrowSlice(Place slice, MirType type, IOperation operation)
    {
        var (needed, isExclusive) = (type.Element!.Element!, type.Kind == MirTypeKind.ExclusiveReference);
        if (TypeOf(slice)!.Element == needed)
        {
            return new MirRvalue.BorrowRange(slice, null, null, isExclusive);
        }

        Report(
            DiagnosticCodes.MayBeNull,
            $"the elements of '{operation.Syntax}' {(needed.IsNullable ? "cannot be null, but the span would let null in" : "can be null, but this needs a span of elements that cannot")}; write both types with the same '?'",
            operation);
        return new MirRvalue.ConstSlice(needed, [], isExclusive);
    }

    /// <param name="value">A span, or an array or string of which a method of .NET takes all elements.</param>
    /// <param name="type">The type of a parameter.</param>
    private MirOperand LowerSpanArgument(IOperation value, MirType type)
    {
        var slice = SpanTypes.HasForm(value.Type) ? LowerSpan(value) : LowerRange(value, [], type.Kind == MirTypeKind.ExclusiveReference, value);
        return Evaluate(type, BorrowSlice(slice, type, value), SpanOf(value));
    }

    /// <summary>A variable that is declared with a span. What the span refers to stays until the end of the block, if nothing else has it.</summary>
    private void LowerSpanDeclarator(ILocalSymbol local, IOperation? value)
    {
        if (value is null)
        {
            DeclareVariable(local, ToMirType(local.Type), MirLocalKind.User);
            return;
        }

        int mark = _open.Count;
        var slice = LowerSpan(value);
        EndGuards(mark);
        KeepTemporaries(mark);
        bool isInferred = local.DeclaringSyntaxReferences[0].GetSyntax() is VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Type.IsVar: true } };
        var type = ToMirType(local.Type);
        Bind(DeclareVariable(local, isInferred ? MirType.Span(TypeOf(slice)!.Element!, type.Kind == MirTypeKind.ExclusiveReference) : type, MirLocalKind.User), slice, value);
    }

    private void LowerSpanAssignment(ISimpleAssignmentOperation assignment)
    {
        int mark = _open.Count;
        var slice = LowerSpan(assignment.Value);
        EndGuards(mark);
        if (assignment.Target is IDiscardOperation)
        {
            EndTemporaries(mark);
            return;
        }

        KeepTemporaries(mark);
        var target = LowerVariable(VariableOf(assignment.Target)!, assignment.Target).Root;
        if (slice.Root == target)
        {
            // The old span ends before the variable is bound again.
            var type = _locals[target.Index].Type;
            var same = NewTemporary(type);
            Bind(same.Root, slice, assignment.Value);
            slice = same.Referent();
        }

        Bind(target, slice, assignment.Value);
    }

    private static ISymbol? VariableOf(IOperation operation) => operation switch
    {
        ILocalReferenceOperation { Local: var local } => local,
        IParameterReferenceOperation { Parameter: var parameter } => parameter,
        _ => null,
    };

    private void LowerSpanReturn(IOperation value)
    {
        int mark = _open.Count;
        Bind(LocalId.Return, LowerSpan(value), value);
        EndGuards(mark);
        EndTemporaries(mark);
    }

    /// <summary>
    /// Only the caller binds a parameter, so one that the method assigns gets a local at the start, which stands for it from then on.
    /// </summary>
    private void CopyAssignedSpans(IOperation body)
    {
        foreach (var parameter in _method.OriginalDefinition.Parameters.Where(p => SpanTypes.HasForm(p.Type) && body.Descendants().Any(o => Assigns(o, p))))
        {
            var given = _variables[parameter];
            var copy = NewLocal(_locals[given.Index].Type, MirLocalKind.User, parameter.Name);
            Assign(new Place(copy), new MirRvalue.BorrowRange(new Place(given).Referent(), null, null, SpanTypes.IsExclusive(parameter.Type)));
            _variables[parameter] = copy;
        }

        static bool Assigns(IOperation operation, IParameterSymbol parameter) =>
            (operation switch
            {
                ISimpleAssignmentOperation { Target: var target } => target,
                IArgumentOperation { Parameter.RefKind: RefKind.Out, Value: var target } => target,
                _ => null,
            }) is IParameterReferenceOperation { Parameter: var assigned } && SymbolEqualityComparer.Default.Equals(assigned, parameter);
    }

    private static bool IsElementOfSpan(IOperation operation) => operation is IPropertyReferenceOperation { Property.ContainingType: var container } && SpanTypes.HasForm(container);

    /// <summary>
    /// C# finds the element, and with it an index that is out of range, before it evaluates the value: the indexer of a span is a
    /// method. MIR only uses the place after the value.
    /// </summary>
    private void CheckBeforeValue(IOperation target, Place place, IOperation value)
    {
        if (IsElementOfSpan(target) && !value.ConstantValue.HasValue && VariableOf(value) is null)
        {
            _current.Statements.Add(new MirStatement.Check(place, SpanOf(target)));
        }
    }

    /// <summary>Whether the operation makes a span or is a member of one. Its value is null if it has none that is not a span.</summary>
    private bool TryLowerSpanOperation(IOperation operation, out MirOperand? result)
    {
        int mark = _open.Count;
        result = null;
        switch (operation)
        {
            case ISimpleAssignmentOperation assignment when SpanTypes.HasForm(assignment.Type):
                LowerSpanAssignment(assignment);
                return true;

            case var _ when SpanTypes.HasForm(operation.Type):
                LowerSpan(operation); // Nothing uses it.
                break;

            case IPropertyReferenceOperation { Instance: { } span, Property: { IsIndexer: false, Name: var name, ContainingType: var container } } when SpanTypes.HasForm(container):
                result = Evaluate(MirType.Int32, new MirRvalue.LengthOf(LowerSpan(span)), SpanOf(operation));
                if (name == "IsEmpty")
                {
                    result = Evaluate(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.Equal, result, MirOperand.ConstInt32(0)));
                }

                break;

            case IInvocationOperation { TargetMethod: var method } call when SpanTypes.Find(method) is { } known:
                switch (known)
                {
                    case SpanMethod.ToText:
                        result = Join(mark, [new MirPiece.Elements(LowerSpan(call.Instance!))], SpanOf(call));
                        return true;
                    case SpanMethod.Split:
                        LowerSplit(call);
                        return true;
                    default:
                        result = CallLibrary(call);
                        break;
                }

                break;

            default:
                return false;
        }

        EndTemporaries(mark);
        return true;
    }

    private MirOperand? CallLibrary(IInvocationOperation call)
    {
        var method = _arguments.Apply(call.TargetMethod);
        var element = SpanTypes.HasForm(method.ContainingType) ? SpanTypes.ElementOf(method.ContainingType) : method.TypeArguments[0];
        int mark = _open.Count;
        if (method.Name == "Sort")
        {
            var sort = StandardLibrary.FindSpanMember(call.Arguments.Length == 1 ? "Sort" : "SortBy", element);
            var given = LowerArguments(call.Arguments, sort, out var delegates);
            EndGuards(mark);
            return Call(call, sort, given, delegates: delegates);
        }

        IOperation[] values = [.. call.Instance is { } instance ? [instance] : Array.Empty<IOperation>(), .. call.Arguments.Select(a => a.Value)];
        var called = StandardLibrary.FindSpanMember(method.Name, element);
        ImmutableArray<MirOperand> arguments = [.. values.Take(called.Parameters.Length).Select((v, i) => _symbols.ToMirType(called.Parameters[i].Type) is { IsSpan: true } span
            ? LowerSpanArgument(v, span)
            : LowerValue(v, _symbols.ToMirType(called.Parameters[i].Type)))];
        EndGuards(mark);
        return Call(call, called, arguments);
    }

    private void LowerSplit(IInvocationOperation call)
    {
        int mark = _open.Count;
        var source = LowerSpan(call.Arguments[0].Value);
        var position = LowerValue(call.Arguments[1].Value);
        EndGuards(mark);
        KeepTemporaries(mark);
        var type = MirType.Span(TypeOf(source)!.Element!, isExclusive: true);
        Place[] halves = [NewTemporary(type), NewTemporary(type)];
        _current.Statements.Add(new MirStatement.Split(halves[0].Root, halves[1].Root, source, position, SpanOf(call)));
        for (int i = 0; i < halves.Length; i++)
        {
            var target = call.Arguments[i + 2].Value;
            LocalId? variable = target switch
            {
                IDeclarationExpressionOperation { Expression: ILocalReferenceOperation { Local: var declared }, Syntax: var syntax } =>
                    DeclareVariable(declared, syntax is DeclarationExpressionSyntax { Type.IsVar: true } ? type : ToMirType(declared.Type), MirLocalKind.User),
                IDiscardOperation => null,
                _ => LowerVariable(VariableOf(target)!, target).Root,
            };
            if (variable is { } bound)
            {
                Bind(bound, halves[i].Referent(), target);
            }
        }
    }

    /// <summary>
    /// The loop has a span of its own, as in C#. It is only exclusive if the variable is a reference that allows changes. So the loop
    /// cannot change the elements in another way.
    /// </summary>
    private void LowerForEachOfSpan(IForEachLoopOperation loop)
    {
        var collection = loop.Collection;
        var variable = (loop.LoopControlVariable as IVariableDeclaratorOperation)?.Symbol;
        var span = SpanOf(collection);
        bool isExclusive = variable?.RefKind == RefKind.Ref;
        int mark = _open.Count;
        var slice = LowerSpan(collection);
        EndGuards(mark);
        KeepTemporaries(mark);
        var elementType = TypeOf(slice)!.Element!;
        var all = NewTemporary(MirType.Span(elementType, isExclusive));
        Bind(all.Root, slice, collection);

        var index = NewTemporary(MirType.Int32);
        Assign(index, new MirRvalue.Use(MirOperand.ConstInt32(0)));
        var test = NewBlock();
        var start = NewBlock();
        var next = NewBlock();
        var exit = NewBlock();
        GoTo(test);

        _current = test;
        var length = Evaluate(MirType.Int32, new MirRvalue.LengthOf(all.Referent()), span);
        Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.LessThan, new MirOperand.Copy(index), length)), start.Id, exit.Id));

        _current = start;
        var element = all.Referent().Element(index.Root);
        if (variable is null)
        {
            LowerLoopParts(LoopSource.Of(loop, _arguments.Apply).Parts!, Duplicate(element, elementType, collection), elementType, collection);
        }
        else if (variable.RefKind != RefKind.None)
        {
            KeepsNull(TypeOfVariable() == elementType);
            Assign(new Place(DeclareVariable(variable, MirType.Reference(elementType, isExclusive), MirLocalKind.User)), new MirRvalue.Borrow(element, isExclusive), span);
        }
        else
        {
            var value = _symbols.IsShared(elementType) ? Evaluate(elementType, new MirRvalue.Share(element), span) : new MirOperand.Copy(element);
            var type = TypeOfVariable();
            var local = new Place(DeclareVariable(variable, type, MirLocalKind.User));
            Assign(local, new MirRvalue.Use(Fit(value, elementType, type, collection)), span);
        }

        LowerLoopBody(loop.Body, exit, next);

        _current = next;
        Assign(index, new MirRvalue.Binary(MirBinaryOperator.Add, new MirOperand.Copy(index), MirOperand.ConstInt32(1)));
        GoTo(test);

        _current = exit;

        MirType TypeOfVariable() =>
            loop.Syntax is ForEachStatementSyntax { Type: var written } && (written is RefTypeSyntax reference ? reference.Type : written).IsVar ? elementType : ToMirType(variable!.Type);

        void KeepsNull(bool isSame)
        {
            if (!isSame)
            {
                Report(DiagnosticCodes.MayBeNull, $"the reference '{variable!.Name}' needs the type of the elements, with the same '?'", collection);
            }
        }
    }
}
