using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Lowers one validated method body to MIR. Every read of a variable is copied to a fresh temporary at the point where
/// C# evaluates it, so later side effects in the same expression cannot change an operand that was already evaluated.
/// Owners are moved to the temporary instead. The end of the scope of every owner and reference is marked; ownership
/// analysis decides later whether there is an object to free.
/// </summary>
internal sealed class MethodLowerer
{
    private readonly ProgramSymbols _symbols;
    private readonly DiagnosticSink _sink;
    private readonly List<MirLocal> _locals = [];
    private readonly Dictionary<ISymbol, LocalId> _variables = new(SymbolEqualityComparer.Default);
    private readonly List<BlockBuilder> _blocks = [];

    /// <summary>Owners and references of each open scope, innermost last.</summary>
    private readonly List<List<LocalId>> _scopes = [];
    private BlockBuilder _current;

    private MethodLowerer(ProgramSymbols symbols, DiagnosticSink sink)
    {
        _symbols = symbols;
        _sink = sink;
        _current = NewBlock();
    }

    public static MirMethod Lower(
        IMethodSymbol method,
        IBlockOperation body,
        ProgramSymbols symbols,
        DiagnosticSink sink)
    {
        var lowerer = new MethodLowerer(symbols, sink);
        var returnType = symbols.ToMirType(method.ReturnType);
        lowerer.NewLocal(returnType, MirLocalKind.Return, name: null);
        lowerer._scopes.Add([]);
        foreach (var parameter in method.Parameters)
        {
            lowerer.DeclareVariable(parameter, symbols.ToMirType(parameter.Type, parameter.RefKind), MirLocalKind.Parameter);
        }

        lowerer.LowerStatement(body);
        if (returnType == MirType.Void)
        {
            lowerer.EndScopes(downTo: 0);
            lowerer.Terminate(new MirTerminator.Return());
        }

        return new MirMethod(
            symbols.Methods[method],
            lowerer.MethodName(method),
            returnType,
            method.Parameters.Length,
            [.. lowerer._locals],
            lowerer.BuildReachableBlocks(method));
    }

    /// <summary>Overloads differ only by parameter types, so the signature is part of the name.</summary>
    private string MethodName(IMethodSymbol method)
    {
        var parameters = method.Parameters.Select(p => MirPrinter.TypeName(_symbols.Classes, _symbols.ToMirType(p.Type, p.RefKind)));
        return $"{method.ContainingType.Name}.{method.Name}({string.Join(",", parameters)})";
    }

    private static InvalidOperationException Unexpected(string what) =>
        new($"Lowering reached {what}, which validation should have rejected.");

    private LocalId NewLocal(MirType type, MirLocalKind kind, string? name)
    {
        var id = new LocalId(_locals.Count);
        _locals.Add(new MirLocal(id, type, kind, name));
        return id;
    }

    private LocalId DeclareVariable(ISymbol symbol, MirType type, MirLocalKind kind)
    {
        var local = NewLocal(type, kind, symbol.Name);
        _variables.Add(symbol, local);
        if (type.IsOwner || type.IsReference)
        {
            _scopes[^1].Add(local);
        }

        return local;
    }

    /// <summary>Ends all scopes from the innermost down to the given depth on the current path, without closing them.</summary>
    private void EndScopes(int downTo)
    {
        for (int scope = _scopes.Count - 1; scope >= downTo; scope--)
        {
            for (int i = _scopes[scope].Count - 1; i >= 0; i--)
            {
                _current.Statements.Add(new MirStatement.StorageDead(_scopes[scope][i]));
            }
        }
    }

    private Place NewTemporary(MirType type) => new(NewLocal(type, MirLocalKind.Temporary, name: null));

    private BlockBuilder NewBlock()
    {
        var block = new BlockBuilder(new BlockId(_blocks.Count));
        _blocks.Add(block);
        return block;
    }

    private void Terminate(MirTerminator terminator)
    {
        if (_current.Terminator is not null)
        {
            throw new InvalidOperationException($"Block {_current.Id} is already terminated.");
        }

        _current.Terminator = terminator;
    }

    private void Assign(Place destination, MirRvalue value, SourceSpan? span = null) =>
        _current.Statements.Add(new MirStatement.Assign(destination, value, span));

    private MirOperand Evaluate(MirType type, MirRvalue value, SourceSpan? span = null)
    {
        var temporary = NewTemporary(type);
        Assign(temporary, value, span);
        return Read(temporary, type);
    }

    /// <summary>Reading an owner or a temporary reference consumes it.</summary>
    private static MirOperand Read(Place place, MirType type) =>
        !type.IsScalar ? new MirOperand.Move(place.Root) : new MirOperand.Copy(place);

