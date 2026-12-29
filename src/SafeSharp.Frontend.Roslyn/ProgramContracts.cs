using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// What the compiler inferred about each method of an accepted program and uses wherever something calls it: whether the
/// method changes its object, what it lends and how, and what happens to the objects that it gets. C# has no syntax for most
/// of this, so a change of a body can change it, see ADR-0029, direction 4. The format is described in docs/contracts.md.
/// </summary>
public sealed class ProgramContracts
{
    private static readonly SymbolDisplayFormat MemberFormat = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeTypeConstraints,
        memberOptions: SymbolDisplayMemberOptions.IncludeType | SymbolDisplayMemberOptions.IncludeRef | SymbolDisplayMemberOptions.IncludeModifiers
            | SymbolDisplayMemberOptions.IncludeParameters,
        kindOptions: SymbolDisplayKindOptions.IncludeTypeKeyword,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeName | SymbolDisplayParameterOptions.IncludeModifiers,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers
            | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private const string OnlyForValues = "no program can use it";

    private readonly ILookup<ISymbol, (string Owners, MethodEffects Effects)> _effects;
    private readonly IReadOnlyCollection<INamedTypeSymbol> _types;

    /// <param name="effects">The ones that the compiler used. Nothing here infers anything again.</param>
    /// <param name="types">In source order.</param>
    internal ProgramContracts(ProgramEffects effects, IReadOnlyCollection<INamedTypeSymbol> types)
    {
        _effects = effects.ByDefinition();
        _types = types;
    }

    /// <summary>The ones of the library, which are the same for every program.</summary>
    internal static ProgramContracts OfLibrary() => new(StandardLibrary.Instance.Effects, StandardLibrary.Instance.Types);

    /// <summary>The text is the same on every host, and its lines end with <c>\n</c>.</summary>
    public string Print()
    {
        var text = new StringBuilder();
        foreach (var type in _types.Where(t => t.TypeKind != TypeKind.Enum))
        {
            var members = type.GetMembers().Select(m => (Header: HeaderOf(m), Lines: DescribeMember(m))).Where(m => m.Lines is not null).ToArray();
            if (members.Length == 0)
            {
                continue;
            }

            text.Append(text.Length == 0 ? "" : "\n").Append(NameOf(type)).Append('\n');
            foreach (var (header, lines) in members)
            {
                text.Append("\n  ").Append(header).Append('\n');
                foreach (string line in lines!)
                {
                    text.Append("    ").Append(line).Append('\n');
                }
            }
        }

        return text.ToString();
    }

    /// <summary>Roslyn calls a union a struct.</summary>
    private static string NameOf(INamedTypeSymbol type)
    {
        string name = type.ToDisplayString(MemberFormat);
        return type.IsUnion ? $"union {name[(name.IndexOf("struct ", StringComparison.Ordinal) + 7)..]}" : name;
    }

    private static string HeaderOf(ISymbol member)
    {
        return member switch
        {
            IMethodSymbol { AssociatedSymbol: IPropertySymbol property } accessor => $"{property.ToDisplayString(MemberFormat)} {{ {KeywordOf(accessor)}; }}",
            IPropertySymbol property => $"{property.ToDisplayString(MemberFormat)} {{ {string.Concat(new[] { property.GetMethod, property.SetMethod }.OfType<IMethodSymbol>().Select(a => $"{KeywordOf(a)}; "))}}}",
            _ => member.ToDisplayString(MemberFormat),
        };

        static string KeywordOf(IMethodSymbol accessor) => accessor.MethodKind == MethodKind.PropertyGet ? "get" : accessor.IsInitOnly ? "init" : "set";
    }

    /// <summary>
    /// Null for what has no code of its own: a field, a property that is described with its accessors, an accessor that is
    /// described with its property, and a constructor that the official compiler adds and that does nothing.
    /// </summary>
    private IEnumerable<string>? DescribeMember(ISymbol member)
    {
        switch (member)
        {
            case IPropertySymbol { IsImplicitlyDeclared: true }:
                return null; // What C# generates for a union, which no program can use.
            case IPropertySymbol property:
                return SubsetTypes.BackingField(property) is null ? null : ["is a field"];
            case IMethodSymbol { AssociatedSymbol: IPropertySymbol property } when SubsetTypes.BackingField(property) is not null:
                return null;
            case IMethodSymbol method when _effects.Contains(method):
                return (method.IsImplicitlyDeclared ? ["is not in the source: gives the fields their values"] : Enumerable.Empty<string>())
                    .Concat(DescribeAll(method, [.. _effects[method].OrderByDescending(e => e.Owners, StringComparer.Ordinal)]));
            case IMethodSymbol method when Comparisons.IsUnusedEquals(method) || Sequences.IsUnused(method.AssociatedSymbol ?? method):
                return null;
            case IMethodSymbol { IsImplicitlyDeclared: false } method:
                throw new InvalidOperationException($"Nothing is known about '{method}'.");
            default:
                return null;
        }
    }

