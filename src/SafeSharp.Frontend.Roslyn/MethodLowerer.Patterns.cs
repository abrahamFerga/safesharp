using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Patterns, <c>switch</c> and unions, see ADR-0039.</summary>
internal sealed partial class MethodLowerer
{
    /// <summary>
    /// Goes to the target of the first pattern that matches. All tests come before the code of any target, so nothing changes the
    /// value in between, and a string in a variable is read where it is.
    /// </summary>
    /// <param name="ways">Patterns, or the constants of <c>case</c>, and what follows <c>when</c>.</param>
    /// <param name="otherwise">Where to go if none matches.</param>
    private void LowerTests(IOperation value, IReadOnlyList<(IOperation Pattern, BlockId Target, IOperation? Guard)> ways, BlockId otherwise)
    {
        if (!TestedValue.IsSupported(value.Type) || ways.Any(w => w.Guard is not null || !PatternForms.IsSet(w.Pattern, value.Type)))
        {
            LowerTestsInOrder(value, ways, otherwise);
            return;
        }

        int mark = _open.Count;
        var tested = new TestedValue(value, ways.Select(w => w.Pattern), _arguments.Apply);
        Place? union = null;
        MirOperand number;
        bool isInterface = SubsetTypes.IsInterfaceOfObject(value.Type);
        if (isInterface)
        {
            union = LowerPlace(value);
            EndGuards(mark);
            number = new MirOperand.Copy(union.Value); // Each test looks at the object.
            foreach (var pattern in ways.SelectMany(w => w.Pattern.DescendantsAndSelf()))
            {
                if (TestedValue.ClassOf(pattern) is { } type)
                {
                    AddTestedClass(value.Type!, pattern, type);
                }
            }
        }
        else if (SubsetTypes.IsUnion(value.Type))
        {
            union = LowerPlace(value);
            if (_symbols.IsMovedStruct(TypeOf(union.Value)!))
            {
                EndGuards(mark); // Nothing comes between the evaluation of the place and the patterns, and they can change it.
            }

            number = Evaluate(MirType.Int32, new MirRvalue.Use(new MirOperand.Copy(union.Value.Field(new FieldId(0)))), SpanOf(value));
        }
        else
        {
            number = LowerForReading(value, isReadNext: true);
        }

        var temporaries = _open.Skip(mark).Select(o => o.Local).Reverse().ToArray(); // Every way out ends them, or keeps them for a variable.
        _open.RemoveRange(mark, temporaries.Length);

        var start = _current;
        bool isRead = false;
        var rest = tested.Possible;
        var exits = new List<(BlockBuilder Block, BlockId Target, IDeclarationPatternOperation? Variable)>();
        foreach (var (pattern, target, _) in ways)
        {
            // Also if nothing is left for this pattern, for example because a type argument makes two case types the same. The code
            // of the target exists then as well, and needs its variable.
            var match = tested.Match(pattern);
            var block = NewBlock();
            exits.Add((block, target, VariableOf(pattern, ifMatch: true)));
            if (rest.And(match).IsEmpty)
            {
                continue;
            }

            rest = rest.Except(match);
            var next = NewBlock();
            if (rest.IsEmpty)
            {
                GoTo(block);
            }
            else
            {
                isRead |= LowerTest(value.Type!, SubsetTypes.IsUnion(value.Type) ? MirType.Int32 : TypeOf(value), SpanOf(value), number, tested, match, block, next);
            }

            _current = next;
        }

        // The place of a string must be read also if no test needs it: its index can be wrong, and its owner moved or null.
        if (!isRead && number is MirOperand.Copy { Place: var text } && TypeOf(text) is { IsText: true } textType)
        {
            var end = _current;
            _current = start;
            Evaluate(
                textType.IsNullable ? MirType.Bool : MirType.Int32,
                textType.IsNullable ? new MirRvalue.IsNull(text) : new MirRvalue.LengthOf(text),
                SpanOf(value));
            _current = end;
        }

        if (!isRead && isInterface)
        {
            // The same is true of the place of an object.
            start.Statements.Add(new MirStatement.Check(union!.Value, SpanOf(value)));
        }

        exits.Add((_current, otherwise, ways is [var (single, _, _)] ? VariableOf(single, ifMatch: false) : null));
        foreach (var (block, target, declaration) in exits)
        {
            _current = block;
            if (declaration is { DeclaredSymbol: { } symbol, MatchedType: { } type })
            {
                var content = isInterface ? AsClass(union!.Value, type) : union!.Value.Field(new FieldId(tested.TagOf(type)));
                var contentType = ToMirType(type);
                if (IsMoved(contentType))
                {
                    LowerMatched((ILocalSymbol)symbol, declaration, value, union.Value, content, contentType);
                    if (_effects.IsLentLocal((ILocalSymbol)symbol))
                    {
                        // The variable can refer to a part of them.
                        _scopes[^1].AddRange(temporaries.AsEnumerable().Reverse().Except(_scopes[^1]).ToArray());
                        Terminate(new MirTerminator.Goto(target));
                        continue;
                    }

                    Array.ForEach(temporaries, End);
                    Terminate(new MirTerminator.Goto(target));
                    continue;
                }

                var variable = new Place(DeclarePatternVariable(symbol, contentType));
                if (KeepsTypeArguments(TypeOf(content), contentType, declaration, "the value in the union"))
                {
                    Assign(variable, _symbols.IsShared(contentType) ? new MirRvalue.Share(content) : new MirRvalue.Use(new MirOperand.Copy(content)), SpanOf(value));
                }
            }

            Array.ForEach(temporaries, End);
            Terminate(new MirTerminator.Goto(target));
        }

        static IDeclarationPatternOperation? VariableOf(IOperation pattern, bool ifMatch) =>
            TestedValue.VariableOf(pattern) is var (declaration, isDeclaredIfMatch) && isDeclaredIfMatch == ifMatch ? (IDeclarationPatternOperation)declaration : null;
    }

