using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Which delegates belong to the subset, and where they can be, see ADR-0049.</summary>
internal static class Delegates
{
    /// <summary>What to add to a message about a delegate in a place where it cannot be.</summary>
    public const string Places = "; a delegate can only be the argument of a method or the first value of a local variable, and be called or passed on from there";

    public static bool IsDelegate(ITypeSymbol? type) => type?.TypeKind == TypeKind.Delegate;

    /// <summary>Whether a variable of a type is no value in MIR, but stands for something that the compiler knows: a delegate or a sequence.</summary>
    public static bool IsShaped(ITypeSymbol? type) => IsDelegate(type) || Sequences.IsSequence(type);

    /// <summary>
    /// A delegate of the program, or one of those of .NET that say nothing but their parameters and result. All of these must be possible
    /// for a method, and none can be a delegate.
    /// </summary>
    public static bool IsSupported(ITypeSymbol? type) => type is INamedTypeSymbol { TypeKind: TypeKind.Delegate, ContainingType: null, IsFileLocal: false, DelegateInvokeMethod: { RefKind: RefKind.None } invoke } named
        && (SubsetTypes.IsDeclaredHere(type) || IsOfSystem(named, "Func", "Action", "Comparison", "Predicate"))
        && (invoke.ReturnsVoid || SubsetTypes.IsValue(invoke.ReturnType))
        && invoke.Parameters.All(p => !p.HasExplicitDefaultValue && !IsDelegate(p.Type) && !SpanTypes.HasForm(p.Type) && SubsetOperationValidator.RejectParameter(p) is null);

    /// <summary>What to add to a message about a delegate that is not supported because of a span, or nothing.</summary>
    public static string ReasonOf(ITypeSymbol? type) =>
        type is INamedTypeSymbol { DelegateInvokeMethod: { } invoke } && invoke.Parameters.Select(p => p.Type).Append(invoke.ReturnType).Any(SpanTypes.HasForm)
            ? "; a delegate cannot take or give a span, so let it take the array with 'in' or 'ref', and the start and length"
            : "";

    private static bool IsOfSystem(INamedTypeSymbol type, params ReadOnlySpan<string> names) =>
        names.Contains(type.Name) && type is { ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true }, DeclaringSyntaxReferences.IsEmpty: true };

    /// <summary>
    /// Whether the parameters of a delegate only lend their objects, shared. The contract of these two is to look at their arguments, and
    /// nobody could sort a list of objects that each comparison takes.
    /// </summary>
    public static bool Lends(ITypeSymbol? type) => type is INamedTypeSymbol named && IsOfSystem(named, "Comparison", "Predicate");

    public static bool IsCall(IOperation operation) => operation is IInvocationOperation { TargetMethod.MethodKind: MethodKind.DelegateInvoke };

    /// <summary>Whether an argument stays with its owner, because the delegate that gets it only borrows it.</summary>
    public static bool IsLentTo(IArgumentOperation argument) => argument is { Parameter.RefKind: RefKind.None, Parent: IInvocationOperation call } && IsCall(call) && Lends(call.TargetMethod.ContainingType);

    /// <summary>The parameters that are delegates or sequences, in their order.</summary>
    public static IEnumerable<IParameterSymbol> ParametersOf(IMethodSymbol method) => method.Parameters.Where(p => IsShaped(p.Type));

    /// <summary>The variable that a delegate is read from, or null if it is a new one.</summary>
    public static ISymbol? VariableOf(IOperation value) => value switch
    {
        ILocalReferenceOperation local => local.Local,
        IParameterReferenceOperation parameter => parameter.Parameter,
        _ => null,
    };
}

/// <summary>A variable of the surrounding code that a lambda uses.</summary>
/// <param name="Variable">Null for <c>this</c>. Also a field of <c>this</c>, if the lambda uses only those.</param>
/// <param name="Type">The type of the reference to it. The lambda gets one for each captured variable.</param>
internal readonly record struct CapturedVariable(ISymbol? Variable, MirType Type);

/// <summary>
/// Which code a delegate calls, and what it borrows. This is always known, so a delegate is no value in MIR: a variable or parameter of
/// this shape is one reference for each part of <see cref="Environment"/>, see ADR-0049. Two shapes of <see cref="ProgramSymbols"/> are
/// the same object if they are equal.
/// </summary>
internal sealed class DelegateShape
{
    /// <summary>The type of the delegate, with type arguments.</summary>
    public required INamedTypeSymbol Type { get; init; }