    /// <summary>
    /// A method without type parameters that can stand for objects has one contract. Any other has one for each set of them
    /// that stands for objects, as far as the program uses it. If all sets are known and have the same contract, it holds for
    /// all type arguments and is printed once.
    /// </summary>
    private static IEnumerable<string> DescribeAll(IMethodSymbol method, ImmutableArray<(string Owners, MethodEffects Effects)> all)
    {
        ITypeParameterSymbol[] parameters = [.. method.MethodKind == MethodKind.LocalFunction ? [] : method.ContainingType.TypeParameters, .. method.TypeParameters];
        int count = parameters.Count(SubsetTypes.IsOwnerParameter);
        (string Owners, string[] Lines)[] contracts =
        [
            .. all.Select(a => (a.Owners, IsOnlyForValues(method, a.Owners) ? new[] { OnlyForValues } : [.. Describe(method, a.Effects)])),
        ];
        if (contracts.Length == Math.Pow(2, count) && contracts.All(c => c.Lines.SequenceEqual(contracts[0].Lines)))
        {
            return contracts[0].Lines;
        }

        return contracts.SelectMany(contract =>
        {
            string condition = string.Join(" and ", parameters.Zip(contract.Owners).Where(p => SubsetTypes.IsOwnerParameter(p.First))
                .Select(p => $"{p.First.Name} is {(p.Second == '1' ? "an object" : "a value")}"));
            return contract.Lines switch
            {
                [] => [$"if {condition}: nothing"],
                [OnlyForValues] => [$"if {condition}: {OnlyForValues}"],
                _ => contract.Lines.Select(l => $"  {l}").Prepend($"if {condition}:"),
            };
        });
    }

    /// <summary>
    /// Whether validation rejects every use of a method of the library with these type arguments, although its effects are
    /// inferred for all of them.
    /// </summary>
    private static bool IsOnlyForValues(IMethodSymbol method, string owners)
    {
        var type = method.ContainingType;
        if (!StandardLibrary.Contains(method) || !type.IsGenericType)
        {
            return false;
        }

        // A method of Contents replaces Unwrap for something that moves.
        return StandardLibrary.ContentOf(method) is ITypeParameterSymbol content ? owners[content.Ordinal] == '1'
            : !type.IsUnion && !SubsetTypes.IsCase(type)
                && ((type.IsValueType && owners[..type.TypeParameters.Length].Contains('1'))
                    || (owners[type.TypeParameters.Length - 1] == '1' && StandardLibrary.RejectElements(type, method) is not null));
    }

    internal static IEnumerable<string> Describe(IMethodSymbol method, MethodEffects effects)
    {
        bool isConstructor = method.MethodKind == MethodKind.Constructor;
        if (!isConstructor && SubsetTypes.HasThis(method))
        {
            yield return $"{(effects.IsExclusive ? "changes" : "does not change")} its {(method.ContainingType.IsValueType ? "struct" : "object")}";
        }

        foreach (var parameter in method.Parameters.Where(p => effects.IsMoved(p.Type)))
        {
            yield return Comparisons.KindOf(parameter) switch
            {
                RefKind.None when SubsetTypes.IsReceiver(parameter) => $"borrows '{parameter.Name}' {(effects.IsExclusive ? "exclusively" : "shared")}",
                RefKind.None => $"takes '{parameter.Name}'",
                RefKind.In => $"borrows '{parameter.Name}' shared",
                RefKind.Ref => $"borrows '{parameter.Name}' exclusively",
                RefKind.Out => $"hands out '{parameter.Name}'",
                var other => throw new InvalidOperationException($"Validation should have rejected a parameter with {other}."),
            };
        }

        if (effects.Replaced.IsAny)
        {
            yield return "can replace or take out any object";
        }
        else if (effects.Replaced.Types.Any())
        {
            yield return $"can replace or take out: {string.Join(", ", effects.Replaced.Types.Select(NameOf).Distinct().Order(StringComparer.Ordinal))}";
        }

        if (isConstructor)
        {
            yield break;
        }

        if (Sequences.IsIterator(method))
        {
            yield return "is an iterator: a loop over its result does this, and needs what it borrows from the call on";
            yield break;
        }

        if (method.RefKind != RefKind.None)
        {
            yield return $"returns {(method.RefKind == RefKind.Ref ? "an exclusive" : "a shared")} reference{SourcesOf(method, lends: false)}";
        }
        else if (SpanTypes.HasForm(method.ReturnType))
        {
            yield return $"returns {(SpanTypes.IsExclusive(method.ReturnType) ? "an exclusive" : "a shared")} reference{SourcesOf(method, lends: false)}";
        }
        else if (effects.Lends)
        {
            string access = effects.LendsExclusively(isAsked: false) ? "exclusively"
                : effects.LendsExclusively(isAsked: true) ? "exclusively if the caller changes it, otherwise shared"
                : "shared";
            yield return $"lends its result{SourcesOf(method, lends: true)}: {access}";
        }
        else if (effects.IsMoved(method.ReturnType))
        {
            yield return "gives its result away";
        }
    }

    /// <summary>
    /// What the caller cannot use freely while it uses the result: everything that the signature allows, whatever the body
    /// returns. This is the rule of the borrow analysis for the parameters that are not scoped in MIR, see ADR-0025.
    /// </summary>
    private static string SourcesOf(IMethodSymbol method, bool lends)
    {
        string[] sources =
        [
            .. SubsetTypes.HasThis(method) && (lends || !method.ContainingType.IsValueType) ? ["this"] : Array.Empty<string>(),
            .. method.Parameters.Where(p => SubsetTypes.IsReceiver(p) || ((p.RefKind is RefKind.Ref or RefKind.In || SpanTypes.HasForm(p.Type)) && p.ScopedKind == ScopedKind.None)).Select(p => $"'{p.Name}'"),
        ];
        return sources.Length == 0 ? "" : $" from {string.Join(", ", sources[..^1])}{(sources.Length > 1 ? " or " : "")}{sources[^1]}";
    }

    /// <summary>Whether the place itself can be null makes no difference to what is replaced.</summary>
    private static string NameOf(ITypeSymbol type) => type.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(MemberFormat.WithKindOptions(SymbolDisplayKindOptions.None));
}
