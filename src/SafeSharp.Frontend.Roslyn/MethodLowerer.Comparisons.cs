using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>What compares and hashes values and objects, see ADR-0052.</summary>
internal sealed partial class MethodLowerer
{
    /// <summary>
    /// <c>CompareTo</c> or <c>Equals</c> of a number, char, bool, enum or string that generic code calls through the interface, or
    /// one of them of a tuple, or <c>Equals</c> of a record without its own.
    /// </summary>
    /// <param name="type">The type of the value. It has no method of the program for this.</param>
    private MirOperand LowerValueMethod(IOperation operation, IMethodSymbol method, IOperation instance, ImmutableArray<IArgumentOperation> arguments, ITypeSymbol type)
    {
        int mark = _open.Count;
        var valueType = ToMirType(type.WithNullableAnnotation(NullableAnnotation.None));
        Place left;
        if (valueType.IsText)
        {
            left = LowerIndexedText(instance, arguments.Select(a => a.Value));
            Check(left.WithoutNonNull(), instance);
        }
        else
        {
            left = LowerReceiver(instance, method, arguments);
        }

        var value = arguments[0].Value;
        Place right;
        if (!valueType.IsText)
        {
            right = LowerCopy(value);
        }
        else if (IsTextPlace(value) && !NullTest.IsNull(value))
        {
            right = LowerPlace(value);
        }
        else
        {
            right = new Place(ToLocal(LowerValue(value, MirType.Nullable(MirType.String)), MirType.Nullable(MirType.String)));
            _open.Add((right.Root, IsGuard: false));
        }

        EndGuards(mark);
        var result = method.Name == "CompareTo" ? CompareOrder(operation, left, right, type)
            : valueType.IsText ? Compare(MirBinaryOperator.Equal, new Place(Shared(left)), new Place(Shared(right)))
            : AreEqual(left, right, valueType, SpanOf(operation));

        EndTemporaries(mark);
        return result;

        LocalId Shared(Place text)
        {
            var type = MirType.Nullable(MirType.String);
            var share = ToLocal(ShareText(text), type);
            _open.Add((share, IsGuard: false));
            return share;
        }
    }

    /// <summary>What the compiler does instead of calling a method of <c>SafeSharp.Library.Values</c>.</summary>
    private MirOperand LowerValues(PlatformMethod method, IInvocationOperation invocation)
    {
        var type = _arguments.Apply(invocation.TargetMethod.TypeArguments[0]);
        var valueType = ToMirType(type);
        int mark = _open.Count;
        Place[] values = [.. invocation.Arguments.Select(a =>
        {
            var place = LowerPlace(a.Value);
            return method != PlatformMethod.IsNull && !valueType.IsNullable && TypeOf(place) is { IsNullable: true } ? place.NonNull(isTrusted: true) : place;
        })];
        var result = method switch
        {
            PlatformMethod.IsNull => IsMissing(values[0], valueType),
            PlatformMethod.IsNotANumber => valueType.IsFloating ? Compare(MirBinaryOperator.NotEqual, values[0], values[0]) : new MirOperand.ConstBool(false),
            PlatformMethod.HasOwnHash => new MirOperand.ConstBool(Comparisons.HasOwn(type, Comparisons.Equality)),
            PlatformMethod.IsNullableValue => new MirOperand.ConstBool(IsNullable(valueType)),
            PlatformMethod.CodeOf => LowerCode(invocation, values[0], type),
            PlatformMethod.Compare => CompareOrder(invocation, values[0], values[1], type),
            PlatformMethod.Hash => LowerHash(invocation, values[0], type),
            PlatformMethod.AreEqual when Comparisons.HasOwn(type, Comparisons.Equality) => AreOwnEqual(invocation, values[0], values[1], type),
            PlatformMethod.AreEqual => AreEqual(values[0], values[1], valueType),
            _ => throw Unexpected($"{method} for a value of type {type}"),
        };
        EndTemporaries(mark);
        return result;
    }

    /// <param name="left">Null only where <c>Introsort.Sink</c> does what .NET does: it calls the method of an object that is not there.</param>
    private MirOperand CompareOrder(IOperation operation, Place left, Place right, ITypeSymbol type)
    {
        if (Comparisons.HasOwn(type, Comparisons.Order))
        {
            return CallOwn(operation, Comparisons.DeclarationFor(type, Comparisons.Order), TypeOf(left) is { IsNullable: true } ? left.NonNull(isAsserted: true) : left, right, type); // Also with null, as .NET does when it sorts.
        }

        var valueType = ToMirType(type);
        if (valueType.IsNullable || IsNullable(valueType))
        {
            return CompareOptional(operation, left, right, valueType, type);
        }

        return SmallTypes.IsTuple(type) ? CompareTuples(operation, left, right, valueType) : CompareValues(operation, type, left, right);
    }