    /// <summary>
    /// Lends the tested object, or an object or a struct with one out of a union, or takes the whole union and then the value out of that, see ADR-0030. Taking
    /// only the value would leave a union that C# does not have.
    /// </summary>
    /// <param name="value">What the pattern looks at.</param>
    /// <param name="union">The place of that value: a union, or an object that is not null.</param>
    /// <param name="content">The field of the union for the case, or the object itself.</param>
    /// <param name="type">The type of the variable. Only for 'var' it can be null.</param>
    private void LowerMatched(ILocalSymbol symbol, IOperation pattern, IOperation value, Place union, Place content, MirType type)
    {
        var span = SpanOf(value);
        bool isOfUnion = content != union;
        bool isKept = KeepsTypeArguments(TypeOf(content), type, pattern, "the value in the union");
        if (_effects.IsLentLocal(symbol))
        {
            var place = !isKept ? NewTemporary(type) : TypeOf(content) is { IsNullable: true } && !type.IsNullable ? content.NonNull(isReferenced: true, isTrusted: isOfUnion) : content;
            bool isExclusive = _exclusiveLentLocals.Contains(symbol);
            if (isExclusive && isKept && !RequireWritable(place, value, $"changed through '{symbol.Name}'"))
            {
                // Reported once. The variable then only shares.
                isExclusive = false;
                _reportedAsShared.Add(symbol);
            }

            var reference = DeclareVariable(symbol, MirType.Reference(type, isExclusive, isLent: type.IsOwner), MirLocalKind.User);
            Assign(new Place(reference), new MirRvalue.Borrow(place, isExclusive, IsLent: type.IsOwner), span);
            _matched.Add(symbol, reference);
            return;
        }

        if (content.Path is [.., MirProjection.As])
        {
            var found = DeclareVariable(symbol, type, MirLocalKind.User);
            _matched.Add(symbol, found);
            TakeMatched(found, value, union, type);
            return;
        }

        var whole = ToLocal(ReadPlace(union, value, _open.Count, _effects.ReasonToTake(value, SpanOf)), TypeOf(union)!);
        if (!isOfUnion)
        {
            // The object itself. It was compared with null before, unless the variable can be null.
            var variable = DeclareVariable(symbol, type, MirLocalKind.User);
            _matched.Add(symbol, variable);
            Assign(new Place(variable), _locals[whole.Index].Type.IsNullable && !type.IsNullable ? new MirRvalue.Unwrap(whole, IsTrusted: true) : new MirRvalue.Use(new MirOperand.Move(whole)), span);
            return;
        }

        var part = new Place(whole, content.Path[^1..]);
        if (!type.IsOwner)
        {
            var variable = new Place(DeclarePatternVariable(symbol, type));
            if (isKept)
            {
                Assign(variable, new MirRvalue.Take(part), span);
            }
        }
        else
        {
            var variable = DeclareVariable(symbol, type, MirLocalKind.User);
            _matched.Add(symbol, variable);
            if (isKept)
            {
                var taken = NewTemporary(TypeOf(part)!);
                Assign(taken, new MirRvalue.Take(part), span);
                Assign(new Place(variable), new MirRvalue.Unwrap(taken.Root, IsTrusted: true), span);
            }
        }

        End(whole);
    }

