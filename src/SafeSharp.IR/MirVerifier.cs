using System.Collections.Immutable;

namespace SafeSharp.IR;

/// <summary>
/// Proof that a program passed <see cref="MirVerifier"/>. Backends accept only this type, so unverified MIR cannot
/// reach code generation.
/// </summary>
public sealed class VerifiedMirProgram
{
    internal VerifiedMirProgram(MirProgram program) => Program = program;

    public MirProgram Program { get; }
}

/// <summary>
/// Independent consistency check of MIR: identifiers, types, control flow, definite initialization of every read, exact
/// ownership and loans, and an acyclic call graph. A failure is a compiler bug, never a user error.
/// </summary>
public static class MirVerifier
{
    /// <summary>
    /// Checks MIR as produced by lowering, before ownership analysis: everything except ownership, loans and recursion,
    /// which can still be errors in the source program. Returns the problems found.
    /// </summary>
    public static ImmutableArray<string> CheckLowered(MirProgram program)
    {
        var verifier = new Verifier(program, isElaborated: false);
        verifier.Run();
        return [.. verifier.Errors];
    }

    public static bool TryVerify(MirProgram program, out VerifiedMirProgram? verified, out ImmutableArray<string> errors)
    {
        var verifier = new Verifier(program, isElaborated: true);
        verifier.Run();
        errors = [.. verifier.Errors];
        verified = errors.IsEmpty ? new VerifiedMirProgram(program) : null;
        return verified is not null;
    }

    private sealed class Verifier(MirProgram program, bool isElaborated)
    {
        public List<string> Errors { get; } = [];

        public void Run()
        {
            if (program.Methods.IsDefaultOrEmpty)
            {
                Errors.Add("program has no methods");
                return;
            }

            if (program.Classes.IsDefault || program.Classes.Any(HasMissingParts) || program.Methods.Any(HasMissingParts))
            {
                Errors.Add("program contains null nodes");
                return;
            }

            VerifyClasses();
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < program.Methods.Length; i++)
            {
                var method = program.Methods[i];
                if (method.Id.Index != i)
                {
                    Errors.Add($"{method.Name}: method id {method.Id.Index} does not match its position {i}");
                }

                if (!method.Name.Contains('('))
                {
                    // The signature keeps overloads apart and method names distinct from runtime symbols such as main.
                    Errors.Add($"{method.Name}: method name does not include its signature");
                }

                if (!names.Add(method.Name))
                {
                    Errors.Add($"{method.Name}: duplicate method name");
                }

                VerifySignature(method);
            }

            if (!IsMethod(program.EntryPoint))
            {
                Errors.Add($"entry point {program.EntryPoint.Index} does not exist");
            }
            else if (program.Methods[program.EntryPoint.Index] is not { ReturnType.Kind: MirTypeKind.Int32, ParameterCount: 0 })
            {
                Errors.Add($"{program.Methods[program.EntryPoint.Index].Name}: entry point must return i32 and take no parameters");
            }

            if (Errors.Count > 0)
            {
                return;
            }

            foreach (var method in program.Methods)
            {
                int before = Errors.Count;
                VerifyBody(method);
                if (Errors.Count == before)
                {
                    VerifyReachabilityAndInitialization(method);
                }

                if (Errors.Count == before && isElaborated)
                {
                    MirOwnershipVerifier.Verify(method, Errors);
                }
            }

            if (Errors.Count == 0 && isElaborated)
            {
                foreach (var (caller, call) in CallGraph.FindRecursiveCalls(program))
                {
                    Errors.Add($"{program.Methods[caller.Index].Name}: recursive call to {program.Methods[call.Callee.Index].Name}");
                }
            }
        }

        private static bool HasMissingParts(MirClass? type) =>
            type?.Name is null || type.Fields.IsDefault || type.Fields.Any(f => f?.Name is null);

        private static bool HasMissingParts(MirMethod? method) =>
            method?.Name is null
            || (!method.Locals.IsDefault && method.Locals.Any(l => l is null))
            || (!method.Blocks.IsDefault && method.Blocks.Any(b => b is null));

