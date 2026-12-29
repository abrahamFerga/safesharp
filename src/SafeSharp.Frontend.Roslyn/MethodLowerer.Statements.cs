using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

internal sealed partial class MethodLowerer
{
    private void LowerStatement(IOperation operation)
    {
        switch (operation)
        {
            case IBlockOperation block:
                InScope(() => LowerStatements(block.Operations));
                break;

            case IEmptyOperation or ILocalFunctionOperation:
                break;

            case IUsingDeclarationOperation @using:
                LowerStatement(@using.DeclarationGroup);
                break;

            case IUsingOperation @using:
                InScope(() => LowerStatements([@using.Resources, @using.Body]));
                break;

            case IVariableDeclarationGroupOperation group:
                foreach (var declarator in group.Declarations.SelectMany(d => d.Declarators).Where(d => !d.Symbol.IsConst))
                {
                    LowerDeclarator(declarator);
                }

                break;

            case IExpressionStatementOperation { Operation: IThrowOperation thrown }:
                LowerThrow(thrown);
                break;

            case IExpressionStatementOperation { Operation: ISimpleAssignmentOperation { Target: IDiscardOperation, Value: var discarded } }:
                LowerUnused(discarded);
                break;

            case IExpressionStatementOperation statement:
                LowerUnused(statement.Operation);
                break;

            case IThrowOperation @throw:
                LowerThrow(@throw);
                break;

            case IReturnOperation { ReturnedValue: IConversionOperation { Operand: IThrowOperation thrown } }:
                LowerThrow(thrown);
                break;

            case IReturnOperation { Kind: OperationKind.YieldReturn, ReturnedValue: { } element }:
                InScope(() => LowerYield(element));
                break;

            case IReturnOperation { Kind: OperationKind.YieldBreak }:
                LeaveIterator();
                _current = NewBlock();
                break;

            case IReturnOperation @return:
                LowerReturn(@return);
                _current = NewBlock(); // Code after a return; pruned as unreachable.
                break;

            case IBranchOperation { BranchKind: BranchKind.GoTo, Target: var label }:
                var (labeled, scopes) = _labels[label];
                EndScopes(scopes);
                GoTo(labeled);
                _current = NewBlock();
                break;

            case ILabeledOperation labeledStatement:
                var start = _labels[labeledStatement.Label].Block;
                GoTo(start);
                _current = start;
                if (labeledStatement.Operation is { } following)
                {
                    LowerStatement(following);
                }

                break;

            case IBranchOperation branch:
                LowerJump(branch);
                _current = NewBlock();
                break;

            case IConditionalOperation conditional:
                LowerIf(conditional);
                break;

            case IWhileLoopOperation loop:
                LowerLoop(loop.Condition, loop.Body, update: [], loop.ConditionIsTop);
                break;

            case IForLoopOperation loop:
                InScope(() =>
                {
                    LowerStatements(loop.Before);
                    LowerLoop(loop.Condition, loop.Body, loop.AtLoopBottom, conditionIsTop: true);
                });
                break;

            case IForEachLoopOperation loop:
                InScope(() => LowerForEach(loop));
                break;

            case ISwitchOperation @switch:
                LowerSwitch(@switch);
                break;

            default:
                throw Unexpected($"statement {operation.Kind}");
        }
    }

