using System.Collections.Generic;

namespace SafeSharp.MiddleEnd;

// What happens to the value of an operand.
internal enum Use
{
    // An operation reads it and is then done.
    Read,

    // Something has it from now on.
    Store,
    Argument,
}

// An access to a local that can be copied.
internal struct Access
{
    public int Local;
    public bool IsWrite;
}

// Checks identifiers, types, control flow, initialization, ownership and loans, like MirVerifier.cs of the compiler, with the
// same errors in the same order. A type that is not known is -1, and was reported where it came from.
internal sealed class Verifier
{
    private const int Void = (int)TypeKind.Void;
    private const int Bool = (int)TypeKind.Bool;
    private const int Char = (int)TypeKind.Char;
    private const int MaxFileName = 286;
    private const int Int32 = (int)TypeKind.Int32;
    private const int Int64 = (int)TypeKind.Int64;
    private const int UInt64 = (int)TypeKind.UInt64;
    private const int String = (int)TypeKind.String;

    public List<string> Errors = new();
    private readonly bool _isElaborated;
    private OwnershipVerifier _ownership = new();

    // The method and the block that are being checked.
    private MethodInfo _method;
    private readonly Stack<Mir> _program = new();
    private int _block;

    // The references that something in the method binds.
    private HashSet<int> _bound = new();
    private List<Access> _accesses = new();

    public Verifier(bool isElaborated)
    {
        _isElaborated = isElaborated;
    }

    private Mir Code => _program.Peek();

    public void Take(Mir program) => _program.Push(program);

    public Mir Give() => _program.Pop();

    private void Error(string message) => Errors.Add(message);

    // An error in the current block.
    private void Report(string message) => Errors.Add($"{MethodName()} bb{_block}: {message}");

    private string MethodName() => Code.Strings[_method.Name];

    private string TypeText(int type)
    {
        var program = Code;
        return Names.OfType(in program, type);
    }

    private string PlaceText(Place place)
    {
        var program = Code;
        return Names.OfPlace(in program, place);
    }

    public void Run()
    {
        if (Code.Methods.Count == 0)
        {
            Error("program has no methods");
            return;
        }

        Code.FindSharedValues();
        VerifyClasses();
        if (Errors.Count > 0)
        {
            return;
        }

        var names = new HashSet<int>();
        for (int i = 0; i < Code.Methods.Count; i++)
        {
            _method = Code.Methods[i];
            if (_method.Id != i)
            {
                Error($"{MethodName()}: method id {_method.Id} does not match its position {i}");
            }

            if (!HasSignature(Code.Strings[_method.Name]))
            {
                Error($"{MethodName()}: method name does not include its signature");
            }

            if (!IsName(Code.Strings[_method.Name]))
            {
                Error($"{MethodName()}: method name with a zero or half a character");
            }

            if (!names.Add(_method.Name))
            {
                Error($"{MethodName()}: duplicate method name");
            }

            VerifySignature();
        }

        for (int i = 0; i < Code.Files.Count; i++)
        {
            string name = Code.Strings[Code.Files[i].Name];
            if (Bytes(name) > MaxFileName)
            {
                Error($"file {name}: its name has more than {MaxFileName} bytes");
            }
        }

        int entry = Code.EntryPoint;
        if (!IsMethod(entry))
        {
            Error($"entry point {entry} does not exist");
        }
        else if (Code.KindOf(Code.Methods[entry].ReturnType) is not (TypeKind.Int32 or TypeKind.Void) || Code.Methods[entry].ParameterCount != 0)
        {
            Error($"{Code.Strings[Code.Methods[entry].Name]}: entry point must return i32 or void and take no parameters");
        }
        else if (Code.Methods[entry].IsOfLibrary)
        {
            // The system starts it, and gives it no place.
            Error($"{Code.Strings[Code.Methods[entry].Name]}: entry point must not be a method of the library");
        }

        if (Errors.Count > 0)
        {
            return;
        }

        for (int i = 0; i < Code.Methods.Count; i++)
        {
            _method = Code.Methods[i];
            int before = Errors.Count;
            VerifyBody();
            if (Errors.Count == before)
            {
                VerifyReachabilityAndInitialization();
            }

            if (Errors.Count == before && _isElaborated)
            {
                _ownership.Take(Give());
                _ownership.Verify(_method);
                Take(_ownership.Give());
                foreach (string error in _ownership.Errors)
                {
                    Errors.Add(error);
                }

                _ownership.Errors.Clear();
            }
        }
    }

    private static bool HasSignature(string name)
    {
        foreach (char c in name)
        {
            if (c == '(')
            {
                return true;
            }
        }

        return false;
    }

    private void VerifyClasses()
    {
        var names = new HashSet<int>();
        for (int i = 0; i < Code.Classes.Count; i++)
        {
            var type = Code.Classes[i];
            string name = Code.Strings[type.Name];
            if (type.Id != i)
            {
                Error($"{name}: class id {type.Id} does not match its position {i}");
            }

            if (name.Length == 0 || !names.Add(type.Name))
            {
                Error($"{name}: empty or duplicate class name");
            }

            if (!IsName(name))
            {
                Error($"{name}: class name with a zero or half a character");
            }

            if (_isElaborated && type.TypeParameter >= 0)
            {
                Error($"{name}: type parameter in a program that is not generic");
            }

            if (type.IsDisposable && (type.IsStruct || !type.IsResource || type.CanBeShared || type.IsThread))
            {
                Error($"{name}: disposable without being an ordinary resource");
            }
            else if (type.IsResource && !type.IsDisposable && (type.IsStruct || type.FieldCount == 0 || Code.KindOf(Code.Fields[type.FirstField].Type) != TypeKind.Int64))
            {
                Error($"{name}: a resource without a handle as its first field");
            }

            if (type.IsLock && (type.IsStruct || type.IsResource || type.FieldCount != 1))
            {
                Error($"{name}: a lock without exactly one field, its content");
            }
            else if (type.IsLock && Code.IsMovedStruct(Code.Fields[type.FirstField].Type))
            {
                Error($"{name}: a lock with a struct that moves");
            }

            if (type.IsShared && (type.IsStruct || type.IsResource || type.IsLock || type.FieldCount != 1))
            {
                Error($"{name}: a shared class without exactly one field, its content");
            }

            if (type.IsThread && (!type.IsResource || type.FieldCount != 1))
            {
                Error($"{name}: a thread that is not a resource with only a handle");
            }

            if (type.IsInterface && !IsInterface(type))
            {
                Error($"{name}: an interface that has fields, or something other than classes behind it");
            }

            for (int n = 0; n < type.FieldCount; n++)
            {
                var field = Code.Fields[type.FirstField + n];
                if (type.IsStruct ? !IsField(field.Type) : !IsValue(field.Type))
                {
                    Error($"{name}: field {Code.Strings[field.Name]} has invalid type {TypeText(field.Type)}");
                }
                else if (Code.IsResource(field.Type))
                {
                    Error($"{name}: field {Code.Strings[field.Name]} is a resource");
                }
                else if (type.IsResource && !type.IsDisposable && Code.IsMovedStruct(field.Type))
                {
                    Error($"{name}: field {Code.Strings[field.Name]} is a struct that moves");
                }
            }
        }

        if (Errors.Count == 0)
        {
            VerifyStructsAreFinite();
        }
    }