        private void VerifyClasses()
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < program.Classes.Length; i++)
            {
                var type = program.Classes[i];
                if (type.Id.Index != i)
                {
                    Errors.Add($"{type.Name}: class id {type.Id.Index} does not match its position {i}");
                }

                if (type.Name.Length == 0 || !names.Add(type.Name))
                {
                    Errors.Add($"{type.Name}: empty or duplicate class name");
                }

                foreach (var field in type.Fields.Where(f => !IsScalar(f.Type)))
                {
                    Errors.Add($"{type.Name}: field {field.Name} has invalid type {field.Type}");
                }
            }
        }

        private bool IsClass(ClassId id) => id.Index >= 0 && id.Index < program.Classes.Length;

        // Whole types are compared, so that a type with a part that does not belong to its kind is never valid.
        private static bool IsScalar(MirType type) => type == MirType.Int32 || type == MirType.Bool;

        private bool IsValue(MirType type) =>
            IsScalar(type) || type == MirType.Int32Array || (type == MirType.Owner(type.Class) && IsClass(type.Class));

        private bool IsVariable(MirType type) =>
            IsValue(type)
            || (type.IsReference
                && type.Referent.IsScalar
                && type == MirType.Reference(type.Referent, type.Kind == MirTypeKind.ExclusiveReference));

        private bool IsMethod(MethodId id) => id.Index >= 0 && id.Index < program.Methods.Length;

        private void VerifySignature(MirMethod method)
        {
            if (method.Locals.IsDefaultOrEmpty || method.ParameterCount < 0 || method.ParameterCount >= method.Locals.Length)
            {
                Errors.Add($"{method.Name}: locals must contain the return slot and every parameter");
                return;
            }

            for (int i = 0; i < method.Locals.Length; i++)
            {
                var local = method.Locals[i];
                if (local.Id.Index != i)
                {
                    Errors.Add($"{method.Name}: local {local.Id} does not match its position {i}");
                }

                bool kindMatches = i == 0
                    ? local.Kind == MirLocalKind.Return
                    : i <= method.ParameterCount
                        ? local.Kind == MirLocalKind.Parameter
                        : local.Kind is MirLocalKind.User or MirLocalKind.Temporary;
                if (!kindMatches)
                {
                    Errors.Add($"{method.Name}: local {local.Id} has unexpected kind {local.Kind}");
                }

                if (i == 0 ? local.Type != method.ReturnType : !IsVariable(local.Type))
                {
                    Errors.Add($"{method.Name}: local {local.Id} has invalid type {local.Type}");
                }
            }

            if (method.ReturnType != MirType.Void && !IsValue(method.ReturnType))
            {
                Errors.Add($"{method.Name}: invalid return type {method.ReturnType}");
            }
        }

        private void VerifyBody(MirMethod method)
        {
            if (method.Blocks.IsDefaultOrEmpty)
            {
                Errors.Add($"{method.Name}: method has no blocks");
                return;
            }

            // The caller binds the parameters.
            var bound = Enumerable.Range(1, method.ParameterCount).Select(i => new LocalId(i)).ToHashSet();
            for (int i = 0; i < method.Blocks.Length; i++)
            {
                string where = $"{method.Name} {new BlockId(i)}";
                var block = method.Blocks[i];
                if (block.Statements.IsDefault)
                {
                    Errors.Add($"{where}: missing statement list");
                    continue;
                }

                foreach (var statement in block.Statements)
                {
                    switch (statement)
                    {
                        case MirStatement.Assign assign:
                            Expect(where, "assignment", TypeOfTarget(method, where, assign.Destination), TypeOf(method, where, assign.Value));
                            if (assign.Value is MirRvalue.Borrow && !bound.Add(assign.Destination.Root))
                            {
                                Errors.Add($"{where}: {assign.Destination} is bound by more than one statement");
                            }

                            break;
                        case MirStatement.Drop drop when isElaborated:
                            Require(method, where, drop.Owner, t => t.IsOwner, "an owner");
                            break;
                        case MirStatement.StorageDead dead when isElaborated:
                            Require(method, where, dead.Local, t => t.IsReference, "a reference");
                            break;
                        case MirStatement.StorageDead dead:
                            Require(method, where, dead.Local, t => t.IsOwner || t.IsReference, "an owner or a reference");
                            break;
                        default:
                            Errors.Add($"{where}: unknown statement, or not valid in this phase");
                            break;
                    }
                }

                VerifyTerminator(method, where, block.Terminator);
            }
        }

        private void VerifyTerminator(MirMethod method, string where, MirTerminator? terminator)
        {
            switch (terminator)
            {
                case MirTerminator.Goto or MirTerminator.Return:
                    break;
                case MirTerminator.CondBranch branch:
                    Expect(where, "branch condition", MirType.Bool, TypeOf(method, where, branch.Condition));
                    break;
                case MirTerminator.Call call:
                    VerifyCall(method, where, call);
                    break;
                default:
                    Errors.Add($"{where}: missing or unknown terminator");
                    return;
            }

            foreach (var target in terminator.Successors)
            {
                if (target.Index < 0 || target.Index >= method.Blocks.Length)
                {
                    Errors.Add($"{where}: invalid branch target {target}");
                }
            }
        }

        private void VerifyCall(MirMethod method, string where, MirTerminator.Call call)
        {
            if (!IsMethod(call.Callee))
            {
                Errors.Add($"{where}: call to unknown method {call.Callee.Index}");
                return;
            }

            var callee = program.Methods[call.Callee.Index];
            if (call.Arguments.IsDefault || call.Arguments.Length != callee.ParameterCount)
            {
                Errors.Add($"{where}: wrong argument count in call to {callee.Name}");
                return;
            }

            for (int i = 0; i < call.Arguments.Length; i++)
            {
                Expect(where, $"argument {i}", callee.Locals[i + 1].Type, TypeOf(method, where, call.Arguments[i], isArgument: true));
            }

            if (call.Destination is { } destination)
            {
                if (callee.ReturnType == MirType.Void)
                {
                    Errors.Add($"{where}: void call to {callee.Name} has a destination");
                }
                else
                {
                    Expect(where, "call result", TypeOfTarget(method, where, destination), callee.ReturnType);
                }
            }
            else if (callee.ReturnType != MirType.Void)
            {
                Errors.Add($"{where}: call to {callee.Name} drops its result implicitly");
            }
        }

        private void Expect(string where, string what, MirType? expected, MirType? actual)
        {
            // A null type was already reported at its origin.
            if (expected is { } e && actual is { } a && (e != a || e == MirType.Void))
            {
                Errors.Add($"{where}: {what} expected {e} but found {a}");
            }
        }

        private void Require(MirMethod method, string where, LocalId local, Func<MirType, bool> isValid, string expected)
        {
            if (TypeOf(method, where, new Place(local)) is { } type && !isValid(type))
            {
                Errors.Add($"{where}: {local} is not {expected}");
            }
        }

        /// <summary>The type of a place that is written.</summary>
        private MirType? TypeOfTarget(MirMethod method, string where, Place place)
        {
            var type = TypeOf(method, where, place);
            if (type is not null && place.IsReferent && method.Locals[place.Root.Index].Type.Kind != MirTypeKind.ExclusiveReference)
            {
                Errors.Add($"{where}: writes through shared reference {place.Root}");
            }

            return type;
        }

        private MirType? TypeOf(MirMethod method, string where, Place place)
        {
            if (place.Root.Index < 0 || place.Root.Index >= method.Locals.Length)
            {
                Errors.Add($"{where}: unknown local {place.Root}");
                return null;
            }

            var type = method.Locals[place.Root.Index].Type;
            if (place.IsReferent)
            {
                if (type.IsReference && !place.IsOwned)
                {
                    return type.Referent;
                }

                Errors.Add($"{where}: {place} is not the referent of a reference");
                return null;
            }

            if (place.Index is { } index)
            {
                Expect(where, $"index of {place}", MirType.Int32, TypeOf(method, where, new Place(index)));
                if (type.Kind == MirTypeKind.Array && place.Field is null)
                {
                    return MirType.Int32;
                }

                Errors.Add($"{where}: {place} is not an array element");
                return null;
            }

            if (place.Field is not { } field)
            {
                return type;
            }

            if (type.Kind == MirTypeKind.Owner && field.Index >= 0 && field.Index < program.Classes[type.Class.Index].Fields.Length)
            {
                return program.Classes[type.Class.Index].Fields[field.Index].Type;
            }

            Errors.Add($"{where}: {place} is not a field");
            return null;
        }

        private MirType? TypeOf(MirMethod method, string where, MirOperand? operand, bool isArgument = false)
        {
            switch (operand)
            {
                case MirOperand.Copy copy:
                    var copied = TypeOf(method, where, copy.Place);
                    if (copied is { IsScalar: false })
                    {
                        Errors.Add($"{where}: copies {copy.Place}, which is not a scalar");
                    }

                    return copied;
                case MirOperand.Move move:
                    Require(
                        method,
                        where,
                        move.Source,
                        t => t.IsOwner || (isArgument && t.IsReference),
                        isArgument ? "an owner or a reference" : "an owner");
                    return TypeOf(method, where, new Place(move.Source));
                case MirOperand.ConstInt32:
                    return MirType.Int32;
                case MirOperand.ConstBool:
                    return MirType.Bool;
                default:
                    Errors.Add($"{where}: unknown operand");
                    return null;
            }
        }

        private MirType? TypeOf(MirMethod method, string where, MirRvalue? value)
        {
            switch (value)
            {
                case MirRvalue.Use use:
                    return TypeOf(method, where, use.Operand);

                case MirRvalue.Allocate allocate:
                    if (IsClass(allocate.Class))
                    {
                        return MirType.Owner(allocate.Class);
                    }

                    Errors.Add($"{where}: allocation of unknown class {allocate.Class.Index}");
                    return null;

                case MirRvalue.AllocateArray allocate:
                    Expect(where, "array length", MirType.Int32, TypeOf(method, where, allocate.Length));
                    return MirType.Int32Array;

                case MirRvalue.ArrayLength length:
                    Require(method, where, length.Array, t => t.Kind == MirTypeKind.Array, "an array");
                    return MirType.Int32;

                case MirRvalue.Borrow borrow:
                    if (TypeOf(method, where, borrow.Place) is not { } referent)
                    {
                        return null;
                    }

                    // Every other local has no name, so no diagnostic could explain a conflicting access to it.
                    bool isVariable = method.Locals[borrow.Place.Root.Index].Kind is MirLocalKind.Parameter or MirLocalKind.User;
                    if (borrow.Place.IsReferent || !referent.IsScalar || !isVariable)
                    {
                        Errors.Add($"{where}: {borrow.Place} cannot be borrowed");
                        return null;
                    }

                    return MirType.Reference(referent, borrow.IsExclusive);

                case MirRvalue.Unary unary:
                    MirType? operandType = unary.Operator switch
                    {
                        MirUnaryOperator.Negate => MirType.Int32,
                        MirUnaryOperator.Not => MirType.Bool,
                        _ => null,
                    };
                    if (operandType is null)
                    {
                        Errors.Add($"{where}: unknown unary operator");
                    }

                    Expect(where, $"{unary.Operator} operand", operandType, TypeOf(method, where, unary.Operand));
                    return operandType;

                case MirRvalue.Binary binary:
                    var left = TypeOf(method, where, binary.Left);
                    var right = TypeOf(method, where, binary.Right);
                    switch (binary.Operator)
                    {
                        case MirBinaryOperator.Add or MirBinaryOperator.Subtract or MirBinaryOperator.Multiply:
                            Expect(where, $"{binary.Operator} left operand", MirType.Int32, left);
                            Expect(where, $"{binary.Operator} right operand", MirType.Int32, right);
                            return MirType.Int32;
                        case MirBinaryOperator.Equal or MirBinaryOperator.NotEqual:
                            Expect(where, $"{binary.Operator} operands", left, right);
                            if (left is { IsOwner: true })
                            {
                                Errors.Add($"{where}: {binary.Operator} compares owners");
                            }

                            return MirType.Bool;
                        case MirBinaryOperator.LessThan or MirBinaryOperator.LessThanOrEqual
                            or MirBinaryOperator.GreaterThan or MirBinaryOperator.GreaterThanOrEqual:
                            Expect(where, $"{binary.Operator} left operand", MirType.Int32, left);
                            Expect(where, $"{binary.Operator} right operand", MirType.Int32, right);
                            return MirType.Bool;
                        default:
                            Errors.Add($"{where}: unknown binary operator");
                            return null;
                    }

                default:
                    Errors.Add($"{where}: unknown rvalue");
                    return null;
            }
        }

        /// <summary>
        /// Forward must-analysis of scalar locals: each is readable only if it is initialized on every path from entry.
        /// Owners and references have their own, stricter check. State is kept only for locals that some block reads before writing.
        /// Every other read follows a write in its own block, and tracking those temporaries would need memory
        /// proportional to blocks times locals.
        /// </summary>
        private void VerifyReachabilityAndInitialization(MirMethod method)
        {
            var slots = FindLocalsReadBeforeWrittenInSomeBlock(method);
            var atEntry = new bool[]?[method.Blocks.Length];
            var initial = new bool[slots.Count];
            foreach (var (local, slot) in slots)
            {
                initial[slot] = local.Index >= 1 && local.Index <= method.ParameterCount;
            }

            atEntry[0] = initial;
            var worklist = new Queue<int>([0]);
            while (worklist.TryDequeue(out int index))
            {
                var state = Transfer(method, index, atEntry[index]!, slots, report: false);
                foreach (var successor in method.Blocks[index].Terminator.Successors)
                {
                    if (Join(ref atEntry[successor.Index], state))
                    {
                        worklist.Enqueue(successor.Index);
                    }
                }
            }

            for (int i = 0; i < method.Blocks.Length; i++)
            {
                if (atEntry[i] is { } state)
                {
                    Transfer(method, i, state, slots, report: true);
                }
                else
                {
                    Errors.Add($"{method.Name} {new BlockId(i)}: unreachable block");
                }
            }
        }

        private static Dictionary<LocalId, int> FindLocalsReadBeforeWrittenInSomeBlock(MirMethod method)
        {
            var slots = new Dictionary<LocalId, int>();
            var lastWrittenIn = new int[method.Locals.Length];
            Array.Fill(lastWrittenIn, -1);
            for (int i = 0; i < method.Blocks.Length; i++)
            {
                foreach (var (local, isWrite) in Accesses(method, method.Blocks[i]))
                {
                    if (isWrite)
                    {
                        lastWrittenIn[local.Index] = i;
                    }
                    else if (lastWrittenIn[local.Index] != i)
                    {
                        slots.TryAdd(local, slots.Count);
                    }
                }
            }

            return slots;
        }

        private static bool Join(ref bool[]? target, bool[] incoming)
        {
            if (target is null)
            {
                target = (bool[])incoming.Clone();
                return true;
            }

            bool changed = false;
            for (int i = 0; i < target.Length; i++)
            {
                if (target[i] && !incoming[i])
                {
                    target[i] = false;
                    changed = true;
                }
            }

            return changed;
        }

        private bool[] Transfer(MirMethod method, int blockIndex, bool[] atEntry, Dictionary<LocalId, int> slots, bool report)
        {
            var initialized = (bool[])atEntry.Clone();
            foreach (var (local, isWrite) in Accesses(method, method.Blocks[blockIndex]))
            {
                if (!slots.TryGetValue(local, out int slot))
                {
                    continue;
                }

                if (isWrite)
                {
                    initialized[slot] = true;
                }
                else if (report && !initialized[slot])
                {
                    Errors.Add($"{method.Name} {new BlockId(blockIndex)}: {local} may be read before initialization");
                }
            }

            return initialized;
        }

        /// <summary>Every read and write of a scalar local in execution order.</summary>
        private static IEnumerable<(LocalId Local, bool IsWrite)> Accesses(MirMethod method, MirBlock block)
        {
            // An element is in an array, which is not a scalar, so a place has at most one scalar local.
            LocalId? ScalarOf(Place place) =>
                place.Index ?? (method.Locals[place.Root.Index].Type.IsScalar ? place.Root : null);

            IEnumerable<(LocalId, bool)> Reads(IEnumerable<MirOperand> operands) =>
                operands.OfType<MirOperand.Copy>().Select(c => ScalarOf(c.Place)).OfType<LocalId>().Select(l => (l, false));

            foreach (var assign in block.Statements.OfType<MirStatement.Assign>())
            {
                MirOperand[] operands = assign.Value switch
                {
                    MirRvalue.Borrow borrow => [new MirOperand.Copy(borrow.Place)],
                    MirRvalue.Use use => [use.Operand],
                    MirRvalue.Unary unary => [unary.Operand],
                    MirRvalue.Binary binary => [binary.Left, binary.Right],
                    MirRvalue.AllocateArray allocate => [allocate.Length],
                    MirRvalue.Allocate or MirRvalue.ArrayLength => [],
                    _ => throw new InvalidOperationException($"Unknown rvalue {assign.Value.GetType().Name}."),
                };
                foreach (var read in Reads(operands))
                {
                    yield return read;
                }

                if (ScalarOf(assign.Destination) is { } written)
                {
                    yield return (written, assign.Destination.Index is null);
                }
            }

            switch (block.Terminator)
            {
                case MirTerminator.CondBranch { Condition: MirOperand.Copy condition } when ScalarOf(condition.Place) is { } tested:
                    yield return (tested, false);
                    break;

                case MirTerminator.Call call:
                    foreach (var read in Reads(call.Arguments))
                    {
                        yield return read;
                    }

                    if (call.Destination is { } destination && ScalarOf(destination) is { } result)
                    {
                        yield return (result, destination.Index is null);
                    }

                    break;

                case MirTerminator.Return when method.ReturnType.IsScalar:
                    yield return (LocalId.Return, false);
                    break;
            }
        }
    }
}
