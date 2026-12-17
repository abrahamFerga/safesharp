using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>MIR identifiers of the classes, fields and methods of one validated program.</summary>
internal sealed class ProgramSymbols
{
    private readonly Dictionary<ITypeSymbol, ClassId> _classes = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<IFieldSymbol, FieldId> _fields = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<IMethodSymbol, MethodId> _methods = new(SymbolEqualityComparer.Default);

    public ProgramSymbols(IEnumerable<INamedTypeSymbol> owners, IEnumerable<IMethodSymbol> methods)
    {
        var classes = ImmutableArray.CreateBuilder<MirClass>();
        foreach (var owner in owners)
        {
            var fields = owner.GetMembers().OfType<IFieldSymbol>().ToArray();
            for (int i = 0; i < fields.Length; i++)
            {
                _fields.Add(fields[i], new FieldId(i));
            }

            var id = new ClassId(classes.Count);
            _classes.Add(owner, id);
            classes.Add(new MirClass(id, owner.Name, [.. fields.Select(f => new MirField(f.Name, ToMirType(f.Type)))]));
        }

        Classes = classes.ToImmutable();
        foreach (var method in methods)
        {
            _methods.Add(method, new MethodId(_methods.Count));
        }
    }

    public ImmutableArray<MirClass> Classes { get; }

    public IReadOnlyDictionary<IFieldSymbol, FieldId> Fields => _fields;

    public IReadOnlyDictionary<IMethodSymbol, MethodId> Methods => _methods;

    /// <summary>The type of a local or parameter.</summary>
    public MirType ToMirType(ITypeSymbol type, RefKind kind) => kind switch
    {
        RefKind.None => ToMirType(type),
        RefKind.Ref => MirType.Reference(ToMirType(type), isExclusive: true),
        RefKind.In => MirType.Reference(ToMirType(type), isExclusive: false),
        _ => throw new InvalidOperationException($"Validation should have rejected reference kind {kind}."),
    };

    public MirType ToMirType(ITypeSymbol type) => type.SpecialType switch
    {
        SpecialType.System_Int32 => MirType.Int32,
        SpecialType.System_Boolean => MirType.Bool,
        SpecialType.System_Void => MirType.Void,
        _ when _classes.TryGetValue(type, out var id) => MirType.Owner(id),
        _ when type is IArrayTypeSymbol { IsSZArray: true, ElementType.SpecialType: SpecialType.System_Int32 } => MirType.Int32Array,
        _ => throw new InvalidOperationException($"Validation should have rejected type {type.ToDisplayString()}."),
    };
}
