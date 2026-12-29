using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Delegates, see ADR-0049. The code of a lambda is a method that gets a reference to each captured variable, and a delegate is these
/// references. So the analyses see borrows and direct calls, and nothing that they do not know.
/// </summary>
internal sealed partial class MethodLowerer
{
    /// <summary>The variables and parameters that are delegates, with a local reference for each part of what they borrow.</summary>
    private Dictionary<ISymbol, (DelegateShape Shape, ImmutableArray<LocalId> References)> _delegates = new(SymbolEqualityComparer.Default);

    /// <summary>The lambda whose code this is, or null for the code of <see cref="_method"/> itself.</summary>
    private DelegateShape? _lambda;

    /// <summary>A borrow for one part of a delegate, which is not evaluated yet.</summary>
    private readonly record struct Loan(MirType Type, MirRvalue Borrow);

    /// <summary>The parameters of the code of a lambda, or of a delegate that is not known.</summary>
    private void DeclareParameters(DelegateShape shape)
    {
        if (shape.Lambda is not { } lambda)
        {
            foreach (var type in shape.Environment)
            {
                NewVariable(type, MirLocalKind.Parameter, name: null, isScoped: !Sequences.IsSequence(shape.Type));
            }

            if (Sequences.IsSequence(shape.Type))
            {
                foreach (var type in shape.Parameters)
                {
                    NewVariable(type, MirLocalKind.Parameter, name: null, isScoped: type.IsReference);
                }

                return;
            }

            foreach (var (parameter, type) in shape.Type.DelegateInvokeMethod!.Parameters.Zip(shape.Parameters))
            {
                DeclareVariable(parameter, type, MirLocalKind.Parameter, isScoped: type.IsReference);
            }

            return;
        }

        foreach (var (variable, type) in shape.Captured.Where(c => c.Variable is not null))
        {
            string name = (variable as IFieldSymbol)?.AssociatedSymbol?.Name ?? variable!.Name;
            _variables.Add(variable!, NewVariable(type, MirLocalKind.Parameter, name, isScoped: true));
        }

        foreach (var (variable, captured) in shape.Delegates)
        {
            DeclareDelegate(variable, captured, MirLocalKind.Parameter);
        }

        foreach (var (parameter, type) in lambda.Symbol.Parameters.Zip(shape.Parameters))
        {
            DeclareVariable(parameter, type, MirLocalKind.Parameter, isScoped: type.IsReference);
        }
    }

    private ImmutableArray<LocalId> DeclareDelegate(ISymbol variable, DelegateShape shape, MirLocalKind kind)
    {
        ImmutableArray<LocalId> references = [.. shape.Environment.Select(t => NewVariable(t, kind, variable.Name, isScoped: kind == MirLocalKind.Parameter))];
        _delegates.Add(variable, (shape, references));
        return references;
    }

