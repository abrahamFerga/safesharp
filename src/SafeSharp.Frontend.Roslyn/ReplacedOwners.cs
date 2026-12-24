using Microsoft.CodeAnalysis;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// The types of the objects and arrays that a method can store in places that its caller can see, or move out of them. The
/// place then has another object or none, and what the old object contained can be gone as well. In generic code, the types
/// contain its type parameters.
/// </summary>
internal sealed class ReplacedOwners
{
    /// <summary>More types than this, or deeper or larger ones, only come from calls with ever larger type arguments.</summary>
    private const int MaxTypes = 100;
    private const int MaxSize = 1_000;
    private const int MaxDepth = 10;

    private readonly HashSet<ITypeSymbol> _types = new(InstanceComparer.Instance);

    /// <summary>Whether the types are not known, so that they can be any.</summary>
    public bool IsAny { get; private set; }

    public IEnumerable<ITypeSymbol> Types => _types;

    /// <summary>Returns whether this was not known yet.</summary>
    public bool Add(ITypeSymbol type)
    {
        if (IsAny)
        {
            return false;
        }

        // Large types are not even compared, which takes as long as they are large.
        if (SubsetTypes.IsLargerThan([type], MaxSize) || Depth(type) > MaxDepth)
        {
            IsAny = true;
        }
        else if (_types.Contains(type))
        {
            return false;
        }
        else if (_types.Count == MaxTypes)
        {
            IsAny = true;
        }
        else
        {
            _types.Add(type);
        }

        return true;
    }

    private static int Depth(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => 1 + Depth(array.ElementType),
        INamedTypeSymbol { TypeArguments: { IsEmpty: false } arguments } => 1 + arguments.Max(Depth),
        _ => 0,
    };

    /// <summary>
    /// Finds what each method replaces, directly or through other calls. A type of a generic callee means the one that the
    /// call gives it.
    /// </summary>
    internal sealed class Propagation(Compilation compilation)
    {
        private readonly Dictionary<MethodEffects, ReplacedOwners> _found = [];
        private readonly Dictionary<MethodEffects, List<(MethodEffects Caller, IMethodSymbol Callee)>> _callers = [];
        private readonly Queue<(MethodEffects Method, ITypeSymbol Type)> _pending = new();

        public void Add(MethodEffects method, ITypeSymbol type) => _pending.Enqueue((method, type));

        public void AddAny(MethodEffects method) => Get(method).IsAny = true;

        /// <param name="target">The callee as the caller refers to it.</param>
        /// <param name="known">What the callee replaces, if this is already known.</param>
        public void AddCall(MethodEffects caller, MethodEffects callee, IMethodSymbol target, ReplacedOwners? known)
        {
            if (known is not null)
            {
                foreach (var type in known.In(compilation, target))
                {
                    Add(caller, type);
                }

                if (known.IsAny)
                {
                    Get(caller).IsAny = true;
                }

                return;
            }

            if (!_callers.TryGetValue(callee, out var callers))
            {
                _callers.Add(callee, callers = []);
            }

            callers.Add((caller, target));
        }

        public ReplacedOwners Get(MethodEffects method)
        {
            if (!_found.TryGetValue(method, out var types))
            {
                _found.Add(method, types = new ReplacedOwners());
            }

            return types;
        }

        public void Run()
        {
            // A method that replaces anything passes that on like a type.
            var unlimited = new Queue<MethodEffects>(_found.Where(f => f.Value.IsAny).Select(f => f.Key));
            while (_pending.Count > 0 || unlimited.Count > 0)
            {
                if (unlimited.TryDequeue(out var any))
                {
                    foreach (var (caller, _) in _callers.GetValueOrDefault(any, []))
                    {
                        if (!Get(caller).IsAny)
                        {
                            Get(caller).IsAny = true;
                            unlimited.Enqueue(caller);
                        }
                    }

                    continue;
                }

                var (method, type) = _pending.Dequeue();
                var types = Get(method);
                if (!types.Add(type))
                {
                    continue;
                }

                if (types.IsAny)
                {
                    unlimited.Enqueue(method);
                    continue;
                }

                foreach (var (caller, target) in _callers.GetValueOrDefault(method, []))
                {
                    _pending.Enqueue((caller, new TypeArguments(compilation, target).Apply(type)));
                }
            }
        }
    }

    /// <summary>The types for one call.</summary>
    /// <param name="target">The method as its caller refers to it.</param>
    public IEnumerable<ITypeSymbol> In(Compilation compilation, IMethodSymbol target)
    {
        var arguments = new TypeArguments(compilation, target);
        return _types.Select(arguments.Apply);
    }
}
