# 03 — Verification strategy and acceptance tests

## Core principle
Three oracles with distinct roles:
1. Official C# compiler/.NET: syntax validity and observable behaviour of accepted sources; independent process built with pinned flags and SDK.
2. rustc: safety decisions on carefully mapped equivalent ownership/borrow cases; MIR/LLVM references when useful. Rust not oracle for C# integer/struct/evaluation/string semantics.
3. SafeSharp: implementation under test. Reject extra unsupported cases explicitly. Never confuse passing tests or reproducing one IR with a proof of soundness.

A Rust reference transpiler (optional later experiment) must preserve C# semantics, reject non-mappable constructs, never use unsafe to bypass borrow checking and never be production compiler. Do NOT use its generated output to define desired behaviour where C# differs. Prioritize independent vertical slice over writing two compilers prematurely.

## Test harness
Use normal .NET test framework pinned in repo; run CLI with bounded timeout and independent temp paths. Fixture metadata contains id, feature/stage, expected SafeSharp result, diagnostic code/span if reject, expected C# result, optional equivalent Rust fixture, origin/commit/license, failure classification and expected execution result. An example:
~~~json
{
  "id": "owner_move_read_source",
  "stage": "M2",
  "csharpExpected": "accept",
  "safeSharpExpected": "reject",
  "diagnostic": "SS200",
  "rustExpected": "reject",
  "rustFixture": "owner_move_read_source.rs",
  "expectedReason": "use after move"
}
~~~
Fixture source is genuinely compilable C# for extra safety rejections; also maintain syntax-invalid and unsupported fixtures separately. Compare expected diagnostics by code and responsible span, not verbatim rustc output. Ensure compilation errors cannot mask negative safety case (e.g. earlier unsupported syntax); verify safe counterpart with same features compiles. Keep snapshot diagnostics stable and human-friendly, include origin of move/loan where possible.

Success test: build both targets, run same source/inputs in controlled environment, compare exit code or actual output; test Debug/O0 and Release/O3, multiple inputs. Do not use exit code to compare full 32-bit values (Linux truncates); use a supported output or assert boolean within program and exit 0 for pass. For native traps verify nonzero failure/no successful result and no sanitizer violation; record managed exception difference per spec. Record platform, versions, flags, elapsed time. Treat crash/timeout as failure, not expected rejection. No environment-dependent nondeterminism except explicit stress cases.

## Minimum test matrix
M1:
- constants, arithmetic, implicit var and static calls.
- unchecked wraparound: int.MaxValue + runtime 1 (avoid unsupported BCL constant accesses by using literal or supported constant), negative arithmetic, signed comparisons. Compare using in-program conditions.
- branching nested if, while back edge, variables initialized across branches.
- short-circuit RHS should not execute; test via supported observable result or nontermination guard, not a hidden unsupported method.
- nested evaluation/assignment ordering once supported; rejected unsupported constructs/dynamic/boxing/PInvoke/GC calls/unknown external methods; invalid C# diagnostic.
- MIR verifier negative test: invalid target block, type mismatch, malformed terminator.
- LLVM verified, linked, runs without CLR/GC.
M2:
- allocate, default field zero, field read/write; move chain; move through call/return once supported.
- use-after-move read, write, second move; reinitialize definitely moved; self-move rejection; overwrite-live rejection; branch use after maybe-moved; loops carrying ownership and moves; no source use.
- allocations zero leaks/double free on normal return and supported scope edges (test instrumented allocator).
- reject owner alias storage/capture/unverified call/nullable/ref-class slots/boxing/identity calls.
- branch/liveness and conditional-drop tests; if not supported assert explicit rejection rather than success.
M3:
- exclusive ref local and scoped ref param; shared read and multiple shared loans; access owner after scope/call end.
- reject two overlapping exclusive loans, shared then exclusive, exclusive then shared, mutation under shared, owner direct read/write during exclusive, moved/dropped borrowed owner, identical arguments ref x/ref x, overlapping owner move+borrow arguments, ref escapes/ref return/capture/unknown call.
- branch/loop loans and lexical endings; preserve ref semantics for scalar locals/fields. Ref syntax C# escape errors separate from additional checker errors.
- conservative precision test (NLL would accept after last use but lexical POC rejects), classify as planned limitation.
M4:
- array length zero, element zero init/read/write, move, last valid index; negative/out-of-range index and negative length, length overflow/allocator failure; no alias/use-after-move. Bounds before memory access. Reject unsupported array types/covariance. Unknown index alias conservative.
M5:
- every numeric type, operator and conversion, with the edge values of each type; every statement; order of evaluation with calls that write text; members, structs and the copies that C# makes; generics; console input and output; recursion and the end of the stack.
- owners in owners: replacing, borrowing and reborrowing at every level, constructors that forget or use a field, arguments that replace the object of their own call.
- failing programs: output before the failure is the same as on .NET.
M6:
- every way to compare with null and to use `!`; what proves that there is an object, and everything that ends such a proof: assignments, moves, references, calls, loops and joins.
- moving out of fields and references, on every path, with the comparison that shows that nothing was moved; objects that lack a part in every kind of use.
- references that move on along lists and trees; objects that the rest of an expression would replace.
- lists, trees and groups of classes that contain each other: no leak, no double free, and no stack use that depends on their size.
- failing programs: `null reference` at the same moment as on .NET. No accepted program without `!` ends like that.
M7:
- every public member of the library has the signature of .NET. Every member runs on .NET and natively, at its limits and after them.
- `Math`: every function for all pairs (`Clamp`: triples) of interesting values, compared bit by bit, including NaN, infinities and negative zero.
- random sequences of operations on collections with several element types: elements and capacity after every step, and the failure at the end, are the same as on .NET. The checked heap finds no access outside of an object and no leak.
- the order of loops over dictionaries and sets is the one of .NET after random insertions and removals.
- members that are not supported are rejected with SS206; changing a collection in its own loop is rejected.
M8:
- loans that end at the last use on one path but not on another, in loops, after `break` and `return`, and through references that move on; the MIR verifier rejects references that end too early.
- returned references from every kind of argument, `scoped` and not, through properties and indexers; every way in which a returned reference could outlive what it refers to is rejected with SS203.
- lent objects from methods, properties, indexers and recursion, used shared and exclusive, stored in variables that move on; giving them away, replacing them, changing them through shared access, and changing their owner while they are used are rejected.
- rustc gets an equivalent program for each fixture where one exists and agrees with its verdict, or the fixture says why SafeSharp is stricter. Random programs still agree with rustc now that loans end at their last use.
Later:
- structs deep Copy, non-copy owner fields, partial initialization; nested/drop paths; generics, FFI validation, exception cleanup, concurrency/capability tests.

