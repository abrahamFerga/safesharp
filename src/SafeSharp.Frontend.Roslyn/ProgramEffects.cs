using Microsoft.CodeAnalysis;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// The <see cref="MethodEffects"/> of every method of a program or of the library. A generic method has them once for each
/// set of type parameters that stand for owners, as far as the program uses it: moving an object out of a place changes
/// that place, and copying a value does not. See ADR-0021.
/// </summary>
internal sealed class ProgramEffects
{
    private readonly Dictionary<ISymbol, MethodBody> _bodies;
    private readonly Dictionary<(ISymbol Definition, string Owners), MethodEffects> _methods = [];
    private readonly Queue<MethodEffects> _unread = new();
    private readonly bool _isComplete;

    /// <param name="compilation">The one that the code belongs to.</param>
    /// <param name="bodies">All code that can call each other.</param>
    /// <param name="isLibrary">Programs can call the library with any type arguments, so it needs all sets.</param>
    public ProgramEffects(Compilation compilation, IReadOnlyCollection<MethodBody> bodies, bool isLibrary = false)
    {
        Compilation = compilation;
        MethodBody[] all = [.. bodies, .. StandardLibrary.MethodsForThreads(compilation).Concat(Comparisons.Declarations(compilation)).Select(m => new MethodBody(m, Body: null, []))];
        _bodies = all.ToDictionary(b => (ISymbol)b.Symbol, SymbolEqualityComparer.Default);
        foreach (var body in all)
        {
            foreach (string owners in isLibrary || MethodEffects.IsDeclaration(body.Symbol) || IsCalledIndirectly(body.Symbol) ? AllOwners(body.Symbol) : [OwnersOf(body.Symbol, caller: null)])
            {
                GetOrAdd(body, owners);
            }
        }

        while (_unread.TryDequeue(out var caller))
        {
            foreach (var callee in caller.AllCallees())
            {
                Find(callee, caller);
            }
        }

        _isComplete = true;
        MethodEffects.Infer([.. _methods.Values]);
    }

    public Compilation Compilation { get; }

    /// <summary>Whether a method lends the object that it returns, see <see cref="MethodEffects.Lends"/>.</summary>
    /// <param name="method">With type arguments. A type parameter stands for itself.</param>
    public bool Lends(IMethodSymbol method) => Find(method) is { Lends: true };

    /// <summary>Whether a method of these bodies lends if all its type parameters that can stand for an owner do.</summary>
    public bool LendsObjects(IMethodSymbol definition) => _methods.GetValueOrDefault((definition, OwnersOf(definition, caller: null))) is { Lends: true };

    /// <inheritdoc cref="MethodEffects.LendsOnlyShared"/>
    /// <param name="method">With type arguments. A type parameter stands for itself.</param>
    public bool LendsOnlyShared(IMethodSymbol method) => Find(method) is { LendsOnlyShared: true };

    /// <inheritdoc cref="MethodEffects.IsExclusive"/>
    /// <param name="method">With type arguments. A type parameter stands for itself.</param>
    public bool IsExclusive(IMethodSymbol method) => Find(method) is { IsExclusive: true };

    /// <summary>
    /// Everything that was inferred, by the definition of the method: once for each set of type parameters that stand for
    /// owners, see <see cref="OwnersOf"/>.
    /// </summary>
    public ILookup<ISymbol, (string Owners, MethodEffects Effects)> ByDefinition() =>
        _methods.ToLookup(m => m.Key.Definition, m => (m.Key.Owners, m.Value), SymbolEqualityComparer.Default);

    /// <param name="method">One that has code, with type arguments. A type parameter stands for itself.</param>
    public MethodEffects Of(IMethodSymbol method) => Find(method) ?? throw new InvalidOperationException($"'{method}' has no code.");

    /// <summary>
    /// The effects of a method of the program, of the library, or of .NET. Null for one that has none, because .NET or the
    /// native runtime implements it or because it only reads or writes a field.
    /// </summary>
    /// <param name="method">With type arguments, or with the type parameters of the caller.</param>
    /// <param name="caller">What the type parameters stand for. Null if each stands for itself.</param>
    public MethodEffects? Find(IMethodSymbol method, MethodEffects? caller = null)
    {
        // The library never calls the program, so its effects are the same for every program.
        var implementation = StandardLibrary.FindTaking(method)
            ?? (StandardLibrary.Contains(method) ? method : PlatformMethods.IsVerified(method) ? null : StandardLibrary.FindMethod(method));
        return implementation is null ? FindOwn(method, caller) : StandardLibrary.Instance.Effects.FindOwn(implementation, caller);
    }

    private MethodEffects? FindOwn(IMethodSymbol method, MethodEffects? caller)
    {
        if (!_bodies.TryGetValue(method.OriginalDefinition, out var body))
        {
            return null;
        }

        string owners = OwnersOf(method, caller);
        return !_isComplete ? GetOrAdd(body, owners)
            : _methods.TryGetValue((body.Symbol, owners), out var known) ? known
            : throw new InvalidOperationException($"Nothing seemed to call '{method}' with these type arguments.");
    }

    private MethodEffects GetOrAdd(MethodBody body, string owners)
    {
        if (!_methods.TryGetValue((body.Symbol, owners), out var effects))
        {
            effects = new MethodEffects(this, body, owners);
            _methods.Add((body.Symbol, owners), effects);
            _unread.Enqueue(effects);
        }

        return effects;
    }

    /// <summary>One character for each type parameter of the type and then of the method: '1' if it stands for something that moves.</summary>
    private static string OwnersOf(IMethodSymbol method, MethodEffects? caller) =>
        method.ContainingType.TypeArguments.IsEmpty && method.TypeArguments.IsEmpty
            ? ""
            : string.Concat(method.ContainingType.TypeArguments.Concat(method.TypeArguments)
                .Select(a => (caller is null ? SubsetTypes.IsMoved(a) : caller.IsMoved(a)) ? '1' : '0'));

    /// <summary>
    /// Whether generic code can call the method through an interface. Then no operation names the type with its type arguments, so all
    /// sets are needed. There are few, see <see cref="SubsetOperationValidator.MaxObjectParameters"/>.
    /// </summary>
    private static bool IsCalledIndirectly(IMethodSymbol definition) =>
        definition is { MethodKind: MethodKind.Ordinary, IsGenericMethod: false, ContainingType: { IsGenericType: true, IsUnion: false, AllInterfaces.IsEmpty: false } };

    /// <remarks>The <c>HashCode</c> of the library only takes values, and eight type parameters have many sets.</remarks>
    private static IEnumerable<string> AllOwners(IMethodSymbol definition) => definition.ContainingType.Name == nameof(HashCode) && StandardLibrary.IsDeclaredIn(definition) ? [new string('0', definition.TypeParameters.Length)] : definition.ContainingType.TypeParameters.Concat(definition.TypeParameters)
        .Aggregate((IEnumerable<string>)[""], (all, parameter) => all.SelectMany<string, string>(o => SubsetTypes.IsOwner(parameter) ? [$"{o}0", $"{o}1"] : [$"{o}0"]));
}
