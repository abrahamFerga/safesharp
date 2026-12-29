using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>What a <c>foreach</c> loop goes through.</summary>
/// <param name="Collection">The array, string or collection. For <c>dictionary.Keys</c>, the dictionary.</param>
/// <param name="Variables">Null for a discard. Empty if the loop has a form that is not supported.</param>
/// <param name="Members">What the library has for such a loop, or null for an array, string or span.</param>
internal sealed record LoopSource(IOperation Collection, ImmutableArray<ILocalSymbol?> Variables, StandardLibrary.LoopMembers? Members)
{
    /// <summary>The variables for the parts of each element, if it is a tuple or a record struct. <see cref="Variables"/> has one null then.</summary>
    public Deconstruction? Parts { get; private init; }

    /// <param name="loop">A loop of the program.</param>
    /// <param name="type">The type of the collection, if it contains type parameters that have arguments.</param>
    public static LoopSource Of(IForEachLoopOperation loop, Func<ITypeSymbol, ITypeSymbol>? type = null)
    {
        // The official compiler shows an array as converted to a collection interface, but does not convert it.
        var collection = loop.Collection is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion ? conversion.Operand : loop.Collection;
        string[] items = ["ItemAt"];
        if (collection is IPropertyReferenceOperation { Instance: { } owner, Property.Name: var name and ("Keys" or "Values") } && IsDictionary(owner))
        {
            collection = owner;
            items = [name == "Keys" ? "KeyAt" : "ValueAt"];
        }

        ImmutableArray<ILocalSymbol?> variables = [];
        if (loop.LoopControlVariable is IVariableDeclaratorOperation { Symbol: var variable })
        {
            variables = [variable];
        }
        else if (TupleOf(loop.LoopControlVariable) is { Elements: [var key, var value] } && items is ["ItemAt"] && IsDictionary(collection))
        {
            var types = ((INamedTypeSymbol)collection.Type!).TypeArguments;
            if (CanBorrow(key, types[0]) && CanBorrow(value, types[1]))
            {
                items = ["KeyAt", "ValueAt"];
                variables = [VariableOf(key), VariableOf(value)];
            }
            else
            {
                variables = [null];
            }
        }
        else if (TupleOf(loop.LoopControlVariable) is not null)
        {
            variables = [null];
        }

        var members = StandardLibrary.FindClass(type is null ? collection.Type : type(collection.Type!)) is { } implementation
            ? StandardLibrary.FindLoopMembers(implementation, items)
            : null;
        var element = collection.Type is IArrayTypeSymbol { ElementType: var inArray } ? inArray
            : SpanTypes.HasForm(collection.Type) ? SpanTypes.ElementOf(collection.Type!)
            : members?.ItemsAt[0].ReturnType ?? Sequences.ElementOf(collection.Type);
        return new LoopSource(collection, variables, members) { Parts = variables is [null] ? Deconstruction.Of(loop, element) : null };
    }

    private static bool IsDictionary(IOperation operation) => StandardLibrary.FindClass(operation.Type) is { Name: "Dictionary" or "SortedDictionary" };

    private static ITupleOperation? TupleOf(IOperation variables) =>
        (variables is IDeclarationExpressionOperation declaration ? declaration.Expression : variables) as ITupleOperation;

    /// <summary>Whether a variable needs no copy of a pair, because it gets the key or the value itself.</summary>
    private static bool CanBorrow(IOperation variable, ITypeSymbol type) => variable switch
    {
        IDiscardOperation => true,
        IDeclarationExpressionOperation declaration => CanBorrow(declaration.Expression, type),
        ILocalReferenceOperation { Local.Type: var declared } => InstanceComparer.AreSame(declared, type) || !SubsetTypes.IsCopy(type),
        _ => false,
    };

    private static ILocalSymbol? VariableOf(IOperation element) => element switch
    {
        IDiscardOperation => null,
        IDeclarationExpressionOperation declaration => VariableOf(declaration.Expression),
        ILocalReferenceOperation local => local.Local,
        _ => throw new InvalidOperationException($"Unexpected {element.Kind} as the variable of a loop."),
    };
}
