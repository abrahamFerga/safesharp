using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Objects behind an interface, see ADR-0051.</summary>
internal sealed partial class MethodLowerer
{
    /// <summary>
    /// The interface of an object as its class implements it. If the declaration of the target says something else about null in the type
    /// arguments, <see cref="KeepsTypeArguments"/> reports that.
    /// </summary>
    private ITypeSymbol InterfaceOf(IConversionOperation upcast) =>
        InterfaceObjects.FindInterface(_arguments.Apply(upcast.Operand.Type!), _arguments.Apply(upcast.Type!))!;

    /// <summary>The class and the interface of a conversion. From now on, objects of the class can be behind the interface.</summary>
    private ClassId AddImplementer(IConversionOperation upcast)
    {
        var id = _symbols.ToMirType(InterfaceOf(upcast)).Class;
        _symbols.AddImplementer(id, ToMirType(upcast.Operand.Type!.WithNullableAnnotation(NullableAnnotation.None)).Class);
        return id;
    }

    /// <summary>Moves an object behind an interface.</summary>
    private MirOperand LowerUpcast(IConversionOperation upcast)
    {
        var type = TypeOf(upcast);
        var id = AddImplementer(upcast);
        return LowerValue(upcast.Operand) is MirOperand.Move { Source: var owner }
            ? Evaluate(type, new MirRvalue.Upcast(owner, id), SpanOf(upcast))
            : throw Unexpected("an object that nothing owns");
    }

    /// <summary>
    /// What a call through an interface runs: it looks at the class of the object and calls the method of that class. All the classes
    /// that can be there are known, because this is done again until nothing adds one.
    /// </summary>
    /// <param name="method">With type arguments, not type parameters.</param>
    /// <param name="receiver">The interface.</param>
    public static MirMethod LowerDispatch(IMethodSymbol method, ProgramSymbols symbols, DiagnosticSink sink, ITypeSymbol receiver)
    {
        var lowerer = Start(new MethodInstance(method, LendsExclusively: false, InstanceUse.Native, receiver), symbols, sink);
        int parameterCount = lowerer._locals.Count - 1;
        var classes = symbols.ImplementersOf(symbols.ToMirType(receiver).Class);
        if (classes.IsEmpty)
        {
            lowerer.Terminate(new MirTerminator.Fail(MirFailure.UnmatchedValue)); // No object can get here.
            return lowerer.Finish(parameterCount);
        }

        foreach (var (index, (id, type)) in classes.Index())
        {
            BlockBuilder? next = null;
            if (index < classes.Length - 1)
            {
                // The place is checked for the last class as well, so a wrong object cannot get anywhere.
                next = lowerer.NewBlock();
                var found = lowerer.NewBlock();
                var isClass = lowerer.Evaluate(MirType.Bool, new MirRvalue.IsClass(lowerer._this!.Value, id));
                lowerer.Terminate(new MirTerminator.CondBranch(isClass, found.Id, next.Id));
                lowerer._current = found;
            }

            var implementation = ProgramSymbols.FindImplementation(method, type);
            lowerer.CallImplementation(MethodEffects.IsDeclaration(implementation) ? symbols.GetDeclaration(implementation, type) : symbols.GetMethod(implementation), symbols.Effects.IsExclusive(implementation), id, parameterCount);
            if (next is not null)
            {
                lowerer._current = next;
            }
        }

        return lowerer.Finish(parameterCount);
    }

    /// <summary>Passes everything on that this method got, and returns what the other one returns.</summary>
    private void CallImplementation(MethodId method, bool isExclusive, ClassId type, int parameterCount)
    {
        var arguments = new List<MirOperand>
        {
            Evaluate(MirType.Reference(MirType.Owner(type), isExclusive, isLent: true), new MirRvalue.Borrow(_this!.Value.As(type), isExclusive, IsLent: true)),
        };
        foreach (var parameter in _locals.Take(parameterCount + 1).Skip(2).ToArray())
        {
            var place = new Place(parameter.Id);
            arguments.Add(Evaluate(parameter.Type, parameter.Type.IsReference
                ? BorrowAgain(place, parameter.Type)
                : new MirRvalue.Use(_symbols.IsCopied(parameter.Type) ? new MirOperand.Copy(place) : new MirOperand.Move(parameter.Id))));
        }

        Place? result = ReturnType == MirType.Void ? null : NewTemporary(ReturnType);
        var next = NewBlock();
        Terminate(new MirTerminator.Call(method, [.. arguments], result, next.Id, Span: null));
        _current = next;
        if (result is { } value)
        {
            Assign(new Place(LocalId.Return), ReturnType.IsReference ? BorrowAgain(value, ReturnType) : new MirRvalue.Use(Read(value, ReturnType)));
        }

        LowerReturn(null);

        static MirRvalue BorrowAgain(Place reference, MirType type)
        {
            bool isExclusive = type.Kind == MirTypeKind.ExclusiveReference;
            return type.IsSpan
                ? new MirRvalue.BorrowRange(reference.Referent(), null, null, isExclusive)
                : new MirRvalue.Borrow(reference.Referent(), isExclusive, IsLent: type.IsLent);
        }
    }

    /// <summary>The object of a class in a place whose type is an interface.</summary>
    private Place AsClass(Place place, ITypeSymbol type)
    {
        var owner = TypeOf(place) is { IsNullable: true } ? place.NonNull(isReferenced: true, isTrusted: true) : place;
        return owner.As(ToMirType(type).Class);
    }

    /// <summary>
    /// A pattern names a class. If objects of it never get behind the interface, the test is still valid. A class that differs only in
    /// the <c>?</c> of a type argument is the same one for .NET, see <see cref="ProgramSymbols.FindConfusedPatterns"/>.
    /// </summary>
    private void AddTestedClass(ITypeSymbol tested, IOperation pattern, ITypeSymbol type)
    {
        var place = ToMirType(tested.WithNullableAnnotation(NullableAnnotation.None));
        var applied = _arguments.Apply(type);
        if (KeepsTypeArguments(_symbols.ToMirType(InterfaceObjects.FindInterface(applied, _arguments.Apply(tested))!), place, pattern))
        {
            _symbols.AddImplementer(place.Class, _symbols.ToMirType(applied).Class);
            _symbols.AddTest(place.Class, applied, Id, SpanOf(pattern));
        }
    }

    /// <summary>Takes the whole object out of the tested place, now as one of its class. See <see cref="LowerMatched"/>.</summary>
    private void TakeMatched(LocalId variable, IOperation value, Place tested, MirType type)
    {
        var span = SpanOf(value);
        var whole = ToLocal(ReadPlace(tested, value, _open.Count, _effects.ReasonToTake(value, SpanOf)), TypeOf(tested)!);
        if (_locals[whole.Index].Type is { IsNullable: true, Element: { } element })
        {
            whole = ToLocal(Evaluate(element, new MirRvalue.Unwrap(whole, IsTrusted: true), span), element);
        }

        Assign(new Place(variable), new MirRvalue.Downcast(whole, type.Class), span);
    }
}
