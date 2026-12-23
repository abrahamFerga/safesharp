# ADR-0004: Self-hosting direction

Status: accepted by the owner on 2026-12-16. Post-M5 goal. None of the four steps is implemented; a trial with one analysis exists, see Trial.

## Context
The compiler is written in C# and SafeSharp is a subset of C#, so the compiler could one day compile itself. The owner asked whether rewriting the main components of rustc would be a way to get there.

Most of rustc handles Rust itself: macros, name resolution, traits and type inference. A rewrite would produce a Rust compiler, not a SafeSharp one. The part that applies here is the middle: MIR, dataflow, move and borrow checking, drop elaboration and monomorphization. docs/02 already plans C# versions of these, except monomorphization, which docs/04 lists as an M5 candidate.

The main obstacle is Roslyn. It depends on inheritance, interfaces, a garbage-collected object graph and the .NET class library, so SafeSharp will not be able to compile it.

As of 2026-12-16, only `SafeSharp.Frontend.Roslyn` uses Roslyn types. `SafeSharp.IR` and `SafeSharp.Backend.LLVM` do not reference it, and MIR refers to locals, blocks and methods by integer ID. However, MIR is built from abstract records, and the verifier and emitter use .NET collections, strings and pattern matching. The subset rejects all of these today.

## Decision
- Self-hosting is a goal for after M5. It does not set the scope, order or gates of M2 to M5, and v0.1 does not depend on it.
- rustc is a reference for algorithms and tests, under the provenance rules in docs/05. It is not ported as a whole.
- LLVM and the linker stay external.
- The work happens in this order, each step with its own acceptance gate:
  1. The language gains what a compiler needs, justified by M5 example programs: copyable structs, closed sum types, generics, vectors, maps, text or bytes, file input and output, and a recursion contract.
  2. Middle end. The Roslyn frontend keeps running on .NET and writes MIR in a versioned format. A native SafeSharp program reads it, verifies it, checks ownership and borrowing, and emits LLVM IR.
  3. Frontend. A parser, binder and type checker for the subset, written in SafeSharp. Roslyn becomes the differential oracle.
  4. Fixpoint. The compiler built by the official C# compiler and running on .NET (stage 1) compiles its own source to a native compiler (stage 2). Stage 2 compiles the same source again (stage 3). Stages 1 and 2 must emit identical LLVM IR for it.
- Until then, existing code is not restricted to the subset. Two properties are kept because they are cheap now and costly to recover: Roslyn types stay inside the frontend project, and MIR entities are referenced by ID.

## Alternatives
- Rewriting rustc in SafeSharp: rejected; it is mostly Rust-specific work and conflicts with the project instructions.
- Extending the subset until it compiles Roslyn: rejected; it would amount to implementing most of C# and .NET.
- Replacing the frontend first: rejected; it is probably the largest part, and it would delay using SafeSharp on real compiler code.
- Writing the compiler in the subset from now on: rejected; the subset cannot express it yet, and ownership checking is not implemented.
- Never self-hosting: viable, and the fallback if a gate fails. The compiler on .NET remains a complete product.

## Consequences
- ADR-0001 says that the compiler runs on .NET. Once the native middle end is accepted, part of it will also run natively; ADR-0001 must be amended then. The .NET build stays supported.
- The compiler can always be rebuilt from source with the official C# compiler, so no earlier SafeSharp binary is needed to bootstrap.
- A self-hosted checker checks itself. A soundness bug could accept the compiler's own faulty code, and a matching fixpoint would not reveal it.
- Replacing Roslyn moves the decision about what is valid C# into our own code, which is a new source of divergence.

## Invariants
- Every self-hosted source file compiles unchanged with the official C# compiler, under the same options as any accepted application.
- Roslyn remains the authority on valid C#. The new frontend must never accept a program that Roslyn rejects.
- MIR read from a file is untrusted input. It is verified in full before analysis or emission, and an unknown version or malformed content is an error.
- An existing component is removed only after its replacement gives the same results on the complete test suite.

## Trial: `ReferenceLiveness` (2026-12-23)
At the owner's request, one analysis of the middle end was written in SafeSharp, to see what stands in the way: `ReferenceLiveness` of ADR-0025, 198 lines in `SafeSharp.Analysis`. The port is `examples/self-hosting/ReferenceLiveness.cs`. The compiler does not use it.

What it is not: the port does not read MIR. The test writes each method as tables of numbers, in a format made for this analysis, and does there what `MirFacts.PlacesOf` does in the original: find the places that a statement or terminator uses. The versioned format of step 2 is still open.