    /// <summary>The first elements that differ decide.</summary>
    private MirOperand CompareTuples(IOperation operation, Place left, Place right, MirType type)
    {
        var result = NewTemporary(MirType.Int32);
        var exit = NewBlock();
        var elements = SmallTypeOf(type)!.TypeArguments;
        for (int i = 0; i < elements.Length; i++)
        {
            var element = ElementType(type, i);
            Assign(result, new MirRvalue.Use(CompareOrder(operation, ElementOf(left, i, element), ElementOf(right, i, element), elements[i])));
            if (i < elements.Length - 1)
            {
                var next = NewBlock();
                Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, new MirRvalue.Binary(MirBinaryOperator.Equal, new MirOperand.Copy(result), MirOperand.ConstInt32(0))), next.Id, exit.Id));
                _current = next;
            }
        }

        GoTo(exit);
        _current = exit;
        return new MirOperand.Copy(result);
    }

    /// <summary>Null comes before every value, as in <c>Comparer&lt;T&gt;.Default</c>.</summary>
    private MirOperand CompareOptional(IOperation operation, Place left, Place right, MirType valueType, ITypeSymbol type)
    {
        var result = NewTemporary(MirType.Int32);
        var isMissing = NewBlock();
        var isThere = NewBlock();
        var areBoth = NewBlock();
        var exit = NewBlock();
        Terminate(new MirTerminator.CondBranch(IsMissing(left, TypeOf(left)!, SpanOf(operation)), isMissing.Id, isThere.Id));
        _current = isMissing;
        Terminate(new MirTerminator.CondBranch(IsMissing(right, TypeOf(right)!, SpanOf(operation)), Decided(0), Decided(-1)));
        _current = isThere;
        Terminate(new MirTerminator.CondBranch(IsMissing(right, TypeOf(right)!, SpanOf(operation)), Decided(1), areBoth.Id));
        _current = areBoth;
        bool isStored = IsNullable(valueType);
        var value = isStored ? SmallTypes.Underlying(type)! : type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        Assign(result, new MirRvalue.Use(CompareOrder(operation, Present(left), Present(right), value)));
        GoTo(exit);
        _current = exit;
        return new MirOperand.Copy(result);

        BlockId Decided(int order)
        {
            var block = NewBlock();
            block.Statements.Add(new MirStatement.Assign(result, new MirRvalue.Use(MirOperand.ConstInt32(order))));
            block.Terminator = new MirTerminator.Goto(exit.Id);
            return block.Id;
        }

        Place Present(Place place) => isStored ? StoredValue(place) : TypeOf(place) is { IsNullable: true } ? place.NonNull(isTrusted: true) : place;
    }

    /// <summary>As EqualityComparer&lt;T&gt;.Default of .NET, which does not call <c>Equals</c> if one of the objects is null.</summary>
    private MirOperand AreOwnEqual(IOperation operation, Place left, Place right, ITypeSymbol type)
    {
        var declaration = Comparisons.DeclarationFor(type, Comparisons.Equality);
        if (TypeOf(left) is not { IsNullable: true } && TypeOf(right) is not { IsNullable: true })
        {
            return CallOwn(operation, declaration, left, right, type);
        }

        var result = NewTemporary(MirType.Bool);
        var isMissing = NewBlock();
        var isThere = NewBlock();
        var areBoth = NewBlock();
        var isOne = NewBlock();
        var exit = NewBlock();
        Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, new MirRvalue.IsNull(left)), isMissing.Id, isThere.Id));
        _current = isMissing;
        Assign(result, new MirRvalue.IsNull(right));
        GoTo(exit);
        _current = isThere;
        Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, new MirRvalue.IsNull(right)), isOne.Id, areBoth.Id));
        _current = isOne;
        Assign(result, new MirRvalue.Use(new MirOperand.ConstBool(false)));
        GoTo(exit);
        _current = areBoth;
        Assign(result, new MirRvalue.Use(CallOwn(operation, declaration, left, right, type)));
        GoTo(exit);
        _current = exit;
        return new MirOperand.Copy(result);
    }

    private MirOperand LowerHash(IOperation operation, Place value, ITypeSymbol type)
    {
        var start = MirOperand.DefaultOf(MirType.UInt64);
        var valueType = ToMirType(type);
        if (!Comparisons.HasOwn(type, Comparisons.Equality))
        {
            return Hash(operation, start, value, valueType);
        }

        return Mix(start, ConvertTo(ConvertTo(CallOwnHash(operation, value, type), MirType.Int32, MirType.UInt32), MirType.UInt32, MirType.UInt64));
    }

    private MirOperand CallOwnHash(IOperation operation, Place value, ITypeSymbol type)
    {
        var own = Comparisons.OwnHash(type) ?? throw Unexpected($"a key of type '{type}' without a hash");
        return CallOwn(operation, ProgramSymbols.MemberOf((INamedTypeSymbol)type, own), value, argument: null, type);
    }

    /// <summary>What <c>value.GetHashCode()</c> returns on .NET, or zero for null.</summary>
    /// <param name="type">One for which <see cref="Comparisons.HasKnownCode"/> is true.</param>
    private MirOperand LowerCode(IOperation operation, Place value, ITypeSymbol type)
    {
        if (Comparisons.HasOwn(type, Comparisons.Equality))
        {
            return CallOwnHash(operation, value, type);
        }

        if (SubsetTypes.IsString(type))
        {
            return ConvertTo(Call(operation, StandardLibrary.TextHash, [ShareText(value)])!, MirType.UInt64, MirType.Int32);
        }

        if (SmallTypes.IsNullable(type))
        {
            var result = NewTemporary(MirType.Int32);
            var isThere = NewBlock();
            var exit = NewBlock();
            Assign(result, new MirRvalue.Use(MirOperand.ConstInt32(0)));
            Terminate(new MirTerminator.CondBranch(new MirOperand.Copy(HasValue(value)), isThere.Id, exit.Id));
            _current = isThere;
            Assign(result, new MirRvalue.Use(LowerCode(operation, StoredValue(value), SmallTypes.Underlying(type)!)));
            GoTo(exit);
            _current = exit;
            return new MirOperand.Copy(result);
        }

        if (SmallTypes.IsTuple(type))
        {
            var valueType = TypeOf(value)!;
            var hash = ((INamedTypeSymbol)type).TypeArguments.Select((e, i) => LowerCode(operation, ElementOf(value, i, ElementType(valueType, i)), e)).ToArray()
                .Aggregate(MirOperand.DefaultOf(MirType.UInt64), (h, c) => Call(operation, StandardLibrary.CodeMixer("Add"), [h, c])!);
            return Call(operation, StandardLibrary.CodeMixer("End"), [hash])!;
        }

        if (type is INamedTypeSymbol { IsRecord: true } record)
        {
            // What the official compiler generates.
            var code = SubsetTypes.InstanceFields(record).Select((f, i) => ConvertTo(LowerCode(operation, value.Field(new FieldId(i)), f.Type), MirType.Int32, MirType.UInt32)).ToArray()
                .Aggregate((sum, c) => Compute(MirBinaryOperator.Add, Compute(MirBinaryOperator.Multiply, sum, new MirOperand.ConstInteger(MirType.UInt32, 2_773_833_001)), c));
            return ConvertTo(code, MirType.UInt32, MirType.Int32);
        }

        var number = type is INamedTypeSymbol { TypeKind: TypeKind.Enum, EnumUnderlyingType: { } underlying } ? underlying : type;
        return Call(operation, StandardLibrary.FindCode(number), [new MirOperand.Copy(value)])!;

        MirOperand Compute(MirBinaryOperator @operator, MirOperand a, MirOperand b) => Evaluate(MirType.UInt32, new MirRvalue.Binary(@operator, a, b));
    }

    /// <summary>
    /// Calls <c>CompareTo</c>, <c>Equals</c> or <c>GetHashCode</c> of a type of the program. <see cref="InterfaceContracts"/> ensures that it
    /// changes nothing.
    /// </summary>
    /// <param name="method">Of the interface or the type.</param>
    /// <param name="value">Not null, or the program ends as in .NET.</param>
    private MirOperand CallOwn(IOperation operation, IMethodSymbol method, Place value, Place? argument, ITypeSymbol type)
    {
        type = type.WithNullableAnnotation(NullableAnnotation.None);
        method = MethodEffects.IsDeclaration(method) ? ProgramSymbols.FindImplementation(method, type) : method;
        value = TypeOf(value) is { IsNullable: true } ? value.NonNull(isTrusted: true) : value; // Still checked.
        var self = TypeOfThis(_symbols, type, isExclusive: false);
        ImmutableArray<MirOperand> arguments = [Evaluate(self, new MirRvalue.Borrow(value, IsExclusive: false, IsLent: self.IsLent))];
        if (argument is { } other)
        {
            var parameter = method.Parameters[0];
            var expected = ToMirType(parameter.Type, Comparisons.KindOf(parameter));
            arguments = arguments.Add(!expected.IsReference ? _symbols.IsShared(expected) ? Evaluate(expected, new MirRvalue.Share(other)) : new MirOperand.Copy(other)
                : Evaluate(expected, new MirRvalue.Borrow(other, IsExclusive: false, IsWidened: expected.Referent.IsNullable && TypeOf(other) is { IsNullable: false })));
        }

        return Call(operation, method, arguments, receiver: type)!;
    }

    /// <summary>Compares numbers, chars, bools, enums or strings with the method of the library.</summary>
    private MirOperand CompareValues(IOperation operation, ITypeSymbol type, Place left, Place right)
    {
        var method = StandardLibrary.FindOrder(type is INamedTypeSymbol { TypeKind: TypeKind.Enum, EnumUnderlyingType: { } underlying } ? underlying : type);
        return Call(operation, method, [ValueOf(left), ValueOf(right)])!;

        MirOperand ValueOf(Place value) => TypeOf(value) is { IsText: true } ? ShareText(value, SpanOf(operation)) : Duplicate(value, TypeOf(value)!, operation);
    }
}
