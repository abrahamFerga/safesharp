using System.Collections.Immutable;
using System.Text;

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
/// Independent consistency check of MIR: identifiers, types, control flow, definite initialization of every read, and
/// exact ownership and loans. A failure is a compiler bug, never a user error.
/// </summary>
public static class MirVerifier
{
    /// <summary>
    /// Checks MIR as produced by lowering, before ownership analysis: everything except ownership, which includes strings
    /// without a value, and loans. These can still be errors in the source program. Returns the problems found.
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

        /// <summary>Set as soon as the classes are complete enough.</summary>
        private SharedValues _shares = new([]);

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

            _shares = new SharedValues(program.Classes);
            VerifyClasses();
            if (Errors.Count > 0)
            {
                return;
            }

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

                if (!IsName(method.Name))
                {
                    Errors.Add($"{method.Name}: method name with a zero or half a character");
                }

                if (!names.Add(method.Name))
                {
                    Errors.Add($"{method.Name}: duplicate method name");
                }

                VerifySignature(method);
            }

            foreach (var file in program.Files)
            {
                if (Encoding.UTF8.GetByteCount(file.Name) > MirSourceFile.MaxNameLength)
                {
                    Errors.Add($"file {file.Name}: its name has more than {MirSourceFile.MaxNameLength} bytes");
                }
            }

            if (!IsMethod(program.EntryPoint))
            {
                Errors.Add($"entry point {program.EntryPoint.Index} does not exist");
            }
            else if (program.Methods[program.EntryPoint.Index] is not { ReturnType.Kind: MirTypeKind.Int32 or MirTypeKind.Void, ParameterCount: 0 })
            {
                Errors.Add($"{program.Methods[program.EntryPoint.Index].Name}: entry point must return i32 or void and take no parameters");
            }
            else if (program.Methods[program.EntryPoint.Index].IsOfLibrary)
            {
                // The system starts it, and gives it no place.
                Errors.Add($"{program.Methods[program.EntryPoint.Index].Name}: entry point must not be a method of the library");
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
                    MirOwnershipVerifier.Verify(program, _shares, method, Errors);
                }
            }

        }

        private static bool HasMissingParts(MirClass? type) =>
            type?.Name is null || type.Fields.IsDefault || type.Fields.Any(f => f?.Name is null || f.Type is null);

        private static bool HasMissingParts(MirMethod? method) =>
            method?.Name is null
            || method.ReturnType is null
            || (!method.Locals.IsDefault && method.Locals.Any(l => l?.Type is null))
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

                if (!IsName(type.Name))
                {
                    Errors.Add($"{type.Name}: class name with a zero or half a character");
                }

                if (isElaborated && type.TypeParameter is not null)
                {
                    Errors.Add($"{type.Name}: type parameter in a program that is not generic");
                }

                if (type.IsDisposable && (type.IsStruct || !type.IsResource || type.CanBeShared || type.IsThread))
                {
                    Errors.Add($"{type.Name}: disposable without being an ordinary resource");
                }
                else if (type.IsResource && !type.IsDisposable && (type.IsStruct || type.Fields is not [{ Type.Kind: MirTypeKind.Int64 }, ..]))
                {
                    Errors.Add($"{type.Name}: a resource without a handle as its first field");
                }

                if (type.IsLock && (type.IsStruct || type.IsResource || type.Fields.Length != 1))
                {
                    Errors.Add($"{type.Name}: a lock without exactly one field, its content");
                }
                else if (type.IsLock && _shares.IsMovedStruct(type.Fields[0].Type))
                {
                    Errors.Add($"{type.Name}: a lock with a struct that moves");
                }

                if (type.IsShared && (type.IsStruct || type.IsResource || type.IsLock || type.Fields.Length != 1))
                {
                    Errors.Add($"{type.Name}: a shared class without exactly one field, its content");
                }

                if (type.IsThread && (!type.IsResource || type.Fields.Length != 1))
                {
                    Errors.Add($"{type.Name}: a thread that is not a resource with only a handle");
                }

                if (type.Implementers is { } implementers
                    && (!type.Fields.IsEmpty || type is not { IsStruct: false, IsResource: false, IsLock: false, IsShared: false, TypeParameter: null }
                        || implementers.IsDefault || implementers.Distinct().Count() != implementers.Length || !implementers.All(CanImplement)))
                {
                    Errors.Add($"{type.Name}: an interface that has fields, or something other than classes behind it");
                }

                foreach (var field in type.Fields)
                {
                    if (type.IsStruct ? !IsField(field.Type) : !IsValue(field.Type))
                    {
                        Errors.Add($"{type.Name}: field {field.Name} has invalid type {field.Type}");
                    }
                    else if (_shares.IsResource(field.Type))
                    {
                        Errors.Add($"{type.Name}: field {field.Name} is a resource");
                    }
                    else if (type.IsResource && !type.IsDisposable && _shares.IsMovedStruct(field.Type))
                    {
                        Errors.Add($"{type.Name}: field {field.Name} is a struct that moves");
                    }
                }
            }

            if (Errors.Count == 0)
            {
                VerifyStructsAreFinite();
            }
        }

        /// <summary>Removes structs that contain only finished ones until none is left. An owner that can be null ends the way.</summary>
        private void VerifyStructsAreFinite()
        {
            var structs = program.Classes.Where(c => c.IsStruct).ToList();
            var finished = new HashSet<ClassId>();
            while (structs.RemoveAll(s => s.Fields.All(f => f.Type.Kind != MirTypeKind.Struct || finished.Contains(f.Type.Class)) && finished.Add(s.Id)) > 0)
            {
            }

            foreach (var type in structs)
            {
                Errors.Add($"{type.Name}: struct contains itself");
            }
        }

        private bool IsClass(ClassId id, bool isStruct) =>
            id.Index >= 0 && id.Index < program.Classes.Length && program.Classes[id.Index].IsStruct == isStruct;

        private bool CanImplement(ClassId id) => IsClass(id, isStruct: false)
            && program.Classes[id.Index] is { IsInterface: false, IsResource: false, IsLock: false, IsShared: false, TypeParameter: null };

        /// <summary>Whether an object behind an owner of this type, which is an interface, can be one of a class.</summary>
        private bool CanBe(MirType? type, ClassId id) =>
            type is { Kind: MirTypeKind.Owner, Class: var known } && program.Classes[known.Index].Implementers is { } implementers && implementers.Contains(id);

        /// <summary>The type of an owner of a class as one of an interface, or null if the class cannot be behind it. Keeps whether it can be null.</summary>
        private MirType? AsInterface(MirType type, ClassId id) => type switch
        {
            { IsNullable: true, Element: { } element } => AsInterface(element, id) is { } seen ? MirType.Nullable(seen) : null,
            { Kind: MirTypeKind.Owner } when IsClass(id, isStruct: false) && CanBe(MirType.Owner(id), type.Class) => MirType.Owner(id),
            _ => null,
        };

        /// <summary>A type of fields, elements, return values and by-value variables.</summary>
        private bool IsValue(MirType? type) => type switch
        {
            null or { IsLent: true } => false,

            // The backend compares whole types, so a part that does not belong to the kind is never valid.
            { Class.Index: not 0 } when type.Kind is not (MirTypeKind.Struct or MirTypeKind.Owner or MirTypeKind.Shared) => false,
            { Element: not null } when type.Kind is not (MirTypeKind.Array or MirTypeKind.Nullable) => false,
            { IsScalar: true } or { Kind: MirTypeKind.String } => true,
            { Kind: MirTypeKind.Struct } => IsClass(type.Class, isStruct: true),
            { Kind: MirTypeKind.Owner or MirTypeKind.Shared } =>
                IsClass(type.Class, isStruct: false) && program.Classes[type.Class.Index].IsShared == (type.Kind == MirTypeKind.Shared),
            { Kind: MirTypeKind.Array } => IsElement(type.Element),
            { Kind: MirTypeKind.Nullable } => CanGetNull(type.Element) && IsValue(type.Element),
            _ => false,
        };

        /// <summary>
        /// A type of array elements. Only strings have none that is zero. A resource is not a part of anything, see ADR-0036.
        /// </summary>
        private bool IsElement(MirType? type) => (StartsAsZero(type) && !_shares.IsResource(type!)) || type == MirType.String;

        /// <summary>
        /// A type of the elements of an array that is created without values. They start as zero, so they are values that can be
        /// copied and have such a value, or objects, arrays or strings that can be null, see ADR-0026 and ADR-0027. A struct that
        /// moves is not one of them, see ADR-0030.
        /// </summary>
        private bool StartsAsZero(MirType? type) => type is { HasDefault: true } && IsValue(type) && !_shares.IsMovedStruct(type);

        /// <summary>
        /// A type of struct fields. They start as zero, so an owner in them can be null, see ADR-0030. The object is never one of an
        /// unknown class.
        /// </summary>
        private bool IsField(MirType? type) => type is { HasDefault: true } && IsValue(type)
            && !(type is { Element: { Kind: MirTypeKind.Owner, Class: var id } } && program.Classes[id.Index].TypeParameter is not null);

        /// <summary>An owner that always has an object or array.</summary>
        private static bool IsObject(MirType? type) => type is { IsOwner: true, IsNullable: false };

        /// <summary>A type without null, for which there is one with null.</summary>
        private static bool CanGetNull(MirType? type) => IsObject(type) || type is { IsCounted: true, IsNullable: false };

        private bool IsVariable(MirType type) => IsValue(type) || type == MirType.Hold || IsReturnedReference(type);

        /// <summary>A lent reference stands for an object, so it refers to an owner, see ADR-0025.</summary>
        private bool IsReturnedReference(MirType type) =>
            type.IsReference && type.Class == default && (IsSpan(type) || (IsValue(type.Element) && (!type.IsLent || type.Element!.IsOwner)));

        private bool IsSpan(MirType type) => type is { IsSpan: true, IsLent: false, Element: { IsLent: false } slice } && slice.Class == default && IsElement(slice.Element);

        /// <summary>
        /// Whether any number of statements can bind a local, as those that hold a span: each has to find it ended, see ADR-0050.
        /// Only the caller binds a parameter.
        /// </summary>
        private static bool CanBeBoundAgain(MirMethod method, LocalId local) =>
            IsLocal(method, local) && method.Locals[local.Index] is { Type.IsSpan: true, Kind: MirLocalKind.User or MirLocalKind.Temporary };

        /// <summary>
        /// The object of a lent reference, which nothing can replace, move or take. Its parts are ordinary places. The same is true of an
        /// object of a known class behind an interface: only the owner of the interface type is replaced, as a whole.
        /// </summary>
        private static bool IsLentObject(MirMethod method, Place place) =>
            place.Path is [.., MirProjection.As]
            || (place.WithoutNonNull().Path is [MirProjection.Referent]
                && place.Root.Index >= 0 && place.Root.Index < method.Locals.Length
                && method.Locals[place.Root.Index].Type.IsLent);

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

                if (local.Kind == MirLocalKind.Parameter && _shares.IsResource(local.Type))
                {
                    Errors.Add($"{method.Name}: parameter {local.Id} is a resource, which the method could only return");
                }

                if (local.IsScoped && !(local.Kind == MirLocalKind.Parameter && local.Type.IsReference))
                {
                    Errors.Add($"{method.Name}: local {local.Id} is scoped, but not a reference parameter");
                }
            }

            if (method.ReturnType != MirType.Void && !IsValue(method.ReturnType) && !IsReturnedReference(method.ReturnType))
            {
                Errors.Add($"{method.Name}: invalid return type {method.ReturnType}");
            }
        }

        /// <summary>
        /// The backend relies on the signatures of the method and its target. They are all that the callers see, so they must say
        /// what happens: only what is behind an exclusive reference changes, or what is behind a lock.
        /// </summary>
        private void VerifyTrusted(MirMethod method)
        {
            if (method.Trusted is not { } trusted)
            {
                return;
            }

            if (!method.IsOfLibrary)
            {
                Errors.Add($"{method.Name}: only a method of the library can have no code");
                return;
            }

            var test = (trusted as MirLockedCall)?.Test;
            if (new[] { trusted.Target, test ?? trusted.Target }.Any(t => !IsMethod(t) || program.Methods[t.Index].Trusted is not null))
            {
                Errors.Add($"{method.Name}: its target is not a method with code");
                return;
            }

            var target = program.Methods[trusted.Target.Index];
            MirType[] own = Parameters(method);
            MirType[] called = Parameters(target);
            bool isValid = method.Blocks is [{ Statements.IsEmpty: true, Terminator: MirTerminator.Fail }]
                && (trusted is MirStartedCall ? IsThread(method.ReturnType) : method.ReturnType == MirType.Void)
                && !own.Any(t => t.IsReference && _shares.IsMovedStruct(t.Element!))
                && trusted switch
                {
                    MirParallelCall => own is [{ Kind: MirTypeKind.Int32 }, { Kind: MirTypeKind.SharedReference } work, { Kind: MirTypeKind.SharedReference } shared]
                        && called is [{ Kind: MirTypeKind.SharedReference } receiver, { Kind: MirTypeKind.Int32 }, { Kind: MirTypeKind.SharedReference } given]
                        && target.ReturnType == MirType.Void
                        && receiver.Element == work.Element
                        && given.Element == shared.Element
                        && !_shares.IsResource(work.Element!)
                        && (!_shares.IsResource(shared.Element!) || (shared.Element is { Kind: MirTypeKind.Owner, Class: var used } && program.Classes[used.Index].CanBeShared)),
                    // The object moves to the thread. A resource would be closed by nobody.
                    MirStartedCall => own is [{ Kind: MirTypeKind.Owner } given]
                        && called is [var taken]
                        && target.ReturnType == MirType.Void
                        && taken == given
                        && !_shares.IsResource(given),
                    MirLockedCall locked => own is [{ Kind: MirTypeKind.SharedReference } @lock, { Kind: MirTypeKind.ExclusiveReference } change]
                        && called is [{ IsReference: true } receiver, { Kind: MirTypeKind.ExclusiveReference } content]
                        && target.ReturnType == MirType.Void
                        && @lock.Element is { Kind: MirTypeKind.Owner, Class: var type }
                        && program.Classes[type.Index] is { IsLock: true, Fields: [{ Type: var stored }] }
                        && content.Element == stored
                        && receiver.Element == change.Element
                        && (receiver.IsLent || !change.IsLent || receiver.Kind == MirTypeKind.SharedReference) // Who gets a lent object may not put another one in its place.
                        && (test is not { } id || (program.Methods[id.Index].ReturnType == MirType.Bool
                            && Parameters(program.Methods[id.Index]) is [{ Kind: MirTypeKind.SharedReference } asked, { Kind: MirTypeKind.SharedReference } seen]
                            && asked.Element == change.Element
                            && seen.Element == stored)),
                    _ => false,
                };
            if (!isValid)
            {
                Errors.Add($"{method.Name}: its signature does not fit what it does with {target.Name}");
            }

            static MirType[] Parameters(MirMethod method) => [.. method.Locals.Skip(1).Take(method.ParameterCount).Select(l => l.Type)];
        }

        private void VerifyBody(MirMethod method)
        {
            if (method.Blocks.IsDefaultOrEmpty)
            {
                Errors.Add($"{method.Name}: method has no blocks");
                return;
            }

            VerifyTrusted(method);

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
                            if (assign.Value is MirRvalue.Borrow or MirRvalue.Hold or MirRvalue.LendNull or MirRvalue.BorrowRange or MirRvalue.ConstSlice)
                            {
                                // Each return statement binds the returned reference.
                                if (assign.Destination.Root != LocalId.Return && !bound.Add(assign.Destination.Root) && !CanBeBoundAgain(method, assign.Destination.Root))
                                {
                                    Errors.Add($"{where}: {assign.Destination} is bound by more than one statement");
                                }
                            }
                            else if (assign.Destination.IsLocal && IsLocal(method, assign.Destination.Root) && method.Locals[assign.Destination.Root.Index].Type.IsLoan)
                            {
                                Errors.Add($"{where}: {assign.Destination} can only be bound by a borrow");
                            }

                            break;
                        case MirStatement.Replace replace:
                            var replaced = TypeOfTarget(method, where, replace.Destination, isReplaced: true);
                            Expect(where, "replacement", replaced, TypeOf(method, where, replace.Value));
                            if (isElaborated && replaced is not null && _shares.IsResource(replaced))
                            {
                                Errors.Add($"{where}: replaces a resource in {replace.Destination} without closing it");
                            }

                            break;
                        case MirStatement.Check check:
                            TypeOf(method, where, check.Place);
                            break;
                        case MirStatement.Rebind rebind:
                            if (TypeOf(method, where, rebind.Place) is { } part
                                && (rebind.Place.Root != rebind.Reference || !rebind.Place.IsReferent || part.Kind == MirTypeKind.Slice || method.Locals[rebind.Reference.Index].Type.Element != part))
                            {
                                Errors.Add($"{where}: {rebind.Reference} cannot refer to {rebind.Place}");
                            }

                            break;
                        case MirStatement.Write write:
                            if (write.Values.IsDefaultOrEmpty)
                            {
                                Errors.Add($"{where}: writes nothing");
                                break;
                            }

                            foreach (var value in write.Values)
                            {
                                if (TypeOf(method, where, value, Use.Read) is { } written && !IsWritable(written))
                                {
                                    Errors.Add($"{where}: writes a value of type {written}");
                                }
                            }

                            break;
                        case MirStatement.WriteLineEnd:
                            break;
                        case MirStatement.Split split:
                            VerifySplit(method, where, split);
                            break;
                        case MirStatement.Drop drop when isElaborated:
                            Require(method, where, drop.Owner, t => _shares.IsReleased(t) && !_shares.IsResource(t), "an owner that is not a resource, or a string");
                            break;
                        case MirStatement.Close close:
                            Require(method, where, close.Owner, _shares.IsResource, "a resource");
                            break;
                        case MirStatement.StorageDead dead when isElaborated:
                            Require(method, where, dead.Local, t => t.IsLoan, "a reference");
                            break;
                        case MirStatement.StorageDead dead:
                            Require(method, where, dead.Local, t => _shares.IsReleased(t) || t.IsLoan, "an owner, a string or a reference");
                            break;
                        default:
                            Errors.Add($"{where}: unknown statement, or not valid in this phase");
                            break;
                    }
                }

                VerifyTerminator(method, where, block.Terminator, bound);
            }
        }

        private void VerifySplit(MirMethod method, string where, MirStatement.Split split)
        {
            Expect(where, "position of a split", MirType.Int32, TypeOf(method, where, split.Position, Use.Read));
            var span = TypeOf(method, where, new MirRvalue.BorrowRange(split.Source, null, null, IsExclusive: true));
            foreach (var half in new[] { split.First, split.Second })
            {
                Expect(where, "half", TypeOf(method, where, new Place(half)), span);
                if (!CanBeBoundAgain(method, half))
                {
                    Errors.Add($"{where}: a split binds {half}");
                }
            }

            if (split.First == split.Second)
            {
                Errors.Add($"{where}: both halves are {split.First}");
            }
        }

        private static bool IsWritable(MirType type) =>
            type.IsText || type.Kind is MirTypeKind.Bool or MirTypeKind.Char or MirTypeKind.Int32 or MirTypeKind.UInt32
                or MirTypeKind.Int64 or MirTypeKind.UInt64;

        private void VerifyTerminator(MirMethod method, string where, MirTerminator? terminator, HashSet<LocalId> bound)
        {
            switch (terminator)
            {
                case MirTerminator.Goto or MirTerminator.Return:
                    break;
                case MirTerminator.Fail fail:
                    if (!Enum.IsDefined(fail.Reason))
                    {
                        Errors.Add($"{where}: unknown failure {fail.Reason}");
                    }

                    break;
                case MirTerminator.CondBranch branch:
                    Expect(where, "branch condition", MirType.Bool, TypeOf(method, where, branch.Condition, Use.Read));
                    break;
                case MirTerminator.Call call:
                    VerifyCall(method, where, call, bound);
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

        /// <param name="bound">The locals that a statement or call binds, which each reference may only be once.</param>
        private void VerifyCall(MirMethod method, string where, MirTerminator.Call call, HashSet<LocalId> bound)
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
                Expect(where, $"argument {i}", callee.Locals[i + 1].Type, TypeOf(method, where, call.Arguments[i], Use.Argument));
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
                    if (callee.ReturnType.IsReference && (!destination.IsLocal || destination.Root == LocalId.Return || (!bound.Add(destination.Root) && !CanBeBoundAgain(method, destination.Root))))
                    {
                        Errors.Add($"{where}: the reference that {callee.Name} returns needs a local of its own");
                    }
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
        /// <param name="isReplaced">Whether the previous value is freed, which a part of a place needs exactly if it is an owner or a string.</param>
        private MirType? TypeOfTarget(MirMethod method, string where, Place place, bool isReplaced = false)
        {
            var type = TypeOf(method, where, place);
            if (type is not null && !IsMutable(method, place))
            {
                Errors.Add($"{where}: writes to {place}, which is read-only");
            }

            if (IsLentObject(method, place))
            {
                Errors.Add($"{where}: writes to {place}, which is a lent object");
            }

            if (type is not null && isReplaced != (_shares.IsReleased(type) && !place.IsLocal))
            {
                Errors.Add($"{where}: {(isReplaced ? "replaces" : "overwrites")} {place} of type {type}");
            }

            return type;
        }

        /// <summary>Requires a valid place.</summary>
        private bool IsMutable(MirMethod method, Place place) =>
            !(place.IsReferent && method.Locals[place.Root.Index].Type.Kind == MirTypeKind.SharedReference)
            && !IsCharacter(method, place)
            && !IsInSharedObject(method, place);

        /// <summary>Whether the place is behind a share. Other shares can lead to the same place, so nothing changes it, see ADR-0054.</summary>
        private bool IsInSharedObject(MirMethod method, Place place) =>
            Enumerable.Range(0, place.Path.Length).Any(i => place.Path[i] is MirProjection.Field && Project(method, place.Prefix(i)) is { Kind: MirTypeKind.Shared });

        private bool IsCharacter(MirMethod method, Place place) =>
            place.Path is [.. var container, MirProjection.Index] && Project(method, new Place(place.Root, [.. container]))?.Kind == MirTypeKind.String;

        private MirType? TypeOf(MirMethod method, string where, Place place)
        {
            if (!IsLocal(method, place.Root))
            {
                Errors.Add($"{where}: unknown local {place.Root}");
                return null;
            }

            foreach (var index in place.Indexes)
            {
                Expect(where, $"index of {place}", MirType.Int32, IsLocal(method, index) ? method.Locals[index.Index].Type : MirType.Void);
            }

            var type = Project(method, place);
            if (type is null)
            {
                Errors.Add($"{where}: {place} does not exist");
            }

            return type;
        }

        private static bool IsLocal(MirMethod method, LocalId local) => local.Index >= 0 && local.Index < method.Locals.Length;

        /// <summary>The type of a place with a valid root, or null if a projection does not fit the type before it.</summary>
        private MirType? Project(MirMethod method, Place place)
        {
            MirType? type = method.Locals[place.Root.Index].Type;
            foreach (var projection in place.Path)
            {
                // Only the runtime reaches the content of a lock. A loan of it would not stop a change through the lock. The same for the
                // handle of a thread, because the runtime trusts it.
                if (projection is MirProjection.Field && IsClass(type.Class, isStruct: false) && type.Kind == MirTypeKind.Owner && program.Classes[type.Class.Index] is { IsLock: true } or { IsThread: true })
                {
                    return null;
                }

                type = (projection, type.Kind) switch
                {
                    (MirProjection.Referent, MirTypeKind.SharedReference or MirTypeKind.ExclusiveReference) => type.Element,
                    (MirProjection.Field field, MirTypeKind.Owner or MirTypeKind.Struct or MirTypeKind.Shared) => FieldType(type.Class, field.Id),
                    (MirProjection.Index, MirTypeKind.Array or MirTypeKind.Slice) => type.Element,
                    (MirProjection.Index, MirTypeKind.String) => MirType.Char,
                    (MirProjection.NonNull, MirTypeKind.Nullable) => type.Element,
                    (MirProjection.As { Class: var known }, MirTypeKind.Owner) when CanBe(type, known) => MirType.Owner(known),
                    _ => null,
                };
                if (type is null)
                {
                    return null;
                }
            }

            return type;
        }

        private MirType? FieldType(ClassId type, FieldId field)
        {
            var fields = program.Classes[type.Index].Fields;
            return field.Index >= 0 && field.Index < fields.Length ? fields[field.Index].Type : null;
        }

        /// <summary>What happens to the value of an operand.</summary>
        private enum Use
        {
            /// <summary>An operation reads it and is then done.</summary>
            Read,

            /// <summary>Something has it from now on.</summary>
            Store,
            Argument,
        }

        private MirType? TypeOf(MirMethod method, string where, MirOperand? operand, Use use = Use.Store)
        {
            switch (operand)
            {
                case MirOperand.Copy copy:
                    var copied = TypeOf(method, where, copy.Place);
                    if (copied is not null && !_shares.IsCopied(copied) && !(use == Use.Read && copied.IsCounted))
                    {
                        Errors.Add($"{where}: copies {copy.Place} of type {copied}");
                    }

                    return copied;
                case MirOperand.Move { Source: var text } when use == Use.Read && IsLocal(method, text) && method.Locals[text.Index].Type.IsCounted:
                    Errors.Add($"{where}: moves the share {text} into an operation that only reads it, so nothing releases it");
                    return null;
                case MirOperand.Move move:
                    Require(
                        method,
                        where,
                        move.Source,
                        t => _shares.IsReleased(t) || (use == Use.Argument && t.IsReference),
                        use == Use.Argument ? "an owner, a string or a reference" : "an owner or a string");
                    return TypeOf(method, where, new Place(move.Source));
                case MirOperand.ConstInteger constant:
                    if (constant.Type is not { IsInteger: true } || !IsValue(constant.Type) || !IsInRange(constant))
                    {
                        Errors.Add($"{where}: {constant.Value} is not a value of type {constant.Type}");
                        return null;
                    }

                    return constant.Type;
                case MirOperand.ConstFloating { Type: { IsFloating: true } floating } constant
                    when IsValue(floating) && (floating != MirType.Single || IsSingle(constant.Value)):
                    return floating;
                case MirOperand.ConstBool:
                    return MirType.Bool;
                case MirOperand.ConstString { Value: not null } or MirOperand.LineEnd:
                    return MirType.String;
                case MirOperand.ConstZero { Type: { Kind: MirTypeKind.Struct } zero } when IsValue(zero):
                    return zero;
                case MirOperand.ConstNull { Type: { IsNullable: true } nullable } when IsValue(nullable):
                    return nullable;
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

                case MirRvalue.Share share:
                    var shared = TypeOf(method, where, share.Place);
                    if (shared is not null && !_shares.IsShared(shared))
                    {
                        Errors.Add($"{where}: shares {share.Place} of type {shared}");
                    }

                    return shared;

                case MirRvalue.Join join:
                    if (join.Pieces.IsDefaultOrEmpty)
                    {
                        Errors.Add($"{where}: joins nothing");
                        return MirType.String;
                    }

                    foreach (var piece in join.Pieces)
                    {
                        Verify(method, where, piece);
                    }

                    return MirType.String;

                case MirRvalue.Repeat repeat:
                    Expect(where, "repeated value", MirType.Char, TypeOf(method, where, repeat.Character, Use.Read));
                    Expect(where, "number of characters", MirType.Int32, TypeOf(method, where, repeat.Count, Use.Read));
                    return MirType.String;

                case MirRvalue.Construct construct:
                    return TypeOf(method, where, construct);

                case MirRvalue.AllocateArray allocate:
                    Expect(where, "array length", MirType.Int32, TypeOf(method, where, allocate.Length, Use.Read));
                    if (IsElement(allocate.Element))
                    {
                        return MirType.Array(allocate.Element);
                    }

                    Errors.Add($"{where}: allocates an array of {allocate.Element}");
                    return null;

                case MirRvalue.NewArray array:
                    if (array.Elements.IsDefault || !IsElement(array.Element))
                    {
                        Errors.Add($"{where}: creates an array of {array.Element}");
                        return null;
                    }

                    foreach (var element in array.Elements)
                    {
                        Expect(where, "element", array.Element, TypeOf(method, where, element));
                    }

                    return MirType.Array(array.Element);

                case MirRvalue.LengthOf length:
                    if (TypeOf(method, where, length.Place) is { Kind: not (MirTypeKind.Array or MirTypeKind.String or MirTypeKind.Slice) } measured)
                    {
                        Errors.Add($"{where}: length of {length.Place} of type {measured}");
                    }

                    return MirType.Int32;

                case MirRvalue.ReadInput:
                    return MirType.Int32;

                case MirRvalue.RandomSeed:
                    return MirType.UInt64;

                case MirRvalue.SystemCall call:
                    MirType[]? expected = call.Function switch
                    {
                        MirSystemFunction.Listen or MirSystemFunction.Connect => [MirType.Int32, MirType.Int32, MirType.Int32],
                        MirSystemFunction.LocalPort or MirSystemFunction.FinishWriting => [MirType.Int64],
                        MirSystemFunction.Accept => [MirType.Int64, MirType.Int32],
                        MirSystemFunction.LockInput or MirSystemFunction.UnlockInput => [],
                        MirSystemFunction.ArgumentUnit or MirSystemFunction.VariableUnit or MirSystemFunction.AreUnitsEqual => [MirType.Int32, MirType.Int32],
                        MirSystemFunction.Exit => [MirType.Int32],
                        MirSystemFunction.ArgumentCount or MirSystemFunction.TickCount or MirSystemFunction.Timestamp
                            or MirSystemFunction.TimestampFrequency or MirSystemFunction.ProcessorCount => [],
                        _ => null,
                    };
                    if (expected is null || call.Arguments.IsDefault || call.Arguments.Length != expected.Length)
                    {
                        Errors.Add($"{where}: unknown system function {call.Function}, or a wrong number of arguments");
                        return null;
                    }

                    for (int i = 0; i < expected.Length; i++)
                    {
                        Expect(where, $"argument {i + 1} of {call.Function}", expected[i], TypeOf(method, where, call.Arguments[i], Use.Read));
                    }

                    return MirType.Int64;

                case MirRvalue.OpenFile open:
                    Expect(where, "path of a file", MirType.Array(MirType.Byte), TypeOf(method, where, open.Path));
                    return MirType.Int64;

                case MirRvalue.Transfer transfer:
                    Expect(where, "handle", MirType.Int64, TypeOf(method, where, transfer.Handle, Use.Read));
                    Expect(where, "buffer", MirType.Array(MirType.Byte), TypeOf(method, where, transfer.Buffer));
                    Expect(where, "start", MirType.Int32, TypeOf(method, where, transfer.Start, Use.Read));
                    Expect(where, "number of bytes", MirType.Int32, TypeOf(method, where, transfer.Count, Use.Read));
                    if (!transfer.IsWrite && IsLocal(method, transfer.Buffer.Root) && !IsMutable(method, transfer.Buffer))
                    {
                        Errors.Add($"{where}: reads into {transfer.Buffer}, which cannot be changed");
                    }

                    return MirType.Int32;

                case MirRvalue.Borrow borrow:
                    if (TypeOf(method, where, borrow.Place) is not { } referent)
                    {
                        return null;
                    }

                    // An ordinary exclusive reference can replace or take what is in its place, so none can lead to a lent
                    // object, or to the place that LendNull refers to. An exclusive one has to be lent as well.
                    if (!IsValue(referent)
                        || IsCharacter(method, borrow.Place)
                        || (borrow.IsExclusive && !IsMutable(method, borrow.Place))
                        || (borrow.IsWidened && ((borrow.IsExclusive && !borrow.IsLent) || !CanGetNull(referent)))
                        || (borrow.IsLent && !referent.IsOwner)
                        || (borrow.IsExclusive && !borrow.IsLent && IsLentObject(method, borrow.Place)))
                    {
                        Errors.Add($"{where}: {borrow.Place} cannot be borrowed");
                        return null;
                    }

                    if (borrow.Interface is { } id)
                    {
                        if ((borrow.IsExclusive && !borrow.IsLent) || AsInterface(referent, id) is not { } seen)
                        {
                            Errors.Add($"{where}: {borrow.Place} of type {referent} cannot be borrowed as interface {id.Index}");
                            return null;
                        }

                        referent = seen;
                    }

                    return MirType.Reference(borrow.IsWidened ? MirType.Nullable(referent) : referent, borrow.IsExclusive, borrow.IsLent);

                case MirRvalue.BorrowRange range:
                    return TypeOf(method, where, range);

                case MirRvalue.ConstSlice constant:
                    return TypeOf(method, where, constant);

                case MirRvalue.LendNull lent:
                    if (!lent.Referent.IsNullable || !IsValue(lent.Referent))
                    {
                        Errors.Add($"{where}: lends null of type {lent.Referent}");
                        return null;
                    }

                    return MirType.Reference(lent.Referent, lent.IsExclusive, isLent: true);

                case MirRvalue.Hold hold:
                    if (TypeOf(method, where, hold.Place) is { } held && (!held.IsOwner || hold.Place != hold.Place.WithoutNonNull()))
                    {
                        Errors.Add($"{where}: holds {hold.Place} of type {held}");
                    }

                    return MirType.Hold;

                case MirRvalue.Take take:
                    var taken = TypeOf(method, where, take.Place);
                    // What stays there is null or zero, so its owner can still drop it. Nothing can leave a gap in an array, see ADR-0026.
                    if (taken is not null && (!((taken.IsNullable && !taken.IsCounted) || _shares.IsMovedStruct(taken)) || take.Place.IsLocal || !IsMutable(method, take.Place) || IsLentObject(method, take.Place)
                        || take.Place.Path.Any(p => p is MirProjection.Index)))
                    {
                        Errors.Add($"{where}: takes {take.Place} of type {taken}");
                    }

                    return taken;

                case MirRvalue.IsNull test:
                    if (TypeOf(method, where, test.Place) is { IsNullable: false } tested)
                    {
                        Errors.Add($"{where}: compares {test.Place} of type {tested} with null");
                    }

                    return MirType.Bool;

                case MirRvalue.Wrap wrap:
                    Require(method, where, wrap.Source, CanGetNull, "an owner with an object, or a string");
                    return TypeOf(method, where, new Place(wrap.Source)) is { } wrapped ? MirType.Nullable(wrapped) : null;

                case MirRvalue.Unwrap unwrap:
                    Require(method, where, unwrap.Source, t => t.IsNullable, "an owner or a string that can be null");
                    return TypeOf(method, where, new Place(unwrap.Source)) is { IsNullable: true } nullable ? nullable.Element : null;

                case MirRvalue.IsClass test:
                    if (TypeOf(method, where, test.Place) is { } looked && !CanBe(looked.IsNullable ? looked.Element : looked, test.Class))
                    {
                        Errors.Add($"{where}: looks for class {test.Class.Index} in {test.Place} of type {looked}");
                    }

                    return MirType.Bool;

                case MirRvalue.Upcast upcast:
                    if (TypeOf(method, where, new Place(upcast.Source)) is not { } own)
                    {
                        return null;
                    }

                    if (AsInterface(own, upcast.Interface) is not { } hidden)
                    {
                        Errors.Add($"{where}: {upcast.Source} of type {own} cannot be behind interface {upcast.Interface.Index}");
                        return null;
                    }

                    return hidden;

                case MirRvalue.Downcast downcast:
                    if (TypeOf(method, where, new Place(downcast.Source)) is not { } behind)
                    {
                        return null;
                    }

                    if (!CanBe(behind, downcast.Class))
                    {
                        Errors.Add($"{where}: {downcast.Source} of type {behind} cannot be of class {downcast.Class.Index}");
                        return null;
                    }

                    return MirType.Owner(downcast.Class);

                case MirRvalue.Convert convert:
                    var converted = TypeOf(method, where, convert.Operand, Use.Read);
                    if (converted is { IsInteger: false, IsFloating: false }
                        || convert.Type is not ({ IsInteger: true } or { IsFloating: true })
                        || !IsValue(convert.Type)
                        || (convert.IsChecked && !convert.Type.IsInteger))
                    {
                        Errors.Add($"{where}: converts {converted} to {convert.Type}");
                        return null;
                    }

                    return convert.Type;

                case MirRvalue.Unary unary:
                    var operandType = TypeOf(method, where, unary.Operand, Use.Read);
                    if (operandType is not null && !IsValid(unary.Operator, operandType))
                    {
                        Errors.Add($"{where}: {unary.Operator} of {operandType}");
                        return null;
                    }

                    return operandType;

                case MirRvalue.Binary binary:
                    return TypeOf(method, where, binary);

                default:
                    Errors.Add($"{where}: unknown rvalue");
                    return null;
            }
        }

        private MirType? TypeOf(MirMethod method, string where, MirRvalue.BorrowRange range)
        {
            foreach (var bound in range.Bounds)
            {
                Expect(where, "position or length of a range", MirType.Int32, TypeOf(method, where, bound, Use.Read));
            }

            if (TypeOf(method, where, range.Source) is not { } source)
            {
                return null;
            }

            // Nothing can change the characters of a string.
            bool isText = source == MirType.String;
            if (!(isText || source.Kind is MirTypeKind.Array or MirTypeKind.Slice) || (range.IsExclusive && (isText || !IsMutable(method, range.Source))))
            {
                Errors.Add($"{where}: a range of {range.Source} of type {source} cannot be borrowed");
                return null;
            }

            return MirType.Span(isText ? MirType.Char : source.Element!, range.IsExclusive);
        }

        private MirType? TypeOf(MirMethod method, string where, MirRvalue.ConstSlice constant)
        {
            if (constant.Elements.IsDefault || !IsElement(constant.Element) || (constant.IsExclusive && !constant.Elements.IsEmpty))
            {
                Errors.Add($"{where}: a constant slice of {constant.Element} that nothing can have");
                return null;
            }

            foreach (var element in constant.Elements)
            {
                if (element is not (MirOperand.ConstInteger or MirOperand.ConstFloating or MirOperand.ConstBool or MirOperand.ConstString))
                {
                    Errors.Add($"{where}: a constant slice with an element that is not constant");
                    return null;
                }

                Expect(where, "element", constant.Element, TypeOf(method, where, element));
            }

            return MirType.Span(constant.Element, constant.IsExclusive);
        }

        private void Verify(MirMethod method, string where, MirPiece? piece)
        {
            var type = piece?.Characters is { } place ? TypeOf(method, where, place) : null;
            switch (piece)
            {
                case MirPiece.Value value:
                    if (TypeOf(method, where, value.Operand, Use.Read) is { } joined && !IsWritable(joined))
                    {
                        Errors.Add($"{where}: joins a value of type {joined}");
                    }

                    break;

                case MirPiece.Elements:
                    if (type is not null && !IsCharacters(type.IsNullable ? type.Element! : type))
                    {
                        Errors.Add($"{where}: joins the elements of {piece.Characters} of type {type}");
                    }

                    break;

                case MirPiece.Slice slice:
                    if (type is not null && type != MirType.String && !IsCharacters(type))
                    {
                        Errors.Add($"{where}: joins a slice of {slice.Source} of type {type}");
                    }

                    Expect(where, "start of a slice", MirType.Int32, TypeOf(method, where, slice.Start, Use.Read));
                    Expect(where, "length of a slice", MirType.Int32, TypeOf(method, where, slice.Length, Use.Read));
                    break;

                default:
                    Errors.Add($"{where}: unknown piece");
                    break;
            }

            static bool IsCharacters(MirType type) => type.Kind is MirTypeKind.Array or MirTypeKind.Slice && type.Element == MirType.Char;
        }

        /// <summary>
        /// Whether LLVM can have a name of its own for this one: it accepts no zero byte, and two names with different halves of a surrogate
        /// pair would be the same in UTF-8.
        /// </summary>
        private static bool IsName(string name)
        {
            for (int i = 0; i < name.Length; i++)
            {
                if (name[i] == '\0' || (char.IsSurrogate(name[i]) && !(i + 1 < name.Length && char.IsSurrogatePair(name[i], name[++i]))))
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsThread(MirType type) => type.Kind == MirTypeKind.Owner && IsClass(type.Class, isStruct: false) && program.Classes[type.Class.Index].IsThread;

        private MirType? TypeOf(MirMethod method, string where, MirRvalue.Construct construct)
        {
            bool isStruct = IsClass(construct.Class, isStruct: true);
            if (!isStruct && !IsClass(construct.Class, isStruct: false))
            {
                Errors.Add($"{where}: creation of unknown class {construct.Class.Index}");
                return null;
            }

            var type = program.Classes[construct.Class.Index];
            if (type.IsThread)
            {
                Errors.Add($"{where}: creates a {type.Name} without a thread"); // Only a MirStartedCall has one.
                return null;
            }

            if (type.IsInterface)
            {
                Errors.Add($"{where}: creation of an object of the interface {type.Name}");
                return null;
            }

            if (construct.Fields.IsDefault || construct.Fields.Length != type.Fields.Length)
            {
                Errors.Add($"{where}: wrong number of field values for {type.Name}");
                return null;
            }

            for (int i = 0; i < type.Fields.Length; i++)
            {
                Expect(where, $"field {type.Fields[i].Name} of {type.Name}", type.Fields[i].Type, TypeOf(method, where, construct.Fields[i]));
            }

            return type.Type;
        }

        private static bool IsInRange(MirOperand.ConstInteger constant)
        {
            int unused = 64 - constant.Type.Bits;
            long truncated = constant.Type.IsSigned
                ? constant.Value << unused >> unused
                : (long)((ulong)constant.Value << unused >> unused);
            return truncated == constant.Value;
        }

        private static bool IsSingle(double value) => double.IsNaN(value) || (float)value == value;

        private static bool IsValid(MirUnaryOperator @operator, MirType type) => @operator switch
        {
            MirUnaryOperator.Negate => IsArithmetic(type) && type != MirType.UInt64 && type != MirType.UInt32,
            MirUnaryOperator.NegateChecked => type == MirType.Int32 || type == MirType.Int64,
            MirUnaryOperator.Not => type == MirType.Bool,
            MirUnaryOperator.Complement => type.IsInteger,
            MirUnaryOperator.SquareRoot => type == MirType.Double,
            _ => false,
        };

        /// <summary>C# converts smaller integers to int first.</summary>
        private static bool IsArithmetic(MirType type) => type.IsFloating || (type.IsInteger && type.Bits >= 32);

        /// <summary>Whether two strings, or two shares of the same class, are compared. Each can be null.</summary>
        private static bool AreComparable(MirType left, MirType right) =>
            left.IsCounted && right.IsCounted && (left.IsNullable ? left.Element : left) == (right.IsNullable ? right.Element : right);

        private MirType? TypeOf(MirMethod method, string where, MirRvalue.Binary binary)
        {
            var left = TypeOf(method, where, binary.Left, Use.Read);
            var right = TypeOf(method, where, binary.Right, Use.Read);
            bool isShift = binary.Operator is MirBinaryOperator.ShiftLeft or MirBinaryOperator.ShiftRight or MirBinaryOperator.UnsignedShiftRight;
            Expect(where, isShift ? "shift count" : $"{binary.Operator} operands", isShift ? MirType.Int32 : left is not null && right is not null && AreComparable(left, right) ? right : left, right);
            if (left is null || right is null)
            {
                return null;
            }

            var (isValid, result) = binary.Operator switch
            {
                MirBinaryOperator.Add or MirBinaryOperator.Subtract or MirBinaryOperator.Multiply
                    or MirBinaryOperator.Divide or MirBinaryOperator.Remainder => (IsArithmetic(left), left),
                MirBinaryOperator.AddChecked or MirBinaryOperator.SubtractChecked or MirBinaryOperator.MultiplyChecked =>
                    (left.IsInteger && left.Bits >= 32, left),
                MirBinaryOperator.And or MirBinaryOperator.Or or MirBinaryOperator.Xor => (left.IsInteger || left == MirType.Bool, left),
                MirBinaryOperator.ShiftLeft or MirBinaryOperator.ShiftRight or MirBinaryOperator.UnsignedShiftRight =>
                    (left.IsInteger && left.Bits >= 32, left),
                MirBinaryOperator.Equal or MirBinaryOperator.NotEqual => (left.IsScalar || left.IsCounted, MirType.Bool),
                MirBinaryOperator.LessThan or MirBinaryOperator.LessThanOrEqual
                    or MirBinaryOperator.GreaterThan or MirBinaryOperator.GreaterThanOrEqual => (left.IsInteger || left.IsFloating, MirType.Bool),
                _ => (false, left),
            };
            if (isValid)
            {
                return result;
            }

            Errors.Add($"{where}: {binary.Operator} of {left}");
            return null;
        }

        /// <summary>
        /// Forward must-analysis of locals that can be copied: each is readable only if it is initialized on every path from entry.
        /// Owners, strings and references have their own, stricter check. State is kept only for locals that some block reads before writing.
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

        private Dictionary<LocalId, int> FindLocalsReadBeforeWrittenInSomeBlock(MirMethod method)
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

        /// <summary>Every read and write of a local that can be copied, in execution order.</summary>
        private IEnumerable<(LocalId Local, bool IsWrite)> Accesses(MirMethod method, MirBlock block)
        {
            IEnumerable<(LocalId, bool)> Read(Place place) =>
                _shares.IsCopied(method.Locals[place.Root.Index].Type) ? [.. place.Indexes.Select(i => (i, false)), (place.Root, false)] : place.Indexes.Select(i => (i, false));

            // Writing a part of a struct needs the rest of it.
            IEnumerable<(LocalId, bool)> Write(Place place) =>
                !place.IsLocal ? Read(place) : _shares.IsCopied(method.Locals[place.Root.Index].Type) ? [(place.Root, true)] : [];

            IEnumerable<(LocalId, bool)> ReadAll(IEnumerable<MirOperand> operands) =>
                operands.OfType<MirOperand.Copy>().SelectMany(c => Read(c.Place));

            IEnumerable<(LocalId, bool)> ReadValue(MirRvalue value) => value switch
            {
                MirRvalue.Use use => ReadAll([use.Operand]),
                MirRvalue.Unary unary => ReadAll([unary.Operand]),
                MirRvalue.Convert convert => ReadAll([convert.Operand]),
                MirRvalue.Binary binary => ReadAll([binary.Left, binary.Right]),
                MirRvalue.Construct construct => ReadAll(construct.Fields),
                MirRvalue.AllocateArray allocate => ReadAll([allocate.Length]),
                MirRvalue.NewArray array => ReadAll(array.Elements),
                MirRvalue.Share share => Read(share.Place),
                MirRvalue.Join join => join.Pieces.SelectMany(p => (p.Characters is { } place ? Read(place) : []).Concat(ReadAll(p.Operands))),
                MirRvalue.Repeat repeat => ReadAll([repeat.Character, repeat.Count]),
                MirRvalue.LengthOf length => Read(length.Place),
                MirRvalue.Borrow borrow => Read(borrow.Place),
                MirRvalue.BorrowRange range => ReadAll(range.Bounds).Concat(Read(range.Source)),
                MirRvalue.Hold hold => Read(hold.Place),
                MirRvalue.Take take => Read(take.Place),
                MirRvalue.IsNull test => Read(test.Place),
                MirRvalue.IsClass test => Read(test.Place),
                MirRvalue.OpenFile open => Read(open.Path),
                MirRvalue.SystemCall call => ReadAll(call.Arguments),
                MirRvalue.Transfer transfer => ReadAll([transfer.Handle, transfer.Start, transfer.Count]).Concat(Read(transfer.Buffer)),
                MirRvalue.ReadInput or MirRvalue.RandomSeed or MirRvalue.Wrap or MirRvalue.Unwrap or MirRvalue.Upcast or MirRvalue.Downcast or MirRvalue.LendNull or MirRvalue.ConstSlice => [],
                _ => throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}."),
            };

            var statements = block.Statements.SelectMany(statement => statement switch
            {
                MirStatement.Assign assign => ReadValue(assign.Value).Concat(Write(assign.Destination)),
                MirStatement.Replace replace => ReadAll([replace.Value]).Concat(Write(replace.Destination)),
                MirStatement.Check check => Read(check.Place),
                MirStatement.Rebind rebind => Read(rebind.Place),
                MirStatement.Split split => ReadAll([split.Position]).Concat(Read(split.Source)),
                MirStatement.Write write => ReadAll(write.Values),
                MirStatement.StorageDead or MirStatement.Drop or MirStatement.Close or MirStatement.WriteLineEnd => [],
                _ => throw new InvalidOperationException($"Unknown statement {statement.GetType().Name}."),
            });
            return statements.Concat(block.Terminator switch
            {
                MirTerminator.CondBranch branch => ReadAll([branch.Condition]),
                MirTerminator.Call call => ReadAll(call.Arguments).Concat(call.Destination is { } destination ? Write(destination) : []),
                MirTerminator.Return when _shares.IsCopied(method.ReturnType) => [(LocalId.Return, false)],
                MirTerminator.Return or MirTerminator.Goto or MirTerminator.Fail => [],
                _ => throw new InvalidOperationException($"Unknown terminator {block.Terminator.GetType().Name}."),
            });
        }
    }
}
