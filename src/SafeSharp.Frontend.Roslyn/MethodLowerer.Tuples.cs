using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Tuples, deconstruction, record structs and <c>with</c>, see ADR-0048.</summary>
internal sealed partial class MethodLowerer
{
    /// <summary>The type of the library that a struct of MIR stands for, or null for every other type.</summary>
    private INamedTypeSymbol? SmallTypeOf(MirType? type) =>
        type is { Kind: MirTypeKind.Struct } && _symbols.SymbolOf(type.Class) is INamedTypeSymbol symbol && SmallTypes.IsTupleOrNullable(symbol) ? symbol : null;

    /// <summary>The type that a tuple says for an element, or a nullable type for its value. The field itself can always be null.</summary>
    private MirType ElementType(MirType type, int index) => _symbols.ToMirType(SmallTypeOf(type)!.TypeArguments[index]);

    /// <summary>The type of <c>t.Item1</c>, or null for every other operation.</summary>
    private MirType? TypeOfElement(IOperation operation) =>
        SmallTypes.IsElement(operation) && operation is IFieldReferenceOperation { Instance: { } tuple, Field: var field } ? ElementType(TypeOf(tuple), SmallTypes.IndexOf(field)) : null;

    /// <param name="type">What the program knows about the element. Null never gets into one that has no '?', but it is still checked.</param>
    private Place ElementOf(Place tuple, int index, MirType type)
    {
        var stored = tuple.Field(new FieldId(index));
        return TypeOf(stored) is { IsNullable: true } && !type.IsNullable ? stored.NonNull(isTrusted: true) : stored;
    }

    /// <summary>Where an assignment stores something. In a new tuple, an element that cannot be null has nothing yet.</summary>
    private static Place StoredPlace(Place place, IOperation operation) => SmallTypes.IsElement(operation) ? place.WithoutNonNull() : place;

    /// <summary>A value for an expression of a certain type, if one of the types is a tuple or nullable. Otherwise null.</summary>
    private MirOperand? LowerSmallValue(IOperation operation, MirType type)
    {
        if (NullTest.IsNull(operation))
        {
            return IsNullable(type) ? MirOperand.DefaultOf(type) : null;
        }

        if (Deconstruction.TupleOf(operation) is { } tuple && SmallTypes.IsTuple(SmallTypeOf(type)))
        {
            return LowerTuple(tuple, type);
        }

        if (operation is IConversionOperation { OperatorMethod: null, Operand: var content } && Deconstruction.TupleOf(content) is { } present && SmallTypes.IsTuple(SmallTypes.Underlying(SmallTypeOf(type))))
        {
            // The type that is asked for says which elements can be null. That of the conversion is what C# concludes about these ones.
            return WithValue(LowerTuple(present, ElementType(type, 0)), type);
        }

        var actual = TypeOf(operation);
        return actual != type && (SmallTypeOf(actual) ?? SmallTypeOf(type)) is not null ? Adapt(LowerValue(operation), actual, type, operation) : null;
    }

    private MirOperand LowerSmallConversion(IConversionOperation conversion)
    {
        var (operand, type) = (conversion.Operand, TypeOf(conversion));
        if (NullTest.IsNull(operand) && !IsNullable(type) && operand.Type is not null && IsNullable(TypeOf(operand)))
        {
            return Adapt(MirOperand.DefaultOf(TypeOf(operand)), TypeOf(operand), type, operand, conversion); // (int)(int?)null
        }

        return NullTest.IsNull(operand) || Deconstruction.TupleOf(operand) is not null || TypeOf(operand) == type
            ? LowerValue(operand, type)
            : Adapt(LowerValue(operand), TypeOf(operand), type, operand, conversion);
    }

    private MirOperand LowerTuple(ITupleOperation tuple, MirType type)
    {
        var elements = tuple.Elements.Select((e, i) => LowerValue(e, ElementType(type, i))).ToArray();
        return MakeTuple(elements, type, tuple);
    }