    /// <summary>The variables of patterns that have no value from the start of the method, because an object and a reference have no zero.</summary>
    private Dictionary<ISymbol, LocalId> _matched = new(SymbolEqualityComparer.Default);

    /// <summary>
    /// The uses of these variables: the block, and the last statement before the use. Not the assignment of a new value to the whole
    /// variable.
    /// </summary>
    private readonly List<(ISymbol Variable, LocalId Local, BlockBuilder Block, MirStatement? Before)> _usesOfMatched = [];

    private void AddUseOfMatched(ISymbol variable, IOperation use)
    {
        if (_matched.TryGetValue(variable, out var matched)
            && !(use.Parent is ISimpleAssignmentOperation assignment && assignment.Target == use)
            && use.Parent is not IArgumentOperation { Parameter.RefKind: RefKind.Out })
        {
            _usesOfMatched.Add((variable, matched, _current, _current.Statements.LastOrDefault()));
        }
    }

    /// <summary>
    /// C# knows from more conditions than MIR that a pattern matched. A variable that MIR would read without a value on some way is
    /// reported here, instead of guessing what the official compiler knows.
    /// </summary>
    private void CheckMatched(bool[] reachable)
    {
        foreach (var uses in _usesOfMatched.GroupBy(u => u.Local)) // The code of a loop can be there several times, see ADR-0053.
        {
            var variable = uses.First().Variable;
            if (CanBeUnset(uses.Key, [.. uses.Select(u => (u.Block, u.Before))]))
            {
                _sink.Unsupported($"the way in which '{variable.Name}' gets its value here; declare it in the condition of an 'if' of its own", variable.Locations[0]);
            }
        }

        bool CanBeUnset(LocalId local, (BlockBuilder Block, MirStatement? Before)[] uses)
        {
            var visited = new HashSet<int> { 0 };
            var pending = new Stack<(int Block, int Statement)>([(0, 0)]);
            foreach (var (i, _) in reachable.Index().Where(b => b.Item))
            {
                // The end of its scope in a loop.
                foreach (var (index, statement) in _blocks[i].Statements.Index())
                {
                    if (statement is MirStatement.StorageDead { Local: var ended } && ended == local)
                    {
                        pending.Push((i, index + 1));
                    }
                }
            }

            while (pending.TryPop(out var start))
            {
                var block = _blocks[start.Block];
                int set = block.Statements.FindIndex(start.Statement, s => s is MirStatement.Assign { Destination: { IsLocal: true, Root: var root } } && root == local);
                int end = set < 0 ? int.MaxValue : set;
                if (uses.Any(u => u.Block == block && PositionOf(block, u.Before) is var position && position >= start.Statement && position <= end))
                {
                    return true;
                }

                if (set < 0)
                {
                    foreach (var successor in block.Terminator!.Successors.Where(s => visited.Add(s.Index)))
                    {
                        pending.Push((successor.Index, 0));
                    }
                }
            }

            return false;
        }

        static int PositionOf(BlockBuilder block, MirStatement? before) => before is null ? 0 : block.Statements.FindIndex(s => ReferenceEquals(s, before)) + 1;
    }

