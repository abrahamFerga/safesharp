using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

internal sealed partial class MethodLowerer
{
    /// <summary>An access to a property or indexer, for which C# evaluates the object and the arguments only once.</summary>
    /// <param name="Property">With type arguments, not type parameters.</param>
    private readonly record struct PropertyAccess(
        IPropertySymbol Property,
        IOperation Instance,
        Place Object,
        ImmutableArray<MirOperand> Arguments);

    /// <param name="target">A method or constructor of the program, as the operation refers to it.</param>
    private MirOperand? LowerCall(IOperation operation, IMethodSymbol target, IOperation? instance, ImmutableArray<IArgumentOperation> arguments)
    {
        int mark = _open.Count;
        var method = _arguments.Apply(target);
        Place? receiver = instance is null ? null : LowerReceiver(instance, method, arguments);
        var values = LowerArguments(arguments, method);
        EndGuards(mark);
        if (receiver is { } place)
        {
            values = values.Insert(0, BorrowReceiver(place, method, instance!));
        }

        var result = Call(operation, method, values);
        EndTemporaries(mark);
        return result;
    }

    private MirOperand LowerPropertyRead(IPropertyReferenceOperation reference)
    {
        int mark = _open.Count;
        var access = PrepareAccess(reference, value: null);
        EndGuards(mark);
        var value = CallAccessor(access, access.Property.GetMethod!)!;
        EndTemporaries(mark);
        return value;
    }

    /// <param name="value">The assigned expression, which is evaluated after this.</param>
    private PropertyAccess PrepareAccess(IPropertyReferenceOperation reference, IOperation? value)
    {
        var property = _arguments.Apply(reference.Property);
        var instance = reference.Instance ?? throw Unexpected("a static property");
        var accessor = (value is null ? property.GetMethod : property.SetMethod) ?? property.SetMethod!;
        IEnumerable<IOperation> following = value is null ? reference.Arguments : [.. reference.Arguments, value];
        var place = LowerReceiver(instance, accessor, following);
        return new PropertyAccess(property, instance, place, LowerArguments(reference.Arguments, accessor));
    }

    /// <param name="assigned">For a set accessor, the new value.</param>
    private MirOperand? CallAccessor(PropertyAccess access, IMethodSymbol accessor, params ReadOnlySpan<MirOperand> assigned) =>
        Call(access.Instance, accessor, [BorrowReceiver(access.Object, accessor, access.Instance), .. access.Arguments, .. assigned]);

    private MirOperand? Call(IOperation operation, IMethodSymbol method, ImmutableArray<MirOperand> arguments)
    {
        var returnType = _symbols.ToMirType(method.MethodKind == MethodKind.Constructor ? method.ContainingType : method.ReturnType);
        Place? destination = returnType == MirType.Void ? null : NewTemporary(returnType);
        var next = NewBlock();
        Terminate(new MirTerminator.Call(_symbols.GetMethod(method), arguments, destination, next.Id, SpanOf(operation)));
        _current = next;
        return destination is { } place ? Read(place, returnType) : null;
    }

    /// <summary>
    /// Evaluates the object that a method is called on. It is only borrowed at the call, so the arguments can still use
    /// it, as in Rust.
    /// </summary>
    private Place LowerReceiver(IOperation instance, IMethodSymbol method, IEnumerable<IOperation> following)
    {
        if (TypeOf(instance).IsCopy && (!IsPlace(instance) || (_symbols.Effects.IsExclusive(method) && IsReadOnly(instance))))
        {
            // C# also copies a struct in a read-only variable, unless the method promises that it does not change it.
            // For a method that does not, the copy makes no difference.
            return LowerCopy(instance);
        }

        var place = LowerObject(instance);
        if (following.Any())
        {
            Check(place.WithoutNonNull(), instance);
        }

        Guard(place, instance, isItself: true, following);
        return place;
    }

    private MirOperand BorrowReceiver(Place receiver, IMethodSymbol method, IOperation instance)
    {
        bool isExclusive = _symbols.Effects.IsExclusive(method);
        if (isExclusive)
        {
            RequireWritable(receiver, instance);
        }

        var type = MirType.Reference(_symbols.ToMirType(method.ContainingType), isExclusive);
        return Evaluate(type, new MirRvalue.Borrow(receiver, isExclusive), SpanOf(instance));
    }

