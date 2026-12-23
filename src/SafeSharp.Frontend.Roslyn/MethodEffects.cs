using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// What calling the methods of a program can change, directly or through other calls, and which methods lend an object.
/// Both are computed for every <see cref="MethodPattern"/> that the program can use, and for the one with which every
/// generic method is checked.
/// </summary>
internal sealed class MethodEffects
{
    private readonly Dictionary<ISymbol, MethodBody> _definitions;
    private readonly Dictionary<MethodPattern, BodyEffects> _bodies = [];
    private readonly HashSet<MethodPattern> _lending = [];
    private readonly HashSet<MethodPattern> _lendingShared = [];
    private HashSet<MethodPattern> _exclusive = [];
    private HashSet<MethodPattern> _replacingOwners = [];

    public MethodEffects(IReadOnlyCollection<MethodBody> bodies)
    {
        _definitions = bodies.ToDictionary(b => (ISymbol)b.Symbol, SymbolEqualityComparer.Default);
        FindPatterns(bodies);
        FindLending();

        // Whether a ref variable only walks depends on whether the methods of structs that it calls change them. Those never
        // lend, so a first round without walkers is right for them. The second round has the walkers.
        Propagate();
        foreach (var body in _bodies.Values)
        {
            body.FindWalkers();
        }

        Propagate();
    }

    /// <summary>
    /// Whether the program uses more patterns than it can have instances. Each of them needs an instance, so the program is
    /// rejected, and nothing else that is known here matters.
    /// </summary>
    public bool HasTooManyPatterns { get; private set; }

    /// <summary>What the code of one instance of a method does.</summary>
    /// <param name="method">Of the program or of the library, with type arguments, not type parameters.</param>
    public BodyEffects For(IMethodSymbol method)
    {
        var (effects, pattern) = Find(method, SubsetTypes.IsOwner);
        return effects._bodies.TryGetValue(pattern, out var body)
            ? body
            : throw new InvalidOperationException($"The effects of '{method.ToDisplayString()}' were not computed.");
    }

    /// <summary>
    /// Whether an instance method changes its object or passes it on to something that can. It then borrows the object
    /// exclusively, while all others share it. C# has no syntax for this on classes, so it is inferred, see ADR-0009.
    /// </summary>
    /// <param name="method">With type arguments, not type parameters.</param>
    public bool IsExclusive(IMethodSymbol method) => IsExclusive(method, SubsetTypes.IsOwner);

    /// <inheritdoc cref="BodyEffects.Lends"/>
    public bool Lends(IMethodSymbol method) => Lends(method, SubsetTypes.IsOwner);

    /// <inheritdoc cref="BodyEffects.LendsOnlyShared"/>
    public bool LendsOnlyShared(IMethodSymbol method) => LendsOnlyShared(method, SubsetTypes.IsOwner);

    public bool IsExclusive(IMethodSymbol method, Func<ITypeSymbol, bool> isOwner) => Find(method, isOwner) is var (effects, pattern) && effects._exclusive.Contains(pattern);

    public bool ReplacesOwner(IMethodSymbol method, Func<ITypeSymbol, bool> isOwner) => Find(method, isOwner) is var (effects, pattern) && effects._replacingOwners.Contains(pattern);

    public bool Lends(IMethodSymbol method, Func<ITypeSymbol, bool> isOwner) => Find(method, isOwner) is var (effects, pattern) && effects._lending.Contains(pattern);

    /// <summary>Whether a method of this program lends if all its type parameters that can stand for owners do.</summary>
    public bool LendsObjects(IMethodSymbol method) => _lending.Contains(MethodPattern.OfDefinition(method));

    public bool LendsOnlyShared(IMethodSymbol method, Func<ITypeSymbol, bool> isOwner) => Find(method, isOwner) is var (effects, pattern) && effects._lendingShared.Contains(pattern);

    /// <summary>
    /// The effects that belong to a method: those of the library, or those of this program. The library never calls the
    /// program, so its effects are the same for every program.
    /// </summary>
    /// <param name="method">Of the program, of the library, or of .NET.</param>
    private (MethodEffects Effects, MethodPattern Pattern) Find(IMethodSymbol method, Func<ITypeSymbol, bool> isOwner)
    {
        var implementation = StandardLibrary.Contains(method) ? method : PlatformMethods.IsVerified(method) ? null : StandardLibrary.FindMethod(method);
        return implementation is null
            ? (this, MethodPattern.Of(method, isOwner))
            : (StandardLibrary.Instance.Effects, MethodPattern.Of(implementation, isOwner));
    }

