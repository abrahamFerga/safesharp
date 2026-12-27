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
    /// <param name="ways">Patterns, or the constants of <c>case</c>.</param>
    /// <param name="otherwise">Where to go if none matches.</param>
    private void LowerTests(IOperation value, IReadOnlyList<(IOperation Pattern, BlockId Target)> ways, BlockId otherwise)
    {
        int mark = _open.Count;
        var tested = new TestedValue(value, ways.Select(w => w.Pattern), _arguments.Apply);
        Place? union = null;
        MirOperand number;
        if (SubsetTypes.IsUnion(value.Type))
        {
            union = LowerPlace(value);
            number = Evaluate(MirType.Int32, new MirRvalue.Use(new MirOperand.Copy(union.Value.Field(new FieldId(0)))), SpanOf(value));
        }
        else
        {
            number = LowerForReading(value, isReadNext: true);
        }

        var temporaries = _open.Skip(mark).Select(o => o.Local).Reverse().ToArray(); // Every way out ends them.
        _open.RemoveRange(mark, temporaries.Length);

        var start = _current;
        bool isRead = false;
        var rest = tested.Possible;
        var exits = new List<(BlockBuilder Block, BlockId Target, IDeclarationPatternOperation? Variable)>();
        foreach (var (pattern, target) in ways)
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
                isRead |= LowerTest(value, number, tested, match, block, next);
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

        exits.Add((_current, otherwise, ways is [var (single, _)] ? VariableOf(single, ifMatch: false) : null));
        foreach (var (block, target, declaration) in exits)
        {
            _current = block;
            if (declaration is { DeclaredSymbol: { } symbol, MatchedType: { } type })
            {
                var content = union!.Value.Field(new FieldId(tested.TagOf(type)));
                var contentType = ToMirType(type);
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
            TestedValue.VariableOf(pattern) is var (declaration, isDeclaredIfMatch) && isDeclaredIfMatch == ifMatch ? declaration : null;
    }

    /// <summary>
    /// The variable has a value from the start of the method, like one of an <c>out</c> argument: C# knows of more ways than MIR on
    /// which only a match leads to a use, for example through <c>?:</c>.
    /// </summary>
    private LocalId DeclarePatternVariable(ISymbol symbol, MirType type)
    {
        var variable = DeclareVariable(symbol, type, MirLocalKind.User, isForMethod: true);
        _blocks[0].Statements.Insert(0, new MirStatement.Assign(new Place(variable), new MirRvalue.Use(MirOperand.DefaultOf(type))));
        return variable;
    }

    /// <summary>Tests the ranges of a set, or those of all other values if there are fewer.</summary>
    /// <param name="number">The number, the tag or the string itself.</param>
    /// <param name="match">Neither empty nor every value.</param>
    /// <returns>Whether a test reads the value on every way.</returns>
    private bool LowerTest(IOperation value, MirOperand number, TestedValue tested, ValueRanges match, BlockBuilder whenTrue, BlockBuilder whenFalse)
    {
        bool isText = SubsetTypes.IsString(value.Type);
        var start = _current;
        var others = tested.All.Except(match);
        if (isText ? match.Contains(tested.Texts.Length + 1) : others.Ranges.Length < match.Ranges.Length)
        {
            (match, whenTrue, whenFalse) = (others, whenFalse, whenTrue);
        }

        if (isText)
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
            var type = SubsetTypes.IsUnion(value.Type) ? MirType.Int32 : TypeOf(value);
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
            Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, condition, SpanOf(value)), whenTrue.Id, next.Id));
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
            [.. sections.SelectMany(s => s.Case.Clauses.Where(c => c is not IDefaultCaseClauseOperation).Select(c => (PatternOf(c), s.Block.Id)))],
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
        unmatched.Terminator = new MirTerminator.Fail(MirFailure.UnmatchedValue);

        // The references that these holds are of are not used on this way, so they end before it.
        unmatched.Statements.AddRange(_open.Where(o => o.IsGuard).Reverse().Select(o => new MirStatement.StorageDead(o.Local)));
        LowerTests(@switch.Value, [.. arms.Select(a => ((IOperation)a.Arm.Pattern, a.Block.Id))], unmatched.Id);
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