    /// <summary>
    /// Whether the official compiler protects a place from the methods that are called on it. For the variable of a
    /// foreach loop, it only protects the fields, not the variable itself.
    /// </summary>
    private bool IsReadOnly(IOperation place) => place switch
    {
        ILocalReferenceOperation { Local: var local } => local.RefKind == RefKind.In,
        IParameterReferenceOperation { Parameter: var parameter } => parameter.RefKind == RefKind.In,
        IInstanceReferenceOperation => _method is { IsReadOnly: true, ContainingType.TypeKind: TypeKind.Struct },
        IFieldReferenceOperation { Instance: { } container, Field: var field } =>
            (field.IsReadOnly && !(_method is { MethodKind: MethodKind.Constructor } or { IsInitOnly: true } && container is IInstanceReferenceOperation))
                || (container.Type?.TypeKind == TypeKind.Struct
                    && (IsReadOnly(container) || container is ILocalReferenceOperation { Local.IsForEach: true })),
        _ => false,
    };

    /// <summary>Evaluates arguments in the order of the source, and returns them in the order of the parameters.</summary>
    /// <param name="method">With type arguments, not type parameters.</param>
    private ImmutableArray<MirOperand> LowerArguments(ImmutableArray<IArgumentOperation> arguments, IMethodSymbol method)
    {
        var values = new MirOperand[arguments.Length];
        foreach (var argument in arguments)
        {
            int position = (argument.Parameter ?? throw Unexpected("an argument without a parameter")).Ordinal;
            values[position] = LowerArgument(argument.Value, ToMirType(method.Parameters[position].Type, method.Parameters[position].RefKind));
        }

        return [.. values];
    }

    private MirOperand LowerArgument(IOperation value, MirType type)
    {
        if (!type.IsReference)
        {
            return LowerValue(value, type);
        }

        if (value is not (IDiscardOperation or IDeclarationExpressionOperation))
        {
            return Evaluate(type, LowerBorrow(value, type), SpanOf(value));
        }

        // An out argument. C# does not allow reading it before the call assigns it.
        var variable = value is IDeclarationExpressionOperation { Expression: ILocalReferenceOperation { Local: var local } }
            ? new Place(DeclareVariable(local, type.Referent, MirLocalKind.User))
            : NewTemporary(type.Referent);
        Assign(variable, new MirRvalue.Use(InitialValue(type.Referent)));
        return Evaluate(type, new MirRvalue.Borrow(variable, IsExclusive: true), SpanOf(value));
    }

    private MirOperand? LowerPlatformCall(PlatformMethod method, IInvocationOperation invocation)
    {
        switch (method)
        {
            case PlatformMethod.Write or PlatformMethod.WriteLine:
                // C# builds the whole text before it writes any of it.
                foreach (var part in invocation.Arguments.SelectMany(a => LowerText(a.Value)).ToArray())
                {
                    Write(part);
                }

                if (method == PlatformMethod.WriteLine)
                {
                    Write(new MirOperand.ConstString("\r\n")); // As .NET does on the only target, Windows.
                }

                return null;

            case PlatformMethod.Read:
                return Evaluate(MirType.Int32, new MirRvalue.ReadInput());

            case PlatformMethod.SquareRoot:
                return Evaluate(MirType.Double, new MirRvalue.Unary(MirUnaryOperator.SquareRoot, LowerValue(invocation.Arguments[0].Value)));

            default:
                throw Unexpected($"platform method {method}");
        }
    }

    private void Write(MirOperand value) => _current.Statements.Add(new MirStatement.Write(value));

    private IEnumerable<MirOperand> LowerText(IOperation text)
    {
        if (text is not IInterpolatedStringOperation { ConstantValue.HasValue: false } interpolated)
        {
            return [LowerValue(text)];
        }

        return interpolated.Parts.Select(part =>
        {
            var value = part switch
            {
                IInterpolatedStringTextOperation { Text: var literal } => literal,
                IInterpolationOperation { Expression: var expression } => expression,
                _ => throw Unexpected($"{part.Kind} in an interpolated string"),
            };
            var type = TypeOf(value);
            return ConvertTo(LowerValue(value), type, type == MirType.Char ? type : Promote(type));
        });
    }
}