    /// <summary>
    /// Follows every call from the patterns with which generic code is checked, and from the code that is not generic. The
    /// number of patterns is finite, but grows fast with the number of type parameters.
    /// </summary>
    private void FindPatterns(IReadOnlyCollection<MethodBody> bodies)
    {
        var pending = new Queue<BodyEffects>();
        foreach (var body in bodies)
        {
            Add(MethodPattern.OfDefinition(body.Symbol));
        }

        while (pending.TryDequeue(out var caller))
        {
            foreach (var callee in caller.Mentioned())
            {
                var (effects, pattern) = Find(callee, caller.IsOwner);
                if (effects == this && _definitions.ContainsKey(pattern.Definition) && !_bodies.ContainsKey(pattern))
                {
                    if (_bodies.Count - bodies.Count >= ProgramSymbols.MaxInstances)
                    {
                        HasTooManyPatterns = true;
                        return;
                    }

                    Add(pattern);
                }
            }
        }

        void Add(MethodPattern pattern)
        {
            var body = new BodyEffects(this, _definitions[pattern.Definition], pattern);
            _bodies.Add(pattern, body);
            pending.Enqueue(body);
        }
    }

    /// <summary>
    /// The smallest sets that are consistent: a method lends if one of its returned expressions does, and a variable has a
    /// lent object if its initial value is one.
    /// </summary>
    private void FindLending()
    {
        var candidates = _bodies.Values.Where(b => b.CanLend).ToArray();
        bool isChanged;
        do
        {
            isChanged = false;
            foreach (var body in _bodies.Values)
            {
                isChanged |= body.FindLentLocals();
            }

            foreach (var body in candidates.Where(b => !_lending.Contains(b.Pattern)))
            {
                if (body.Returned().Any(r => r is Handover.Lends or Handover.LendsShared))
                {
                    isChanged |= _lending.Add(body.Pattern);
                }
            }
        }
        while (isChanged);

        do
        {
            isChanged = false;
            foreach (var body in candidates.Where(b => _lending.Contains(b.Pattern) && !_lendingShared.Contains(b.Pattern)))
            {
                if (body.Returned().Contains(Handover.LendsShared))
                {
                    isChanged |= _lendingShared.Add(body.Pattern);
                }
            }
        }
        while (isChanged);
    }

    private void Propagate()
    {
        var exclusive = new Propagation();
        var replacing = new Propagation();
        foreach (var body in _bodies.Values)
        {
            body.Propagate(exclusive, replacing);
        }

        _exclusive = exclusive.Run();
        _replacingOwners = replacing.Run();
    }

    /// <param name="exclusive">Null if the caller does not pass its own object on.</param>
    public void AddCall(BodyEffects caller, IMethodSymbol callee, Propagation? exclusive, Propagation replacing)
    {
        var (effects, pattern) = Find(callee, caller.IsOwner);
        if (effects == this)
        {
            replacing.AddCall(caller.Pattern, pattern);
            exclusive?.AddCall(caller.Pattern, pattern);
            return;
        }

        if (effects._replacingOwners.Contains(pattern))
        {
            replacing.Add(caller.Pattern);
        }

        if (effects._exclusive.Contains(pattern))
        {
            exclusive?.Add(caller.Pattern);
        }
    }

    /// <summary>Finds the methods with some property and their direct and indirect callers.</summary>
    internal sealed class Propagation
    {
        private readonly Dictionary<MethodPattern, List<MethodPattern>> _callers = [];
        private readonly Stack<MethodPattern> _pending = new();

        public void Add(MethodPattern method) => _pending.Push(method);

        public void AddCall(MethodPattern caller, MethodPattern callee)
        {
            if (!_callers.TryGetValue(callee, out var callers))
            {
                _callers.Add(callee, callers = []);
            }

            callers.Add(caller);
        }

        public HashSet<MethodPattern> Run()
        {
            var found = new HashSet<MethodPattern>();
            while (_pending.TryPop(out var method))
            {
                if (found.Add(method) && _callers.TryGetValue(method, out var callers))
                {
                    callers.ForEach(_pending.Push);
                }
            }

            return found;
        }
    }
}