    private bool IsInterface(ClassInfo type)
    {
        if (type.FieldCount > 0 || type.IsStruct || type.IsResource || type.IsLock || type.IsShared || type.TypeParameter >= 0)
        {
            return false;
        }

        var known = new HashSet<int>();
        for (int i = 0; i < type.ImplementerCount; i++)
        {
            int implementer = Code.Implementers[type.FirstImplementer + i];
            if (!known.Add(implementer) || !CanImplement(implementer))
            {
                return false;
            }
        }

        return true;
    }

    private bool CanImplement(int id)
    {
        if (!IsClass(id, false))
        {
            return false;
        }

        var type = Code.Classes[id];
        return !type.IsInterface && !type.IsResource && !type.IsLock && !type.IsShared && type.TypeParameter < 0;
    }

    // Whether an object behind an owner of this type, which is an interface, can be one of a class.
    private bool CanBe(int type, int id)
    {
        if (type < 0 || Code.KindOf(type) != TypeKind.Owner)
        {
            return false;
        }

        var known = Code.Classes[Code.Types[type].Class];
        for (int i = 0; i < known.ImplementerCount; i++)
        {
            if (Code.Implementers[known.FirstImplementer + i] == id)
            {
                return true;
            }
        }

        return false;
    }

    // The type of an owner of a class as one of an interface, or -1 if the class cannot be behind it. Keeps whether it can be null.
    private int AsInterface(int type, int id)
    {
        if (Code.IsNullable(type))
        {
            int seen = AsInterface(Code.ElementOf(type), id);
            return seen < 0 ? -1 : Code.TypeWith(TypeKind.Nullable, seen);
        }

        if (Code.KindOf(type) != TypeKind.Owner || !IsClass(id, false))
        {
            return -1;
        }

        int hidden = Code.TypeOfClass(TypeKind.Owner, id);
        return CanBe(hidden, Code.Types[type].Class) ? hidden : -1;
    }

    // Finishes structs that contain only finished ones until there is none left. An owner that can be null ends the way.
    private void VerifyStructsAreFinite()
    {
        var isFinished = new bool[Code.Classes.Count];
        bool hasChanged = true;
        while (hasChanged)
        {
            hasChanged = false;
            for (int i = 0; i < isFinished.Length; i++)
            {
                if (Code.Classes[i].IsStruct && !isFinished[i] && ContainsOnlyFinished(Code.Classes[i], in isFinished))
                {
                    isFinished[i] = true;
                    hasChanged = true;
                }
            }
        }

        for (int i = 0; i < isFinished.Length; i++)
        {
            if (Code.Classes[i].IsStruct && !isFinished[i])
            {
                Error($"{Code.Strings[Code.Classes[i].Name]}: struct contains itself");
            }
        }
    }

    private bool ContainsOnlyFinished(ClassInfo type, in bool[] isFinished)
    {
        for (int i = 0; i < type.FieldCount; i++)
        {
            int field = Code.Fields[type.FirstField + i].Type;
            if (Code.KindOf(field) == TypeKind.Struct && !isFinished[Code.Types[field].Class])
            {
                return false;
            }
        }

        return true;
    }

    private bool IsClass(int id, bool isStruct) => id >= 0 && id < Code.Classes.Count && Code.Classes[id].IsStruct == isStruct;

    // A type of fields, elements, return values and by-value variables.
    private bool IsValue(int type)
    {
        if (type < 0 || Code.Types[type].IsLent)
        {
            return false;
        }

        var info = Code.Types[type];
        if ((info.Class != 0 && info.Kind is not (TypeKind.Struct or TypeKind.Owner or TypeKind.Shared))
            || (info.Element >= 0 && info.Kind is not (TypeKind.Array or TypeKind.Nullable)))
        {
            return false;
        }

        if (Code.IsScalar(type) || info.Kind == TypeKind.String)
        {
            return true;
        }

        return info.Kind switch
        {
            TypeKind.Struct => IsClass(info.Class, true),
            TypeKind.Owner or TypeKind.Shared => IsClass(info.Class, false) && Code.Classes[info.Class].IsShared == (info.Kind == TypeKind.Shared),
            TypeKind.Array => IsElement(info.Element),
            TypeKind.Nullable => CanGetNull(info.Element) && IsValue(info.Element),
            _ => false,
        };
    }

    private bool IsElement(int type) => (StartsAsZero(type) && !Code.IsResource(type)) || type == String;

    private bool StartsAsZero(int type) => type >= 0 && Code.HasDefault(type) && IsValue(type) && !Code.IsMovedStruct(type);

    // A type of struct fields. An owner in them can be null, and is never an object of an unknown class.
    private bool IsField(int type) => type >= 0 && Code.HasDefault(type) && IsValue(type) && !CanBeUnknown(Code.ElementOf(type));

    private bool CanBeUnknown(int type) => type >= 0 && Code.KindOf(type) == TypeKind.Owner && Code.Classes[Code.Types[type].Class].TypeParameter >= 0;

    private bool CanGetNull(int type) => type >= 0 && !Code.IsNullable(type) && (Code.IsOwner(type) || Code.IsCounted(type));

    private bool IsVariable(int type) => IsValue(type) || type == Mir.HoldType || IsReturnedReference(type);

    private bool IsReturnedReference(int type)
    {
        var info = Code.Types[type];
        return Code.IsReference(type) && info.Class == 0 && (IsSpan(type) || (IsValue(info.Element) && (!info.IsLent || Code.IsOwner(info.Element))));
    }

    private bool IsSpan(int type)
    {
        if (!Code.IsSpan(type) || Code.Types[type].IsLent)
        {
            return false;
        }

        var slice = Code.Types[Code.ElementOf(type)];
        return !slice.IsLent && slice.Class == 0 && IsElement(slice.Element);
    }

    // Whether any number of statements can bind a local, as those that hold a span: each has to find it ended, see ADR-0050. Only
    // the caller binds a parameter.
    private bool CanBeBoundAgain(int local) =>
        IsLocal(local) && Code.IsSpan(TypeOfLocal(local)) && Code.Locals[_method.FirstLocal + local].Kind is LocalKind.User or LocalKind.Temporary;

    private bool IsLocal(int local) => local >= 0 && local < _method.LocalCount;

    private int TypeOfLocal(int local) => Code.Locals[_method.FirstLocal + local].Type;

    private bool IsLentObject(Place place) =>
        (place.Count > 0 && Code.Projections[place.First + place.Count - 1].Kind == ProjectionKind.As)
        || (Code.IsReferent(place)
            && Code.WithoutNonNull(place).Count == 1
            && IsLocal(place.Root)
            && Code.Types[TypeOfLocal(place.Root)].IsLent);

    private bool IsMethod(int id) => id >= 0 && id < Code.Methods.Count;

    private void VerifySignature()
    {
        if (_method.LocalCount == 0 || _method.ParameterCount < 0 || _method.ParameterCount >= _method.LocalCount)
        {
            Error($"{MethodName()}: locals must contain the return slot and every parameter");
            return;
        }

        for (int i = 0; i < _method.LocalCount; i++)
        {
            var local = Code.Locals[_method.FirstLocal + i];
            if (local.Id != i)
            {
                Error($"{MethodName()}: local _{local.Id} does not match its position {i}");
            }

            bool kindMatches = i == 0
                ? local.Kind == LocalKind.Return
                : i <= _method.ParameterCount
                    ? local.Kind == LocalKind.Parameter
                    : local.Kind is LocalKind.User or LocalKind.Temporary;
            if (!kindMatches)
            {
                Error($"{MethodName()}: local _{local.Id} has unexpected kind {Names.Of(local.Kind)}");
            }

            if (i == 0 ? local.Type != _method.ReturnType : !IsVariable(local.Type))
            {
                Error($"{MethodName()}: local _{local.Id} has invalid type {TypeText(local.Type)}");
            }

            if (local.Kind == LocalKind.Parameter && Code.IsResource(local.Type))
            {
                Error($"{MethodName()}: parameter _{local.Id} is a resource, which the method could only return");
            }

            if (local.IsScoped && !(local.Kind == LocalKind.Parameter && Code.IsReference(local.Type)))
            {
                Error($"{MethodName()}: local _{local.Id} is scoped, but not a reference parameter");
            }
        }

        if (_method.ReturnType != Void && !IsValue(_method.ReturnType) && !IsReturnedReference(_method.ReturnType))
        {
            Error($"{MethodName()}: invalid return type {TypeText(_method.ReturnType)}");
        }
    }