    private SourceSpan? SpanOf(IOperation operation) => _sink.ToSpan(operation.Syntax.GetLocation());

    private void LowerStatement(IOperation operation)
    {
        switch (operation)
        {
            case IBlockOperation block:
                _scopes.Add([]);
                foreach (var statement in block.Operations)
                {
                    LowerStatement(statement);
                }

                EndScopes(downTo: _scopes.Count - 1);
                _scopes.RemoveAt(_scopes.Count - 1);
                break;

            case IVariableDeclarationGroupOperation group:
                foreach (var declarator in group.Declarations.SelectMany(d => d.Declarators))
                {
                    LowerDeclarator(declarator);
                }

                break;

            case IExpressionStatementOperation statement:
                if (LowerExpression(statement.Operation) is MirOperand.Move discarded)
                {
                    _current.Statements.Add(new MirStatement.StorageDead(discarded.Source));
                }

                break;

            case IReturnOperation @return:
                if (@return.ReturnedValue is { } value)
                {
                    Assign(new Place(LocalId.Return), new MirRvalue.Use(LowerValue(value)));
                }

                EndScopes(downTo: 0);
                Terminate(new MirTerminator.Return());
                _current = NewBlock(); // Code after a return; pruned as unreachable.
                break;

            case IConditionalOperation conditional:
                LowerIf(conditional);
                break;

            case IWhileLoopOperation loop:
                LowerWhile(loop);
                break;

            default:
                throw Unexpected($"statement {operation.Kind}");
        }
    }

    private void LowerDeclarator(IVariableDeclaratorOperation declarator)
    {
        var symbol = declarator.Symbol;
        var type = _symbols.ToMirType(symbol.Type, symbol.RefKind);
        var local = DeclareVariable(symbol, type, MirLocalKind.User);
        if (declarator.Initializer is not { } initializer)
        {
            return;
        }

        if (type.IsReference)
        {
            Assign(new Place(local), Borrow(initializer.Value, type), SpanOf(initializer.Value));
        }
        else
        {
            Assign(new Place(local), new MirRvalue.Use(LowerValue(initializer.Value)), SpanOf(declarator));
        }
    }

    private void LowerIf(IConditionalOperation conditional)
    {
        var whenTrue = NewBlock();
        var join = NewBlock();
        var whenFalse = conditional.WhenFalse is null ? join : NewBlock();
        LowerCondition(conditional.Condition, whenTrue.Id, whenFalse.Id);

        _current = whenTrue;
        LowerStatement(conditional.WhenTrue);
        Terminate(new MirTerminator.Goto(join.Id));

        if (conditional.WhenFalse is { } otherwise)
        {
            _current = whenFalse;
            LowerStatement(otherwise);
            Terminate(new MirTerminator.Goto(join.Id));
        }

        _current = join;
    }

    private void LowerWhile(IWhileLoopOperation loop)
    {
        var header = NewBlock();
        var body = NewBlock();
        var exit = NewBlock();
        Terminate(new MirTerminator.Goto(header.Id));

        _current = header;
        LowerCondition(loop.Condition ?? throw Unexpected("a loop without a condition"), body.Id, exit.Id);

        _current = body;
        LowerStatement(loop.Body);
        Terminate(new MirTerminator.Goto(header.Id));

        _current = exit;
    }

    /// <summary>
    /// Branches on a condition. Constant operands branch unconditionally, which makes MIR reachability agree with the
    /// C# rules for end points (for example after <c>while (true)</c>). Comparison with a constant bool branches on the
    /// other operand, because C# definite assignment also looks through it.
    /// </summary>
    private void LowerCondition(IOperation condition, BlockId whenTrue, BlockId whenFalse)
    {
        switch (condition)
        {
            case { ConstantValue: { HasValue: true, Value: bool value } }:
                Terminate(new MirTerminator.Goto(value ? whenTrue : whenFalse));
                break;

            case IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalAnd } and:
                var andRight = NewBlock();
                LowerCondition(and.LeftOperand, andRight.Id, whenFalse);
                _current = andRight;
                LowerCondition(and.RightOperand, whenTrue, whenFalse);
                break;

            case IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalOr } or:
                var orRight = NewBlock();
                LowerCondition(or.LeftOperand, whenTrue, orRight.Id);
                _current = orRight;
                LowerCondition(or.RightOperand, whenTrue, whenFalse);
                break;

            case IUnaryOperation { OperatorKind: UnaryOperatorKind.Not } not:
                LowerCondition(not.Operand, whenFalse, whenTrue);
                break;