    /// <param name="elements">With the types that the tuple says.</param>
    private MirOperand MakeTuple(MirOperand[] elements, MirType type, IOperation operation)
    {
        var fields = _symbols.Classes[type.Class.Index].Fields;
        return Evaluate(type, new MirRvalue.Construct(type.Class, [.. elements.Select((e, i) => Fit(e, ElementType(type, i), fields[i].Type, operation))]), SpanOf(operation));
    }

    /// <summary>Takes a part out of a temporary value, or shares or copies it.</summary>
    private MirOperand TakePart(Place part, MirType type, IOperation operation)
    {
        if (!IsMoved(type))
        {
            return Duplicate(part, type, operation);
        }

        if (part.WithoutNonNull() is var stored && stored == part)
        {
            return Evaluate(type, new MirRvalue.Take(part), SpanOf(operation));
        }

        var taken = Evaluate(MirType.Nullable(type), new MirRvalue.Take(stored), SpanOf(operation));
        return Evaluate(type, new MirRvalue.Unwrap(((MirOperand.Move)taken).Source, IsTrusted: true), SpanOf(operation));
    }

    /// <summary>Another copy or share of a value that is not moved.</summary>
    /// <param name="operation">Names the line if reaching the place can fail.</param>
    private MirOperand Duplicate(Place place, MirType type, IOperation? operation = null) =>
        Evaluate(type, _symbols.IsShared(type) ? new MirRvalue.Share(place) : new MirRvalue.Use(new MirOperand.Copy(place)), operation is null ? null : SpanOf(operation));

    private void EndIfReleased(Place temporary)
    {
        if (_symbols.IsReleased(TypeOf(temporary)!))
        {
            End(temporary.Root);
        }
    }

    /// <summary>Converts a value as C# does. Validation checked that it can.</summary>
    /// <param name="conversion">The one in the program, if it can lose something.</param>
    private MirOperand Adapt(MirOperand value, MirType from, MirType to, IOperation operation, IConversionOperation? conversion = null)
    {
        if (from == to)
        {
            return value;
        }

        var (source, target) = (SmallTypeOf(from), SmallTypeOf(to));
        if (SmallTypes.IsNullable(target))
        {
            if (!SmallTypes.IsNullable(source))
            {
                return WithValue(Adapt(value, from, ElementType(to, 0), operation, conversion), to);
            }

            var optional = new Place(ToLocal(value, from));
            var result = Lift(to, [(optional, from)], v => Adapt(v[0], ElementType(from, 0), ElementType(to, 0), operation, conversion));
            EndIfReleased(optional);
            return result;
        }

        if (SmallTypes.IsNullable(source))
        {
            return Adapt(ValueOf(value, from, operation), ElementType(from, 0), to, operation, conversion);
        }

        if (source is not null && target is not null)
        {
            var whole = new Place(ToLocal(value, from));
            var parts = new MirOperand[source.TypeArguments.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                var type = ElementType(from, i);
                parts[i] = Adapt(TakePart(ElementOf(whole, i, type), type, operation), type, ElementType(to, i), operation, conversion);
            }

            EndIfReleased(whole);
            return MakeTuple(parts, to, operation);
        }

        return from.IsReleased || to.IsReleased || from.Kind == MirTypeKind.Struct || to.Kind == MirTypeKind.Struct ? Fit(value, from, to, operation) : ConvertTo(value, from, to, conversion);
    }

    /// <summary>A side of a comparison, or an element of one: a value in a temporary, a tuple expression, or null.</summary>
    private sealed record Compared(Place Place, MirType? Type, ImmutableArray<Compared> Elements);

