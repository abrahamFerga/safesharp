# 2026-12-24, WP-07: printed contracts

An agent of a Claude Code cloud session, in its own worktree, on the branch `worktree-agent-aa279c36f8d25b3a9`, from 138b448.

## The request
The owner, to the session that started this agent: "Continue with the next milestones". The task: WP-07 of docs/DIRECTION.md. `safesharp contracts <file>` prints for each method whether it changes its object, what it lends and how, and what happens to the objects that it gets, from the results that the compiler itself uses; golden files for the examples and the library.

## What changed
- `safesharp contracts <file.cs> [-o <file>]`, described in docs/contracts.md. Without `-o` it writes to standard output. A rejected program gives what `check` gives, and no contracts.
- `ProgramContracts.cs` (new) prints. `FrontendResult.Contracts` is there exactly when there is a program. It holds the `ProgramEffects` that lowering used; nothing is inferred a second time.
- Small edits in the inference, without any change of a verdict: `MethodEffects.Replaced` can be read; `ProgramEffects.ByDefinition` lists what was inferred; the rule for exclusive lending moved from `ProgramSymbols` into `MethodEffects.LendsExclusively`, so that lowering and the output ask the same function.
- One thing is not a result of the inference: from where a method can lend. Lowering takes that from the declaration when it creates the parameters, in a file that this package must not touch, so `ProgramContracts.SourcesOf` has the rule again. `ContractMirTests` compares it, and everything else except `can replace or take out`, with the signatures in MIR.
- Tests: `ContractTests` and `ContractGoldens` (unit), `ContractMirTests` and new cases in `CliTests` (integration), 19 golden files in tests/contracts.
- README and docs/02.

## Decisions
- **Generic code is printed once for each combination of "object" and "value"** that was inferred, because that is what the inference has. If all possible ones are there and agree, once without a condition.
- **What a method can replace is printed too.** The package does not name it, but it decides about SS202 at callers, so it is a part of what callers may do.
- **The library has no command.** Its contracts are the same for every program and are in its golden file.
- **What a method does with an object passed by value** (free, store, give on) is not printed: the inference has no summary of it.

## Commands and results
Cloud VM, Linux x64, 4 cores shared with other sessions, SDK 11.0.101, LLVM from `tools/linux/bootstrap.sh`, Debug build.
- Before the implementation: with a printer that returns an empty text, 11 of the 18 new unit tests failed. Before the command existed, 11 of 16 selected cases of `CliTests` failed; the other five expect a usage error, which an unknown command also is.
- `dotnet build SafeSharp.slnx -m:2`: 0 warnings, 0 errors.
- `dotnet test tests/SafeSharp.UnitTests --no-build`: 1,361 passed, 0 failed, 0 skipped. It was 1,324 at 138b448.
- `dotnet test tests/SafeSharp.IntegrationTests --no-build --filter "FullyQualifiedName~CliTests|FullyQualifiedName~ContractMirTests|FullyQualifiedName~GateTests"`: 88 passed, 0 failed, 1 skipped (`Ignores_linker_options_injected_through_the_environment`, Windows only), of 89.
- `ContractMirTests` requires more than 300 accepted programs, 2,000 methods and 100 methods that lend. With `scoped` ignored in `SourcesOf` on purpose, it failed.
- `safesharp contracts examples/m8/Warehouse.cs` and its golden file: the same bytes.

## What the contracts showed
No contract was found that promises less than the method does. Two are more careful than necessary:
1. **A method "replaces" what is inside its own objects.** `MethodEffects.FindDirectEffects` passes on what a callee replaces without asking whose object it changes. So a method with a local `List<int>` "can replace or take out: int[]", such as `World.Rows` in m7/Life.cs, which does not even change its object, and `Program.Main` nearly everywhere. This rejects valid programs: with `int Next() { var list = new List<int>(); list.Add(1); _n++; return list.Count; }`, `Items[0] = Next();` in the same class is SS202, and without the list it is accepted. `ContractTests.What_a_method_replaces_includes_its_own_objects` keeps this visible. A constructor that stores an object in its own new array is the same: `Shop` in m7/Workshop.cs, `MethodAnalysis` in self-hosting.
2. **Reading through a `ref` method counts as a change.** In m8/Warehouse.cs, `Store.Count` only reads, but through `ref int Counter(...)`, so `Count` and `Check` change their object and cannot be called through `in` (SS209). This is the rule of ADR-0025; a second method with `ref readonly` avoids it.

## Not verified
- Windows, and CI: nothing is pushed.
- The full integration suite was not run, as the task said.
- No independent review. The package changes no analysis, but it touches `MethodEffects`, `LentObjects`, `ProgramEffects` and `ProgramSymbols`.

## Left out
- More than one file (WP-08), and JSON for the contracts.
- docs/STATUS.md and docs/DIRECTION.md are not edited, as the task said. The session that merges adds the bullet.

## Next
- When `StringBuilder` and other members come into the library, their golden file has to be written again; docs/contracts.md says how.
- Finding 1: pass on what a callee replaces only for places that the caller's caller can see. It makes a check less careful, so it needs an amendment of ADR-0014 and a review.