    /// <summary>
    /// The method that contains the lambda, or the one that the delegate calls if <see cref="Lambda"/> is null. Null if the code is not
    /// known, in the instance of a method that is only checked.
    /// </summary>
    public IMethodSymbol? Method { get; init; }

    public IAnonymousFunctionOperation? Lambda { get; init; }

    /// <summary>For a lambda in a method of an interface that has code: the type of <c>this</c>, which <see cref="Captured"/> has as well if the lambda uses it.</summary>
    public ITypeSymbol? Receiver { get; init; }

    public ImmutableArray<CapturedVariable> Captured { get; init; } = [];

    /// <summary>The delegates that a lambda uses. Its own code gets what they borrow after what it captures itself.</summary>
    public ImmutableArray<(ISymbol Variable, DelegateShape Shape)> Delegates { get; init; } = [];

    /// <summary>For a sequence that is an array, string, collection or object of the program: its type, with type arguments. See ADR-0053.</summary>
    public ITypeSymbol? Collection { get; init; }

    /// <summary>For a collection of the library: the name of what it gives for each element.</summary>
    public string Items { get; init; } = "";

    /// <summary>For the sequence of an iterator: the iterators whose code calls it, from the outside, and <see cref="Method"/> itself.</summary>
    public ImmutableArray<IMethodSymbol> Callers { get; init; } = [];

    /// <summary>Whether nothing is known about it, in the instance of a method that is only checked.</summary>
    public bool IsUnknown => Method is null && Collection is null;

    /// <summary>What a call gets after the references.</summary>
    public required ImmutableArray<MirType> Parameters { get; init; }

    /// <summary>For a sequence, the type of its elements.</summary>
    public required MirType ReturnType { get; init; }

    /// <summary>The types of the references.</summary>
    public required ImmutableArray<MirType> Environment { get; init; }

    /// <summary>Whether an error in the lambda is one of the code that contains it, whatever that is used with.</summary>
    public bool StandsForItself { get; set; }

    /// <summary>The lambdas in the code of this one, which are its code too.</summary>
    public HashSet<DelegateShape> Inner { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>The method of MIR for a lambda or unknown code, as soon as something calls it.</summary>
    public MethodId? Id { get; set; }

    /// <summary>The source of the lambda and of all lambdas that it uses, at any depth.</summary>
    private ImmutableHashSet<SyntaxNode> Sources => _sources ??= Delegates.Aggregate(
        Source is null ? [] : ImmutableHashSet.Create(Source), (all, d) => all.Union(d.Shape.Sources));

    private SyntaxNode? Source => Lambda?.Syntax ?? (Callers.IsEmpty ? null : Callers[^1].DeclaringSyntaxReferences[0].GetSyntax());

    private ImmutableHashSet<SyntaxNode>? _sources;

    /// <summary>
    /// Whether a lambda uses a delegate that the same lambda made before. Only such ones can need copies without end, because there are
    /// only so many lambdas in the source.
    /// </summary>
    public bool IsAroundItself => _isAroundItself ??= Delegates.Any(d => d.Shape.IsAroundItself || (Source is not null && d.Shape.Sources.Contains(Source)));

    private bool? _isAroundItself;

    /// <summary>The captured variable or field at the start of a message such as <c>'a.B' can be null here</c>, or null for anything else.</summary>
    public string? NameOfCaptured(string message)
    {
        string name = message.StartsWith('\'') ? message[1..message.IndexOf('\'', 1)] : "";
        string start = name.Split('.', '[')[0];
        return start.Length > 0 && Captured.Any(c => c.Variable is null ? start == "this" || c.Type.Referent is { Kind: MirTypeKind.Owner } && Method!.ContainingType.GetMembers(start).Length > 0
            : start == ((c.Variable as IFieldSymbol)?.AssociatedSymbol ?? c.Variable).Name) ? name : null;
    }

    public bool IsSameAs(DelegateShape other) => InstanceComparer.Instance.Equals(Type, other.Type)
        && InstanceComparer.Instance.Equals(Method, other.Method)
        && Lambda?.Syntax == other.Lambda?.Syntax
        && InstanceComparer.Instance.Equals(Collection, other.Collection)
        && Items == other.Items
        && Callers.SequenceEqual<ISymbol>(other.Callers, SymbolEqualityComparer.Default)
        && Captured.SequenceEqual(other.Captured)
        && Parameters.SequenceEqual(other.Parameters)
        && ReturnType == other.ReturnType
        && Environment.SequenceEqual(other.Environment)
        && Delegates.Length == other.Delegates.Length
        && Delegates.Zip(other.Delegates).All(p => ReferenceEquals(p.First.Shape, p.Second.Shape));
}