    /// <summary>
    /// Nothing can catch an exception, so this writes its text and ends the program, see ADR-0046. As in every failure, nothing is freed
    /// and no resource is closed.
    /// </summary>
    private void LowerThrow(IThrowOperation @throw)
    {
        var exception = ThrownException.Of(@throw) ?? throw Unexpected($"'{@throw.Syntax}'");
        int mark = _open.Count;
        string start = $"{MirSourceFile.MessageStart}{MirSourceFile.Place(_symbols.Files, SpanOf(@throw))}{exception.Constructor!.ContainingType.ToDisplayString()}";
        var message = exception.Arguments.FirstOrDefault(a => a.Parameter!.Name == "message")?.Value;
        string standard = ThrownException.StandardMessage(exception.Constructor.ContainingType, hasMessage: message is not null);
        List<MirOperand> written = [];
        if (exception.Arguments.All(a => IsNullOrEmptyText(a.Value) is not null))
        {
            var texts = exception.Arguments.ToDictionary(a => a.Parameter!.Name, a => (IsEmpty: IsNullOrEmptyText(a.Value)!.Value, Texts: NullTest.IsNull(a.Value) ? null : LowerTexts(a.Value)));
            var (isEmpty, given) = texts.GetValueOrDefault("message");
            bool hasParameter = texts.TryGetValue("paramName", out var parameter) && !parameter.IsEmpty;
            written.AddRange([
                new MirOperand.ConstString($"{start}{(given is not null && isEmpty && !hasParameter ? "" : ": ")}{(given is null ? standard : "")}"),
                .. isEmpty ? [] : given ?? [],
                .. hasParameter ? [new MirOperand.ConstString(" (Parameter '"), .. parameter.Texts!, new MirOperand.ConstString("')")] : Array.Empty<MirOperand>()]);
        }
        else
        {
            // Only the running program knows whether a text is null or empty.
            var type = MirType.Nullable(MirType.String);
            var texts = exception.Arguments.ToDictionary(a => a.Parameter!.Name, a => LowerValue(a.Value, type));
            var text = Call(@throw, StandardLibrary.FindInternal("Pieces", "Thrown"), [
                texts.GetValueOrDefault("message", new MirOperand.ConstNull(type)),
                new MirOperand.ConstString(standard),
                texts.GetValueOrDefault("paramName", new MirOperand.ConstNull(type))])!;
            written.AddRange([new MirOperand.ConstString(start), KeepText(text)]);
        }

        _current.Statements.Add(new MirStatement.Write([.. written]) { IsError = true });
        _current.Statements.Add(new MirStatement.WriteLineEnd { IsError = true });
        EndTemporaries(mark);
        Terminate(new MirTerminator.Fail(MirFailure.Thrown) { Span = SpanOf(@throw) });
        _current = NewBlock(); // Unreachable.
    }
    /// <summary>The labels in the blocks around the current statement, with the number of scopes that are open at them.</summary>
    private Dictionary<ILabelSymbol, (BlockBuilder Block, int ScopeCount)> _labels = new(SymbolEqualityComparer.Default);

    /// <summary>Whether a string is null or empty, or null if only the running program knows.</summary>
    private bool? IsNullOrEmptyText(IOperation text)
    {
        if (text.ConstantValue.HasValue)
        {
            return text.ConstantValue.Value is null or "";
        }

        return PartsOf(text).Any(p => p.Value.ConstantValue is { HasValue: true, Value: var value } ? value is not (null or "") : !TypeOf(p.Value).IsText) ? false : null;
    }

    private void LowerStatements(IEnumerable<IOperation> statements)
    {
        foreach (var statement in statements)
        {
            for (var labeled = statement as ILabeledOperation; labeled is not null; labeled = labeled.Operation as ILabeledOperation)
            {
                _labels[labeled.Label] = (NewBlock(), _scopes.Count);
            }
        }

        foreach (var statement in statements)
        {
            LowerStatement(statement);
        }
    }

    /// <summary>
    /// A statement that belongs to another one. C# gives it a scope also without braces, for the variables of its patterns and <c>out</c>
    /// arguments. What a statement keeps until the end of its scope must not stay for the ways that do not get here.
    /// </summary>
    private void LowerEmbedded(params IEnumerable<IOperation> statements) => InScope(() => LowerStatements(statements));

