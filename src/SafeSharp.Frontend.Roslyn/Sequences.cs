using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// <c>IEnumerable&lt;T&gt;</c>, iterators, and types of the program that <c>foreach</c> can go through, see ADR-0053. A sequence is no
/// value in MIR. As for a delegate, the compiler always knows what it stands for.
/// </summary>
internal static class Sequences
{
    /// <summary>What to add to a message about a sequence in a place where it cannot be.</summary>
    public const string Places = "; an 'IEnumerable<T>' can only be what a 'foreach' goes through, the argument of a method, or the first value of a local variable; to return one, write a method with 'yield return'";

    /// <summary>Whether a type is <c>IEnumerable&lt;T&gt;</c>.</summary>
    public static bool IsSequence(ITypeSymbol? type) => type?.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T;

    private static bool IsEnumerator(ITypeSymbol? type) => type?.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerator_T;

    /// <summary>One of the interfaces of .NET for loops. The two without type arguments only come with the others.</summary>
    public static bool IsInterface(ITypeSymbol? type) => IsSequence(type) || IsEnumerator(type)
        || type?.SpecialType is SpecialType.System_Collections_IEnumerable or SpecialType.System_Collections_IEnumerator;

    /// <summary>Whether a type of the program can name one of them after its own name.</summary>
    public static bool CanImplement(INamedTypeSymbol declared, ITypeSymbol? type) =>
        IsSupported(type) || (IsEnumerator(type) && declared.TypeKind == TypeKind.Class && IsElement(((INamedTypeSymbol)type!).TypeArguments[0]));

    /// <summary>What a loop can lend or copy for one round.</summary>
    private static bool IsElement(ITypeSymbol type) => SubsetTypes.IsValue(type) && !SubsetTypes.IsMovedStruct(type) && !SubsetTypes.IsResource(type);

    public static bool IsSupported(ITypeSymbol? type) => IsSequence(type) && IsElement(ElementOf(type)!);

    /// <summary>The element type of a sequence, of an enumerator, or of a type of the program with one. Null for anything else.</summary>
    public static ITypeSymbol? ElementOf(ITypeSymbol? type) => IsSequence(type) || IsEnumerator(type)
        ? ((INamedTypeSymbol)type!).TypeArguments[0]
        : FindOwn(type) is { } own ? own.IsIterator ? ElementOf(own.GetEnumerator.ReturnType) : own.Current.Type : null;

    /// <summary>Whether a method has <c>yield</c> in its code. A lambda cannot.</summary>
    public static bool IsIterator(IMethodSymbol method) => method.OriginalDefinition is { IsImplicitlyDeclared: false, DeclaringSyntaxReferences: [var declaration] } definition
        && (IsSequence(definition.ReturnType) || IsEnumerator(definition.ReturnType))
        && declaration.GetSyntax() is var code && code.DescendantNodes(n => n == code || n is not (LambdaExpressionSyntax or AnonymousMethodExpressionSyntax or LocalFunctionStatementSyntax)).Any(n => n is YieldStatementSyntax);

    /// <summary>Why a method that returns a sequence is not supported, or null.</summary>
    public static string? RejectResult(IMethodSymbol method)
    {
        string type = method.ReturnType.ToDisplayString();
        return IsIterator(method) && method is { MethodKind: MethodKind.Ordinary or MethodKind.PropertyGet, ContainingType.TypeKind: TypeKind.Interface } ? $"the iterator '{method.Name}' in an interface; write a static method with a parameter for the object"
            : !IsIterator(method) ? $"return type '{type}' of a method without 'yield'{(IsEnumerator(method.ReturnType) ? "; write the loop with 'yield return' here, or return the class of the enumerator" : Places)}"
            : !IsElement(ElementOf(method.ReturnType)!) ? $"elements of type '{ElementOf(method.ReturnType)!.ToDisplayString()}'{SubsetTypes.ReasonOf(ElementOf(method.ReturnType))}"
            : method.RefKind != RefKind.None || method.MethodKind is not (MethodKind.Ordinary or MethodKind.PropertyGet or MethodKind.LocalFunction) ? $"this form of iterator '{method.Name}'"
            : IsEnumerator(method.ReturnType) && !IsGetEnumerator(method) ? $"an iterator that returns '{type}'; only 'GetEnumerator()' can, so return 'IEnumerable<{ElementOf(method.ReturnType)!.ToDisplayString()}>'"
            : null;
    }

    private static bool IsGetEnumerator(IMethodSymbol method) =>
        method is { Name: "GetEnumerator", IsStatic: false, IsGenericMethod: false, Parameters.IsEmpty: true, MethodKind: MethodKind.Ordinary, DeclaredAccessibility: Accessibility.Public };

    /// <summary>How <c>foreach</c> goes through a type of the program, by the pattern of C#.</summary>
    /// <param name="MoveNext">Null for an iterator, as <paramref name="Current"/>.</param>
    public sealed record OwnLoop(IMethodSymbol GetEnumerator, IMethodSymbol? MoveNext, IPropertySymbol? CurrentOrNull)
    {
        public bool IsIterator => MoveNext is null;

