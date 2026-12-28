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
            return null;
        }

        if (Deconstruction.TupleOf(operation) is { } tuple && SmallTypes.IsTuple(SmallTypeOf(type)))
        {
            return LowerTuple(tuple, type);
        }

        var actual = TypeOf(operation);
        return actual != type && (SmallTypeOf(actual) ?? SmallTypeOf(type)) is not null ? Adapt(LowerValue(operation), actual, type, operation) : null;
    }

    private MirOperand LowerSmallConversion(IConversionOperation conversion)
    {
        var (operand, type) = (conversion.Operand, TypeOf(conversion));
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
            Deconstruction.TupleOf(side) is { } tuple ? new Compared(default, null, [.. tuple.Elements.Select(Evaluated).ToArray()])
            : NullTest.IsNull(side) ? new Compared(default, null, [])
            : new Compared(LowerCopy(side), TypeOf(side), []);

        ImmutableArray<Compared> ElementsOf(Compared tuple) => tuple.Type is not { } type ? tuple.Elements
            : [.. SmallTypeOf(type)!.TypeArguments.Select((_, i) => ElementType(type, i) is var element ? new Compared(ElementOf(tuple.Place, i, element), element, []) : throw Unexpected("no element"))];

        MirOperand AreEqual(Compared a, Compared b)
        {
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

        MirOperand IsMissing(Place place, MirType type) => type.IsNullable ? Evaluate(MirType.Bool, new MirRvalue.IsNull(place))
            : SmallTypes.IsNullable(SmallTypeOf(type)) ? Not(new MirOperand.Copy(HasValue(place)))
            : new MirOperand.ConstBool(false);
    }

    private MirOperand Not(MirOperand value) => Evaluate(MirType.Bool, new MirRvalue.Unary(MirUnaryOperator.Not, value));

    private MirOperand And(MirOperand left, MirOperand right) => Evaluate(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.And, left, right));

    /// <summary>What C# generates for <c>==</c>, <c>!=</c> and <c>Equals</c> of a record struct.</summary>
    private MirOperand LowerRecordEquality(IOperation left, IOperation right, bool isEqual)
    {
        int mark = _open.Count;
        var first = LowerCopy(left);
        var result = AreEqual(first, LowerCopy(right), TypeOf(left));
        EndTemporaries(mark);
        return isEqual ? result : Not(result);
    }

    /// <summary>The copy, or the value itself if it moves, gets the new values.</summary>
    private MirOperand LowerWith(IWithOperation with) => LowerInitializer(LowerValue(with.Operand), TypeOf(with), with.Initializer);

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
        PreparedTarget[] prepared = [.. targets.Select((t, i) => Prepare(t, targets[..i], [.. targets, operation.Value])).ToArray()];

        int valueMark = _open.Count;
        var values = new List<(MirOperand Value, MirType Type)>();
        LowerParts(parts, values);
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
    private PreparedTarget Prepare(IOperation target, IOperation[] before, IOperation[] others)
    {
        int mark = _open.Count;
        switch (target)
        {
            case IDiscardOperation or ILocalReferenceOperation { IsDeclaration: true }:
                return new PreparedTarget(target, null, null, []);

            case ILocalReferenceOperation { Local: var local } when _effects.IsLentLocal(local):
                ReportLentVariable(local, "a deconstruction cannot assign to it", target);
                return new PreparedTarget(target, NewTemporary(TypeOf(target)), null, []);

            case IPropertyReferenceOperation { Property: var property } reference when IsComputed(property):
                var access = PrepareAccess(reference, others[^1]);
                Guard(access.Object, access.Instance, isItself: true, IsNeeded);
                return new PreparedTarget(target, null, access, Guards());

            default:
                var place = StoredPlace(LowerPlace(target), target);
                RequireWritable(place, target);
                // C# takes the address of an element now if no other type can be in the array, and otherwise looks for the element later.
                Check(target is IArrayElementReferenceOperation { Type.IsSealed: true } ? place : LoadedBeforeValue(place), target);
                Guard(place, target, isItself: false, IsNeeded);
                return new PreparedTarget(target, place, null, Guards());
        }

        // An earlier target can be where the object of this one is.
        bool IsNeeded(MirType owner) => before.Any(b => b is not IDiscardOperation && IsMoved(TypeOf(b)) && _symbols.CanContain(_arguments.Apply(b.Type!), owner))
            || others.Any(o => _effects.MayReplaceOwner(o, t => _symbols.CanContain(_arguments.Apply(t), owner)));

        ImmutableArray<LocalId> Guards()
        {
            ImmutableArray<LocalId> guards = [.. _open.Skip(mark).Where(o => o.IsGuard).Select(o => o.Local)];
            _open.RemoveAll(o => o.IsGuard && guards.Contains(o.Local));
            return guards;
        }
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
                var variableType = IsVar(local) ? type : ToMirType(local.Type);
                var adapted = Adapt(value, type, variableType, target.Operation);
                Assign(new Place(DeclareVariable(local, variableType, MirLocalKind.User)), new MirRvalue.Use(adapted), span);
                break;
        }

        static bool IsVar(ILocalSymbol local) => local.DeclaringSyntaxReferences[0].GetSyntax().Parent is ParenthesizedVariableDesignationSyntax or DeclarationExpressionSyntax { Type.IsVar: true };
    }

    /// <summary>Evaluates a value and adds its parts for the targets, each in a temporary of its own.</summary>
    private void LowerParts(Deconstruction whole, List<(MirOperand Value, MirType Type)> parts)
    {
        var value = whole.Value!;
        if (whole.Parts.IsEmpty)
        {
            parts.Add((LowerValue(value), TypeOf(value)));
        }
        else if (Deconstruction.TupleOf(value) is not null)
        {
            foreach (var part in whole.Parts)
            {
                LowerParts(part, parts);
            }
        }
        else if (whole.Method is { } method && !SmallTypes.HasParts(method))
        {
            Split(whole, LowerReceiver(value, _arguments.Apply(method), []), parts, value);
        }
        else
        {
            var temporary = new Place(ToLocal(LowerValue(value), TypeOf(value)));
            Split(whole, temporary, parts, value);
            EndIfReleased(temporary);
        }
    }

    /// <summary>Takes the parts out of a value.</summary>
    /// <param name="value">For a method of the program, only borrowed. The caller ends it.</param>
    private void Split(Deconstruction whole, Place value, List<(MirOperand Value, MirType Type)> parts, IOperation operation)
    {
        var type = TypeOf(value)!;
        var values = new List<(MirOperand Value, MirType Type)>();
        if (whole.Method is { } method && !SmallTypes.HasParts(method))
        {
            var called = _arguments.Apply(method);
            Place[] results = [.. called.Parameters.Select(p => NewTemporary(_symbols.ToMirType(p.Type)))];
            var arguments = ImmutableArray.CreateBuilder<MirOperand>();
            foreach (var result in results)
            {
                Assign(result, new MirRvalue.Use(InitialValue(TypeOf(result)!)));
                arguments.Add(Evaluate(MirType.Reference(TypeOf(result)!, isExclusive: true), new MirRvalue.Borrow(result, IsExclusive: true), SpanOf(operation)));
            }

            Call(operation, called, [BorrowReceiver(value, called, operation), .. arguments]);
            values.AddRange(results.Select(r => (Read(r, TypeOf(r)!), TypeOf(r)!)));
        }
        else
        {
            for (int i = 0; i < whole.Parts.Length; i++)
            {
                var part = whole.Method is not { } generated ? ElementOf(value, i, ElementType(type, i))
                    : generated.ContainingType.IsRecord ? value.Field(ProgramSymbols.GetField(SmallTypes.PositionalField(generated.ContainingType.OriginalDefinition, generated.Parameters[i].Name)!))
                    : ElementOf(value, i, ToMirType(generated.Parameters[i].Type));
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