    private void LowerDeclarator(IVariableDeclaratorOperation declarator)
    {
        var symbol = declarator.Symbol;
        var value = declarator.Initializer?.Value;
        if (SpanTypes.HasForm(symbol.Type))
        {
            LowerSpanDeclarator(symbol, value);
            return;
        }

        if (Delegates.IsShaped(symbol.Type))
        {
            LowerDelegateVariable(symbol, value!);
            return;
        }

        var type = TypeOf(symbol, value);
        bool isLent = _effects.IsLentLocal(symbol);
        if (symbol.IsUsing && isLent)
        {
            Report(DiagnosticCodes.MoveOutOfBorrow, $"'{symbol.Name}' would only borrow its object, and 'using' would close it for the one who has it", value!);
        }

        if (symbol.RefKind != RefKind.None || isLent)
        {
            int mark = _open.Count;
            var borrowed = value!;
            if (symbol.RefKind != RefKind.None && borrowed is ILocalReferenceOperation { Local: var lent } && _effects.IsLentLocal(lent) && SubsetTypes.IsOwner(lent.Type))
            {
                ReportLentVariable(lent, "no reference to the variable itself can be declared", borrowed);
            }

            // A variable with a lent object borrows it. So does a ref variable that walks to the object that the method lends.
            // See ADR-0025.
            type = isLent
                ? MirType.Reference(type, isExclusive: _exclusiveLentLocals.Contains(symbol), isLent: true)
                : MirType.Reference(type, isExclusive: symbol.RefKind == RefKind.Ref && (!_effects.IsWalker(symbol) || _lendsExclusively));
            var borrow = LowerBorrow(borrowed, type);
            EndGuards(mark);
            KeepTemporaries(mark);
            Assign(new Place(DeclareVariable(symbol, type, MirLocalKind.User)), borrow, SpanOf(borrowed));
            return;
        }

        var local = new Place(DeclareVariable(symbol, type, MirLocalKind.User));
        if (!StartsWithoutValue(type) && (value is null || Uses(value, symbol)))
        {
            // C# does not allow a read before the first assignment, but an out argument or a field needs a valid place,
            // also in the initializer of the variable itself.
            Assign(local, new MirRvalue.Use(InitialValue(type)));
        }

        if (value is not null)
        {
            Assign(local, new MirRvalue.Use(LowerValue(value, type)), SpanOf(declarator));
        }

        if (symbol.IsUsing)
        {
            _closed.Add(local.Root, SpanOf(declarator));
            AddDisposed(local.Root, _arguments.Apply(symbol.Type));
        }
    }

    private static bool Uses(IOperation operation, ILocalSymbol local) => operation.DescendantsAndSelf()
        .Any(o => o is ILocalReferenceOperation reference && SymbolEqualityComparer.Default.Equals(reference.Local, local));

    /// <summary>Whether a variable has no value before the first assignment, because there is none to give it.</summary>
    private static bool StartsWithoutValue(MirType type) => type.IsOwner || type.IsSharedObject;

    private static MirOperand InitialValue(MirType type) =>
        type == MirType.String ? new MirOperand.ConstString("") : MirOperand.DefaultOf(type);

    /// <summary>
    /// Evaluates the values of the fields, which C# does before the body of a constructor. A union with an object gets no zero: it would
    /// be an empty union, and the analysis would not find a constructor that reads or leaves it, see ADR-0030.
    /// </summary>
    private void LowerInitializers(MethodBody constructor, Dictionary<ISymbol, LocalId> fields)
    {
        foreach (var field in SubsetTypes.InstanceFields(constructor.Symbol.ContainingType))
        {
            var type = ToMirType(field.Type);
            var local = NewVariable(type, MirLocalKind.User, field.AssociatedSymbol?.Name ?? field.Name);
            fields.Add(field, local);
            if (type.HasDefault && !(SubsetTypes.IsUnion(field.Type) && _symbols.IsMovedStruct(type)) && SmallTypes.KindOf(field.Type) != TupleKind.Text)
            {
                Assign(new Place(local), new MirRvalue.Use(MirOperand.DefaultOf(type)));
            }
        }

        LowerPositional(constructor, fields);
        foreach (var (field, value) in constructor.Initializers)
        {
            var local = new Place(fields[field]);
            Assign(local, new MirRvalue.Use(LowerValue(value, _locals[local.Root.Index].Type)), SpanOf(value));
        }
    }

