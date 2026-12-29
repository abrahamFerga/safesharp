using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Sequences and iterators, see ADR-0053. The code of an iterator becomes a part of the loop: <c>yield return</c> runs the body of the loop
/// and goes on. So the analyses see one method, and nothing that they do not know.
/// </summary>
internal sealed partial class MethodLowerer
{
    /// <summary>More bodies than this in one method are an error, because loops in each other can need very many.</summary>
    private const int MaxLoopBodies = 1_000;

    /// <summary>The same for the statements of MIR in all of them. The analyses and LLVM take more than linear time for one method.</summary>
    private const int MaxCopiedStatements = 15_000;

    private const string LessCopies = "; use fewer 'yield return', or fewer loops inside each other";

    /// <summary>
    /// How deep the code of iterators can be inside each other, in statements. It keeps the lowerer within its stack, which has room for
    /// twice as many.
    /// </summary>
    private const int MaxLevels = 6_000;

    /// <summary>What an iterator needs of <see cref="MaxLevels"/> besides its statements.</summary>
    private const int LevelsOfIterator = 5;

    /// <summary>What a loop that is still one in MIR needs, because the analyses take much more time for each around another.</summary>
    private const int LevelsOfLoop = 20;

    private int _loopBodies;
    private int _iterators;
    private int _levels;

    /// <summary>The statements that are no part of a loop over an iterator.</summary>
    private int _statementsBefore;
    private int _copiedBefore;

    /// <summary>Whether the method exceeds a limit. Then no loop goes through an iterator any more, because that could take for ever.</summary>
    private bool _isTooLarge;

    /// <summary>The iterator whose code is being lowered, or null for the code of the method itself.</summary>
    private Iteration? _iteration;

    /// <summary>One element for one round of a loop.</summary>
    /// <param name="Value">A value or a string. Null for an object, or for a reference to a value.</param>
    /// <param name="Place">Where the element is, if it has no value here.</param>
    /// <param name="Type">The type of the element.</param>
    private readonly record struct SequenceElement(MirOperand? Value, Place Place, MirType Type);

    /// <param name="Element">The type of the elements.</param>
    /// <param name="Consume">Lowers what the loop does with an element. After it, the code of the iterator goes on.</param>
    /// <param name="ScopeCount">The number of scopes that stay open when the iterator ends.</param>
    /// <param name="Callers">See <see cref="DelegateShape.Callers"/>.</param>
    private sealed record Iteration(MirType Element, Action<SequenceElement> Consume, BlockBuilder Exit, int ScopeCount, ImmutableArray<IMethodSymbol> Callers);

    /// <summary>Everything that belongs to the code of one method, while the code of another one is lowered into the same method of MIR.</summary>
    private sealed record Frame(
        IMethodSymbol Method,
        ITypeSymbol? Receiver,
        TypeArguments Arguments,
        MethodEffects Effects,
        bool IsOfLibrary,
        Dictionary<ISymbol, LocalId> Variables,
        Dictionary<ISymbol, (DelegateShape, ImmutableArray<LocalId>)> Delegates,
        Dictionary<ISymbol, LocalId> Matched,
        Dictionary<ILabelSymbol, (BlockBuilder Block, int ScopeCount)> Labels,
        List<JumpTarget> JumpTargets,
        Dictionary<ISymbol, LocalId>? Fields,
        Place? This,
        bool LendsExclusively,
        bool StandsForItself,
        DelegateShape? Lambda,
        ImmutableHashSet<ILocalSymbol> ExclusiveLentLocals,
        Place Initialized,
        Iteration? Iteration);

    private Frame CurrentFrame() => new(_method, _receiver, _arguments, _effects, _isOfLibrary, _variables, _delegates, _matched, _labels, _jumpTargets, _fields, _this,
        _lendsExclusively, _standsForItself, _lambda, _exclusiveLentLocals, _initialized, _iteration);

    private void Enter(Frame frame)
    {
        (_method, _receiver, _arguments, _effects, _isOfLibrary) = (frame.Method, frame.Receiver, frame.Arguments, frame.Effects, frame.IsOfLibrary);
        (_variables, _delegates, _matched, _labels, _jumpTargets, _fields) = (frame.Variables, frame.Delegates, frame.Matched, frame.Labels, frame.JumpTargets, frame.Fields);
        (_this, _lendsExclusively, _standsForItself, _lambda) = (frame.This, frame.LendsExclusively, frame.StandsForItself, frame.Lambda);
        (_exclusiveLentLocals, _initialized, _iteration) = (frame.ExclusiveLentLocals, frame.Initialized, frame.Iteration);
    }

    /// <summary>Another copy of the code in a frame, which declares its variables again.</summary>
    private static Frame Copy(Frame frame) => frame with
    {
        Variables = new(frame.Variables, SymbolEqualityComparer.Default),
        Delegates = new(frame.Delegates, SymbolEqualityComparer.Default),
        Matched = new(frame.Matched, SymbolEqualityComparer.Default),
        Labels = new(frame.Labels, SymbolEqualityComparer.Default),
        JumpTargets = [.. frame.JumpTargets],
    };