Property-based tests: generate small well-typed supported programs (bounded loops and inputs, reproducible seeds), run C# vs native O0/O3; malformed/negative mutants (add use-after-move, conflicting borrow, scope escape). Minimize counterexamples, preserve seed and regression source. Generate MIR directly to stress dataflow solver separately. Time bound all fuzz runs. Do not execute arbitrary downloaded tests with unrestricted permissions; filter harnesses and isolate untrusted executables.

## Upstream Rust test strategy
Pin rustc release/commit tools and source tree SHA in docs/upstream-lock.json, which comes with the first ported test; none is ported yet. Use sparse checkout or pinned archive as practical. Start with dozens of straightforward Move/borrow tests in tests/ui/borrowck; inspect path at pinned revision. Then MIR opt, run-pass/ui and codegen tests, guided by rustc-dev-guide test formats. Upstream expected diagnostics, feature flags, edition, compiler revisions, platform-specific directives and test harness code vary. Translate meaning, not just syntax. Record mapping and manual review. Cases relying on Rust traits, macros, interior mutability, drop semantics or nightly features may be intentionally unsupported.

Statuses per test: translated+equivalent, conservative rejection, non-equivalent, unimplemented, blocked, actual pass/fail. Report denominator and counts of each. Passing translated tests is evidence, not proof. No blanket copying of source/tests with unknown licenses. Preserve notices and provenance; see refs.

Example comparison: Rust Box<i32> move -> SafeSharp sealed Box with int field move. Rust &mut int -> SafeSharp scoped ref int; Rust &int -> scoped in int, restricted explicit addressable place. Use rustc --emit=mir,llvm-ir with --crate-type=lib where appropriate and pinned flags; MIR textual output not stable interchange format. Use Miri optionally on equivalent Rust programs to detect UB specific to reference program (not proof for SafeSharp binaries).

## Native correctness / security review
LLVM structural verification on each module; run sanitized native test builds when supported (ASan/UBSan; note sanitizer coverage depends on generated IR/instrumentation, cannot guarantee all UB detected), optional Valgrind/counters. Inspect generated IR for UB hazards and target layout, inspect binary linker dependencies (e.g. readelf -d or objdump, avoid running untrusted ldd on arbitrary binaries). Runtime allocator injection tests for failures where feasible. Verify source diagnostics cannot be bypassed via alternate CLI commands; invalid source produces no output artifact.

Independent reviewer checklist: try to break move/loan analysis at CFG joins, loops, temporary arguments, owner/referent escape, calls, in parameters/readonly shallow refs, copies via implicit conversions, unreachable paths, early exits, drop ordering, stale pointers, integer overflow and out-of-bounds. Every counterexample becomes a regression. If uncertain, reject feature or narrow spec; do not ship unsafe acceptance. Keep a threat model/trusted computing base (Roslyn, verifier, LLVM, allocator, runtime/FFI). Note no protection against compiler bugs, OS bugs or malicious trusted dependencies.

## Benchmarks
Only after correctness gates; compare optimized .NET JIT (warmup, stable tier/GC settings), .NET NativeAOT if available, Rust release (pin flags), SafeSharp O3 and equivalent algorithms/data layout. Include allocation-heavy ownership example, arithmetic kernel, arrays, game-like entity update, parsing later. Report throughput, latency distribution p50/p95/p99, peak RSS, allocations, executable size, startup; document CPU/OS/toolchains, repeat counts, data sizes, warmup and variance. Use real samples not fabricated numbers; no unsupported claims. Distinguish throughput from tail latency. No-GC does not imply faster: allocation strategy, cache, checks, optimizer, JIT/PGO matter. Do not omit managed optimized idiomatic implementation.