    /// <param name="statement">Null at the end of a method that returns nothing.</param>
    private void LowerReturn(IReturnOperation? statement)
    {
        int open = _scopes.Count;
        if (_fields is { } fields)
        {
            // References to the fields, which are variables until now, must not outlive them.
            open = 1;
            EndScopes(downTo: open);

            // The definition has its fields in the order of the class in MIR.
            var values = SubsetTypes.InstanceFields(_method.ContainingType.OriginalDefinition).Select(f => Read(new Place(fields[f]), _locals[fields[f].Index].Type));
            var kept = CapturedParameters.IsPrimary(_method) ? _symbols.KeptBy(_method.ContainingType.OriginalDefinition).Select(p => new Place(_variables[p])).ToArray() : [];
            var created = new MirRvalue.Construct(ReturnType.Class, [.. values, .. kept.Select(p => Read(p, TypeOf(p)!))]);
            Assign(new Place(LocalId.Return), created, statement is null ? _sink.ToSpan(_method.OriginalDefinition.Locations[0]) : SpanOf(statement));
        }
        else if (statement?.ReturnedValue is { } span && ReturnType.IsSpan)
        {
            LowerSpanReturn(span);
        }
        else if (statement?.ReturnedValue is { } place && ReturnType.IsReference)
        {
            // The analyses check that the reference outlives the method, so temporaries that it could refer to can end.
            int mark = _open.Count;
            Assign(new Place(LocalId.Return), ReturnType.IsLent ? Lend(place) : LowerBorrow(place, ReturnType), SpanOf(place));
            EndGuards(mark);
            EndTemporaries(mark);
        }
        else if (statement?.ReturnedValue is { } value)
        {
            Assign(new Place(LocalId.Return), new MirRvalue.Use(LowerValue(value, ReturnType)), SpanOf(value));
        }

        EndScopes(downTo: 0, open);
        Terminate(new MirTerminator.Return());
    }

    /// <summary>What a method that lends an object returns, see ADR-0025.</summary>
    private MirRvalue Lend(IOperation returned)
    {
        bool isExclusive = ReturnType.Kind == MirTypeKind.ExclusiveReference;
        switch (_effects.Classify(returned))
        {
            case Handover.Null when !ReturnType.Referent.IsNullable:
                Report(DiagnosticCodes.MayBeNull, "null is used where an object is needed; only a type with '?' includes null", returned);
                return Nothing();

            case Handover.Null:
                return new MirRvalue.LendNull(ReturnType.Referent, isExclusive);

            case Handover.Gives:
                Report(
                    DiagnosticCodes.MoveOutOfBorrow,
                    $"'{_method.Name}' gives an object away here, but lends one on another path; a method has to do one of them",
                    returned);
                return Nothing();

            case var _ when returned is IConditionalOperation or ICoalesceOperation:
                _sink.Unsupported("a conditional expression that lends an object; use 'if' with two 'return' statements", returned.Syntax.GetLocation());
                return Nothing();

            default:
                return LowerBorrow(returned, ReturnType);
        }

        // Only after an error, so that the program still has valid types.
        MirRvalue Nothing() => ReturnType.Referent.IsNullable
            ? new MirRvalue.LendNull(ReturnType.Referent, isExclusive)
            : new MirRvalue.Borrow(NewTemporary(ReturnType.Referent), isExclusive, IsLent: true);
    }

    private void LowerJump(IBranchOperation branch)
    {
        bool isContinue = branch.BranchKind == BranchKind.Continue;
        var target = _jumpTargets.Last(t => !isContinue || t.Continue is not null);
        EndScopes(isContinue ? target.ContinueScopeCount ?? target.ScopeCount : target.ScopeCount);
        GoTo(isContinue ? target.Continue! : target.Break);
    }