    private void VerifyTrusted()
    {
        if (_method.Trusted == TrustedKind.None)
        {
            return;
        }

        if (!_method.IsOfLibrary)
        {
            Error($"{MethodName()}: only a method of the library can have no code");
            return;
        }

        int test = _method.Trusted == TrustedKind.LockedWithTest ? _method.Test : _method.Target;
        if (!IsMethod(_method.Target) || Code.Methods[_method.Target].Trusted != TrustedKind.None || !IsMethod(test) || Code.Methods[test].Trusted != TrustedKind.None)
        {
            Error($"{MethodName()}: its target is not a method with code");
            return;
        }

        var target = Code.Methods[_method.Target];
        bool isValid = _method.BlockCount == 1
            && Code.Blocks[_method.FirstBlock].StatementCount == 0
            && Code.Blocks[_method.FirstBlock].Kind == TerminatorKind.Fail
            && (_method.Trusted == TrustedKind.Started ? IsThread(_method.ReturnType) : _method.ReturnType == Void)
            && target.ReturnType == Void
            && !HasReferenceToMovedStruct()
            && (_method.Trusted == TrustedKind.Parallel ? IsParallelCall(target) : _method.Trusted == TrustedKind.Started ? IsStartedCall(target) : IsLockedCall(target));
        if (!isValid)
        {
            Error($"{MethodName()}: its signature does not fit what it does with {Code.Strings[target.Name]}");
        }
    }

    private bool HasReferenceToMovedStruct()
    {
        for (int i = 0; i < _method.ParameterCount; i++)
        {
            if (Code.IsReference(ParameterType(_method, i)) && Code.IsMovedStruct(ReferentOf(_method, i)))
            {
                return true;
            }
        }

        return false;
    }

    private int ParameterType(MethodInfo method, int position) => Code.Locals[method.FirstLocal + 1 + position].Type;

    private bool IsParameter(MethodInfo method, int position, TypeKind kind) => Code.KindOf(ParameterType(method, position)) == kind;

    private int ReferentOf(MethodInfo method, int position) => Code.ElementOf(ParameterType(method, position));

    private bool IsParallelCall(MethodInfo target)
    {
        if (_method.ParameterCount != 3
            || target.ParameterCount != 3
            || !IsParameter(_method, 0, TypeKind.Int32)
            || !IsParameter(_method, 1, TypeKind.SharedReference)
            || !IsParameter(_method, 2, TypeKind.SharedReference)
            || !IsParameter(target, 0, TypeKind.SharedReference)
            || !IsParameter(target, 1, TypeKind.Int32)
            || !IsParameter(target, 2, TypeKind.SharedReference)
            || ReferentOf(target, 0) != ReferentOf(_method, 1)
            || ReferentOf(target, 2) != ReferentOf(_method, 2))
        {
            return false;
        }

        var shared = Code.Types[ReferentOf(_method, 2)];
        return !Code.IsResource(ReferentOf(_method, 1))
            && (!Code.IsResource(ReferentOf(_method, 2)) || (shared.Kind == TypeKind.Owner && Code.Classes[shared.Class].CanBeShared));
    }

    // LLVM accepts no zero byte in a name, and two names with different halves of a surrogate pair would be the same in UTF-8.
    private static bool IsName(string name)
    {
        for (int i = 0; i < name.Length; i++)
        {
            bool isPair = name[i] >= '\uD800' && name[i] < '\uDC00' && i + 1 < name.Length && name[i + 1] >= '\uDC00' && name[i + 1] < '\uE000';
            if (name[i] == '\0' || (name[i] >= '\uD800' && name[i] < '\uE000' && !isPair))
            {
                return false;
            }

            i += isPair ? 1 : 0;
        }

        return true;
    }

    private bool IsThread(int type) => Code.KindOf(type) == TypeKind.Owner && IsClass(Code.Types[type].Class, false) && Code.Classes[Code.Types[type].Class].IsThread;

    private bool IsStartedCall(MethodInfo target) =>
        _method.ParameterCount == 1
        && target.ParameterCount == 1
        && IsParameter(_method, 0, TypeKind.Owner)
        && ParameterType(target, 0) == ParameterType(_method, 0)
        && !Code.IsResource(ParameterType(_method, 0));

    private bool IsLockedCall(MethodInfo target)
    {
        if (_method.ParameterCount != 2
            || target.ParameterCount != 2
            || !IsParameter(_method, 0, TypeKind.SharedReference)
            || !IsParameter(_method, 1, TypeKind.ExclusiveReference)
            || !Code.IsReference(ParameterType(target, 0))
            || !IsParameter(target, 1, TypeKind.ExclusiveReference))
        {
            return false;
        }

        var type = Code.Types[ReferentOf(_method, 0)];
        if (type.Kind != TypeKind.Owner || !Code.Classes[type.Class].IsLock || Code.Classes[type.Class].FieldCount != 1)
        {
            return false;
        }

        int content = Code.Fields[Code.Classes[type.Class].FirstField].Type;
        int change = ReferentOf(_method, 1);
        if (ReferentOf(target, 1) != content
            || ReferentOf(target, 0) != change
            || (Code.Types[ParameterType(_method, 1)].IsLent && IsParameter(target, 0, TypeKind.ExclusiveReference) && !Code.Types[ParameterType(target, 0)].IsLent))
        {
            return false;
        }

        if (_method.Trusted == TrustedKind.Locked)
        {
            return true;
        }

        var test = Code.Methods[_method.Test];
        return test.ReturnType == Bool
            && test.ParameterCount == 2
            && IsParameter(test, 0, TypeKind.SharedReference)
            && IsParameter(test, 1, TypeKind.SharedReference)
            && ReferentOf(test, 0) == change
            && ReferentOf(test, 1) == content;
    }

    private void VerifyBody()
    {
        if (_method.BlockCount == 0)
        {
            Error($"{MethodName()}: method has no blocks");
            return;
        }

        VerifyTrusted();

        // The caller binds the parameters.
        _bound.Clear();
        for (int i = 1; i <= _method.ParameterCount; i++)
        {
            _bound.Add(i);
        }

        for (_block = 0; _block < _method.BlockCount; _block++)
        {
            var block = Code.Blocks[_method.FirstBlock + _block];
            for (int i = 0; i < block.StatementCount; i++)
            {
                VerifyStatement(Code.Statements[block.FirstStatement + i]);
            }

            VerifyTerminator(block);
        }
    }