    private DelegateShape UnknownSequence(ITypeSymbol type) => _symbols.UnknownSequence((INamedTypeSymbol)type, _symbols.ToMirType(Sequences.ElementOf(type)!));

    /// <summary>What a sequence is, and what it borrows. The caller ends the temporaries.</summary>
    /// <param name="expected">The type of the parameter or variable that gets it, with type arguments, or null.</param>
    private (DelegateShape Shape, ImmutableArray<Loan> Loans) LowerSequence(IOperation value, ITypeSymbol? expected)
    {
        value = Sequences.Unwrap(value);
        DelegateShape shape;
        ImmutableArray<Loan> loans;
        if (Delegates.VariableOf(value) is { } variable)
        {
            (shape, var references) = FindDelegate(variable, value);
            loans = [.. references.Select(Reborrow)];
        }
        else if (Sequences.CallOf(value) is var (iterator, instance, arguments))
        {
            (shape, loans) = LowerIteratorCall(value, _arguments.Apply(iterator), instance, arguments);
        }
        else if (Sequences.CollectionOf(value) is var (collection, items))
        {
            if (NullTest.IsAsserted(collection))
            {
                // .NET would fail when the loop starts, after everything before it.
                Report(DiagnosticCodes.MayBeNull, $"'{collection.Syntax}' can be null here, and C# does not check for null when it makes a sequence of it; compare it with null before, without '!'", collection);
                return (UnknownSequence(_arguments.Apply(value.Type!)), []);
            }

            (shape, loans) = LowerCollection(collection, items);
        }
        else
        {
            throw Unexpected($"a sequence from {value.Kind}");
        }

        if (expected is not null && _symbols.ToMirType(Sequences.ElementOf(expected)!) != shape.ReturnType)
        {
            Report(
                DiagnosticCodes.MayBeNull,
                $"the elements of '{value.Syntax}' have the type '{MirPrinter.TypeName(_symbols.Classes, shape.ReturnType)}', but this needs '{MirPrinter.TypeName(_symbols.Classes, _symbols.ToMirType(Sequences.ElementOf(expected)!))}'; the '?' of an element cannot change, because null could then be used as an object",
                value);
            return (UnknownSequence(expected), []);
        }

        return (shape, loans);
    }

    /// <summary>An array, string or collection, or an object or struct of the program with a <c>GetEnumerator()</c>.</summary>
    private (DelegateShape Shape, ImmutableArray<Loan> Loans) LowerCollection(IOperation collection, string items)
    {
        var type = _arguments.Apply(collection.Type!);
        if (Sequences.FindOwn(type) is { IsIterator: var isIterator } own)
        {
            return isIterator ? LowerIteratorCall(collection, own.GetEnumerator, collection, [])
                : LowerOwnCollection(collection, type, own);
        }

        int mark = _open.Count;
        var place = TypeOf(collection).IsText ? new Place(ToLocal(LowerPresentText(collection), MirType.String)) : LowerObject(collection);
        if (TypeOf(collection).IsText)
        {
            _open.Add((place.Root, IsGuard: false));
        }

        EndGuards(mark);
        var referent = TypeOf(place)!;
        var reference = MirType.Reference(referent.IsNullable ? referent.Element! : referent, isExclusive: false, isLent: referent.IsOwner);
        return (_symbols.Intern(new DelegateShape
        {
            Type = SequenceOf(type, items),
            Collection = type.WithNullableAnnotation(NullableAnnotation.None),
            Items = items,
            Parameters = [],
            ReturnType = ElementTypeOf(type, items),
            Environment = [reference],
        }), [Keep(reference, new MirRvalue.Borrow(place, IsExclusive: false, IsLent: reference.IsLent), collection)]);
    }

    private (DelegateShape Shape, ImmutableArray<Loan> Loans) LowerOwnCollection(IOperation collection, ITypeSymbol type, Sequences.OwnLoop own)
    {
        int mark = _open.Count;
        var start = own.GetEnumerator;
        if (_symbols.Effects.Lends(start))
        {
            _sink.Unsupported($"a loop over '{collection.Syntax}', because '{start.ToDisplayString()}' only lends its enumerator, and the next loop would go on with it; return a new one", collection.Syntax.GetLocation());
            return (UnknownSequence(SequenceOf(type, "")), []);
        }

        var place = LowerReceiver(collection, start, []);
        EndGuards(mark);
        bool isExclusive = _symbols.Effects.IsExclusive(start);
        if (isExclusive && type.IsValueType)
        {
            _sink.Unsupported($"a loop over '{collection.Syntax}', because '{start.ToDisplayString()}' changes the struct; C# could call it on a copy, so declare it 'readonly'", collection.Syntax.GetLocation());
        }
        else if (isExclusive)
        {
            RequireWritable(place, collection);
        }

        var reference = TypeOfThis(_symbols, type, isExclusive);
        return (_symbols.Intern(new DelegateShape
        {
            Type = SequenceOf(type, ""),
            Collection = type.WithNullableAnnotation(NullableAnnotation.None),
            Parameters = [],
            ReturnType = _symbols.ToMirType(own.Current.Type),
            Environment = [reference],
        }), [Keep(reference, new MirRvalue.Borrow(place, isExclusive, IsLent: reference.IsLent), collection)]);
    }