    private void LowerIf(IConditionalOperation conditional)
    {
        var whenTrue = NewBlock();
        var join = NewBlock();
        var whenFalse = conditional.WhenFalse is null ? join : NewBlock();
        LowerCondition(conditional.Condition, whenTrue.Id, whenFalse.Id);

        _current = whenTrue;
        LowerEmbedded(conditional.WhenTrue);
        GoTo(join);

        if (conditional.WhenFalse is { } otherwise)
        {
            _current = whenFalse;
            LowerEmbedded(otherwise);
            GoTo(join);
        }

        _current = join;
    }

    /// <param name="condition">Null in a <c>for</c> loop that only ends by a jump.</param>
    private void LowerLoop(IOperation? condition, IOperation body, IEnumerable<IOperation> update, bool conditionIsTop)
    {
        var test = NewBlock();
        var start = NewBlock();
        var next = NewBlock();
        var exit = NewBlock();
        GoTo(conditionIsTop ? test : start);

        _current = test;
        if (condition is null)
        {
            GoTo(start);
        }
        else
        {
            LowerCondition(condition, start.Id, exit.Id);
        }

        _current = start;
        LowerLoopBody(body, exit, next);

        _current = next;
        LowerEmbedded(update);
        GoTo(test);

        _current = exit;
    }

    private void LowerLoopBody(IOperation body, BlockBuilder exit, BlockBuilder next)
    {
        _jumpTargets.Add(new JumpTarget(exit, next, _scopes.Count));
        LowerEmbedded(body);
        GoTo(next);
        _jumpTargets.RemoveAt(_jumpTargets.Count - 1);
    }

    /// <summary>
    /// C# reads the variable with the array once, so the loop keeps its array even if the variable gets another one. Here
    /// a shared loan for the whole loop excludes that, and with it changes to the elements. A reference to the object
    /// around the array can still move on, so the loop only uses its own reference to the array.
    /// </summary>
    private void LowerForEach(IForEachLoopOperation loop)
    {
        if (SpanTypes.HasForm(loop.Collection.Type))
        {
            LowerForEachOfSpan(loop);
            return;
        }

        var source = LoopSource.Of(loop, _arguments.Apply);
        var (collection, variables, members) = source;
        if (Sequences.ElementOf(collection.Type) is not null)
        {
            LowerSequenceLoop(loop, source);
            return;
        }

        var type = TypeOf(collection);
        var span = SpanOf(collection);
        Place elements;
        bool changes = false;
        if (type.IsText)
        {
            elements = new Place(ToLocal(LowerPresentText(collection), MirType.String));
            _scopes[^1].Add(elements.Root);
        }
        else
        {
            int mark = _open.Count;
            var place = LowerObject(collection);
            EndGuards(mark);
            KeepTemporaries(mark);
            // The loop changes an array of objects if it changes an object through its variable, see ADR-0026.
            changes = variables.Any(v => v is not null && _exclusiveLentLocals.Contains(v));
            var called = !changes ? null : loop.Body.Descendants().OfType<IInvocationOperation>()
                .FirstOrDefault(i => MethodEffects.LacksPure(i.TargetMethod) && i.Instance is ILocalReferenceOperation { Local: var used } && variables.Contains(used, SymbolEqualityComparer.Default))
                ?.TargetMethod;
            if (changes && !RequireWritable(place, collection, "changed through the variable of the loop", called: called))
            {
                // Reported once, here or where the array was lent. The variable then only shares.
                changes = false;
                _reportedAsShared.UnionWith(variables.OfType<ILocalSymbol>());
            }
            var array = new Place(NewVariable(MirType.Reference(type.IsNullable ? type.Element! : type, isExclusive: changes, isLent: true), MirLocalKind.Temporary, name: null));
            Assign(array, new MirRvalue.Borrow(place, IsExclusive: changes, IsLent: true), span);
            elements = array.Referent();
        }

        var index = NewTemporary(MirType.Int32);
        Assign(index, new MirRvalue.Use(members?.Start is { } first ? Call(collection, first, [Share()])! : MirOperand.ConstInt32(0)));
        var test = NewBlock();
        var start = NewBlock();
        var next = NewBlock();
        var exit = NewBlock();
        GoTo(test);

        _current = test;
        var length = members is not null ? Call(collection, members.End, [Share()])! : Evaluate(MirType.Int32, new MirRvalue.LengthOf(elements), span);
        var inside = Evaluate(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.LessThan, new MirOperand.Copy(index), length));
        Terminate(new MirTerminator.CondBranch(inside, start.Id, exit.Id));