    /// <summary>The loans last as long as something uses the variable.</summary>
    private void LowerDelegateVariable(ILocalSymbol variable, IOperation value)
    {
        int mark = _open.Count;
        bool isVar = variable.DeclaringSyntaxReferences[0].GetSyntax() is VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Type.IsVar: true } };
        var (shape, loans) = LowerDelegate(value, isVar ? null : _arguments.Apply(variable.Type));
        EndGuards(mark);
        KeepTemporaries(mark);
        foreach (var (reference, loan) in DeclareDelegate(variable, shape, MirLocalKind.User).Zip(loans))
        {
            Assign(new Place(reference), loan.Borrow, SpanOf(value));
        }
    }

    /// <summary>What a delegate calls, and the loans that whoever gets it needs. The caller ends the temporaries.</summary>
    /// <param name="type">For a sequence: the type that it must have, with type arguments, or null.</param>
    private (DelegateShape Shape, ImmutableArray<Loan> Loans) LowerDelegate(IOperation value, ITypeSymbol? type = null)
    {
        if (Sequences.IsSequence(value.Type))
        {
            return LowerSequence(value, type);
        }

        if (Delegates.VariableOf(value) is { } variable)
        {
            var (shape, references) = FindDelegate(variable, value);
            return (shape, [.. references.Select(Reborrow)]);
        }

        return value switch
        {
            IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda } => LowerLambda(value, lambda),
            IDelegateCreationOperation { Target: IMethodReferenceOperation reference } => LowerMethodName(value, reference),
            _ => throw Unexpected($"a delegate from {value.Kind}"),
        };
    }

    private Loan Reborrow(LocalId reference)
    {
        var type = _locals[reference.Index].Type;
        return new Loan(type, new MirRvalue.Borrow(new Place(reference).Referent(), type.Kind == MirTypeKind.ExclusiveReference, IsLent: type.IsLent));
    }

    private (DelegateShape Shape, ImmutableArray<LocalId> References) FindDelegate(ISymbol variable, IOperation use)
    {
        if (_delegates.TryGetValue(variable, out var found))
        {
            return found;
        }

        _sink.Unsupported($"use of '{variable.Name}', which another section of the switch declares", use.Syntax.GetLocation());
        if (Sequences.IsSequence(use.Type))
        {
            return (UnknownSequence(_arguments.Apply(use.Type!)), []);
        }

        return (NewShape((INamedTypeSymbol)_arguments.Apply(use.Type!), method: null, [], VoidOr(use.Type!)), []);

        MirType VoidOr(ITypeSymbol type) => ToMirType(((INamedTypeSymbol)type).DelegateInvokeMethod!.ReturnType);
    }

    private DelegateShape NewShape(INamedTypeSymbol type, IMethodSymbol? method, ImmutableArray<MirType> environment, MirType returnType) => _symbols.Intern(new DelegateShape
    {
        Type = type,
        Method = method,
        Parameters = [.. (method ?? type.DelegateInvokeMethod!).Parameters.Select(p => _symbols.ToParameterType(p.Type, p.RefKind, Delegates.Lends(type)))],
        ReturnType = returnType,
        Environment = environment,
    });

    private (DelegateShape Shape, ImmutableArray<Loan> Loans) LowerLambda(IOperation creation, IAnonymousFunctionOperation lambda)
    {
        var captured = ImmutableArray.CreateBuilder<CapturedVariable>();
        var delegates = ImmutableArray.CreateBuilder<(ISymbol, DelegateShape)>();
        var loans = ImmutableArray.CreateBuilder<Loan>();
        var others = ImmutableArray.CreateBuilder<Loan>();
        bool isValid = true;
        foreach (var (variable, uses) in _effects.CapturedBy(lambda))
        {
            if (variable is not null && Delegates.IsShaped(uses[0].Type))
            {
                var (shape, references) = FindDelegate(variable, uses[0]);
                delegates.Add((variable, shape));
                others.AddRange(references.Select(Reborrow));
                continue;
            }

            if (Capture(variable, uses, creation) is not { } place)
            {
                isValid = false;
                continue;
            }

            bool isExclusive = _effects.IsChangedBy(uses, _exclusiveLentLocals.Contains);
            var type = MirType.Reference(TypeOf(place)!, isExclusive, isLent: IsLentObject(place));
            if (isExclusive)
            {
                RequireWritable(place, uses[0]);
            }

            captured.Add(new CapturedVariable(variable, type));
            loans.Add(new Loan(type, new MirRvalue.Borrow(place, isExclusive, IsLent: type.IsLent)));
        }

        var delegateType = (INamedTypeSymbol)_arguments.Apply(creation.Type!);
        bool isLent = Delegates.Lends(delegateType);
        ImmutableArray<Loan> all = [.. loans, .. others];
        if (!isValid)
        {
            // Its code would report the same variable again.
            return (NewShape(delegateType, method: null, [.. all.Select(l => l.Type)], _symbols.ToMirType(delegateType.DelegateInvokeMethod!.ReturnType)), all);
        }

        _symbols.StartCall(creation);
        var created = _symbols.Intern(new DelegateShape
        {
            Type = delegateType,
            Method = _method,
            Lambda = lambda,
            Receiver = _receiver,
            Captured = captured.ToImmutable(),
            Delegates = delegates.ToImmutable(),
            Parameters = [.. lambda.Symbol.Parameters.Select(p => _symbols.ToParameterType(_arguments.Apply(p.Type), p.RefKind, isLent))],
            ReturnType = _symbols.ToMirType(delegateType.DelegateInvokeMethod!.ReturnType),
            Environment = [.. all.Select(l => l.Type)],
            StandsForItself = _standsForItself,
        });
        _lambda?.Inner.Add(created);
        _symbols.GetCode(created); // Also if nothing calls it, so that its errors are found.
        return (created, all);
    }

    /// <summary>Whether the place is an object that this lambda got from a delegate that only lends it, or a part of one.</summary>
    private bool IsLentToLambda(Place place) => _lambda is { Lambda: { } lambda } && Delegates.Lends(_lambda.Type)
        && lambda.Symbol.Parameters.Any(p => p.RefKind == RefKind.None && _variables.TryGetValue(p, out var local) && local == place.Root);

    /// <summary>The place of a captured variable or field, or null after an error.</summary>
    /// <param name="variable">Null for <c>this</c>.</param>
    private Place? Capture(ISymbol? variable, ImmutableArray<IOperation> uses, IOperation creation)
    {
        if (variable is null)
        {
            if (_this is null)
            {
                _sink.Unsupported("use of an object in a lambda in its own constructor; the object is only complete at the end", uses[0].Syntax.GetLocation());
            }

            return _this;
        }

        if (variable is IFieldSymbol || CapturedParameters.IsUse(uses[0]))
        {
            return LowerPlace(uses[0]);
        }

        if (!_variables.TryGetValue(variable, out var local))
        {
            _sink.Unsupported($"use of '{variable.Name}', which another section of the switch declares", uses[0].Syntax.GetLocation());
            return null;
        }

        if (variable is ILocalSymbol symbol && (_effects.IsMatched(symbol) || _effects.MovesOn(symbol)))
        {
            _sink.Unsupported(
                _effects.IsMatched(symbol)
                    ? $"use of '{variable.Name}' in a lambda, because a pattern gives it an object of a union; test the union in the lambda"
                    : $"use of '{variable.Name}' in a lambda, because it moves on to other objects; declare another variable with the object",
                uses[0].Syntax.GetLocation());
            return null;
        }

        AddUseOfMatched(variable, creation);
        return Variable(local);
    }

    private (DelegateShape Shape, ImmutableArray<Loan> Loans) LowerMethodName(IOperation creation, IMethodReferenceOperation reference)
    {
        var delegateType = (INamedTypeSymbol)_arguments.Apply(creation.Type!);
        var method = ProgramSymbols.Implementation(_arguments.Apply(reference.Method));
        Loan[] loans = [];
        if (reference.Instance is { } instance)
        {
            var place = LowerObject(instance);
            bool isExclusive = _symbols.Effects.IsExclusive(method);
            if (isExclusive)
            {
                RequireWritable(place, instance);
            }

            var type = TypeOfThis(_symbols, method.ContainingType, isExclusive);
            loans = [new Loan(type, new MirRvalue.Borrow(place, isExclusive, IsLent: type.IsLent))];
        }

        if (_symbols.Effects.Lends(method))
        {
            _sink.Unsupported($"'{method.Name}' as a delegate, because it lends what it returns and whoever calls a delegate becomes its owner", reference.Syntax.GetLocation());
        }
        else if (method.Parameters.Any(Comparisons.IsLent))
        {
            _sink.Unsupported($"'{method.Name}' as a delegate, because it only borrows its object; write a lambda that calls it", reference.Syntax.GetLocation());
        }
        else if (Delegates.Lends(delegateType) && method.Parameters.Any(p => p.RefKind == RefKind.None && SubsetTypes.IsOwner(p.Type)))
        {
            _sink.Unsupported($"'{method.Name}' as a '{delegateType.Name}', because it takes its objects and a '{delegateType.Name}' only looks at them; write a lambda that passes them on with 'in'", reference.Syntax.GetLocation());
        }
        else
        {
            return (NewShape(delegateType, method, [.. loans.Select(l => l.Type)], _symbols.ToMirType(method.ReturnType)), [.. loans]);
        }

        // After an error, so that the program still has valid types.
        return (NewShape(delegateType, method: null, [.. loans.Select(l => l.Type)], _symbols.ToMirType(delegateType.DelegateInvokeMethod!.ReturnType)), [.. loans]);
    }

    /// <summary>
    /// A call of a delegate. What it borrows is only used at the call itself, so an argument can call it as well. C# evaluates the
    /// delegate first, but nothing can assign its variable.
    /// </summary>
    private MirOperand? LowerDelegateCall(IInvocationOperation invocation)
    {
        int mark = _open.Count;
        var (shape, references) = FindDelegate(Delegates.VariableOf(invocation.Instance!)!, invocation.Instance!);
        var arguments = new MirOperand[shape.Parameters.Length];
        foreach (var argument in invocation.Arguments)
        {
            int position = argument.Parameter!.Ordinal;
            arguments[position] = argument.Parameter.RefKind == RefKind.Out
                ? LowerOutArgument(argument.Value, shape.Parameters[position])
                : LowerArgument(argument.Value, shape.Parameters[position]);
        }

        EndGuards(mark);
        MirOperand[] environment = [.. Evaluate(references.Select(Reborrow), invocation)];
        _symbols.StartCall(invocation);
        var id = shape is { Lambda: null, Method: { } method } ? _symbols.GetMethod(method) : _symbols.GetCode(shape);
        var result = Call(invocation, id, shape.ReturnType, [.. environment, .. arguments]);
        EndTemporaries(mark);
        return result is null ? null : Fit(result, shape.ReturnType, TypeOf(invocation), invocation);
    }

    private IEnumerable<MirOperand> Evaluate(IEnumerable<Loan> loans, IOperation operation) => loans.Select(l => Evaluate(l.Type, l.Borrow, SpanOf(operation)));
}