    private void VerifyStatement(Statement statement)
    {
        switch (statement.Kind)
        {
            case StatementKind.Assign:
                VerifyAssignment(statement.Place, statement.Value);
                break;
            case StatementKind.Replace:
                int replaced = TypeOfTarget(statement.Place, true);
                Expect("replacement", replaced, TypeOfOperand(statement.Value.FirstOperand, Use.Store));
                if (_isElaborated && replaced >= 0 && Code.IsResource(replaced))
                {
                    Report($"replaces a resource in {PlaceText(statement.Place)} without closing it");
                }

                break;
            case StatementKind.Check:
                TypeOf(statement.Place);
                break;
            case StatementKind.Rebind:
                int part = TypeOf(statement.Place);
                if (part >= 0 && (statement.Place.Root != statement.Local || !Code.IsReferent(statement.Place) || Code.KindOf(part) == TypeKind.Slice || Code.ElementOf(TypeOfLocal(statement.Local)) != part))
                {
                    Report($"_{statement.Local} cannot refer to {PlaceText(statement.Place)}");
                }

                break;
            case StatementKind.Write:
                if (statement.Value.OperandCount == 0)
                {
                    Report("writes nothing");
                }

                for (int i = 0; i < statement.Value.OperandCount; i++)
                {
                    int written = TypeOfOperand(statement.Value.FirstOperand + i, Use.Read);
                    if (written >= 0 && !IsWritable(written))
                    {
                        Report($"writes a value of type {TypeText(written)}");
                    }
                }

                break;
            case StatementKind.WriteLineEnd:
                break;
            case StatementKind.Split:
                VerifySplit(statement);
                break;
            case StatementKind.StorageDead:
                int dead = TypeOf(Mir.Whole(statement.Local));
                if (dead >= 0 && !Code.IsLoan(dead) && (_isElaborated || !Code.IsReleased(dead)))
                {
                    Report($"_{statement.Local} is not {(_isElaborated ? "a reference" : "an owner, a string or a reference")}");
                }

                break;
            case StatementKind.Drop:
                if (!_isElaborated)
                {
                    Report("unknown statement, or not valid in this phase");
                    break;
                }

                int dropped = TypeOf(Mir.Whole(statement.Local));
                if (dropped >= 0 && (!Code.IsReleased(dropped) || Code.IsResource(dropped)))
                {
                    Report($"_{statement.Local} is not an owner that is not a resource, or a string");
                }

                break;
            case StatementKind.Close:
                int closed = TypeOf(Mir.Whole(statement.Local));
                if (closed >= 0 && !Code.IsResource(closed))
                {
                    Report($"_{statement.Local} is not a resource");
                }

                break;
        }
    }

    private void VerifySplit(Statement split)
    {
        Expect("position of a split", Int32, TypeOfOperand(split.Value.FirstOperand, Use.Read));
        int span = TypeOfRange(new Rvalue { Kind = RvalueKind.BorrowRange, Place = split.Place, Flag = true });
        VerifyHalf(split.Local, span);
        VerifyHalf(split.Value.Code, span);
        if (split.Local == split.Value.Code)
        {
            Report($"both halves are _{split.Local}");
        }
    }

    private void VerifyHalf(int half, int span)
    {
        Expect("half", TypeOf(Mir.Whole(half)), span);
        if (!CanBeBoundAgain(half))
        {
            Report($"a split binds _{half}");
        }
    }

    private void VerifyAssignment(Place destination, Rvalue value)
    {
        Expect("assignment", TypeOfTarget(destination, false), TypeOfRvalue(value));
        if (value.Kind is RvalueKind.Borrow or RvalueKind.Hold or RvalueKind.LendNull or RvalueKind.BorrowRange or RvalueKind.ConstSlice)
        {
            // Each return statement binds the returned reference.
            if (destination.Root != 0 && !_bound.Add(destination.Root) && !CanBeBoundAgain(destination.Root))
            {
                Report($"{PlaceText(destination)} is bound by more than one statement");
            }
        }
        else if (destination.Count == 0 && IsLocal(destination.Root) && Code.IsLoan(TypeOfLocal(destination.Root)))
        {
            Report($"{PlaceText(destination)} can only be bound by a borrow");
        }
    }

    private bool IsWritable(int type) =>
        Code.IsText(type) || Code.KindOf(type) is TypeKind.Bool or TypeKind.Char or TypeKind.Int32 or TypeKind.UInt32 or TypeKind.Int64 or TypeKind.UInt64;

    private void VerifyTerminator(Block block)
    {
        switch (block.Kind)
        {
            case TerminatorKind.CondBranch:
                Expect("branch condition", Bool, TypeOfOperand(block.FirstOperand, Use.Read));
                break;
            case TerminatorKind.Call:
                VerifyCall(block);
                break;
        }

        for (int i = 0; i < Mir.SuccessorCount(block); i++)
        {
            int target = Mir.Successor(block, i);
            if (target < 0 || target >= _method.BlockCount)
            {
                Report($"invalid branch target bb{target}");
            }
        }
    }

    private void VerifyCall(Block call)
    {
        if (!IsMethod(call.Callee))
        {
            Report($"call to unknown method {call.Callee}");
            return;
        }

        var callee = Code.Methods[call.Callee];
        if (call.OperandCount != callee.ParameterCount)
        {
            Report($"wrong argument count in call to {Code.Strings[callee.Name]}");
            return;
        }

        for (int i = 0; i < call.OperandCount; i++)
        {
            int argument = TypeOfOperand(call.FirstOperand + i, Use.Argument);
            if (IsDifferent(ParameterType(callee, i), argument))
            {
                Expect($"argument {i}", ParameterType(callee, i), argument);
            }
        }

        if (!call.HasDestination)
        {
            if (callee.ReturnType != Void)
            {
                Report($"call to {Code.Strings[callee.Name]} drops its result implicitly");
            }
        }
        else if (callee.ReturnType == Void)
        {
            Report($"void call to {Code.Strings[callee.Name]} has a destination");
        }
        else
        {
            Expect("call result", TypeOfTarget(call.Destination, false), callee.ReturnType);
            if (Code.IsReference(callee.ReturnType) && (call.Destination.Count > 0 || call.Destination.Root == 0 || (!_bound.Add(call.Destination.Root) && !CanBeBoundAgain(call.Destination.Root))))
            {
                Report($"the reference that {Code.Strings[callee.Name]} returns needs a local of its own");
            }
        }
    }

    private static bool IsDifferent(int expected, int actual) => expected >= 0 && actual >= 0 && (expected != actual || expected == Void);

    private void Expect(string what, int expected, int actual)
    {
        if (IsDifferent(expected, actual))
        {
            Report($"{what} expected {TypeText(expected)} but found {TypeText(actual)}");
        }
    }

    // The type of a place that is written.
    private int TypeOfTarget(Place place, bool isReplaced)
    {
        int type = TypeOf(place);
        if (type >= 0 && !IsMutable(place))
        {
            Report($"writes to {PlaceText(place)}, which is read-only");
        }

        if (IsLentObject(place))
        {
            Report($"writes to {PlaceText(place)}, which is a lent object");
        }

        if (type >= 0 && isReplaced != (Code.IsReleased(type) && place.Count > 0))
        {
            Report($"{(isReplaced ? "replaces" : "overwrites")} {PlaceText(place)} of type {TypeText(type)}");
        }

        return type;
    }

    // Requires a valid place.
    private bool IsMutable(Place place) =>
        !(Code.IsReferent(place) && Code.KindOf(TypeOfLocal(place.Root)) == TypeKind.SharedReference)
        && !IsCharacter(place)
        && !IsInSharedObject(place);