        _current = start;
        if (members?.HasItemAt is { } hasItem)
        {
            var read = NewBlock();
            Terminate(new MirTerminator.CondBranch(Call(collection, hasItem, [Share(), new MirOperand.Copy(index)])!, read.Id, next.Id));
            _current = read;
        }

        for (int i = 0; i < variables.Length; i++)
        {
            if (variables[i] is { } borrower && _effects.IsLentLocal(borrower))
            {
                // Each round borrows the next element, in the way in which the loop uses it.
                bool isExclusive = changes && _exclusiveLentLocals.Contains(borrower);
                var element = members is null ? elements.Element(index.Root) : LendItem(members.ItemsAt[i], isExclusive);
                var elementType = TypeOf(element)!;
                var declared = ToMirType(borrower.Type);
                KeepsTypeArguments(elementType, declared, collection, $"an element of '{collection.Syntax}'");
                if (members is not null && !IsVar(loop) && elementType.IsNullable && !declared.IsNullable)
                {
                    Report(
                        DiagnosticCodes.MayBeNull,
                        $"the elements of '{collection.Syntax}' can be null, so the variable '{borrower.Name}' needs a type with '?'",
                        collection);
                }

                bool isWidened = members is not null && !IsVar(loop) && declared.IsNullable && !elementType.IsNullable;
                var lent = new Place(DeclareVariable(borrower, MirType.Reference(isWidened ? declared : elementType, isExclusive, isLent: true), MirLocalKind.User));
                Assign(lent, new MirRvalue.Borrow(element, isExclusive, isWidened, IsLent: true), span);
            }
            else if (variables[i] is { } shared && members is null && TypeOf(elements.Element(index.Root)) is { } sharedType && _symbols.IsShared(sharedType))
            {
                // Each round has a share of its own, as C# copies the element into the variable.
                var share = Evaluate(sharedType, new MirRvalue.Share(elements.Element(index.Root)), span);
                var declared = IsVar(loop) ? sharedType : ToMirType(shared.Type);
                var local = new Place(DeclareVariable(shared, declared, MirLocalKind.User));
                Assign(local, new MirRvalue.Use(Fit(share, sharedType, declared, collection)), span);
            }
            else if (variables[i] is { } variable)
            {
                var declared = ToMirType(variable.Type);
                var element = members is not null
                    ? Call(collection, members.ItemsAt[i], [Share(), new MirOperand.Copy(index)])!
                    : new MirOperand.Copy(elements.Element(index.Root));
                if (declared.IsCounted && element is MirOperand.Move { Source: var text })
                {
                    var actual = _locals[text.Index].Type;
                    declared = IsVar(loop) ? actual : declared; // The type of a local with var always includes null.
                    element = Fit(element, actual, declared, collection);
                }

                else if (declared.Kind == MirTypeKind.Struct)
                {
                    var actual = element switch
                    {
                        MirOperand.Copy { Place: var read } => TypeOf(read)!,
                        MirOperand.Move { Source: var moved } => _locals[moved.Index].Type,
                        _ => declared,
                    };
                    declared = IsVar(loop) ? actual : declared;
                    if (!KeepsTypeArguments(actual, declared, collection, $"an element of '{collection.Syntax}'"))
                    {
                        element = Read(NewTemporary(declared), declared);
                    }
                }

                var local = new Place(DeclareVariable(variable, declared, MirLocalKind.User));
                Assign(local, new MirRvalue.Use(element), span);
            }
        }