    /// <summary>
    /// The variable has a value from the start of the method, like one of an <c>out</c> argument: C# knows of more ways than MIR on
    /// which only a match leads to a use, for example through <c>?:</c>.
    /// </summary>
    private LocalId DeclarePatternVariable(ISymbol symbol, MirType type)
    {
        if (StartsWithoutValue(type))
        {
            return DeclareVariable(symbol, type, MirLocalKind.User);
        }

        var variable = DeclareVariable(symbol, type, MirLocalKind.User, isForMethod: true);
        _blocks[0].Statements.Insert(0, new MirStatement.Assign(new Place(variable), new MirRvalue.Use(type == MirType.String ? new MirOperand.ConstString("") : MirOperand.DefaultOf(type))));
        return variable;
    }

    /// <summary>Tests the ranges of a set, or those of all other values if there are fewer.</summary>
    /// <param name="number">The number, the tag or the string itself.</param>
    /// <param name="match">Neither empty nor every value.</param>
    /// <returns>Whether a test reads the value on every way.</returns>
    private bool LowerTest(ITypeSymbol input, MirType type, SourceSpan? span, MirOperand number, TestedValue tested, ValueRanges match, BlockBuilder whenTrue, BlockBuilder whenFalse)
    {
        bool isText = SubsetTypes.IsString(input);
        bool isInterface = SubsetTypes.IsInterfaceOfObject(input);
        var start = _current;
        var others = tested.All.Except(match);
        if (isText || isInterface ? match.Contains(tested.Texts.Length + tested.Classes.Length + 1) : others.Ranges.Length < match.Ranges.Length)
        {
            (match, whenTrue, whenFalse) = (others, whenFalse, whenTrue);
        }

        if (isInterface)
        {
            var place = ((MirOperand.Copy)number).Place;
            if (match.Contains(0) && TypeOf(place) is { IsNullable: true })
            {
                BranchIf(new MirRvalue.IsNull(place));
            }

            foreach (var (_, @class) in tested.Classes.Index().Where(c => match.Contains(c.Index + 1)))
            {
                BranchIf(new MirRvalue.IsClass(place, _symbols.ToMirType(@class).Class));
            }
        }
        else if (isText)
        {
            for (int i = 0; i <= tested.Texts.Length; i++)
            {
                if (!match.Contains(i))
                {
                    continue;
                }

                if (i > 0)
                {
                    BranchIf(new MirRvalue.Binary(MirBinaryOperator.Equal, number, new MirOperand.ConstString(tested.Texts[i - 1])));
                }
                else if (number is MirOperand.Copy { Place: var text } && TypeOf(text) is { IsNullable: true })
                {
                    BranchIf(new MirRvalue.IsNull(text));
                }
            }
        }
        else
        {
            var (least, most) = (tested.All.Ranges[0].First, tested.All.Ranges[^1].Last);
            foreach (var (first, last) in match.Ranges)
            {
                if (first == last)
                {
                    BranchIf(new MirRvalue.Binary(MirBinaryOperator.Equal, number, NumberOf(first, type)));
                }
                else if (first == least)
                {
                    BranchIf(new MirRvalue.Binary(MirBinaryOperator.LessThanOrEqual, number, NumberOf(last, type)));
                }
                else if (last == most)
                {
                    BranchIf(new MirRvalue.Binary(MirBinaryOperator.GreaterThanOrEqual, number, NumberOf(first, type)));
                }
                else
                {
                    var above = NewBlock();
                    var next = NewBlock();
                    var isAbove = Evaluate(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.GreaterThanOrEqual, number, NumberOf(first, type)));
                    Terminate(new MirTerminator.CondBranch(isAbove, above.Id, next.Id));
                    _current = above;
                    var isBelow = Evaluate(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.LessThanOrEqual, number, NumberOf(last, type)));
                    Terminate(new MirTerminator.CondBranch(isBelow, whenTrue.Id, next.Id));
                    _current = next;
                }
            }
        }

        bool hasTest = _current != start;
        GoTo(whenFalse);
        return hasTest;

        void BranchIf(MirRvalue condition)
        {
            var next = NewBlock();
            Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, condition, span), whenTrue.Id, next.Id));
            _current = next;
        }

        static MirOperand NumberOf(Int128 value, MirType type) =>
            type == MirType.Bool ? new MirOperand.ConstBool(value == 1) : new MirOperand.ConstInteger(type, unchecked((long)value));
    }

    private void LowerSwitch(ISwitchOperation @switch)
    {
        var exit = NewBlock();
        var sections = @switch.Cases.Select(c => (Case: c, Block: NewBlock())).ToArray();
        LowerTests(
            @switch.Value,
            [.. sections.SelectMany(s => s.Case.Clauses.Where(c => c is not IDefaultCaseClauseOperation).Select(c => (PatternOf(c), s.Block.Id, (c as IPatternCaseClauseOperation)?.Guard)))],
            (sections.FirstOrDefault(s => s.Case.Clauses.Any(c => c is IDefaultCaseClauseOperation)).Block ?? exit).Id);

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

        static IOperation PatternOf(ICaseClauseOperation clause) => clause switch
        {
            ISingleValueCaseClauseOperation { Value: var value } => value,
            IPatternCaseClauseOperation { Pattern: var pattern } => pattern,
            _ => throw Unexpected($"case clause {clause.CaseKind}"),
        };
    }

    private MirOperand LowerSwitchExpression(ISwitchExpressionOperation @switch)
    {
        var type = TypeOf(@switch);
        var result = NewTemporary(type);
        var arms = @switch.Arms.Select(a => (Arm: a, Block: NewBlock())).ToArray();
        var join = NewBlock();
        var unmatched = NewBlock(); // Only for an empty union, which validation excludes.
        unmatched.Terminator = new MirTerminator.Fail(MirFailure.UnmatchedValue) { Span = SpanOf(@switch) };

        // The references that these holds are of are not used on this way, so they end before it.
        unmatched.Statements.AddRange(_open.Where(o => o.IsGuard).Reverse().Select(o => new MirStatement.StorageDead(o.Local)));
        LowerTests(@switch.Value, [.. arms.Select(a => ((IOperation)a.Arm.Pattern, a.Block.Id, a.Arm.Guard))], unmatched.Id);
        foreach (var (arm, block) in arms)
        {
            _current = block;
            Assign(result, new MirRvalue.Use(LowerValue(arm.Value, type)));
            GoTo(join);
        }

        _current = join;
        return Read(result, type);
    }

    /// <summary>A struct with the tag and the value. All other fields are zero, see ADR-0039.</summary>
    /// <param name="constructor">The one that C# generates for a case type and the official compiler chose.</param>
    private MirOperand LowerUnion(IMethodSymbol constructor, IOperation value)
    {
        var union = (INamedTypeSymbol)_arguments.Apply(constructor.ContainingType);
        int tag = TestedValue.TagOf(SubsetTypes.CasesOf(union), _arguments.Apply(constructor.Parameters[0].Type));
        var type = _symbols.ToMirType(union);
        var fields = _symbols.Classes[type.Class.Index].Fields;
        var content = LowerCase(value, fields[tag].Type);
        return Evaluate(type, new MirRvalue.Construct(
            type.Class,
            [MirOperand.ConstInt32(tag), .. fields.Skip(1).Select((f, i) => i + 1 == tag ? content : MirOperand.DefaultOf(f.Type))]));
    }

    /// <summary>The value for the field of a case. Null is a value of the field, but would make the union empty in C#.</summary>
    private MirOperand LowerCase(IOperation value, MirType field)
    {
        if (field is not { IsOwner: true, Element: { } type })
        {
            return LowerValue(value, field);
        }

        if (NullTest.IsNull(value))
        {
            Report(DiagnosticCodes.MayBeNull, "a union is never empty, so null cannot be its value; compare with null before, or add a case for 'nothing'", value);
            return MirOperand.DefaultOf(field);
        }

        return Evaluate(field, new MirRvalue.Wrap(ToLocal(LowerValue(value, type), type)), SpanOf(value));
    }
}
