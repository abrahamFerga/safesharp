using Microsoft.CodeAnalysis;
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

            case IEmptyOperation:
                break;

            case IVariableDeclarationGroupOperation group:
                foreach (var declarator in group.Declarations.SelectMany(d => d.Declarators).Where(d => !d.Symbol.IsConst))
                {
                    LowerDeclarator(declarator);
                }

                break;

            case IExpressionStatementOperation statement:
                if (LowerExpression(statement.Operation) is MirOperand.Move unused)
                {
                    End(unused.Source);
                }

                break;

            case IReturnOperation @return:
                LowerReturn(@return.ReturnedValue);
                _current = NewBlock(); // Code after a return; pruned as unreachable.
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

    private void LowerStatements(IEnumerable<IOperation> statements)
    {
        foreach (var statement in statements)
        {
            LowerStatement(statement);
        }
    }

    private void LowerDeclarator(IVariableDeclaratorOperation declarator)
    {
        var symbol = declarator.Symbol;
        var type = ToMirType(symbol.Type, symbol.RefKind);
        if (type.IsReference)
        {
            int mark = _open.Count;
            var borrowed = declarator.Initializer!.Value;
            var borrow = LowerBorrow(borrowed, type);
            KeepTemporaries(mark);
            Assign(new Place(DeclareVariable(symbol, type, MirLocalKind.User)), borrow, SpanOf(borrowed));
            return;
        }

        var local = new Place(DeclareVariable(symbol, type, MirLocalKind.User));
        var value = declarator.Initializer?.Value;
        if (type.IsCopy && (value is null || Uses(value, symbol)))
        {
            // C# does not allow a read before the first assignment, but an out argument or a field needs a valid place,
            // also in the initializer of the variable itself.
            Assign(local, new MirRvalue.Use(InitialValue(type)));
        }

        if (value is not null)
        {
            Assign(local, new MirRvalue.Use(LowerValue(value)), SpanOf(declarator));
        }
    }

    private static bool Uses(IOperation operation, ILocalSymbol local) => operation.DescendantsAndSelf()
        .Any(o => o is ILocalReferenceOperation reference && SymbolEqualityComparer.Default.Equals(reference.Local, local));

    private static MirOperand InitialValue(MirType type) =>
        type == MirType.String ? new MirOperand.ConstString("") : MirOperand.DefaultOf(type);

    /// <summary>Evaluates the values of the fields, which C# does before the body of a constructor.</summary>
    private void LowerInitializers(MethodBody constructor, Dictionary<ISymbol, LocalId> fields)
    {
        foreach (var field in SubsetTypes.InstanceFields(constructor.Symbol.ContainingType))
        {
            var type = ToMirType(field.Type);
            var local = NewVariable(type, MirLocalKind.User, field.AssociatedSymbol?.Name ?? field.Name);
            fields.Add(field, local);
            if (type.HasDefault)
            {
                Assign(new Place(local), new MirRvalue.Use(MirOperand.DefaultOf(type)));
            }
        }

        foreach (var (field, value) in constructor.Initializers)
        {
            Assign(new Place(fields[field]), new MirRvalue.Use(LowerValue(value)), SpanOf(value));
        }
    }

    private void LowerReturn(IOperation? value)
    {
        if (_fields is { } fields)
        {
            // The definition has its fields in the order of the class in MIR.
            var values = SubsetTypes.InstanceFields(_method.ContainingType.OriginalDefinition).Select(f => Read(new Place(fields[f]), _locals[fields[f].Index].Type));
            var created = new MirRvalue.Construct(ReturnType.Class, [.. values]);
            Assign(new Place(LocalId.Return), created, _sink.ToSpan(_method.OriginalDefinition.Locations[0]));
        }
        else if (value is not null)
        {
            Assign(new Place(LocalId.Return), new MirRvalue.Use(LowerValue(value)));
        }

        EndScopes(downTo: 0);
        Terminate(new MirTerminator.Return());
    }

    private void LowerJump(IBranchOperation branch)
    {
        bool isContinue = branch.BranchKind == BranchKind.Continue;
        var target = _jumpTargets.Last(t => !isContinue || t.Continue is not null);
        EndScopes(target.ScopeCount);
        GoTo(isContinue ? target.Continue! : target.Break);
    }

    private void LowerIf(IConditionalOperation conditional)
    {
        var whenTrue = NewBlock();
        var join = NewBlock();
        var whenFalse = conditional.WhenFalse is null ? join : NewBlock();
        LowerCondition(conditional.Condition, whenTrue.Id, whenFalse.Id);

        _current = whenTrue;
        LowerStatement(conditional.WhenTrue);
        GoTo(join);

        if (conditional.WhenFalse is { } otherwise)
        {
            _current = whenFalse;
            LowerStatement(otherwise);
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
        LowerStatements(update);
        GoTo(test);

        _current = exit;
    }

    private void LowerLoopBody(IOperation body, BlockBuilder exit, BlockBuilder next)
    {
        _jumpTargets.Add(new JumpTarget(exit, next, _scopes.Count));
        LowerStatement(body);
        GoTo(next);
        _jumpTargets.RemoveAt(_jumpTargets.Count - 1);
    }

    /// <summary>
    /// C# reads the variable with the array once, so the loop keeps its array even if the variable gets another one. Here
    /// a shared loan for the whole loop excludes that, and with it changes to the elements.
    /// </summary>
    private void LowerForEach(IForEachLoopOperation loop)
    {
        var collection = SubsetOperationValidator.CollectionOf(loop);
        var type = TypeOf(collection);
        var span = SpanOf(collection);
        Place elements;
        if (type == MirType.String)
        {
            elements = LowerCopy(collection);
        }
        else
        {
            int mark = _open.Count;
            elements = LowerPlace(collection);
            KeepTemporaries(mark);
            var guard = NewVariable(MirType.Reference(type, isExclusive: false), MirLocalKind.Temporary, name: null);
            Assign(new Place(guard), new MirRvalue.Borrow(elements, IsExclusive: false), span);
        }

        var index = NewTemporary(MirType.Int32);
        Assign(index, new MirRvalue.Use(MirOperand.ConstInt32(0)));
        var test = NewBlock();
        var start = NewBlock();
        var next = NewBlock();
        var exit = NewBlock();
        GoTo(test);

        _current = test;
        var length = Evaluate(MirType.Int32, new MirRvalue.LengthOf(elements), span);
        var inside = Evaluate(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.LessThan, new MirOperand.Copy(index), length));
        Terminate(new MirTerminator.CondBranch(inside, start.Id, exit.Id));

        _current = start;
        var variable = ((IVariableDeclaratorOperation)loop.LoopControlVariable).Symbol;
        var local = new Place(DeclareVariable(variable, ToMirType(variable.Type), MirLocalKind.User));
        Assign(local, new MirRvalue.Use(new MirOperand.Copy(elements.Element(index.Root))), span);
        LowerLoopBody(loop.Body, exit, next);

        _current = next;
        Assign(index, new MirRvalue.Binary(MirBinaryOperator.Add, new MirOperand.Copy(index), MirOperand.ConstInt32(1)));
        GoTo(test);

        _current = exit;
    }

    private void LowerSwitch(ISwitchOperation @switch)
    {
        var type = TypeOf(@switch.Value);
        var value = LowerValue(@switch.Value);
        var exit = NewBlock();
        var sections = @switch.Cases.Select(c => (Case: c, Block: NewBlock())).ToArray();
        var otherwise = sections.FirstOrDefault(s => s.Case.Clauses.Any(c => c is IDefaultCaseClauseOperation)).Block ?? exit;
        var cases = sections
            .SelectMany(s => s.Case.Clauses.OfType<ISingleValueCaseClauseOperation>().Select(c => (Value: c.Value.ConstantValue.Value!, s.Block)))
            .ToList();

        if (@switch.Value.ConstantValue is { HasValue: true, Value: var known })
        {
            // Only one section is reachable, and the official compiler knows it.
            GoTo(cases.FirstOrDefault(c => Equals(c.Value, known)).Block ?? otherwise);
        }
        else
        {
            if (type == MirType.Bool && cases.Count == 2)
            {
                otherwise = cases[1].Block; // There is no third value, which the official compiler knows as well.
                cases.RemoveAt(1);
            }

            foreach (var (constant, block) in cases)
            {
                var next = NewBlock();
                var matches = Evaluate(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.Equal, value, Constant(constant, type)));
                Terminate(new MirTerminator.CondBranch(matches, block.Id, next.Id));
                _current = next;
            }

            GoTo(otherwise);
        }

        _jumpTargets.Add(new JumpTarget(exit, Continue: null, _scopes.Count));
        foreach (var (section, block) in sections)
        {
            _current = block;
            InScope(() => LowerStatements(section.Body));
            GoTo(exit); // Never reached: C# requires a jump at the end of a section.

            // C# lets other sections use these variables, but their scope here has ended.
            foreach (var local in @switch.Locals)
            {
                _variables.Remove(local);
            }
        }

        _jumpTargets.RemoveAt(_jumpTargets.Count - 1);
        _current = exit;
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

            default:
                // Evaluated first: a nested call or && moves _current to a new block.
                var operand = LowerValue(condition);
                Terminate(new MirTerminator.CondBranch(operand, whenTrue, whenFalse));
                break;
        }
    }

    /// <summary>Evaluation order is unaffected: a constant has no effects.</summary>
    private static (bool Constant, IOperation Other)? MatchBoolConstant(IBinaryOperation comparison) => comparison switch
    {
        { LeftOperand.ConstantValue: { HasValue: true, Value: bool left } } => (left, comparison.RightOperand),
        { RightOperand.ConstantValue: { HasValue: true, Value: bool right } } => (right, comparison.LeftOperand),
        _ => null,
    };
}