        if (source.Parts is { } parts)
        {
            var place = members is null ? elements.Element(index.Root) : default;
            var element = members is null ? Duplicate(place, TypeOf(place)!, collection) : Call(collection, members.ItemsAt[0], [Share(), new MirOperand.Copy(index)])!;
            LowerLoopParts(parts, element, members is null ? TypeOf(place)! : _symbols.ToMirType(members.ItemsAt[0].ReturnType), collection);
        }

        LowerLoopBody(loop.Body, exit, next);

        _current = next;
        Assign(index, members?.Next is { } following
            ? new MirRvalue.Use(Call(collection, following, [Share(), new MirOperand.Copy(index)])!)
            : new MirRvalue.Binary(MirBinaryOperator.Add, new MirOperand.Copy(index), MirOperand.ConstInt32(1)));
        GoTo(test);

        _current = exit;

        MirOperand Share() => Lend(isExclusive: false);

        MirOperand Lend(bool isExclusive) =>
            Evaluate(MirType.Reference(TypeOf(elements)!, isExclusive, isLent: true), new MirRvalue.Borrow(elements, isExclusive, IsLent: true), span);

        Place LendItem(IMethodSymbol itemAt, bool isExclusive) =>
            Call(collection, itemAt, [Lend(isExclusive), new MirOperand.Copy(index)], isExclusive) is MirOperand.Move { Source: var item }
                ? new Place(item).Referent()
                : throw Unexpected($"no object lent by '{itemAt}'");