    private INamedTypeSymbol SequenceOf(ITypeSymbol type, string items)
    {
        var element = type switch
        {
            IArrayTypeSymbol array => array.ElementType,
            { SpecialType: SpecialType.System_String } => _symbols.Compilation.GetSpecialType(SpecialType.System_Char),
            _ when StandardLibrary.FindClass(type) is { } found => StandardLibrary.FindLoopMembers(found, items).ItemsAt[0].ReturnType,
            _ => Sequences.ElementOf(type)!,
        };
        return ProgramSymbols.Construct(_symbols.Compilation.GetSpecialType(SpecialType.System_Collections_Generic_IEnumerable_T), [element]);
    }

    private MirType ElementTypeOf(ITypeSymbol type, string items) => _symbols.ToMirType(Sequences.ElementOf(SequenceOf(type, items))!);

    /// <summary>Borrows something now, as C# takes it now, and gives a loan for as long as the sequence is used.</summary>
    private Loan Keep(MirType reference, MirRvalue borrow, IOperation operation)
    {
        var kept = NewReference(reference, NameFor(operation));
        Assign(kept, borrow, SpanOf(operation));
        return Reborrow(kept.Root);
    }

    /// <summary>A temporary with a name for messages about what is behind it.</summary>
    private Place NewReference(MirType type, string name) => new(NewLocal(type, MirLocalKind.Temporary, name));

    private static string NameFor(IOperation operation) =>
        operation.Syntax.ToString() is { Length: <= 40 } text && !text.Any(char.IsControl) ? text : "the sequence";

    /// <summary>
    /// Whether the code of an iterator needs another one, also through others. An iterator that is only checked does not contain the code
    /// of others, so this does not depend on what the program uses.
    /// </summary>
    private bool GoesThrough(IMethodSymbol iterator, IMethodSymbol other)
    {
        var known = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default) { iterator };
        var pending = new Stack<IMethodSymbol>(known);
        while (pending.TryPop(out var next))
        {
            var operations = new Stack<IOperation>([_symbols.BodyOf(next).Body!]);
            while (operations.TryPop(out var operation))
            {
                var called = Sequences.CalledBy(operation).Select(c => c.Method).Where(Sequences.IsIterator);
                if (Sequences.CallOf(operation) is { Method: var direct })
                {
                    called = called.Append(direct);
                }

                foreach (var definition in called.Select(m => m.OriginalDefinition))
                {
                    if (SymbolEqualityComparer.Default.Equals(definition, other))
                    {
                        return true;
                    }

                    if (known.Add(definition))
                    {
                        pending.Push(definition);
                    }
                }

                foreach (var part in operation.ChildOperations.Where(o => o is not IAnonymousFunctionOperation))
                {
                    operations.Push(part);
                }
            }
        }