    /// <summary>C# evaluates all of both sides first. Comparing changes nothing, so it does not matter that C# stops at a difference.</summary>
    private MirOperand LowerTupleComparison(ITupleBinaryOperation comparison)
    {
        int mark = _open.Count;
        var left = Evaluated(comparison.LeftOperand);
        var right = Evaluated(comparison.RightOperand);
        var result = AreEqual(left, right);
        EndTemporaries(mark);
        return comparison.OperatorKind == BinaryOperatorKind.Equals ? result : Not(result);

        Compared Evaluated(IOperation side) =>
            (Deconstruction.TupleOf(side) ?? InNullable(side)) is { } tuple ? new Compared(default, null, [.. tuple.Elements.Select(Evaluated).ToArray()])
            : NullTest.IsNull(side) ? new Compared(default, null, [])
            : new Compared(LowerCopy(side), TypeOf(side), []);

        // A tuple expression with the type of a nullable one always has a value.
        static ITupleOperation? InNullable(IOperation side) => side is IConversionOperation { OperatorMethod: null, Operand: var operand } && SmallTypes.IsNullable(side.Type)
            && Deconstruction.TupleOf(operand) is { } tuple && InstanceComparer.AreSame(tuple.Type, SmallTypes.Underlying(side.Type)) ? tuple : null;

        ImmutableArray<Compared> ElementsOf(Compared tuple) => tuple.Type is not { } type ? tuple.Elements
            : [.. SmallTypeOf(type)!.TypeArguments.Select((_, i) => ElementType(type, i) is var element ? new Compared(ElementOf(tuple.Place, i, element), element, []) : throw Unexpected("no element"))];

        MirOperand AreEqual(Compared a, Compared b)
        {
            var (hasFirst, hasSecond) = (IsNullableTuple(a), IsNullableTuple(b));
            if ((hasFirst || hasSecond) && !IsNull(a) && !IsNull(b))
            {
                var areThere = hasFirst && hasSecond ? Compare(MirBinaryOperator.Equal, HasValue(a.Place), HasValue(b.Place)) : new MirOperand.Copy(HasValue(hasFirst ? a.Place : b.Place));
                return And(areThere, AreEqual(ValueOf(a), ValueOf(b))); // Without a value, its place has the default.
            }

            if (!a.Elements.IsEmpty || !b.Elements.IsEmpty || (a.Type is not null && b.Type is not null && SmallTypes.IsTuple(SmallTypeOf(a.Type))))
            {
                return ElementsOf(a).Zip(ElementsOf(b)).Select(p => AreEqual(p.First, p.Second)).ToArray().Aggregate(And);
            }

            return (a.Type, b.Type) switch
            {
                (null, null) => new MirOperand.ConstBool(true),
                (null, { } type) => IsMissing(b.Place, type),
                ({ } type, null) => IsMissing(a.Place, type),
                var (type, _) when SmallTypes.IsNullable(SmallTypeOf(type)) => And(Compare(MirBinaryOperator.Equal, HasValue(a.Place), HasValue(b.Place)), Compare(MirBinaryOperator.Equal, StoredValue(a.Place), StoredValue(b.Place))),
                _ => Compare(MirBinaryOperator.Equal, a.Place, b.Place, SpanOf(comparison)),
            };
        }

        static bool IsNull(Compared value) => value.Type is null && value.Elements.IsEmpty;

        bool IsNullableTuple(Compared value) => value.Type is { } type && SmallTypeOf(type) is { } small && SmallTypes.IsNullable(small) && SmallTypes.IsTuple(SmallTypes.Underlying(small));

        Compared ValueOf(Compared value) => IsNullableTuple(value) ? new Compared(StoredValue(value.Place), TypeOf(StoredValue(value.Place)), []) : value;
    }

    /// <summary>
    /// The type of a tuple expression, or null if the official compiler knows it. In a deconstruction and before <c>with</c>, it does not say
    /// whether an element can be null.
    /// </summary>
    private INamedTypeSymbol? TypeOfTuple(ITupleOperation tuple)
    {
        if (tuple.Type is not INamedTypeSymbol { TypeArguments.Length: <= SmallTypes.MaxElements } declared)
        {
            return null;
        }

        var elements = ((INamedTypeSymbol)_arguments.Apply(declared)).TypeArguments.ToArray();
        bool isKnown = true;
        for (int i = 0; i < elements.Length; i++)
        {
            var (element, value) = (elements[i], tuple.Elements[i]);
            if (SmallTypes.IsTuple(element) && value is ITupleOperation or ILocalReferenceOperation or IWithOperation)
            {
                elements[i] = SmallTypeOf(TypeOf(value)) ?? element;
                isKnown &= SymbolEqualityComparer.IncludeNullability.Equals(element, elements[i]);
            }
            else if (element is { NullableAnnotation: NullableAnnotation.None, IsReferenceType: true })
            {
                bool canBeNull = !IsTrusted(value) && TypeOf(value).IsNullable;
                elements[i] = element.WithNullableAnnotation(canBeNull ? NullableAnnotation.Annotated : NullableAnnotation.NotAnnotated);
                isKnown = false;
            }
        }

        return isKnown ? null : _symbols.Compilation.CreateTupleTypeSymbol([.. elements]);
    }

