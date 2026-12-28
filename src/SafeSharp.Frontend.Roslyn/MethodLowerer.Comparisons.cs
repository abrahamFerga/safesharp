using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>What compares and hashes values and objects, see ADR-0052.</summary>
internal sealed partial class MethodLowerer
{
    /// <summary>
    /// <c>CompareTo</c>, <c>Equals</c> or <c>GetHashCode</c> of a number, char, bool or string, called on it or, in generic code, through
    /// the interface.
    /// </summary>
    /// <param name="type">The type of the value, never one of the program.</param>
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

        MirOperand result;
        if (method.Name == nameof(GetHashCode))
        {
            result = CallForValue(operation, "Hash", type, [left]);
        }
        else
        {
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
            result = method.Name == "CompareTo" ? CallForValue(operation, "Compare", type, [left, right])
                : valueType.IsText ? Compare(MirBinaryOperator.Equal, new Place(Shared(left)), new Place(Shared(right)))
                : AreEqual(left, right, valueType);
        }

        EndTemporaries(mark);
        return result;

        LocalId Shared(Place text)
        {
            var type = MirType.Nullable(MirType.String);
            var share = ToLocal(ShareText(text, TypeOf(text)!), type);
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
            PlatformMethod.IsNull => valueType.IsNullable ? Evaluate(MirType.Bool, new MirRvalue.IsNull(values[0])) : new MirOperand.ConstBool(false),
            PlatformMethod.IsNotANumber => valueType.IsFloating ? Compare(MirBinaryOperator.NotEqual, values[0], values[0]) : new MirOperand.ConstBool(false),
            PlatformMethod.HasOwnHash => new MirOperand.ConstBool(Comparisons.HasOwn(type, Comparisons.Equality)),
            PlatformMethod.Compare => CompareOrder(invocation, values[0], values[1], type),
            PlatformMethod.Hash => LowerHash(invocation, values[0], type),
            PlatformMethod.AreEqual when Comparisons.HasOwn(type, Comparisons.Equality) => AreOwnEqual(invocation, values[0], values[1], type),
            PlatformMethod.AreEqual => AreEqual(values[0], values[1], valueType),
            _ => throw Unexpected($"{method} for a value of type {type}"),
        };
        EndTemporaries(mark);
        return result;
    }

    /// <param name="left">Not null.</param>
    private MirOperand CompareOrder(IOperation operation, Place left, Place right, ITypeSymbol type)
    {
        if (!Comparisons.HasOwn(type, Comparisons.Order))
        {
            return CallForValue(operation, "Compare", type, [left, right]);
        }

        return CallOwn(operation, Comparisons.DeclarationFor(type, Comparisons.Order), left, right, type);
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

        var own = Comparisons.OwnHash(type) ?? throw Unexpected($"a key of type '{type}' without a hash");
        var hash = CallOwn(operation, ProgramSymbols.MemberOf((INamedTypeSymbol)type, own), value, argument: null, type);
        return Mix(start, ConvertTo(ConvertTo(hash, MirType.Int32, MirType.UInt32), MirType.UInt32, MirType.UInt64));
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

    /// <summary>Calls the method of <c>SafeSharp.Library.BuiltIn</c> for a number, char, bool, enum or string.</summary>
    private MirOperand CallForValue(IOperation operation, string name, ITypeSymbol type, Place[] values)
    {
        var special = type is INamedTypeSymbol { TypeKind: TypeKind.Enum, EnumUnderlyingType: { } underlying } ? underlying.SpecialType : type.SpecialType;
        return Call(operation, StandardLibrary.FindForValue(name, special), [.. values.Select(v => TypeOf(v) is { IsText: true } text ? ShareText(v, text) : new MirOperand.Copy(v))])!;
    }
}