        static bool IsVar(IForEachLoopOperation loop) => loop.Syntax is ForEachStatementSyntax { Type.IsVar: true } or ForEachVariableStatementSyntax;
    }

    /// <summary>
    /// Branches on a condition. Constant operands branch unconditionally, which makes MIR reachability agree with the
    /// C# rules for end points (for example after <c>while (true)</c>). Comparison with a constant bool branches on the
    /// other operand, because C# definite assignment also looks through it. Operators of the program are calls.
    /// </summary>
    private void LowerCondition(IOperation condition, BlockId whenTrue, BlockId whenFalse)
    {
        switch (condition)
        {
            case { ConstantValue: { HasValue: true, Value: bool value } }:
                Terminate(new MirTerminator.Goto(value ? whenTrue : whenFalse));
                break;

            case var _ when NullTest.Find(condition) is { } test:
                var isNull = LowerNullTest(test.Owner);
                Terminate(new MirTerminator.CondBranch(isNull, test.IsEqual ? whenTrue : whenFalse, test.IsEqual ? whenFalse : whenTrue));
                break;

            case IIsPatternOperation { Value: var tested, Pattern: var pattern }:
                LowerTests(tested, [(pattern, whenTrue, null)], whenFalse);
                break;

            case IIsTypeOperation { ValueOperand: var tested }:
                LowerTests(tested, [(condition, whenTrue, null)], whenFalse);
                break;

            case IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalAnd, OperatorMethod: null } and:
                var andRight = NewBlock();
                LowerCondition(and.LeftOperand, andRight.Id, whenFalse);
                _current = andRight;
                LowerCondition(and.RightOperand, whenTrue, whenFalse);
                break;

            case IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalOr, OperatorMethod: null } or:
                var orRight = NewBlock();
                LowerCondition(or.LeftOperand, whenTrue, orRight.Id);
                _current = orRight;
                LowerCondition(or.RightOperand, whenTrue, whenFalse);
                break;

            case IUnaryOperation { OperatorKind: UnaryOperatorKind.Not, OperatorMethod: null } not:
                LowerCondition(not.Operand, whenFalse, whenTrue);
                break;

            case IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals, OperatorMethod: null } comparison
                when MatchBoolConstant(comparison) is { } match:
                bool sameSense = match.Constant == (comparison.OperatorKind == BinaryOperatorKind.Equals);
                LowerCondition(match.Other, sameSense ? whenTrue : whenFalse, sameSense ? whenFalse : whenTrue);
                break;

            // C# knows on which ways a pattern in it matched, so MIR has to know them as well.
            case IConditionalOperation { IsRef: false, WhenFalse: { } otherwise } choice
                when choice.Descendants().Any(o => PatternForms.VariableOf(o) is { } local && _effects.IsMatched(local)):
                var first = NewBlock();
                var second = NewBlock();
                LowerCondition(choice.Condition, first.Id, second.Id);
                _current = first;
                LowerCondition(choice.WhenTrue, whenTrue, whenFalse);
                _current = second;
                LowerCondition(otherwise, whenTrue, whenFalse);
                break;

            case IInvocationOperation invocation when PlatformMethods.Find(invocation.TargetMethod) is (PlatformMethod.IsNullOrEmpty or PlatformMethod.IsNullOrWhiteSpace) and var test:
                LowerIsNullOrEmpty(invocation, isWhiteSpace: test == PlatformMethod.IsNullOrWhiteSpace, whenTrue, whenFalse);
                break;

            // The variables have an object if the method returns true. That is checked like every other proof of the library.
            case IInvocationOperation invocation when GivenElements(invocation) is { Count: > 0 } variables:
                var isGiven = LowerValue(invocation);
                var given = NewBlock();
                Terminate(new MirTerminator.CondBranch(isGiven, given.Id, whenFalse));
                _current = given;
                foreach (var variable in variables)
                {
                    if (Variable(_variables[variable]) is var place && TypeOf(place) is { IsNullable: true })
                    {
                        _current.Statements.Add(new MirStatement.Check(place.NonNull(isAsserted: false, isTrusted: true), SpanOf(invocation)));
                    }
                }

                Terminate(new MirTerminator.Goto(whenTrue));
                break;

            default:
                // Evaluated first: a nested call or && moves _current to a new block.
                var operand = LowerValue(condition);
                Terminate(operand is MirOperand.ConstBool { Value: var isTrue } // Whether a type parameter stands for an owner.
                    ? new MirTerminator.Goto(isTrue ? whenTrue : whenFalse)
                    : new MirTerminator.CondBranch(operand, whenTrue, whenFalse));
                break;
        }
    }

    /// <summary>
    /// The variables that have an element of a collection if a call returns true, and null if not. Without those for elements that
    /// can be null.
    /// </summary>
    private List<ISymbol> GivenElements(IInvocationOperation invocation)
    {
        var method = _arguments.Apply(invocation.TargetMethod);
        if (!StandardLibrary.GivesElementIfTrue(method))
        {
            return [];
        }

        // Only a queue with priorities gives two, in the order of its type arguments. All others give the last one of theirs.
        var elements = method.ContainingType.TypeArguments;
        int first = method.Parameters[0].RefKind == RefKind.Out ? 0 : elements.Length - 1;
        return [.. invocation.Arguments.Where(a => a.Parameter!.RefKind == RefKind.Out).OrderBy(a => a.Parameter!.Ordinal)
            .Where((_, i) => (SubsetTypes.IsOwner(elements[first + i]) || SubsetTypes.IsCounted(elements[first + i])) && !SubsetTypes.CanBeNull(elements[first + i]))
            .Select(ISymbol? (a) => a.Value switch
            {
                IDeclarationExpressionOperation { Expression: ILocalReferenceOperation { Local: var declared } } => declared,
                ILocalReferenceOperation { Local: var local } when !_effects.IsLentLocal(local) => local,
                IParameterReferenceOperation { Parameter: var parameter } => parameter,
                _ => null,
            })
            .OfType<ISymbol>()];
    }

    /// <summary>Evaluation order is unaffected: a constant has no effects.</summary>
    private static (bool Constant, IOperation Other)? MatchBoolConstant(IBinaryOperation comparison) => comparison switch
    {
        { LeftOperand.ConstantValue: { HasValue: true, Value: bool left } } => (left, comparison.RightOperand),
        { RightOperand.ConstantValue: { HasValue: true, Value: bool right } } => (right, comparison.LeftOperand),
        _ => null,
    };
}