    // Whether the place is behind a share, so that nothing changes it.
    private bool IsInSharedObject(Place place)
    {
        for (int i = place.Count - 1; i >= 0; i--)
        {
            place.Count = i;
            int type = Project(place);
            if (Code.Projections[place.First + i].Kind == ProjectionKind.Field && type >= 0 && Code.KindOf(type) == TypeKind.Shared)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsCharacter(Place place)
    {
        if (place.Count == 0 || Code.Projections[place.First + place.Count - 1].Kind != ProjectionKind.Index)
        {
            return false;
        }

        place.Count--;
        int container = Project(place);
        return container >= 0 && Code.KindOf(container) == TypeKind.String;
    }

    private int TypeOf(Place place)
    {
        if (!IsLocal(place.Root))
        {
            Report($"unknown local _{place.Root}");
            return -1;
        }

        for (int i = 0; i < place.Count; i++)
        {
            var projection = Code.Projections[place.First + i];
            if (projection.Kind == ProjectionKind.Index)
            {
                int index = IsLocal(projection.Id) ? TypeOfLocal(projection.Id) : Void;
                if (index != Int32)
                {
                    Report($"index of {PlaceText(place)} expected Int32 but found {TypeText(index)}");
                }
            }
        }

        int type = Project(place);
        if (type < 0)
        {
            Report($"{PlaceText(place)} does not exist");
        }

        return type;
    }

    // The type of a place with a valid root, or -1 if a projection does not fit the type before it.
    private int Project(Place place)
    {
        int type = TypeOfLocal(place.Root);
        for (int i = 0; i < place.Count && type >= 0; i++)
        {
            var projection = Code.Projections[place.First + i];
            var info = Code.Types[type];
            bool isOfRuntime = projection.Kind == ProjectionKind.Field && info.Kind == TypeKind.Owner && IsClass(info.Class, false) && (Code.Classes[info.Class].IsLock || Code.Classes[info.Class].IsThread);
            if (isOfRuntime)
            {
                return -1;
            }

            int before = type;
            type = -1;
            switch (projection.Kind)
            {
                case ProjectionKind.Referent:
                    if (info.Kind is TypeKind.SharedReference or TypeKind.ExclusiveReference)
                    {
                        type = info.Element;
                    }

                    break;
                case ProjectionKind.Field:
                    if (info.Kind is TypeKind.Owner or TypeKind.Struct or TypeKind.Shared && projection.Id >= 0 && projection.Id < Code.Classes[info.Class].FieldCount)
                    {
                        type = Code.Fields[Code.Classes[info.Class].FirstField + projection.Id].Type;
                    }

                    break;
                case ProjectionKind.Index:
                    if (info.Kind is TypeKind.Array or TypeKind.Slice or TypeKind.String)
                    {
                        type = info.Kind == TypeKind.String ? Char : info.Element;
                    }

                    break;
                case ProjectionKind.NonNull:
                    if (info.Kind == TypeKind.Nullable)
                    {
                        type = info.Element;
                    }

                    break;
                case ProjectionKind.As:
                    if (CanBe(before, projection.Id))
                    {
                        type = Code.TypeOfClass(TypeKind.Owner, projection.Id);
                    }

                    break;
            }
        }

        return type;
    }

    private int TypeOfOperand(int id, Use use)
    {
        var operand = Code.Operands[id];
        switch (operand.Kind)
        {
            case OperandKind.Copy:
                int copied = TypeOf(operand.Place);
                if (copied >= 0 && !Code.IsCopied(copied) && !(use == Use.Read && Code.IsCounted(copied)))
                {
                    Report($"copies {PlaceText(operand.Place)} of type {TypeText(copied)}");
                }

                return copied;
            case OperandKind.Move:
                return TypeOfMove(operand.Place.Root, use);
            case OperandKind.Integer:
                if (!Code.IsInteger(operand.Type) || !IsValue(operand.Type) || !IsInRange(operand))
                {
                    Report($"{operand.Value} is not a value of type {TypeText(operand.Type)}");
                    return -1;
                }

                return operand.Type;
            case OperandKind.Floating:
                if (Code.IsFloating(operand.Type) && IsValue(operand.Type) && (Code.KindOf(operand.Type) != TypeKind.Single || IsSingle(operand.Value)))
                {
                    return operand.Type;
                }

                break;
            case OperandKind.Bool:
                return Bool;
            case OperandKind.String:
            case OperandKind.LineEnd:
                return String;
            case OperandKind.Zero:
                if (Code.KindOf(operand.Type) == TypeKind.Struct && IsValue(operand.Type))
                {
                    return operand.Type;
                }

                break;
            case OperandKind.Null:
                if (Code.IsNullable(operand.Type) && IsValue(operand.Type))
                {
                    return operand.Type;
                }

                break;
        }

        Report("unknown operand");
        return -1;
    }

    private int TypeOfMove(int source, Use use)
    {
        if (use == Use.Read && IsLocal(source) && Code.IsCounted(TypeOfLocal(source)))
        {
            Report($"moves the share _{source} into an operation that only reads it, so nothing releases it");
            return -1;
        }

        int moved = TypeOf(Mir.Whole(source));
        if (moved >= 0 && !Code.IsReleased(moved) && !(use == Use.Argument && Code.IsReference(moved)))
        {
            Report($"_{source} is not {(use == Use.Argument ? "an owner, a string or a reference" : "an owner or a string")}");
        }

        // The compiler asks twice, so it reports a local that does not exist twice.
        return moved >= 0 ? moved : TypeOf(Mir.Whole(source));
    }

    private bool IsInRange(Operand constant)
    {
        int unused = 64 - Code.BitsOf(constant.Type);
        long truncated = Code.IsSigned(constant.Type)
            ? constant.Value << unused >> unused
            : (long)((ulong)constant.Value << unused >> unused);
        return truncated == constant.Value;
    }

    // Whether the bits of a double are those of a value that a float can have.
    private static bool IsSingle(long bits)
    {
        const long FractionMask = (1L << 52) - 1;
        long fraction = bits & FractionMask;
        int exponent = (int)((bits >> 52) & 0x7FF);
        if (exponent == 0x7FF || (exponent == 0 && fraction == 0))
        {
            return true;
        }

        // A float has 23 bits of fraction, and fewer below its smallest normal exponent.
        int power = exponent - 1023;
        int lost = power >= -126 ? 29 : 29 + (-126 - power);
        if (exponent == 0 || power > 127 || lost > 52)
        {
            return false;
        }

        return (fraction & ((1L << lost) - 1)) == 0;
    }

    private void RequireSource(int local, bool isNullable)
    {
        int type = TypeOf(Mir.Whole(local));
        if (type >= 0 && !(isNullable ? Code.IsNullable(type) : CanGetNull(type)))
        {
            Report($"_{local} is not {(isNullable ? "an owner or a string that can be null" : "an owner with an object, or a string")}");
        }
    }

    private int TypeOfRvalue(Rvalue value)
    {
        int first = value.FirstOperand;
        switch (value.Kind)
        {
            case RvalueKind.Use:
                return TypeOfOperand(first, Use.Store);

            case RvalueKind.Share:
                int shared = TypeOf(value.Place);
                if (shared >= 0 && !Code.IsShared(shared))
                {
                    Report($"shares {PlaceText(value.Place)} of type {TypeText(shared)}");
                }

                return shared;

            case RvalueKind.Join:
                if (value.PieceCount == 0)
                {
                    Report("joins nothing");
                }

                for (int i = 0; i < value.PieceCount; i++)
                {
                    VerifyPiece(Code.Pieces[value.FirstPiece + i]);
                }

                return String;

            case RvalueKind.Repeat:
                Expect("repeated value", Char, TypeOfOperand(first, Use.Read));
                Expect("number of characters", Int32, TypeOfOperand(first + 1, Use.Read));
                return String;

            case RvalueKind.Construct:
                return TypeOfConstruct(value);

            case RvalueKind.AllocateArray:
                Expect("array length", Int32, TypeOfOperand(first, Use.Read));
                if (IsElement(value.Type))
                {
                    return Code.TypeWith(TypeKind.Array, value.Type);
                }

                Report($"allocates an array of {TypeText(value.Type)}");
                return -1;

            case RvalueKind.NewArray:
                if (!IsElement(value.Type))
                {
                    Report($"creates an array of {TypeText(value.Type)}");
                    return -1;
                }

                for (int i = 0; i < value.OperandCount; i++)
                {
                    Expect("element", value.Type, TypeOfOperand(first + i, Use.Store));
                }

                return Code.TypeWith(TypeKind.Array, value.Type);

            case RvalueKind.LengthOf:
                int measured = TypeOf(value.Place);
                if (measured >= 0 && Code.KindOf(measured) is not (TypeKind.Array or TypeKind.String or TypeKind.Slice))
                {
                    Report($"length of {PlaceText(value.Place)} of type {TypeText(measured)}");
                }

                return Int32;

            case RvalueKind.ReadInput:
                return Int32;

            case RvalueKind.RandomSeed:
                return UInt64;

            case RvalueKind.SystemCall:
                return TypeOfSystemCall(value);

            case RvalueKind.OpenFile:
                Expect("path of a file", BytesType(), TypeOf(value.Place));
                return Int64;

            case RvalueKind.Transfer:
                Expect("handle", Int64, TypeOfOperand(first, Use.Read));
                Expect("buffer", BytesType(), TypeOf(value.Place));
                Expect("start", Int32, TypeOfOperand(first + 1, Use.Read));
                Expect("number of bytes", Int32, TypeOfOperand(first + 2, Use.Read));
                if (!value.Flag && IsLocal(value.Place.Root) && !IsMutable(value.Place))
                {
                    Report($"reads into {PlaceText(value.Place)}, which cannot be changed");
                }

                return Int32;

            case RvalueKind.Borrow:
                return TypeOfBorrow(value);

            case RvalueKind.BorrowRange:
                return TypeOfRange(value);

            case RvalueKind.ConstSlice:
                return TypeOfConstants(value);

            case RvalueKind.LendNull:
                if (!Code.IsNullable(value.Type) || !IsValue(value.Type))
                {
                    Report($"lends null of type {TypeText(value.Type)}");
                    return -1;
                }

                return Code.Reference(value.Type, value.Flag, true);

            case RvalueKind.Hold:
                int held = TypeOf(value.Place);
                if (held >= 0 && (!Code.IsOwner(held) || value.Place.Count != Code.WithoutNonNull(value.Place).Count))
                {
                    Report($"holds {PlaceText(value.Place)} of type {TypeText(held)}");
                }

                return Mir.HoldType;

            case RvalueKind.Take:
                int taken = TypeOf(value.Place);
                bool canBeTaken = taken >= 0 && ((Code.IsNullable(taken) && !Code.IsCounted(taken)) || Code.IsMovedStruct(taken));
                if (taken >= 0
                    && (!canBeTaken || value.Place.Count == 0 || !IsMutable(value.Place) || IsLentObject(value.Place) || HasIndex(value.Place)))
                {
                    Report($"takes {PlaceText(value.Place)} of type {TypeText(taken)}");
                }

                return taken;

            case RvalueKind.IsNull:
                int tested = TypeOf(value.Place);
                if (tested >= 0 && !Code.IsNullable(tested))
                {
                    Report($"compares {PlaceText(value.Place)} of type {TypeText(tested)} with null");
                }

                return Bool;

            case RvalueKind.Wrap:
                RequireSource(value.Place.Root, false);
                int wrapped = TypeOf(Mir.Whole(value.Place.Root));
                return wrapped < 0 ? -1 : Code.TypeWith(TypeKind.Nullable, wrapped);

            case RvalueKind.Unwrap:
                RequireSource(value.Place.Root, true);
                int nullable = TypeOf(Mir.Whole(value.Place.Root));
                return nullable >= 0 && Code.IsNullable(nullable) ? Code.ElementOf(nullable) : -1;

            case RvalueKind.IsClass:
                int looked = TypeOf(value.Place);
                if (looked >= 0 && !CanBe(Code.IsNullable(looked) ? Code.ElementOf(looked) : looked, value.Code))
                {
                    Report($"looks for class {value.Code} in {PlaceText(value.Place)} of type {TypeText(looked)}");
                }

                return Bool;

            case RvalueKind.Upcast:
                int own = TypeOf(Mir.Whole(value.Place.Root));
                int hidden = own < 0 ? -1 : AsInterface(own, value.Code);
                if (own >= 0 && hidden < 0)
                {
                    Report($"_{value.Place.Root} of type {TypeText(own)} cannot be behind interface {value.Code}");
                }

                return hidden;

            case RvalueKind.Downcast:
                int behind = TypeOf(Mir.Whole(value.Place.Root));
                if (behind < 0)
                {
                    return -1;
                }

                if (!CanBe(behind, value.Code))
                {
                    Report($"_{value.Place.Root} of type {TypeText(behind)} cannot be of class {value.Code}");
                    return -1;
                }

                return Code.TypeOfClass(TypeKind.Owner, value.Code);

            case RvalueKind.Convert:
                int converted = TypeOfOperand(first, Use.Read);
                if ((converted >= 0 && !Code.IsInteger(converted) && !Code.IsFloating(converted))
                    || (!Code.IsInteger(value.Type) && !Code.IsFloating(value.Type))
                    || !IsValue(value.Type)
                    || (value.Flag && !Code.IsInteger(value.Type)))
                {
                    Report($"converts {TypeText(converted)} to {TypeText(value.Type)}");
                    return -1;
                }

                return value.Type;

            case RvalueKind.Unary:
                int operand = TypeOfOperand(first, Use.Read);
                if (operand >= 0 && !IsValid((UnaryOperator)value.Code, operand))
                {
                    Report($"{Names.Of((UnaryOperator)value.Code)} of {TypeText(operand)}");
                    return -1;
                }

                return operand;

            case RvalueKind.Binary:
                return TypeOfBinary(value);
        }

        return -1;
    }

    private int TypeOfRange(Rvalue range)
    {
        for (int i = 0; i < range.OperandCount; i++)
        {
            Expect("position or length of a range", Int32, TypeOfOperand(range.FirstOperand + i, Use.Read));
        }

        int source = TypeOf(range.Place);
        if (source < 0)
        {
            return -1;
        }

        // Nothing can change the characters of a string.
        bool isText = source == String;
        if (!(isText || Code.KindOf(source) is TypeKind.Array or TypeKind.Slice) || (range.Flag && (isText || !IsMutable(range.Place))))
        {
            Report($"a range of {PlaceText(range.Place)} of type {TypeText(source)} cannot be borrowed");
            return -1;
        }

        int element = isText ? Char : Code.ElementOf(source);
        return Code.Span(element, range.Flag);
    }

    private int TypeOfConstants(Rvalue constant)
    {
        if (!IsElement(constant.Type) || (constant.Flag && constant.OperandCount > 0))
        {
            Report($"a constant slice of {TypeText(constant.Type)} that nothing can have");
            return -1;
        }

        for (int i = 0; i < constant.OperandCount; i++)
        {
            if (Code.Operands[constant.FirstOperand + i].Kind is not (OperandKind.Integer or OperandKind.Floating or OperandKind.Bool or OperandKind.String))
            {
                Report("a constant slice with an element that is not constant");
                return -1;
            }

            Expect("element", constant.Type, TypeOfOperand(constant.FirstOperand + i, Use.Read));
        }

        return Code.Span(constant.Type, constant.Flag);
    }

    // How long a text is in UTF-8. Half of a surrogate pair becomes a character of three bytes.
    public static int Bytes(string text)
    {
        int count = 0;
        for (int i = 0; i < text.Length; i++)
        {
            int unit = text[i];
            if (unit is >= 0xD800 and < 0xDC00 && i + 1 < text.Length && text[i + 1] >= 0xDC00 && text[i + 1] < 0xE000)
            {
                count += 4;
                i++;
            }
            else
            {
                count += unit < 0x80 ? 1 : unit < 0x800 ? 2 : 3;
            }
        }

        return count;
    }

    private int BytesType() => Code.TypeWith(TypeKind.Array, (int)TypeKind.Byte);

    private bool HasIndex(Place place)
    {
        for (int i = 0; i < place.Count; i++)
        {
            if (Code.Projections[place.First + i].Kind == ProjectionKind.Index)
            {
                return true;
            }
        }

        return false;
    }

    private int TypeOfBorrow(Rvalue borrow)
    {
        int referent = TypeOf(borrow.Place);
        if (referent < 0)
        {
            return -1;
        }

        bool isExclusive = borrow.Flag;
        if (!IsValue(referent)
            || IsCharacter(borrow.Place)
            || (isExclusive && !IsMutable(borrow.Place))
            || (borrow.IsWidened && ((isExclusive && !borrow.IsLent) || !CanGetNull(referent)))
            || (borrow.IsLent && !Code.IsOwner(referent))
            || (isExclusive && !borrow.IsLent && IsLentObject(borrow.Place)))
        {
            Report($"{PlaceText(borrow.Place)} cannot be borrowed");
            return -1;
        }

        if (borrow.Code >= 0)
        {
            int seen = AsInterface(referent, borrow.Code);
            if ((isExclusive && !borrow.IsLent) || seen < 0)
            {
                Report($"{PlaceText(borrow.Place)} of type {TypeText(referent)} cannot be borrowed as interface {borrow.Code}");
                return -1;
            }

            referent = seen;
        }

        int target = borrow.IsWidened ? Code.TypeWith(TypeKind.Nullable, referent) : referent;
        return Code.Reference(target, isExclusive, borrow.IsLent);
    }

    private int TypeOfSystemCall(Rvalue call)
    {
        var function = (SystemFunction)call.Code;
        int count = function switch
        {
            SystemFunction.Listen or SystemFunction.Connect => 3,
            SystemFunction.Accept or SystemFunction.ArgumentUnit or SystemFunction.VariableUnit or SystemFunction.AreUnitsEqual => 2,
            SystemFunction.LocalPort or SystemFunction.FinishWriting or SystemFunction.Exit => 1,
            _ => 0,
        };
        if (call.OperandCount != count)
        {
            Report($"unknown system function {Names.Of(function)}, or a wrong number of arguments");
            return -1;
        }

        for (int i = 0; i < count; i++)
        {
            int expected = i == 0 && function is SystemFunction.LocalPort or SystemFunction.Accept or SystemFunction.FinishWriting ? Int64 : Int32;
            int actual = TypeOfOperand(call.FirstOperand + i, Use.Read);
            if (IsDifferent(expected, actual))
            {
                Expect($"argument {i + 1} of {Names.Of(function)}", expected, actual);
            }
        }

        return Int64;
    }

    private void VerifyPiece(Piece piece)
    {
        int type = piece.Kind == PieceKind.Value ? -1 : TypeOf(piece.Characters);
        switch (piece.Kind)
        {
            case PieceKind.Value:
                int joined = TypeOfOperand(piece.FirstOperand, Use.Read);
                if (joined >= 0 && !IsWritable(joined))
                {
                    Report($"joins a value of type {TypeText(joined)}");
                }

                break;
            case PieceKind.Elements:
                if (type >= 0 && !IsCharacters(Code.IsNullable(type) ? Code.ElementOf(type) : type))
                {
                    Report($"joins the elements of {PlaceText(piece.Characters)} of type {TypeText(type)}");
                }

                break;
            case PieceKind.Slice:
                if (type >= 0 && type != String && !IsCharacters(type))
                {
                    Report($"joins a slice of {PlaceText(piece.Characters)} of type {TypeText(type)}");
                }

                Expect("start of a slice", Int32, TypeOfOperand(piece.FirstOperand, Use.Read));
                Expect("length of a slice", Int32, TypeOfOperand(piece.FirstOperand + 1, Use.Read));
                break;
        }
    }

    private bool IsCharacters(int type) => Code.KindOf(type) is TypeKind.Array or TypeKind.Slice && Code.ElementOf(type) == Char;

    private int TypeOfConstruct(Rvalue construct)
    {
        bool isStruct = IsClass(construct.Code, true);
        if (!isStruct && !IsClass(construct.Code, false))
        {
            Report($"creation of unknown class {construct.Code}");
            return -1;
        }

        var type = Code.Classes[construct.Code];
        if (type.IsThread)
        {
            Report($"creates a {Code.Strings[type.Name]} without a thread"); // Only a method that starts one has one.
            return -1;
        }

        if (type.IsInterface)
        {
            Report($"creation of an object of the interface {Code.Strings[type.Name]}");
            return -1;
        }

        if (construct.OperandCount != type.FieldCount)
        {
            Report($"wrong number of field values for {Code.Strings[type.Name]}");
            return -1;
        }

        for (int i = 0; i < type.FieldCount; i++)
        {
            var field = Code.Fields[type.FirstField + i];
            int actual = TypeOfOperand(construct.FirstOperand + i, Use.Store);
            if (IsDifferent(field.Type, actual))
            {
                Expect($"field {Code.Strings[field.Name]} of {Code.Strings[type.Name]}", field.Type, actual);
            }
        }

        return Code.TypeOfClass(isStruct ? TypeKind.Struct : type.IsShared ? TypeKind.Shared : TypeKind.Owner, type.Id);
    }

    private bool IsValid(UnaryOperator kind, int type) => kind switch
    {
        UnaryOperator.Negate => IsArithmetic(type) && type != UInt64 && type != (int)TypeKind.UInt32,
        UnaryOperator.NegateChecked => type == Int32 || type == Int64,
        UnaryOperator.Not => type == Bool,
        UnaryOperator.Complement => Code.IsInteger(type),
        _ => type == (int)TypeKind.Double,
    };

    // C# converts smaller integers to int first.
    private bool IsArithmetic(int type) => Code.IsFloating(type) || (Code.IsInteger(type) && Code.BitsOf(type) >= 32);

    // Whether two strings, or two shares of the same class, are compared. Each can be null.
    private bool AreComparable(int left, int right)
    {
        int first = Code.IsNullable(left) ? Code.ElementOf(left) : left;
        int second = Code.IsNullable(right) ? Code.ElementOf(right) : right;
        return Code.IsCounted(left) && Code.IsCounted(right) && first == second;
    }

    private int TypeOfBinary(Rvalue binary)
    {
        var kind = (BinaryOperator)binary.Code;
        int left = TypeOfOperand(binary.FirstOperand, Use.Read);
        int right = TypeOfOperand(binary.FirstOperand + 1, Use.Read);
        bool isShift = kind is BinaryOperator.ShiftLeft or BinaryOperator.ShiftRight or BinaryOperator.UnsignedShiftRight;
        int expected = isShift ? Int32 : left >= 0 && right >= 0 && AreComparable(left, right) ? right : left;
        if (IsDifferent(expected, right))
        {
            Expect(isShift ? "shift count" : $"{Names.Of(kind)} operands", expected, right);
        }

        if (left < 0 || right < 0)
        {
            return -1;
        }

        bool isValid = kind switch
        {
            BinaryOperator.Add or BinaryOperator.Subtract or BinaryOperator.Multiply or BinaryOperator.Divide or BinaryOperator.Remainder => IsArithmetic(left),
            BinaryOperator.AddChecked or BinaryOperator.SubtractChecked or BinaryOperator.MultiplyChecked => Code.IsInteger(left) && Code.BitsOf(left) >= 32,
            BinaryOperator.And or BinaryOperator.Or or BinaryOperator.Xor => Code.IsInteger(left) || left == Bool,
            BinaryOperator.ShiftLeft or BinaryOperator.ShiftRight or BinaryOperator.UnsignedShiftRight => Code.IsInteger(left) && Code.BitsOf(left) >= 32,
            BinaryOperator.Equal or BinaryOperator.NotEqual => Code.IsScalar(left) || Code.IsCounted(left),
            _ => Code.IsInteger(left) || Code.IsFloating(left),
        };
        if (!isValid)
        {
            Report($"{Names.Of(kind)} of {TypeText(left)}");
            return -1;
        }

        return kind is >= BinaryOperator.Equal and <= BinaryOperator.GreaterThanOrEqual ? Bool : left;
    }

    // Every local that can be copied is only read if it is initialized on every path. Only locals that some block reads
    // before writing them need a state for each block.
    private void VerifyReachabilityAndInitialization()
    {
        var slots = new int[_method.LocalCount];
        int count = FindSlots(ref slots);
        int blocks = _method.BlockCount;
        var isReached = new bool[blocks];
        var atEntry = new bool[blocks * count];
        for (int i = 1; i <= _method.ParameterCount; i++)
        {
            if (slots[i] >= 0)
            {
                atEntry[slots[i]] = true;
            }
        }

        isReached[0] = true;
        var state = new bool[count];
        var pending = new Queue<int>();
        pending.Enqueue(0);
        while (pending.TryDequeue(out int index))
        {
            Transfer(index, in atEntry, ref state, in slots, false);
            var block = Code.Blocks[_method.FirstBlock + index];
            for (int i = 0; i < Mir.SuccessorCount(block); i++)
            {
                int next = Mir.Successor(block, i);
                bool hasChanged = !isReached[next];
                for (int slot = 0; slot < count; slot++)
                {
                    bool before = atEntry[next * count + slot];
                    if (!isReached[next] || (before && !state[slot]))
                    {
                        atEntry[next * count + slot] = state[slot];
                        hasChanged = true;
                    }
                }

                isReached[next] = true;
                if (hasChanged)
                {
                    pending.Enqueue(next);
                }
            }
        }

        for (int i = 0; i < blocks; i++)
        {
            _block = i;
            if (isReached[i])
            {
                Transfer(i, in atEntry, ref state, in slots, true);
            }
            else
            {
                Report("unreachable block");
            }
        }
    }

    // Gives a number to each local that some block reads before it writes it, and -1 to the others. Returns how many there are.
    private int FindSlots(ref int[] slots)
    {
        var lastWrittenIn = new int[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            lastWrittenIn[i] = -1;
            slots[i] = -1;
        }

        int count = 0;
        for (int i = 0; i < _method.BlockCount; i++)
        {
            FindAccesses(Code.Blocks[_method.FirstBlock + i]);
            foreach (var access in _accesses)
            {
                if (access.IsWrite)
                {
                    lastWrittenIn[access.Local] = i;
                }
                else if (lastWrittenIn[access.Local] != i && slots[access.Local] < 0)
                {
                    slots[access.Local] = count;
                    count++;
                }
            }
        }

        return count;
    }

    private void Transfer(int index, in bool[] atEntry, ref bool[] state, in int[] slots, bool isReport)
    {
        for (int i = 0; i < state.Length; i++)
        {
            state[i] = atEntry[index * state.Length + i];
        }

        FindAccesses(Code.Blocks[_method.FirstBlock + index]);
        for (int i = 0; i < _accesses.Count; i++)
        {
            var access = _accesses[i];
            int slot = slots[access.Local];
            if (slot < 0)
            {
                continue;
            }

            if (access.IsWrite)
            {
                state[slot] = true;
            }
            else if (isReport && !state[slot])
            {
                Report($"_{access.Local} may be read before initialization");
            }
        }
    }

    // Every read and write of a local that can be copied, in the order in which they happen.
    private void FindAccesses(Block block)
    {
        _accesses.Clear();
        for (int i = 0; i < block.StatementCount; i++)
        {
            var statement = Code.Statements[block.FirstStatement + i];
            switch (statement.Kind)
            {
                case StatementKind.Assign:
                    FindReads(statement.Value);
                    FindWrites(statement.Place);
                    break;
                case StatementKind.Replace:
                    FindReads(statement.Value.FirstOperand, 1);
                    FindWrites(statement.Place);
                    break;
                case StatementKind.Split:
                    FindReads(statement.Value.FirstOperand, 1);
                    FindReads(statement.Place);
                    break;
                case StatementKind.Check:
                case StatementKind.Rebind:
                    FindReads(statement.Place);
                    break;
                case StatementKind.Write:
                    FindReads(statement.Value.FirstOperand, statement.Value.OperandCount);
                    break;
            }
        }

        FindReads(block.FirstOperand, block.OperandCount);
        if (block.Kind == TerminatorKind.Call && block.HasDestination)
        {
            FindWrites(block.Destination);
        }
        else if (block.Kind == TerminatorKind.Return && Code.IsCopied(_method.ReturnType))
        {
            _accesses.Add(new Access { Local = 0 });
        }
    }

    private void FindReads(Rvalue value)
    {
        for (int i = 0; i < value.PieceCount; i++)
        {
            var piece = Code.Pieces[value.FirstPiece + i];
            if (piece.Kind != PieceKind.Value)
            {
                FindReads(piece.Characters);
            }

            FindReads(piece.FirstOperand, piece.OperandCount);
        }

        FindReads(value.FirstOperand, value.OperandCount);
        switch (value.Kind)
        {
            case RvalueKind.Share:
            case RvalueKind.LengthOf:
            case RvalueKind.Borrow:
            case RvalueKind.Hold:
            case RvalueKind.Take:
            case RvalueKind.IsNull:
            case RvalueKind.IsClass:
            case RvalueKind.OpenFile:
            case RvalueKind.Transfer:
            case RvalueKind.BorrowRange:
                FindReads(value.Place);
                break;
        }
    }

    private void FindReads(int firstOperand, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var operand = Code.Operands[firstOperand + i];
            if (operand.Kind == OperandKind.Copy)
            {
                FindReads(operand.Place);
            }
        }
    }

    private void FindReads(Place place)
    {
        for (int i = 0; i < place.Count; i++)
        {
            var projection = Code.Projections[place.First + i];
            if (projection.Kind == ProjectionKind.Index)
            {
                _accesses.Add(new Access { Local = projection.Id });
            }
        }

        if (Code.IsCopied(TypeOfLocal(place.Root)))
        {
            _accesses.Add(new Access { Local = place.Root });
        }
    }

    // Writing a part of a struct needs the rest of it.
    private void FindWrites(Place place)
    {
        if (place.Count > 0)
        {
            FindReads(place);
        }
        else if (Code.IsCopied(TypeOfLocal(place.Root)))
        {
            _accesses.Add(new Access { Local = place.Root, IsWrite = true });
        }
    }
}