The port has 784 lines: 379 for the analysis itself, about 240 for the tables and reading them, and the rest for sets, blocks, output and comments.

| What the original uses | What the port does | What would remove the difference |
| --- | --- | --- |
| Records in closed hierarchies and `switch` on them | Structs with a kind and fields that only some kinds use | Sum types: ADR-0020, whose first phase has values only. MIR nodes contain lists, so they need its second phase or IDs into tables |
| `List<MirBlock?>` | An array with room for the most blocks possible | Owners as type arguments: ADR-0021 |
| `List<int>[]`, `HashSet<LocalId>[]` | A list of edges linked by index, and a class with a `bool[]` | Arrays of library objects, an open question of ADR-0026 |
| `UnionWith`, `Except`, LINQ, lambdas, tuples of sequences | Loops, and a class `Effects` | Members of `HashSet<T>` one by one; the rest is not planned |
| Calls of its own methods in the constructor | A method that runs after it | Rejected today with SS100 |
| Exceptions for invalid input | A flag that stays set, after which every number is zero | Not planned |

Ownership and borrowing asked for little. The set of live references moves into the array of the blocks as in the original, no copy was added to satisfy the checker, and the only error of the first `check` was the call in the constructor. Two conflicts were avoided while writing: a method of the object cannot get one of the object's fields by `ref`, and a field that is passed by `ref` cannot be `readonly`, which is a rule of C#. Strings that are created at run time (ADR-0027) were not needed here; the LLVM emitter will need them.

So for the middle end, ADR-0021 and a way to write sum types matter most. This is one small analysis on integers; the verifier and the emitter use more of .NET and can show other obstacles.

`ReferenceLivenessPortTests` compares the port with the original, see Test coverage.

## Test coverage
For the trial, `ReferenceLivenessPortTests` runs the port on .NET and natively at O0 and O3 and compares every block, end of a reference and successor with the original: for all methods of the fixtures and examples that reach the analysis, and for 20,000 random graphs. It also runs the port on the checked heap and gives it malformed tables.

There is no implementation of the four steps. Required before accepting each step:
- Middle end: identical diagnostics and LLVM IR from the .NET and native versions on all fixtures and random programs, plus malformed MIR files.
- Frontend: the same accept or reject decision as Roslyn plus the allowlists on all fixtures and random programs, with every difference explained.
- Fixpoint: the stage comparison above, and the full suite run with the stage 2 compiler.

## Open questions
- The recursion and stack-depth contract. SS102 rejects recursion today, and ADR-0003 leaves it open.
- How to represent closed sum types in standard C# without inheritance.
- Text representation: UTF-16 strings, explicit UTF-8 bytes, or both.
- The MIR file format and its versioning.
- Whether native code starts LLVM tools as processes or a small .NET driver keeps doing so.
- How to check the self-hosted ownership checker independently of itself.

## Amendment of 2026-12-23
By [ADR-0029](ADR-0029-decisions-and-direction.md), direction 8, under the authority that the owner gave that day.
- **Stage 2 stays the goal,** after v0.1: the analyses, the verifier and the emitter written in the subset, compiled by the compiler, and compared with the .NET versions on the whole suite. It is also the yardstick for the language: what the middle end needs comes first. A trial of 2026-12-23 wrote one analysis, `ReferenceLiveness`, in SafeSharp; what stood in its way were collections of owners (ADR-0021) and sum types (ADR-0020), which is the order of docs/DIRECTION.md.
- **Stages 3 and 4 are no longer planned:** a parser, binder and type checker of our own, and the fixpoint. Roslyn decides what valid C# is; that is the first rule of the project (CLAUDE.md, "Validate with Roslyn"). A second frontend would be a second definition of C#, and every difference from Roslyn, in overload resolution, conversions or definite assignment, would be a way for the managed and the native program to disagree. "Consequences" above already names this risk. The compiler on .NET with Roslyn stays the product.
- Whoever wants stages 3 and 4 back writes an ADR with the evidence of stage 2.
- Of the open questions above: recursion is answered by ADR-0010, closed sum types by ADR-0020, and text by ADR-0027 (UTF-16 in memory) with ADR-0031 (UTF-8 at the edge of the process). The MIR file format, who starts the LLVM tools, and how to check a checker that checks itself stay open until stage 2 starts.
- **Later the same day,** the owner accepted [ADR-0035](ADR-0035-apis-and-benchmarks.md): after v0.1, interfaces and a small API that serves requests come before stage 2. Stage 2 stays planned after them. It is no longer the only yardstick for the language: until then, what the API needs comes first.