        public IPropertySymbol Current => CurrentOrNull!;

        public ITypeSymbol Enumerator => GetEnumerator.ReturnType;
    }

    /// <param name="type">With type arguments. Null is the result for everything that the pattern does not fit.</param>
    public static OwnLoop? FindOwn(ITypeSymbol? type)
    {
        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } || !SubsetTypes.IsDeclaredHere(type)
            || type.GetMembers("GetEnumerator").OfType<IMethodSymbol>().SingleOrDefault(IsGetEnumerator) is not { } start)
        {
            return null;
        }

        if (IsIterator(start))
        {
            return new OwnLoop(start, null, null);
        }

        return start.ReturnType is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } enumerator && SubsetTypes.IsDeclaredHere(enumerator)
                && enumerator.GetMembers("MoveNext").OfType<IMethodSymbol>().SingleOrDefault(m => m is { IsStatic: false, IsGenericMethod: false, Parameters.IsEmpty: true, DeclaredAccessibility: Accessibility.Public }) is { ReturnType.SpecialType: SpecialType.System_Boolean } next
                && enumerator.GetMembers("Current").OfType<IPropertySymbol>().SingleOrDefault() is { IsStatic: false, DeclaredAccessibility: Accessibility.Public, GetMethod: { } } current
            ? new OwnLoop(start, next, current)
            : null;
    }

    /// <summary>The call of an iterator, or null.</summary>
    public static (IMethodSymbol Method, IOperation? Instance, ImmutableArray<IArgumentOperation> Arguments)? CallOf(IOperation value) => value switch
    {
        IInvocationOperation { TargetMethod: var method } call when IsIterator(ProgramSymbols.Implementation(method)) => (ProgramSymbols.Implementation(method), call.Instance, call.Arguments),
        IPropertyReferenceOperation { Property: { IsIndexer: false, GetMethod: { } getter } } read when IsIterator(getter) => (getter, read.Instance, []),
        _ => null,
    };

    /// <summary>
    /// The array, string, collection or object that a conversion makes a sequence of, or null. The items are the name of the library for
    /// what the loop gets of each element.
    /// </summary>
    public static (IOperation Collection, string Items)? CollectionOf(IOperation value)
    {
        if (value is not IConversionOperation { IsImplicit: true, OperatorMethod: null, Operand: var operand } || !IsSequence(value.Type) || IsSequence(operand.Type))
        {
            return null;
        }

        return operand is IPropertyReferenceOperation { Instance: { } owner, Property.Name: var name and ("Keys" or "Values") } && StandardLibrary.FindClass(owner.Type) is { Name: "Dictionary" or "SortedDictionary" }
            ? (owner, name == "Keys" ? "KeyAt" : "ValueAt")
            : (operand, "ItemAt");
    }

    /// <summary>Whether a variable stands for the elements of a sequence, in a loop.</summary>
    public static bool IsElementVariable(ILocalSymbol variable) => variable.DeclaringSyntaxReferences is [var declaration]
        && declaration.GetSyntax() is ForEachStatementSyntax;

    /// <summary>The sequence behind conversions to the same type.</summary>
    public static IOperation Unwrap(IOperation value)
    {
        while (value is IConversionOperation { IsImplicit: true, OperatorMethod: null, Operand: var operand } && IsSequence(operand.Type))
        {
            value = operand;
        }

        return value;
    }

    /// <summary>
    /// Why an expression that is a sequence is not supported, or null. The operand of a conversion, the object and the arguments are
    /// validated on their own.
    /// </summary>
    public static string? Reject(IOperation value)
    {
        string type = value.Type!.ToDisplayString();
        if (!IsSupported(value.Type))
        {
            return $"type '{type}'{(ElementOf(value.Type) is { } element ? SubsetTypes.ReasonOf(element) : "")}";
        }

        var whole = value;
        while (whole.Parent is IConversionOperation { IsImplicit: true } or IParenthesizedOperation)
        {
            whole = whole.Parent;
        }

        bool isPlace = whole.Parent is IForEachLoopOperation or IVariableInitializerOperation { Parent: IVariableDeclaratorOperation }
            || (whole.Parent is IArgumentOperation { Parameter.Type: var expected } && IsSequence(expected));
        if (!isPlace)
        {
            return $"{(value is IAssignmentOperation ? "assignment of a sequence" : $"a '{type}' here")}{Places}";
        }

        if (value is ILocalReferenceOperation or IParameterReferenceOperation || CallOf(value) is not null)
        {
            return null;
        }

        if (value is IConversionOperation { IsImplicit: true, OperatorMethod: null, Operand: var operand } && IsSequence(operand.Type))
        {
            return InstanceComparer.AreSame(operand.Type, value.Type) ? null : $"conversion from '{operand.Type!.ToDisplayString()}' to '{type}'";
        }

        if (CollectionOf(value) is not var (collection, items))
        {
            return $"this expression as an '{type}'{(value is IInvocationOperation { TargetMethod: var called } && DiagnosticSink.IsOfLinq(called) ? "; LINQ is not supported, so write a loop, or an iterator with 'yield return'" : Places)}";
        }

        var given = collection.Type switch
        {
            IArrayTypeSymbol array when SubsetTypes.IsArray(array) => array.ElementType,
            { SpecialType: SpecialType.System_String } => ElementOf(value.Type),
            _ when StandardLibrary.FindClass(collection.Type) is { } found && StandardLibrary.FindLoopMembers(found, items) is { End: not null, ItemsAt: [{ } itemAt] } =>
                StandardLibrary.RejectElements(itemAt.ContainingType, itemAt) is null ? itemAt.ReturnType : null,
            _ => ElementOf(collection.Type),
        };
        return given is not null && InstanceComparer.AreSame(StandardLibrary.FindStruct(given) ?? given, StandardLibrary.FindStruct(ElementOf(value.Type)!) ?? ElementOf(value.Type)) ? null
            : $"'{collection.Type?.ToDisplayString() ?? "null"}' as an '{type}'{(given is null ? "" : "; its elements must have exactly this type")}";
    }

    /// <summary>
    /// The methods of the program that a loop calls, or that a sequence of an object will call, with that object. The effects of an
    /// iterator belong to the method with the loop.
    /// </summary>
    public static IEnumerable<(IMethodSymbol Method, IOperation? Receiver)> CalledBy(IOperation operation)
    {
        var source = operation switch
        {
            IForEachLoopOperation loop => LoopSource.Of(loop).Collection,
            _ => CollectionOf(operation)?.Collection,
        };
        if (FindOwn(source?.Type) is not { } own)
        {
            yield break;
        }

        yield return (own.GetEnumerator, source);
        if (!own.IsIterator)
        {
            yield return (own.MoveNext!, null);
            yield return (own.Current.GetMethod!, null);
        }
    }

    /// <summary>
    /// Whether nothing can call a member of a type of the program: one that C# requires for the interfaces without type arguments, and one
    /// for <c>IEnumerable&lt;T&gt;</c> that only calls the public method. A loop over an <c>IEnumerable&lt;T&gt;</c> does call
    /// <c>IEnumerator.MoveNext()</c>, see <see cref="IsOtherMoveNext"/>.
    /// </summary>
    public static bool IsUnused(ISymbol member) => member switch
    {
        IMethodSymbol { AssociatedSymbol: IPropertySymbol property } => IsUnused(property),
        IPropertySymbol { ExplicitInterfaceImplementations: [{ ContainingType.SpecialType: SpecialType.System_Collections_IEnumerator }] } => true,
        IMethodSymbol { ExplicitInterfaceImplementations: [{ ContainingType: var type }] } method =>
            type.SpecialType == SpecialType.System_Collections_IEnumerable
                || (type.SpecialType == SpecialType.System_Collections_IEnumerator && !IsOtherMoveNext(method)) || (IsSequence(type) && OnlyCallsPublic(method)),
        _ => false,
    };

    /// <summary>Whether a method would be the <c>MoveNext</c> of loops over an <c>IEnumerable&lt;T&gt;</c>, but not of those over the type itself.</summary>
    public static bool IsOtherMoveNext(ISymbol? member) => member is IMethodSymbol { ExplicitInterfaceImplementations: [{ Name: "MoveNext", ContainingType.SpecialType: SpecialType.System_Collections_IEnumerator }] };

    private static bool OnlyCallsPublic(IMethodSymbol method)
    {
        return method.DeclaringSyntaxReferences[0].GetSyntax() is MethodDeclarationSyntax syntax
            && (syntax.ExpressionBody?.Expression ?? (syntax.Body?.Statements is [ReturnStatementSyntax { Expression: { } returned }] ? returned : null)) is InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0, Expression: var called }
            && called is IdentifierNameSyntax { Identifier.ValueText: "GetEnumerator" } or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax { Identifier.ValueText: "GetEnumerator" } }
            && FindOwn(method.ContainingType) is not null;
    }

    /// <summary>Whether what C# calls in a loop is what <see cref="FindOwn"/> found.</summary>
    public static bool IsAsInCSharp(IForEachLoopOperation loop, OwnLoop own)
    {
        var info = loop.SemanticModel!.GetForEachStatementInfo((CommonForEachStatementSyntax)loop.Syntax);
        bool isDisposed = SubsetTypes.IsOwnDisposable(own.Enumerator);
        return SymbolEqualityComparer.Default.Equals(info.GetEnumeratorMethod, own.GetEnumerator)
            && (own.IsIterator || (SymbolEqualityComparer.Default.Equals(info.MoveNextMethod, own.MoveNext)
                && SymbolEqualityComparer.Default.Equals(info.CurrentProperty, own.Current)
                && info.DisposeMethod is not null == isDisposed));
    }
}
