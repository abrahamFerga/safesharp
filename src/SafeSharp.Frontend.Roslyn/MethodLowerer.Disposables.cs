using Microsoft.CodeAnalysis;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Calls <c>Dispose</c> of the program at the end of a <c>using</c> variable, see ADR-0058.</summary>
internal sealed partial class MethodLowerer
{
    /// <summary>The variables of <c>using</c> that have a class of the program.</summary>
    private readonly Dictionary<LocalId, IMethodSymbol> _disposed = [];

    private void AddDisposed(LocalId variable, ITypeSymbol type)
    {
        if (SubsetTypes.IsOwnDisposable(type))
        {
            var disposable = type.AllInterfaces.Single(i => i.SpecialType == SpecialType.System_IDisposable);
            _disposed.Add(variable, (IMethodSymbol)type.FindImplementationForInterfaceMember(disposable.GetMembers(nameof(IDisposable.Dispose)).Single())!);
        }
    }

    /// <summary>C# does nothing for null. The object is freed after the call, by closing it.</summary>
    private void Dispose(LocalId variable)
    {
        if (!_disposed.TryGetValue(variable, out var method))
        {
            return;
        }

        var place = new Place(variable);
        var span = _closed[variable];
        bool canBeNull = _locals[variable.Index].Type.IsNullable;
        var exit = NewBlock();
        if (canBeNull)
        {
            var isThere = NewBlock();
            Terminate(new MirTerminator.CondBranch(Evaluate(MirType.Bool, new MirRvalue.IsNull(place), span), exit.Id, isThere.Id));
            _current = isThere;
            place = place.NonNull(isTrusted: true); // Still checked.
        }

        bool isExclusive = _symbols.Effects.IsExclusive(method);
        var self = TypeOfThis(_symbols, method.ContainingType, isExclusive);
        Terminate(new MirTerminator.Call(_symbols.GetMethod(method), [Evaluate(self, new MirRvalue.Borrow(place, isExclusive, IsLent: self.IsLent), span)], Destination: null, exit.Id, span));
        _current = exit;
    }
}
