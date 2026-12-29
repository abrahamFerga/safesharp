using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The MIR of a method has the signature that its callers are checked against. The printed contract must say the same, for
/// every method of every accepted fixture and example, and for the methods of the library that they use. What a method can
/// replace is not in MIR.
/// </summary>
public class ContractMirTests
{
    private const string Both = "exclusively if the caller changes it, otherwise shared";

    [Fact]
    public void Contracts_say_what_the_signatures_in_mir_say()
    {
        string[] sources =
        [
            .. new[] { "fixtures", "examples" }
                .SelectMany(d => Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, d), "*.cs", SearchOption.AllDirectories))
                .Order(StringComparer.Ordinal),
        ];
        int programs = 0, methods = 0, lending = 0;
        Load.ForEach(sources, source =>
        {
            byte[] text = File.ReadAllBytes(source);
            if (RoslynFrontend.Compile(source, text).Program is null)
            {
                return;
            }

            var tree = CSharpProgram.Parse(SourceText.From(text, text.Length), source);
            var compilation = CSharpProgram.Create(tree);
            var sink = new DiagnosticSink(source);
            var valid = SubsetValidation.Run(compilation, [tree], sink)!;
            var symbols = new ProgramSymbols(compilation, valid.Types, valid.Bodies);
            var lowered = RoslynFrontend.LowerMethods(symbols, sink);
            var shares = new SharedValues(symbols.Classes); // Also those of generic code.
            foreach (var (instance, mir) in symbols.Methods.Zip(lowered).Where(m => m.First.Lambda is null)) // A lambda has no contract.
            {
                if (Comparisons.IsInterface(instance.Method.ContainingType))
                {
                    continue; // .NET declares it, so no contract is printed. The methods that implement it are compared.
                }

                string[] printed =
                [
                    .. ProgramContracts.Describe(instance.Method.OriginalDefinition, symbols.Effects.Of(instance.Method))
                        .Where(l => !l.StartsWith("can replace", StringComparison.Ordinal) && !l.StartsWith("is an iterator", StringComparison.Ordinal)), // No signature says these.
                ];
                bool isEntryPoint = SymbolEqualityComparer.Default.Equals(instance.Method, compilation.GetEntryPoint(TestContext.Current.CancellationToken));
                if (isEntryPoint && instance.Method.Parameters is [var arguments])
                {
                    // It gets its arguments itself, so in MIR they are a variable that it owns, see ADR-0045.
                    Assert.Equal(0, mir.ParameterCount);
                    Assert.Equal([$"takes '{arguments.Name}'"], printed);
                    Assert.Contains(mir.Locals, l => l.Name == arguments.Name && l is { Kind: MirLocalKind.User, Type.IsOwner: true });
                    continue;
                }

                string[] expected = [.. FromMir(instance, mir, shares, isBoth: printed.Any(l => l.EndsWith(Both, StringComparison.Ordinal)))];
                Assert.True(expected.SequenceEqual(printed), $"{source}, {mir.Name}:\nMIR: {string.Join("; ", expected)}\ncontract: {string.Join("; ", printed)}");
                Interlocked.Increment(ref methods);
                Interlocked.Add(ref lending, mir.ReturnType.IsLent ? 1 : 0);
            }

            Interlocked.Increment(ref programs);
        });

        TestContext.Current.SendDiagnosticMessage($"contracts: {programs} programs, {methods} methods, {lending} of them lend");
        Assert.True(programs > 300 && methods > 2_000 && lending > 100, $"{programs} programs, {methods} methods, {lending} of them lend");
    }

    /// <param name="isBoth">Whether MIR has one method for each way to lend. The exclusive one then also borrows its object exclusively.</param>
    private static IEnumerable<string> FromMir(MethodInstance instance, MirMethod mir, SharedValues shares, bool isBoth)
    {
        static bool IsShaped(IParameterSymbol p) =>
            p.Type.TypeKind == TypeKind.Delegate || p.Type.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T;
        bool Moves(MirType type) => type.IsOwner || shares.IsMovedStruct(type);
        var parameters = mir.Locals.Skip(1).Take(mir.ParameterCount).ToArray();
        bool hasThis = !instance.Method.IsStatic && instance.Method.MethodKind is not (MethodKind.Constructor or MethodKind.LocalFunction); // A local function uses nothing around it.
        if (hasThis)
        {
            bool isExclusive = parameters[0].Type.Kind == MirTypeKind.ExclusiveReference;
            if (isBoth)
            {
                Assert.Equal(instance.LendsExclusively, isExclusive);
                isExclusive = false;
            }

            yield return $"{(isExclusive ? "changes" : "does not change")} its {(instance.Method.ContainingType.IsValueType ? "struct" : "object")}";
        }

        // A delegate is any number of references to what its lambda captured, and a sequence to what it goes through. The contract has no
        // line for them.
        var values = parameters.Skip(hasThis ? 1 : 0).ToList();
        int position = 0;
        int next = 0;
        foreach (var symbol in instance.Method.Parameters)
        {
            if (IsShaped(symbol))
            {
                values.RemoveRange(position, instance.Delegates[next++].Environment.Length);
            }
            else
            {
                position++;
            }
        }

        foreach (var (parameter, symbol) in values.Zip(instance.Method.Parameters.Where(p => !IsShaped(p))))
        {
            if (Moves(parameter.Type))
            {
                yield return $"takes '{parameter.Name}'";
            }
            else if (parameter.Type.IsReference && Moves(parameter.Type.Referent))
            {
                bool isExclusive = parameter.Type.Kind == MirTypeKind.ExclusiveReference;
                if (isBoth && SubsetTypes.IsReceiver(symbol))
                {
                    // The receiver of an extension method is like 'this'.
                    Assert.Equal(instance.LendsExclusively, isExclusive);
                    isExclusive = false;
                }

                yield return symbol.RefKind == RefKind.Out ? $"hands out '{parameter.Name}'" : $"borrows '{parameter.Name}' {(isExclusive ? "exclusively" : "shared")}";
            }
        }

        if (instance.Method.MethodKind == MethodKind.Constructor)
        {
            yield break;
        }

        string[] from = [.. parameters.Where(p => p.Type.IsReference && !p.IsScoped).Select(p => p.Name == "this" ? "this" : $"'{p.Name}'")];
        string sources = from.Length == 0 ? "" : $" from {string.Join(", ", from[..^1])}{(from.Length > 1 ? " or " : "")}{from[^1]}";
        bool returnsExclusive = mir.ReturnType.Kind == MirTypeKind.ExclusiveReference;
        if (mir.ReturnType.IsLent)
        {
            Assert.Equal(instance.LendsExclusively, returnsExclusive);
            yield return $"lends its result{sources}: {(isBoth ? Both : returnsExclusive ? "exclusively" : "shared")}";
        }
        else if (mir.ReturnType.IsReference)
        {
            yield return $"returns {(returnsExclusive ? "an exclusive" : "a shared")} reference{sources}";
        }
        else if (Moves(mir.ReturnType))
        {
            yield return "gives its result away";
        }
    }
}