        return false;
    }

    /// <summary>
    /// The call of an iterator runs none of its code. It keeps the values that it got, of which each loop gets a copy, and borrows
    /// <c>this</c> and the objects.
    /// </summary>
    /// <param name="method">With type arguments.</param>
    /// <param name="instance">Null for a static method.</param>
    private (DelegateShape Shape, ImmutableArray<Loan> Loans) LowerIteratorCall(IOperation call, IMethodSymbol method, IOperation? instance, ImmutableArray<IArgumentOperation> arguments)
    {
        var element = Sequences.ElementOf(method.ReturnType)!;
        var callers = _iteration?.Callers ?? [];
        if (callers.Contains(method.OriginalDefinition, SymbolEqualityComparer.Default) || (callers is [var caller] && GoesThrough(method.OriginalDefinition, caller)))
        {
            _sink.Unsupported(
                $"'{method.Name}' in its own code, because the loop would contain itself; let a method without 'yield' call itself, and fill a 'ref List<T>' with the elements or call a delegate for each",
                call.Syntax.GetLocation());
            return (_symbols.UnknownSequence(NewSequence(element), _symbols.ToMirType(element)), []);
        }

        int mark = _open.Count;
        Place? receiver = null;
        bool isCopied = instance is not null && method.ContainingType.IsValueType && !SubsetTypes.IsMovedStruct(method.ContainingType);
        if (isCopied)
        {
            receiver = LowerCopy(instance!); // Also in C#.
        }
        else if (instance is not null)
        {
            receiver = LowerReceiver(instance, method, arguments);
        }

        var values = LowerArguments(arguments, method, out var shapes);
        EndGuards(mark);
        var loans = ImmutableArray.CreateBuilder<Loan>();
        if (receiver is { } self)
        {
            bool isExclusive = !isCopied && _symbols.Effects.IsExclusive(method);
            if (isExclusive && method.ContainingType.IsValueType)
            {
                _sink.Unsupported($"'{method.Name}' on '{instance!.Syntax}', because the iterator changes a struct with an object, and C# gives it a copy", instance.Syntax.GetLocation());
                isExclusive = false;
            }
            else if (isExclusive)
            {
                RequireWritable(self, instance!, called: method);
            }

            var reference = TypeOfThis(_symbols, method.ContainingType, isExclusive);
            loans.Add(Keep(reference, new MirRvalue.Borrow(self, isExclusive, IsLent: reference.IsLent), instance!));
        }

        // The first references are those of the first parameter, and so on.
        int position = 0;
        int next = 0;
        foreach (var parameter in method.Parameters)
        {
            if (Delegates.IsShaped(parameter.Type))
            {
                foreach (var type in shapes[next++].Environment)
                {
                    loans.Add(KeepArgument(values[position++], type));
                }

                continue;
            }

            loans.Add(KeepArgument(values[position++], ToMirType(parameter.Type, Comparisons.KindOf(parameter))));
        }

        return (_symbols.Intern(new DelegateShape
        {
            Type = NewSequence(element),
            Method = method,
            Callers = callers.Add(method.OriginalDefinition),
            Delegates = [.. Delegates.ParametersOf(method).Zip(shapes).Select(p => ((ISymbol)p.First.OriginalDefinition, p.Second))],
            Parameters = [],
            ReturnType = _symbols.ToMirType(element),
            Environment = [.. loans.Select(l => l.Type)],
        }), loans.ToImmutable());

        Loan KeepArgument(MirOperand value, MirType type)
        {
            if (type.IsReference)
            {
                return Reborrow(((MirOperand.Move)value).Source);
            }

            var kept = NewTemporary(type);
            Assign(kept, new MirRvalue.Use(value), SpanOf(call));
            if (_symbols.IsReleased(type))
            {
                _open.Add((kept.Root, IsGuard: false));
            }

            return Keep(MirType.Reference(type, isExclusive: false), new MirRvalue.Borrow(kept, IsExclusive: false), call);
        }

        INamedTypeSymbol NewSequence(ITypeSymbol element) =>
            ProgramSymbols.Construct(_symbols.Compilation.GetSpecialType(SpecialType.System_Collections_Generic_IEnumerable_T), [element]);
    }

    /// <summary>A loop over a sequence or over an object of the program.</summary>
    private void LowerSequenceLoop(IForEachLoopOperation loop, LoopSource source)
    {
        var collection = source.Collection;
        DelegateShape shape;
        ImmutableArray<LocalId> references;
        if (Sequences.IsSequence(collection.Type) && Delegates.VariableOf(Sequences.Unwrap(collection)) is { } variable)
        {
            (shape, references) = FindDelegate(variable, collection);
            references = [.. references.Select(l => Hold(Reborrow(l), variable.Name))]; // So that a message names this place, not one in the iterator.
        }
        else
        {
            int mark = _open.Count;
            (shape, var loans) = Sequences.IsSequence(collection.Type) ? LowerSequence(collection, expected: null) : LowerCollection(collection, "");
            EndGuards(mark);
            KeepTemporaries(mark);
            references = [.. loans.Select(l => Hold(l, NameFor(collection)))];
        }

        _symbols.AddLoopPlace(SpanOf(collection));
        var exit = NewBlock();
        int scopes = _scopes.Count;
        var frame = CurrentFrame();
        int levels = LevelsOf(loop);
        if (_levels == 0)
        {
            _statementsBefore = CountStatements() - _copiedBefore;
        }

        _levels += levels;
        if (shape.Method is null)
        {
            Enumerate(shape, references, collection, LowerBody);
        }
        else if (_instance.Use != InstanceUse.Native)
        {
            EnumerateUnknown(shape, references, collection, LowerBody);
        }
        else if (HasRoom())
        {
            _symbols.AddLoop();
            // Also if no loop gets a body, because the innermost iterator has no element.
            if (++_iterators > MaxLoopBodies)
            {
                ReportTooLarge($"needs more than {MaxLoopBodies} copies of iterators, one for each loop that goes through them" + LessCopies);
            }
            else
            {
                Enumerate(shape, references, collection, LowerBody);
                CheckSize(loop);
            }
        }

        _levels -= levels;
        if (_levels == 0)
        {
            _copiedBefore = CountStatements() - _statementsBefore;
        }

        GoTo(exit);
        _current = exit;

        LocalId Hold(Loan loan, string name)
        {
            var reference = NewReference(loan.Type, name);
            Assign(reference, loan.Borrow, SpanOf(collection));
            return reference.Root;
        }

        void LowerBody(SequenceElement element)
        {
            if (_isTooLarge)
            {
                return;
            }

            var iterator = CurrentFrame();
            Enter(Copy(frame));
            var next = NewBlock();
            _jumpTargets.Add(new JumpTarget(exit, next, scopes, _scopes.Count));
            InScope(() =>
            {
                DeclareElement(loop, source, element);
                LowerStatement(loop.Body);
            });
            GoTo(next);
            _current = next;
            Enter(iterator);
            if (iterator.Iteration is null)
            {
                return; // Not a copy.
            }

            if (++_loopBodies > MaxLoopBodies)
            {
                ReportTooLarge($"needs more than {MaxLoopBodies} copies of the bodies of its loops, one for each 'yield return' that they go through" + LessCopies);
            }
            else
            {
                CheckSize(loop);
            }
        }
    }

    private void CheckSize(IForEachLoopOperation loop)
    {
        if (CountStatements() - _statementsBefore > MaxCopiedStatements)
        {
            var body = loop.Body is IBlockOperation { Operations: [var only], Locals.IsEmpty: true } ? only : loop.Body;
            bool isCall = body is IBlockOperation { Operations.IsEmpty: true } or IExpressionStatementOperation { Operation: IInvocationOperation } or IReturnOperation;
            ReportTooLarge(
                $"gets too large, because it needs a copy of an iterator for each loop, and one of the body of the loop for each 'yield return': more than {MaxCopiedStatements} instructions"
                + (isCall ? "; put parts of the iterator into methods" : "; put the body of the loop into a method") + LessCopies.Replace("; use", ", or use", StringComparison.Ordinal));
        }
    }

    /// <summary>Whether the lowerer can go one level deeper into the code of iterators.</summary>
    private bool HasRoom()
    {
        if (_levels > MaxLevels)
        {
            ReportTooLarge($"goes through iterators inside each other with more than {MaxLevels} levels of statements; use fewer iterators or statements inside each other");
        }

        return !_isTooLarge;
    }

    /// <summary>Names the method that has the copies, not the iterator whose loop has the last one.</summary>
    private void ReportTooLarge(string problem)
    {
        if (!_isTooLarge)
        {
            _isTooLarge = true;
            _sink.Error(
                DiagnosticCodes.ProgramTooComplex,
                $"{(_instance.Lambda is null ? "" : "a lambda in ")}'{_instance.Method.ToDisplayString()}' {problem}",
                _instance.Method.Locations[0]);
        }
    }

    private int CountStatements() => _blocks.Sum(b => b.Statements.Count + 1);

    private static int LevelsOf(IOperation operation)
    {
        int levels = LevelsOfIterator;
        for (var outer = operation; outer is not (null or IAnonymousFunctionOperation); outer = outer.Parent)
        {
            levels += outer switch
            {
                IForEachLoopOperation loop when Sequences.IsSequence(Sequences.Unwrap(loop.Collection).Type) => 2,
                ILoopOperation => LevelsOfLoop,
                _ => 1,
            };
        }

        return levels;
    }

    /// <summary>For a message: that a method of an interface may change its object only because it does not say otherwise.</summary>
    private static string PureInstead(IForEachLoopOperation loop, ILocalSymbol variable) =>
        loop.Body.Descendants().OfType<IInvocationOperation>().FirstOrDefault(c => MethodEffects.LacksPure(c.TargetMethod) && !StandardLibrary.IsInterfaceForThreads(c.TargetMethod.ContainingType)
            && c.Instance is ILocalReferenceOperation { Local: var called } && SymbolEqualityComparer.Default.Equals(called, variable)) is { TargetMethod: var method }
            ? $"; if '{method.ContainingType.Name}.{method.Name}' changes nothing, declare it in the interface with '[Pure]' of System.Diagnostics.Contracts"
            : "";

    private void DeclareElement(IForEachLoopOperation loop, LoopSource source, SequenceElement element)
    {
        var (collection, variables, _) = source;
        var (value, place, type) = element;
        if (source.Parts is { } parts)
        {
            LowerLoopParts(parts, value ?? Duplicate(place, type, collection), type, collection);
            return;
        }

        var variable = variables[0]!;
        bool isVar = loop.Syntax is ForEachStatementSyntax { Type: var written } && (written is RefTypeSyntax reference ? reference.Type : written).IsVar;
        var declared = isVar ? type : ToMirType(variable.Type);
        var span = SpanOf(collection);
        if (variable.RefKind != RefKind.None)
        {
            bool isExclusive = variable.RefKind == RefKind.Ref;
            KeepsTypeArguments(type, declared, collection, $"an element of '{collection.Syntax}'");
            var local = new Place(DeclareVariable(variable, MirType.Reference(type, isExclusive), MirLocalKind.User));
            Assign(local, new MirRvalue.Borrow(place, isExclusive), span);
        }
        else if (type.IsOwner)
        {
            if (_exclusiveLentLocals.Contains(variable))
            {
                Report(
                    DiagnosticCodes.SharedMutation,
                    $"'{variable.Name}' cannot be changed in this loop, because a sequence only lends its elements for reading; go through the array or collection itself{PureInstead(loop, variable)}",
                    collection);
                _reportedAsShared.Add(variable);
            }

            KeepsTypeArguments(type, declared, collection, $"an element of '{collection.Syntax}'");
            if (type.IsNullable && !declared.IsNullable)
            {
                Report(
                    DiagnosticCodes.MayBeNull,
                    $"the elements of '{collection.Syntax}' can be null, so the variable '{variable.Name}' needs a type with '?'",
                    collection);
            }

            bool isWidened = declared.IsNullable && !type.IsNullable;
            var local = new Place(DeclareVariable(variable, MirType.Reference(isWidened ? declared : type, isExclusive: false, isLent: true), MirLocalKind.User));
            Assign(local, new MirRvalue.Borrow(place, IsExclusive: false, isWidened, IsLent: true), span);
        }
        else
        {
            var copy = value ?? Duplicate(place, type, collection);
            var local = new Place(DeclareVariable(variable, declared, MirLocalKind.User));
            Assign(local, new MirRvalue.Use(Fit(copy, type, declared, collection)), span);
        }
    }

    /// <summary>Lowers all rounds of a loop over a sequence. Afterwards, the current block is the end of the sequence.</summary>
    private void Enumerate(DelegateShape shape, ImmutableArray<LocalId> references, IOperation collection, Action<SequenceElement> consume)
    {
        if (shape.IsUnknown)
        {
            EnumerateUnknown(shape, references, collection, consume);
        }
        else if (shape.Method is { } iterator)
        {
            EnumerateIterator(shape, iterator, references, consume);
        }
        else if (Sequences.FindOwn(shape.Collection) is { } own)
        {
            EnumerateOwn(own, references[0], collection, consume);
        }
        else
        {
            EnumerateCollection(shape, references[0], collection, consume);
        }
    }

    /// <summary>
    /// In a method that is only checked: two calls without code say whether there is another element, and give it. They can do everything
    /// that the references allow, in any number of rounds.
    /// </summary>
    private void EnumerateUnknown(DelegateShape shape, ImmutableArray<LocalId> references, IOperation collection, Action<SequenceElement> consume)
    {
        var span = SpanOf(collection);
        if (references.IsEmpty)
        {
            // So that an element belongs to something.
            var sequence = NewTemporary(MirType.Int32);
            Assign(sequence, new MirRvalue.Use(MirOperand.ConstInt32(0)), span);
            var reference = NewReference(MirType.Reference(MirType.Int32, isExclusive: false), NameFor(collection));
            Assign(reference, new MirRvalue.Borrow(sequence, IsExclusive: false), span);
            references = [reference.Root];
        }

        ImmutableArray<MirType> environment = [.. references.Select(r => _locals[r.Index].Type)];
        var test = NewBlock();
        var start = NewBlock();
        var exit = NewBlock();
        GoTo(test);
        _current = test;
        var hasNext = Call(collection, _symbols.GetCode(_symbols.AnyRound(shape.Type, MirType.Bool, environment)), MirType.Bool, [.. Evaluate(references.Select(Reborrow), collection)])!;
        Terminate(new MirTerminator.CondBranch(hasNext, start.Id, exit.Id));

        _current = start;
        var type = shape.ReturnType;
        var given = type.IsOwner ? MirType.Reference(type, isExclusive: false, isLent: true) : type;
        InScope(() =>
        {
            var loans = references.Select(Reborrow);
            if (type.IsOwner)
            {
                // The iterator can free the element after the round, so it is lent from something that ends then.
                var array = MirType.Array(MirType.Int32);
                var round = new Place(NewVariable(array, MirLocalKind.User, ProgramSymbols.ElementMark + ElementNameOf(collection)));
                Assign(round, new MirRvalue.AllocateArray(MirType.Int32, MirOperand.ConstInt32(0)), span);
                loans = loans.Append(new Loan(MirType.Reference(array, isExclusive: false), new MirRvalue.Borrow(round, IsExclusive: false)));
            }

            loans = [.. loans];
            var element = Call(collection, _symbols.GetCode(_symbols.AnyRound(shape.Type, given, [.. loans.Select(l => l.Type)])), given, [.. Evaluate(loans, collection)])!;
            consume(type.IsOwner ? new SequenceElement(null, new Place(((MirOperand.Move)element).Source).Referent(), type) : new SequenceElement(element, default, type));
        });
        GoTo(test);
        _current = exit;
    }

    private static string ElementNameOf(IOperation collection)
    {
        var loop = collection;
        while (loop is not (null or IForEachLoopOperation))
        {
            loop = loop.Parent;
        }

        return loop is IForEachLoopOperation { LoopControlVariable: IVariableDeclaratorOperation { Symbol.Name: var name } } ? name : "element";
    }

    /// <summary>The same steps as for a loop over the array, string or collection itself, but only shared.</summary>
    private void EnumerateCollection(DelegateShape shape, LocalId reference, IOperation collection, Action<SequenceElement> consume)
    {
        var elements = new Place(reference).Referent();
        var members = StandardLibrary.FindClass(shape.Collection) is { } found ? StandardLibrary.FindLoopMembers(found, shape.Items) : null;
        var span = SpanOf(collection);
        var index = NewTemporary(MirType.Int32);
        Assign(index, new MirRvalue.Use(members?.Start is { } first ? Call(collection, first, [Share()])! : MirOperand.ConstInt32(0)));
        var test = NewBlock();
        var start = NewBlock();
        var next = NewBlock();
        var exit = NewBlock();
        GoTo(test);

        _current = test;
        var length = members is not null ? Call(collection, members.End, [Share()])! : Evaluate(MirType.Int32, new MirRvalue.LengthOf(elements), span);
        Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.LessThan, new MirOperand.Copy(index), length)), start.Id, exit.Id));

        _current = start;
        if (members?.HasItemAt is { } hasItem)
        {
            var read = NewBlock();
            Terminate(new MirTerminator.CondBranch(Call(collection, hasItem, [Share(), new MirOperand.Copy(index)])!, read.Id, next.Id));
            _current = read;
        }

        var type = shape.ReturnType;
        if (members is null)
        {
            var place = elements.Element(index.Root);
            consume(type.IsOwner ? new SequenceElement(null, place, type) : new SequenceElement(Duplicate(place, type, collection), default, type));
        }
        else
        {
            var item = Call(collection, members.ItemsAt[0], [Share(), new MirOperand.Copy(index)])!;
            consume(type.IsOwner ? new SequenceElement(null, new Place(((MirOperand.Move)item).Source).Referent(), type) : new SequenceElement(item, default, type));
        }

        GoTo(next);
        _current = next;
        Assign(index, members?.Next is { } following
            ? new MirRvalue.Use(Call(collection, following, [Share(), new MirOperand.Copy(index)])!)
            : new MirRvalue.Binary(MirBinaryOperator.Add, new MirOperand.Copy(index), MirOperand.ConstInt32(1)));
        GoTo(test);
        _current = exit;

        MirOperand Share() => Evaluate(MirType.Reference(TypeOf(elements)!, isExclusive: false, isLent: true), new MirRvalue.Borrow(elements, IsExclusive: false, IsLent: true), span);
    }

    /// <summary>The pattern of C#: the loop owns the enumerator, and closes it if it can be closed.</summary>
    private void EnumerateOwn(Sequences.OwnLoop own, LocalId reference, IOperation collection, Action<SequenceElement> consume)
    {
        var span = SpanOf(collection);
        var exit = NewBlock();
        InScope(() =>
        {
            var type = _symbols.ToMirType(own.Enumerator);
            var enumerator = new Place(NewVariable(type, MirLocalKind.Temporary, name: null));
            var loan = Reborrow(reference);
            Assign(enumerator, new MirRvalue.Use(Call(collection, own.GetEnumerator, [Evaluate(loan.Type, loan.Borrow, span)])!), span);
            if (SubsetTypes.IsOwnDisposable(own.Enumerator))
            {
                _closed.Add(enumerator.Root, span);
                AddDisposed(enumerator.Root, own.Enumerator);
            }

            var test = NewBlock();
            var start = NewBlock();
            var end = NewBlock();
            GoTo(test);
            _current = test;
            Terminate(new MirTerminator.CondBranch(Call(collection, own.MoveNext!, [Borrow(own.MoveNext!)])!, start.Id, end.Id));

            _current = start;
            InScope(() => consume(ReadCurrent()));
            GoTo(test);
            _current = end;

            SequenceElement ReadCurrent()
            {
                var element = _symbols.ToMirType(own.Current.Type);
                if (_effects.FieldOf(own.Current) is { } field && own.Current.RefKind == RefKind.None)
                {
                    var stored = enumerator.Field(ProgramSymbols.GetField(field));
                    return element.IsOwner ? new SequenceElement(null, stored, element) : new SequenceElement(Duplicate(stored, element, collection), default, element);
                }

                var result = Call(collection, own.Current.GetMethod!, [Borrow(own.Current.GetMethod!)])!;
                if (result is MirOperand.Move { Source: var returned } && _locals[returned.Index].Type.IsReference)
                {
                    return new SequenceElement(null, new Place(returned).Referent(), element);
                }

                if (!element.IsOwner)
                {
                    return new SequenceElement(result, default, element);
                }

                var given = new Place(NewVariable(element, MirLocalKind.Temporary, name: null)); // Freed at the end of the round.
                Assign(given, new MirRvalue.Use(result), span);
                return new SequenceElement(null, given, element);
            }

            MirOperand Borrow(IMethodSymbol method)
            {
                bool isExclusive = _symbols.Effects.IsExclusive(method);
                var self = TypeOfThis(_symbols, method.ContainingType, isExclusive);
                return Evaluate(self, new MirRvalue.Borrow(enumerator, isExclusive, IsLent: self.IsLent), span);
            }
        });
        GoTo(exit);
        _current = exit;
    }

    /// <summary>Lowers the code of an iterator here, with variables of its own.</summary>
    private void EnumerateIterator(DelegateShape shape, IMethodSymbol iterator, ImmutableArray<LocalId> references, Action<SequenceElement> consume)
    {
        var outer = CurrentFrame();
        var effects = _symbols.Effects.Of(iterator);
        var exit = NewBlock();
        _scopes.Add([]);
        int next = 0;
        Place? self = null;
        if (!iterator.IsStatic)
        {
            var given = new Place(references[next++]).Referent();
            self = given;
            if (iterator.ContainingType.IsValueType && !SubsetTypes.IsMovedStruct(iterator.ContainingType))
            {
                var type = TypeOf(given)!;
                var copy = new Place(NewVariable(type, MirLocalKind.User, "this"));
                Assign(copy, new MirRvalue.Use(Duplicate(given, type)));
                self = copy;
            }
        }

        Enter(new Frame(
            iterator,
            Receiver: null,
            new TypeArguments(_symbols.Effects.Compilation, iterator),
            effects,
            StandardLibrary.Contains(iterator),
            new(SymbolEqualityComparer.Default),
            new(SymbolEqualityComparer.Default),
            new(SymbolEqualityComparer.Default),
            new(SymbolEqualityComparer.Default),
            [],
            Fields: null,
            self,
            LendsExclusively: false,
            StandsForItself: false,
            Lambda: null,
            effects.ExclusiveLentLocals(false),
            default,
            new Iteration(shape.ReturnType, consume, exit, _scopes.Count - 1, shape.Callers)));
        int shapeIndex = 0;
        foreach (var parameter in iterator.OriginalDefinition.Parameters)
        {
            if (Delegates.IsShaped(parameter.Type))
            {
                var part = shape.Delegates[shapeIndex++].Shape;
                _delegates.Add(parameter, (part, [.. references.Skip(next).Take(part.Environment.Length)]));
                next += part.Environment.Length;
                continue;
            }

            var reference = references[next++];
            if (Comparisons.IsLent(iterator.Parameters[parameter.Ordinal]))
            {
                var loan = Reborrow(reference);
                Assign(new Place(DeclareVariable(parameter, loan.Type, MirLocalKind.User)), loan.Borrow);
                continue;
            }

            var kept = new Place(reference).Referent();
            var type = TypeOf(kept)!;
            var value = Duplicate(kept, type);
            Assign(new Place(DeclareVariable(parameter, type, MirLocalKind.User)), new MirRvalue.Use(value));
        }

        LowerStatement(_symbols.BodyOf(iterator).Body!);
        EndScopes(downTo: _scopes.Count - 1);
        GoTo(exit);
        _scopes.RemoveAt(_scopes.Count - 1);
        Enter(outer);
        _current = exit;
    }

    /// <summary>The code of an iterator on its own, which is only checked. A call without code stands for the loop.</summary>
    private void LowerIteratorAlone(IOperation body)
    {
        var type = ToMirType(Sequences.ElementOf(_method.ReturnType)!);
        var given = type.IsOwner ? MirType.Reference(type, isExclusive: false, isLent: true) : type;
        var sequence = ProgramSymbols.Construct(_symbols.Compilation.GetSpecialType(SpecialType.System_Collections_Generic_IEnumerable_T), [Sequences.ElementOf(_method.ReturnType)!]);
        var exit = NewBlock();
        _iteration = new Iteration(type, Consume, exit, ScopeCount: 0, [_method.OriginalDefinition]);
        LowerStatement(body);
        EndScopes(downTo: 0);
        GoTo(exit);
        _current = exit;
        Terminate(new MirTerminator.Return());

        void Consume(SequenceElement element)
        {
            var value = element.Value ?? Evaluate(given, new MirRvalue.Borrow(element.Place, IsExclusive: false, IsLent: true));
            var goesOn = Call(body, _symbols.GetCode(_symbols.UnknownSequence(sequence, MirType.Bool, given)), MirType.Bool, [value])!;
            var next = NewBlock();
            var stop = NewBlock();
            Terminate(new MirTerminator.CondBranch(goesOn, next.Id, stop.Id));
            _current = stop;
            LeaveIterator();
            _current = next;
        }
    }

    private void LeaveIterator()
    {
        EndScopes(_iteration!.ScopeCount);
        GoTo(_iteration.Exit);
    }

    /// <summary>An object is lent to the loop, wherever it is. A new one lives until the end of the round.</summary>
    private void LowerYield(IOperation value)
    {
        var (type, inLoop) = (_iteration!.Element, _iteration.Consume);
        if (!type.IsOwner)
        {
            Consume(new SequenceElement(LowerValue(value, type), default, type));
            return;
        }

        var reference = MirType.Reference(type, isExclusive: false, isLent: true);
        MirRvalue borrow;
        if (NullTest.IsNull(value))
        {
            if (!type.IsNullable)
            {
                Report(DiagnosticCodes.MayBeNull, "null is used where an object is needed; only a type with '?' includes null", value);
                borrow = new MirRvalue.Borrow(NewTemporary(type), IsExclusive: false, IsLent: true);
            }
            else
            {
                borrow = new MirRvalue.LendNull(type, IsExclusive: false);
            }
        }
        else
        {
            int mark = _open.Count;
            borrow = LowerBorrow(value, reference);
            EndGuards(mark);
            KeepTemporaries(mark);
        }

        var lent = NewTemporary(reference);
        Assign(lent, borrow, SpanOf(value));
        Consume(new SequenceElement(null, lent.Referent(), type));

        void Consume(SequenceElement element)
        {
            int levels = LevelsOf(value);
            _levels += levels;
            if (HasRoom())
            {
                inLoop(element);
            }

            _levels -= levels;
        }
    }
}