            case IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } comparison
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

    private MirOperand LowerValue(IOperation operation) =>
        LowerExpression(operation) ?? throw Unexpected("a void value");

    /// <summary>Returns the value of the expression, or null for a call to a void method or an owner assignment.</summary>
    private MirOperand? LowerExpression(IOperation operation)
    {
        if (operation.ConstantValue is { HasValue: true, Value: var constant })
        {
            return constant switch
            {
                int value => new MirOperand.ConstInt32(value),
                bool value => new MirOperand.ConstBool(value),
                _ => throw Unexpected($"constant {constant}"),
            };
        }

        switch (operation)
        {
            case ILocalReferenceOperation or IParameterReferenceOperation or IFieldReferenceOperation or IArrayElementReferenceOperation:
                var place = LowerPlace(operation);
                var type = _symbols.ToMirType(operation.Type!);
                return Evaluate(type, new MirRvalue.Use(Read(place, type)), SpanOf(operation));

            case ISimpleAssignmentOperation assignment:
                return LowerAssignment(assignment);

            case IObjectCreationOperation creation:
                var created = _symbols.ToMirType(creation.Type!);
                return Evaluate(created, new MirRvalue.Allocate(created.Class));

            case IArrayCreationOperation array:
                return Evaluate(MirType.Int32Array, new MirRvalue.AllocateArray(LowerValue(array.DimensionSizes[0])));

            case IPropertyReferenceOperation { Instance: { } measured }: // Validation allows only the length of an array.
                return Evaluate(MirType.Int32, new MirRvalue.ArrayLength(LowerPlace(measured).Root), SpanOf(operation));

            case IUnaryOperation unary:
                var operand = LowerValue(unary.Operand);
                return unary.OperatorKind switch
                {
                    UnaryOperatorKind.Minus => Evaluate(MirType.Int32, new MirRvalue.Unary(MirUnaryOperator.Negate, operand)),
                    UnaryOperatorKind.Not => Evaluate(MirType.Bool, new MirRvalue.Unary(MirUnaryOperator.Not, operand)),
                    _ => throw Unexpected($"unary operator {unary.OperatorKind}"),
                };

            case IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalAnd or BinaryOperatorKind.ConditionalOr }:
                return LowerShortCircuitValue(operation);

            case IBinaryOperation binary:
                var @operator = ToMirOperator(binary.OperatorKind);
                var left = LowerValue(binary.LeftOperand);
                var right = LowerValue(binary.RightOperand);
                return Evaluate(_symbols.ToMirType(binary.Type!), new MirRvalue.Binary(@operator, left, right));

            case IInvocationOperation invocation:
                return LowerCall(invocation);

            default:
                throw Unexpected($"expression {operation.Kind}");
        }
    }

    /// <summary>
    /// C# evaluates the receiver of a field or element and the index before the assigned value, and checks the index
    /// after it. Using the variable that owns the object only afterwards is equivalent, because validation guarantees
    /// that the value cannot assign another object to the variable. References are never rebound, so the same holds for
    /// them.
    /// </summary>
    private MirOperand? LowerAssignment(ISimpleAssignmentOperation assignment)
    {
        if (assignment.Type is { } type && _symbols.ToMirType(type).IsOwner
            && SymbolEqualityComparer.Default.Equals(VariableOf(assignment.Target), VariableOf(assignment.Value)))
        {
            // Without a temporary, ownership analysis can recognize and reject it.
            var self = LowerPlace(assignment.Target);
            Assign(self, new MirRvalue.Use(new MirOperand.Move(self.Root)), SpanOf(assignment));
            return null;
        }

        var target = LowerPlace(assignment.Target);
        var value = LowerValue(assignment.Value);
        Assign(target, new MirRvalue.Use(value), SpanOf(assignment.Target));
        return value is MirOperand.Move ? null : value;
    }

    private static ISymbol? VariableOf(IOperation operation) => operation switch
    {
        ILocalReferenceOperation local => local.Local,
        IParameterReferenceOperation parameter => parameter.Parameter,
        _ => null,
    };

    private MirRvalue.Borrow Borrow(IOperation variable, MirType reference) =>
        new(LowerPlace(variable), reference.Kind == MirTypeKind.ExclusiveReference);

    /// <summary>Evaluates the index of an element; every other place has nothing to evaluate.</summary>
    private Place LowerPlace(IOperation operation)
    {
        switch (operation)
        {
            case IFieldReferenceOperation { Instance: { } instance } field:
                return new Place(LowerPlace(instance).Root, _symbols.Fields[field.Field]);

            case IArrayElementReferenceOperation element:
                // The value of an expression is a constant or a temporary that nothing else changes.
                var index = LowerValue(element.Indices[0]);
                var temporary = index as MirOperand.Copy ?? (MirOperand.Copy)Evaluate(MirType.Int32, new MirRvalue.Use(index));
                return new Place(LowerPlace(element.ArrayReference).Root, Index: temporary.Place.Root);
        }

        var local = _variables[VariableOf(operation) ?? throw Unexpected($"place {operation.Kind}")];
        return new Place(local, IsReferent: _locals[local.Index].Type.IsReference);
    }

    private MirOperand LowerShortCircuitValue(IOperation operation)
    {
        var result = NewTemporary(MirType.Bool);
        var whenTrue = NewBlock();
        var whenFalse = NewBlock();
        var join = NewBlock();
        LowerCondition(operation, whenTrue.Id, whenFalse.Id);

        _current = whenTrue;
        Assign(result, new MirRvalue.Use(new MirOperand.ConstBool(true)));
        Terminate(new MirTerminator.Goto(join.Id));

        _current = whenFalse;
        Assign(result, new MirRvalue.Use(new MirOperand.ConstBool(false)));
        Terminate(new MirTerminator.Goto(join.Id));

        _current = join;
        return new MirOperand.Copy(result);
    }

    private MirOperand? LowerCall(IInvocationOperation invocation)
    {
        var arguments = ImmutableArray.CreateBuilder<MirOperand>(invocation.Arguments.Length);
        foreach (var argument in invocation.Arguments)
        {
            var parameter = argument.Parameter ?? throw Unexpected("an argument without a parameter");
            var type = _symbols.ToMirType(parameter.Type, parameter.RefKind);
            arguments.Add(type.IsReference
                ? Evaluate(type, Borrow(argument.Value, type), SpanOf(argument.Value))
                : LowerValue(argument.Value));
        }

        var returnType = _symbols.ToMirType(invocation.TargetMethod.ReturnType);
        Place? destination = returnType == MirType.Void ? null : NewTemporary(returnType);
        var next = NewBlock();
        Terminate(new MirTerminator.Call(
            _symbols.Methods[invocation.TargetMethod],
            arguments.ToImmutable(),
            destination,
            next.Id,
            _sink.ToSpan(invocation.Syntax.GetLocation())));
        _current = next;
        return destination is { } place ? Read(place, returnType) : null;
    }

    private static MirBinaryOperator ToMirOperator(BinaryOperatorKind kind) => kind switch
    {
        BinaryOperatorKind.Add => MirBinaryOperator.Add,
        BinaryOperatorKind.Subtract => MirBinaryOperator.Subtract,
        BinaryOperatorKind.Multiply => MirBinaryOperator.Multiply,
        BinaryOperatorKind.Equals => MirBinaryOperator.Equal,
        BinaryOperatorKind.NotEquals => MirBinaryOperator.NotEqual,
        BinaryOperatorKind.LessThan => MirBinaryOperator.LessThan,
        BinaryOperatorKind.LessThanOrEqual => MirBinaryOperator.LessThanOrEqual,
        BinaryOperatorKind.GreaterThan => MirBinaryOperator.GreaterThan,
        BinaryOperatorKind.GreaterThanOrEqual => MirBinaryOperator.GreaterThanOrEqual,
        _ => throw Unexpected($"binary operator {kind}"),
    };

    private ImmutableArray<MirBlock> BuildReachableBlocks(IMethodSymbol method)
    {
        var reachable = new bool[_blocks.Count];
        var pending = new Stack<int>([0]);
        reachable[0] = true;
        while (pending.TryPop(out int index))
        {
            var terminator = _blocks[index].Terminator
                ?? throw new InvalidOperationException(
                    $"Control can reach the end of '{method.ToDisplayString()}', although the C# compiler accepted it.");
            foreach (var successor in terminator.Successors)
            {
                if (!reachable[successor.Index])
                {
                    reachable[successor.Index] = true;
                    pending.Push(successor.Index);
                }
            }
        }

        var renumbered = new BlockId[_blocks.Count];
        int next = 0;
        for (int i = 0; i < renumbered.Length; i++)
        {
            renumbered[i] = new BlockId(reachable[i] ? next++ : -1);
        }

        BlockId Map(BlockId id) => renumbered[id.Index];
        return [.. _blocks.Where(b => reachable[b.Id.Index]).Select(b => new MirBlock(
            [.. b.Statements],
            b.Terminator switch
            {
                MirTerminator.Goto g => new MirTerminator.Goto(Map(g.Target)),
                MirTerminator.CondBranch c => c with { IfTrue = Map(c.IfTrue), IfFalse = Map(c.IfFalse) },
                MirTerminator.Call c => c with { Next = Map(c.Next) },
                MirTerminator.Return r => r,
                _ => throw new InvalidOperationException("Unknown terminator."),
            }))];
    }

    private sealed class BlockBuilder(BlockId id)
    {
        public BlockId Id { get; } = id;

        public List<MirStatement> Statements { get; } = [];

        public MirTerminator? Terminator { get; set; }
    }
}