    private MirOperand IsMissing(Place place, MirType type, SourceSpan? span = null) => type.IsNullable ? Evaluate(MirType.Bool, new MirRvalue.IsNull(place), span)
        : IsNullable(type) ? Not(new MirOperand.Copy(HasValue(place)), span)
        : new MirOperand.ConstBool(false);

    private MirOperand Not(MirOperand value, SourceSpan? span = null) => Evaluate(MirType.Bool, new MirRvalue.Unary(MirUnaryOperator.Not, value), span);

    private MirOperand And(MirOperand left, MirOperand right) => Evaluate(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.And, left, right));

    /// <summary>What C# generates for <c>==</c>, <c>!=</c> and <c>Equals</c> of a record struct.</summary>
    /// <param name="called">For <c>Equals</c>: the method, which gets the address of the left one. The operators get copies of both.</param>
    private MirOperand LowerRecordEquality(IOperation left, IOperation right, bool isEqual, IMethodSymbol? called)
    {
        int mark = _open.Count;
        var first = called is null ? LowerCopy(left) : LowerReceiver(left, called, [right]);
        var result = AreEqual(first, LowerCopy(right), TypeOf(left), SpanOf(left));
        EndTemporaries(mark);
        return isEqual ? result : Not(result);
    }

    /// <summary>The copy, or the value itself if it moves, gets the new values.</summary>
    private MirOperand LowerWith(IWithOperation with) => LowerInitializer(LowerValue(with.Operand), TypeOf(with.Operand), with.Initializer);

    /// <summary>Stores the positional members of a record in the fields behind them.</summary>
    private void LowerPositional(MethodBody constructor, Dictionary<ISymbol, LocalId> fields)
    {
        foreach (var (field, parameter) in constructor.Positional)
        {
            var target = new Place(fields[field]);
            var source = Variable(_variables[parameter]);
            var type = TypeOf(source)!;
            Assign(target, new MirRvalue.Use(IsMoved(type) ? new MirOperand.Move(source.Root) : Duplicate(source, type)), _sink.ToSpan(parameter.Locations[0]));
        }
    }

    /// <summary>A target of which everything that C# evaluates before the value is known.</summary>
    /// <param name="Guards">They keep what the target is in, until it gets its value.</param>
    private sealed record PreparedTarget(IOperation Operation, Place? Place, PropertyAccess? Access, ImmutableArray<LocalId> Guards);

    /// <summary>
    /// First the targets, then the value, then the assignments, each from left to right. Every part of the value is in a temporary before the
    /// first assignment, so objects can change places.
    /// </summary>
    private void LowerDeconstruction(IDeconstructionAssignmentOperation operation)
    {
        if (ElementSwap.Find(operation) is { } swap && LowerSwap(swap, operation))
        {
            return;
        }

        int mark = _open.Count;
        var parts = Deconstruction.Of(operation);
        IOperation[] targets = [.. parts.Leaves().Select(p => p.Target)];
        PreparedTarget[] prepared = [.. targets.Select((t, i) => Prepare(t, targets[..i], [.. targets, operation.Value], [.. parts.Calls().Select(c => c.Method)])).ToArray()];

        int valueMark = _open.Count;
        var values = LowerParts(parts);
        EndTemporaries(valueMark);
        for (int i = 0; i < prepared.Length; i++)
        {
            StorePart(prepared[i], values[i].Value, values[i].Type);
        }

        EndTemporaries(mark);
    }

    /// <returns>False for elements that are copied, which need nothing special.</returns>
    private bool LowerSwap(ElementSwap swap, IOperation operation)
    {
        int mark = _open.Count;
        var type = TypeOf(swap.Collection);
        var collection = _arguments.Apply(swap.Collection.Type!);
        var element = collection is IArrayTypeSymbol array ? array.ElementType : ((INamedTypeSymbol)collection).TypeArguments[0];
        if (!IsMoved(_symbols.ToMirType(element)))
        {
            return false;
        }

        if (collection is IArrayTypeSymbol)
        {
            var place = LowerPlace(swap.Collection);
            RequireWritable(place, swap.Collection);
            var (first, second) = (LowerValue(swap.First, MirType.Int32), LowerValue(swap.Second, MirType.Int32));
            var borrowed = Evaluate(MirType.Reference(type, isExclusive: true), new MirRvalue.Borrow(place, IsExclusive: true), SpanOf(swap.Collection));
            Call(operation, StandardLibrary.SwapInArray(element.WithNullableAnnotation(NullableAnnotation.NotAnnotated)), [borrowed, first, second]);
        }
        else
        {
            var method = StandardLibrary.SwapInList(StandardLibrary.FindClass(collection)!);
            var list = LowerReceiver(swap.Collection, method, []);
            var (first, second) = (LowerValue(swap.First, MirType.Int32), LowerValue(swap.Second, MirType.Int32));
            Call(operation, method, [BorrowReceiver(list, method, swap.Collection), first, second]);
        }

        EndTemporaries(mark);
        return true;
    }

    /// <param name="before">The targets that get their values before this one.</param>
    /// <param name="others">Everything that is evaluated or called before this target gets its value.</param>
    /// <param name="methods">What gives the parts of the value.</param>
    private PreparedTarget Prepare(IOperation target, IOperation[] before, IOperation[] others, IMethodSymbol[] methods)
    {
        int mark = _open.Count;
        switch (target)
        {
            case IDiscardOperation or ILocalReferenceOperation { IsDeclaration: true }:
                return new PreparedTarget(target, null, null, []);

            case ILocalReferenceOperation { Local: var local } when _effects.IsLentLocal(local):
                ReportLentVariable(local, "a deconstruction cannot assign to it", target);
                return new PreparedTarget(target, NewTemporary(TypeOf(target)), null, []);

            case var _ when PropertyUse.Of(target) is { Property: var property } && IsComputed(property):
                var access = PrepareAccess(target, others[^1]);
                Guard(access.Object, access.Instance, isItself: true, IsNeeded);
                return new PreparedTarget(target, null, access, GuardsSince(mark));

            default:
                var place = StoredPlace(LowerPlace(target), target);
                RequireWritable(place, target);
                // C# takes the address of an element now if no other type can be in the array, and otherwise looks for the element later. The
                // indexer of a span is a method that gives the address.
                Check(target is IArrayElementReferenceOperation { Type.IsSealed: true } || IsElementOfSpan(target) ? place : LoadedBeforeValue(place), target);
                Guard(place, target, isItself: false, IsNeeded);
                return new PreparedTarget(target, place, null, GuardsSince(mark));
        }

        // An earlier target can be where the object of this one is.
        bool IsNeeded(MirType owner) => before.Any(b => b is not IDiscardOperation && IsMoved(TypeOf(b)) && _symbols.CanContain(_arguments.Apply(b.Type!), owner))
            || CanReplace(others, methods, owner);
    }

    private bool CanReplace(IEnumerable<IOperation> evaluated, IEnumerable<IMethodSymbol> called, MirType owner)
    {
        return evaluated.Any(e => _effects.MayReplaceOwner(e, CanContain)) || called.Any(c => _effects.MayReplaceOwner(c, CanContain));

        bool CanContain(ITypeSymbol type) => _symbols.CanContain(_arguments.Apply(type), owner);
    }

    /// <summary>Takes the newest guards out of the open temporaries. The caller ends them.</summary>
    private ImmutableArray<LocalId> GuardsSince(int mark)
    {
        ImmutableArray<LocalId> guards = [.. _open.Skip(mark).Where(o => o.IsGuard).Select(o => o.Local)];
        _open.RemoveAll(o => o.IsGuard && guards.Contains(o.Local));
        return guards;
    }

    private void StorePart(PreparedTarget target, MirOperand value, MirType type)
    {
        foreach (var guard in target.Guards.Reverse())
        {
            End(guard);
        }

        var span = SpanOf(target.Operation);
        switch (target)
        {
            case { Operation: IDiscardOperation }:
                if (value is MirOperand.Move { Source: var unused })
                {
                    End(unused);
                }

                break;

            case { Access: { } access }:
                var setter = access.Property.SetMethod!;
                CallAccessor(access, setter, Adapt(value, type, ToMirType(setter.Parameters[^1].Type), target.Operation));
                break;

            case { Place: { } place }:
                var declared = TypeOf(target.Operation);
                Store(place, Fit(Adapt(value, type, declared, target.Operation), declared, TypeOf(place) ?? declared, target.Operation), span);
                break;

            case { Operation: ILocalReferenceOperation { Local: var local } }:
                var variableType = IsInferred(local) ? type : ToMirType(local.Type);
                var adapted = Adapt(value, type, variableType, target.Operation);
                Assign(new Place(DeclareVariable(local, variableType, MirLocalKind.User)), new MirRvalue.Use(adapted), span);
                break;
        }
    }

    /// <summary>Whether a new variable of a deconstruction gets the type of its value.</summary>
    private static bool IsInferred(ILocalSymbol local) => local.DeclaringSyntaxReferences[0].GetSyntax().Parent is ParenthesizedVariableDesignationSyntax or DeclarationExpressionSyntax { Type.IsVar: true };

    /// <summary>What a target makes of its value, or null if it takes every type.</summary>
    private MirType? TypeOfTarget(IOperation target) => target switch
    {
        IDiscardOperation => null,
        ILocalReferenceOperation { IsDeclaration: true, Local: var local } => IsInferred(local) ? null : ToMirType(local.Type),
        _ when PropertyUse.Of(target) is { Property: { SetMethod: { } setter } property } && IsComputed(property) => ToMirType(setter.Parameters[^1].Type),
        _ => TypeOf(target),
    };

    /// <summary>
    /// Evaluates a value and returns its parts for the targets, each in a temporary of its own. C# first evaluates every single part, and every
    /// value that has a <c>Deconstruct</c>. Then it calls these methods and evaluates the other tuples, both from left to right.
    /// </summary>
    private List<(MirOperand Value, MirType Type)> LowerParts(Deconstruction whole)
    {
        Deconstruction.Part[] evaluated = [.. whole.Evaluated()];
        IMethodSymbol[] methods = [.. whole.Calls().Select(c => c.Method)];
        var parts = new List<(MirOperand Value, MirType Type)>[evaluated.Length];
        var later = new List<Action>();
        for (int i = 0; i < evaluated.Length; i++)
        {
            var part = evaluated[i].Of;
            var value = part.Value!;
            List<(MirOperand Value, MirType Type)> found = parts[i] = [];
            if (part.Parts.IsEmpty)
            {
                var type = (Deconstruction.TupleOf(value) is null ? null : TypeOfTarget(part.Target)) ?? TypeOf(value);
                found.Add((LowerValue(value, type), type));
            }
            else if (part.Method is { } method && !SmallTypes.HasParts(method))
            {
                IOperation[] others = [.. evaluated.Select(e => e.Of.Value!).Where(v => v != value)];
                var (receiver, guards) = LowerDeconstructed(value, _arguments.Apply(method), others, methods.Length > 1 ? methods : []);
                later.Add(() =>
                {
                    foreach (var guard in guards.Reverse())
                    {
                        End(guard);
                    }

                    Split(part, receiver, found, value);
                });
            }
            else if (evaluated[i].IsLate)
            {
                later.Add(() => SplitTemporary(ToLocal(LowerValue(value), TypeOf(value))));
            }
            else
            {
                var temporary = ToLocal(LowerValue(value), TypeOf(value));
                later.Add(() => SplitTemporary(temporary));
            }

            void SplitTemporary(LocalId temporary)
            {
                Split(part, new Place(temporary), found, value);
                EndIfReleased(new Place(temporary));
            }
        }

        later.ForEach(split => split());
        return [.. parts.SelectMany(p => p)];
    }

    /// <summary>An object, or a copy of a struct, whose <c>Deconstruct</c> is called after the other parts are evaluated.</summary>
    /// <param name="others">What is evaluated before the call.</param>
    /// <param name="methods">What is called before it.</param>
    private (Place Receiver, ImmutableArray<LocalId> Guards) LowerDeconstructed(IOperation value, IMethodSymbol method, IOperation[] others, IMethodSymbol[] methods)
    {
        var type = TypeOf(value);
        if (_symbols.IsMovedStruct(type))
        {
            return (LowerMovedReceiver(value, method, others, isCopied: true, isChanged: methods.Length > 0), []);
        }

        if (type.IsCopy)
        {
            return (LowerCopy(value), []);
        }

        int mark = _open.Count;
        var place = LowerObject(value);
        if (others.Length > 0)
        {
            Check(place.WithoutNonNull(), value);
        }

        Guard(place, value, isItself: true, owner => CanReplace(others, methods, owner));
        return (place, GuardsSince(mark));
    }

    /// <summary>Takes the parts out of a value.</summary>
    /// <param name="value">For a method of the program, only borrowed. The caller ends it.</param>
    private void Split(Deconstruction whole, Place value, List<(MirOperand Value, MirType Type)> parts, IOperation operation)
    {
        var type = TypeOf(value)!;
        var values = new List<(MirOperand Value, MirType Type)>();
        if (whole.Method is { } method && !SmallTypes.HasParts(method))
        {
            values.AddRange(LowerDeconstruct(_arguments.Apply(method), value, operation).Select(r => (Read(r, TypeOf(r)!), TypeOf(r)!)));
        }
        else
        {
            for (int i = 0; i < whole.Parts.Length; i++)
            {
                var part = whole.Method is not { } generated ? ElementOf(value, i, ElementType(type, i))
                    : PartOf(value, generated, i);
                values.Add((TakePart(part, TypeOf(part)!, operation), TypeOf(part)!));
            }
        }

        for (int i = 0; i < whole.Parts.Length; i++)
        {
            if (whole.Parts[i].Parts.IsEmpty)
            {
                parts.Add(values[i]);
                continue;
            }

            var inner = new Place(ToLocal(values[i].Value, values[i].Type));
            Split(whole.Parts[i], inner, parts, operation);
            EndIfReleased(inner);
        }
    }

    /// <summary>Calls a <c>Deconstruct</c> of the program.</summary>
    /// <param name="method">With type arguments, not type parameters.</param>
    /// <returns>Temporaries with the parts.</returns>
    private Place[] LowerDeconstruct(IMethodSymbol method, Place value, IOperation operation)
    {
        Place[] results = [.. method.Parameters.Select(p => NewTemporary(_symbols.ToMirType(p.Type)))];
        var arguments = ImmutableArray.CreateBuilder<MirOperand>();
        foreach (var result in results)
        {
            Assign(result, new MirRvalue.Use(InitialValue(TypeOf(result)!)));
            arguments.Add(Evaluate(MirType.Reference(TypeOf(result)!, isExclusive: true), new MirRvalue.Borrow(result, IsExclusive: true), SpanOf(operation)));
        }

        Call(operation, method, [BorrowReceiver(value, method, operation), .. arguments]);
        return results;
    }

    /// <summary>A part of a record struct or pair.</summary>
    /// <param name="deconstruct">See <see cref="SmallTypes.HasParts"/>.</param>
    private Place PartOf(Place value, IMethodSymbol deconstruct, int index) => deconstruct.ContainingType.IsRecord
        ? value.Field(ProgramSymbols.GetField(SmallTypes.PositionalField(deconstruct.ContainingType.OriginalDefinition, deconstruct.Parameters[index].Name)!))
        : ElementOf(value, index, ToMirType(deconstruct.Parameters[index].Type));

    /// <summary>The variables of a loop over tuples or record structs get their parts of a copy of the element.</summary>
    private void LowerLoopParts(Deconstruction whole, MirOperand element, MirType type, IOperation collection)
    {
        var value = new Place(ToLocal(element, type));
        var parts = new List<(MirOperand Value, MirType Type)>();
        Split(whole, value, parts, collection);
        EndIfReleased(value);
        foreach (var ((part, partType), target) in parts.Zip(whole.Leaves()))
        {
            StorePart(new PreparedTarget(target.Target, null, null, []), part, partType);
        }
    }
}
