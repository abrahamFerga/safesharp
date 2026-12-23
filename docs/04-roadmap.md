# 04 — Roadmap, agent workflow and immediate implementation task

**Since 2026-12-23 the order of work is in [docs/DIRECTION.md](DIRECTION.md):** the goal v0.1, the work packages and the rules for sessions, decided in [ADR-0029](decisions/ADR-0029-decisions-and-direction.md). This file keeps the milestones and their gates. Where it names a next step that DIRECTION.md orders differently, DIRECTION.md applies.

## Scope, timeline, and economics
Owner is a senior .NET architect/Lead Engineer pursuing an original open-source systems language and a strong engineering portfolio. Budget concept: Claude subscription ~200 USD/month and separate ChatGPT subscription ~200 USD/month, not assuming unlimited usage, continuous autonomous access or guaranteed throughput. Human review, research and verification are the bottleneck. Initial target is a credible POC within weeks, an experimental MVP in months if gates pass, not a promised deadline or Rust-level production safety. Prior conversations suggested 2–4 weeks for a small native POC and roughly 90 days for an experimental MVP at full-time intensity; these are estimates, not commitments. At part-time pace expect longer. Focus time on fewer features and trustworthy evidence.

## M0 — Bootstrap and decide toolchain (first session)
1. Inspect current repo and owner docs; don't overwrite existing work. Run pwd, ls, git status, uname -a (or OS equivalent), dotnet --info, dotnet --list-sdks, rustc -Vv, cargo --version, clang --version, llvm-config --version, opt --version, llc --version, git --version, df -h and optionally available memory, checking whether tools are present. Do not assume Ubuntu/Linux or x86-64. Document exact observations in STATUS.md.
2. Select one host target; prefer Linux x86-64 for initial POC if VM is Linux x86-64. Choose stable SDK version, pinned C# version, matching LLVM/Clang versions. Confirm package/toolchain compatibility before installing or editing global environment. Ask owner about missing global prerequisites; propose commands suited to detected OS, not blanket sudo. Prefer repo-local tool manifests and explicit version locks.
3. Record ADR-0001 scope (strict source-compatible subset; no CLR in native application; compiler C#); ADR-0002 toolchain / backend; ADR-0003 narrow observable semantics and trap limitation. Record target supported features and non-goals.
4. Create solution/project structure as needed. Set deterministic build, nullable enabled, warnings treated as errors for own code as practical, fixed LangVersion, package locking, tests, .gitignore and docs/STATUS.md. Do not commit generated binaries or rust upstream checkout. Add README with scope and warning.
5. Establish build/test commands. If Git repo exists preserve user edits. No remote push, package publishing, or global installs without approval.

## M1 — Minimum end-to-end vertical slice (first working increment)
Do not over-engineer a complete AST or borrow checker before actual binary exists. Acceptance contract:
- Given file Program.cs:
~~~csharp
static class Program
{
    static int Main() { return 42; }
}
~~~
- Roslyn validates it, strict whitelist validates supported operations, lower to own typed MIR, validate MIR, emit legitimate LLVM IR, verify/link with installed compatible LLVM tools, execute native binary exit 42. Standard dotnet builds same source and exits 42. Native binary has no CLR or GC dependency.
- Automated test asserts all of the above. A separate invalid syntax fixture and valid C# unsupported fixture (e.g. a method using dynamic/reflection) fail for correct diagnostic; no extra native artifact.
- Show CLI check, emit-mir, emit-llvm and build. Implement actual exit statuses and short deterministic diagnostic output. Keep generated artifacts in build/test directories. Document actual reproducible commands.
- Expand in tiny iterations: int locals, int arithmetic, bool comparisons, if/else, while, static functions, short circuit, wraparound and CFG tests. Add test before adding each feature. Explicitly reject everything else. Do not advance until tests pass O0/O3. Demonstrate Sum(10) = 55 (see spec).

## M2 — Ownership prototype
- Implement class type layout for restricted sealed scalar-field classes, allocation/zeroing, field access, owning local semantics and move analysis.
- Write fixtures for successful move and use-after-move (read/write/re-move), branches/loops, rejected aliases and unsupported features.
- Add scope cleanup/drop elaboration and allocation/free instrumentation; verify exactly once on normal paths. Initially reject complex ownership flow you cannot verify, then implement drop flags and fixed-point analysis with tests.
- Gate: same actual Box example exits 42 on .NET and native; verifier catches bad examples and native debug/release allocation counts reconcile. No Rust transpilation or GC in native target.

## M3 — Lexical borrow checker
- Define place conflicts, loans, lexical scope graph, call loan contracts, CFG analysis. Start scalar locals/ref parameters; extend primitive fields only with explicit proof of root lifetime.
- Add shared/unique ref local/call tests, conflict cases, diagnostics with originating span, escape tests, conditional control-flow and loop cases.
- Gate: checked scoped ref/in examples run on both targets; forbidden aliasing accepted by stock C# rejected by SafeSharp. Native lifetime checks/IR correct. Unsupported reborrow/NLL/ref-return/threading explicit rejection. Independent adversarial review required before expanding scope.

## M4 — Arrays and first meaningful program
- Native owned int[] allocation, size/bounds checks, zero init, length, indexing, return/scope cleanup. Preserve C# valid-domain semantics; trap behavior documented.
- Example computation (histogram/checksum or simulation of integer entity state) with meaningful data sizes, no GC on native target, identical source on .NET, differential and property tests.
- Gate: repeatable tests and first preliminary benchmarks with honest caveats.
- Optional lightweight IDE analyzer using shared verifier once CLI stable (avoid divergent implementations).

## M5 — Expressiveness and validation
Done: copyable structs, all numeric types, generic monomorphization, strings, reborrowing, loans of fields, owners inside of owners, recursion and the console. ADR-0008 to ADR-0013 describe them, and `examples/m5` has the example programs that decided what was needed.

Proposed next, by value for realistic programs (the list of 2026-12-17; docs/DIRECTION.md has the order since 2026-12-23):
1. Done in M6: nullable owners (`Node?`) with checks for `null`, for lists and trees.
2. The basic .NET library for numbers and structs, see M7.
3. Arrays of owners and owners as type arguments.
4. Strings that are created at run time.
5. Lifetimes: non-lexical loans, returned references and lent objects, see M8.
6. Collections of objects and strings, see the last step of M7.

The original list of candidates:

Candidates ordered by value: copyable structs, more numeric types, generic monomorphization, Option/Result, vector, borrowed slices, strings, native library/FFI ABI with explicit contracts; advanced lifetime inference/reborrowing planned independently. Choose based on real example program, design docs and tests. NLL needs formal constraint/CFG design. Concurrency only once single-threaded safety and ownership of captured state established.
A practical v0.1 demo can be a library/kernel with unchanged managed/native source. Do not delay release until a complete standard library; describe limitations honestly.

## M6 — Owners that can be null
Done: `Node?` and `int[]?`, proofs that there is an object before each use, moves out of fields, references that move on along a list, and freeing without recursion. [ADR-0014](decisions/ADR-0014-nullable-owners.md) describes them, and `examples/m6` has a balanced search tree and a simulation that moves nodes between lists.

Gate: the same examples give the same output on .NET, at O0 and at O3. rustc agrees with the verdicts about random programs with `Option<Box<Node>>`. Structures of a million nodes are freed without using the stack. Independent adversarial review.

## M7 — Basic .NET library
Planned by the owner on 2026-12-17, to start after nullable owners (M6). A program should not have to contain its own list.

A program uses the .NET names, for example `using System.Collections.Generic;` and `List<int>`. With `dotnet` it gets the library of .NET. SafeSharp checks it against the same reference assemblies, but uses its own implementation in the native program. ADR-0011 already does this for `System.Console` and `Math.Sqrt`.

Rules:
- The library is written in SafeSharp, on top of the native runtime, and passes the same analyses as any program.
- Members are supported one by one, by their exact signature, with the results, effects and failures that they have in .NET. Every other member is rejected with a diagnostic.
- A collection is an owner like an object of the program: assigning it moves it. Changing a collection inside its own `foreach` is rejected, where .NET fails at run time.
- The native program only contains the parts of the library that it uses.
- Types that .NET does not have, such as `Option<T>` and `Result<T, E>`, get names of their own, and a reference library for the managed target. Decided on 2026-12-23 (ADR-0029): they are C# 15 unions (ADR-0020, ADR-0028 option A) in the library `SafeSharp.Core`, namespace `SafeSharp`.

Steps:
1. Done: `List<T>`, `Stack<T>` and `Queue<T>` for numbers and structs, and more of `Math`. [ADR-0023](decisions/ADR-0023-library.md) has the members, and `examples/m7` uses them.
2. Done: `Dictionary<K, V>` and `HashSet<T>` for the same values, except for floating-point keys, and searching and sorting. [ADR-0024](decisions/ADR-0024-dictionaries-and-sets.md) has the members and the order of loops.
3. After M8: collections of objects and strings, and `StringBuilder`. This also needs arrays of owners and strings that are created at run time. M8 decides how `people[0]` gives access to an object without moving it. Four parts, each with an ADR first:
   1. Arrays of objects, `Node?[]`: implemented and reviewed; the findings of the review, and of a second review of the corrections, are corrected, see docs/STATUS.md. [ADR-0026](decisions/ADR-0026-arrays-of-owners.md) has the rules.
   2. Owners as type arguments, for `List<T>` and the other collections of objects: the library for any `T`, reading an element lends it, and `T?`; also `out` for objects, and collections and arrays as elements. Implemented and reviewed (WP-11 in docs/DIRECTION.md), see docs/log/2026-12-23-claude-amazing-thompson-g1kxn9.md. [ADR-0021](decisions/ADR-0021-owners-as-type-arguments.md) has the rules and the members.
   3. Strings that are created at run time, and `StringBuilder`. Designed and accepted (ADR-0029), not implemented: [ADR-0027](decisions/ADR-0027-runtime-strings.md) has the rules, the tests and the order of implementation, and what the next part needs from them. WP-12 in docs/DIRECTION.md.
   4. Collections of strings. ADR-0033 first; WP-13 in docs/DIRECTION.md.

Gate: an ADR before the implementation. Every supported member has differential tests, and random sequences of operations give the same output on .NET, at O0, at O3 and with the checked heap. Programs that use unsupported members are rejected for that reason.

## M8 — Lifetimes
Planned by the owner on 2026-12-17, to start after the first two steps of M7. The last step of M7 needs M8.

Status: done. [ADR-0025](decisions/ADR-0025-lifetimes.md) has the rules and the differences from Rust, and `examples/m8` uses them. Two rounds of independent review found no unsafe program and no miscompilation; their other findings are corrected or documented, see docs/STATUS.md.

Before M8, a loan lasted until the end of the block of its reference, and a reference could not be returned or stored. Lifetimes stay without a syntax of their own, because every program must be valid C#: the compiler infers them from the code and from what C# has, such as `scoped`. Where C# cannot express a relation between lifetimes and the compiler cannot infer it, the program is rejected.

Steps:
1. Non-lexical loans: a loan ends when its reference can no longer be used, not at the end of the block. Liveness on the control flow graph is enough, because a reference holds the loans of every reference that it was made from; see ADR-0025 and docs/02.
2. Returned references, such as `static ref int First(ref int a, scoped ref int b)`. The caller treats the result as a loan of every argument that it may refer to: all reference parameters that are not `scoped`, and the objects that are passed. The official compiler does not restrict references into objects, because the garbage collector keeps those alive.
3. Lent objects: a method or an indexer gives access to an object that keeps its owner, for `people[0]`. A C# signature does not say whether a returned object is lent or given away, so the compiler infers it, as ADR-0009 does for methods that change their object.

Later, not in this milestone: references stored in `ref struct` types, such as `Span<T>`.

Gate: an ADR with the rules before the implementation, and an independent adversarial review. Equivalent Rust programs get the same verdict, or the difference is explained. Programs that were rejected because of dangling or conflicting references are still rejected. Random programs give the same output on .NET, at O0, at O3 and with the checked heap.

## v0.1
Decided on 2026-12-23 ([ADR-0029](decisions/ADR-0029-decisions-and-direction.md), direction 2). One release that a C# programmer can try and a reviewer can check: everything in `main`; all of M7; unions of values with `Option<T>` and `Result<T, E>`; programs of more than one file; UTF-8 input and output; buffered output; one flagship program of several files, a tool that reads JSON and writes it formatted; measurements against .NET, Native AOT and Rust; an independent review of the whole. Both targets, green in CI. docs/DIRECTION.md has the table, the work packages and what is left out on purpose.

Gate: the flagship is accepted unchanged and gives the same output on .NET, with Native AOT, and natively at O0 and O3 on both hosts. Every work package before it passed its own gate. The findings of the review are fixed or listed. The owner releases.

## Native AOT as a reference
Decided by the owner on 2026-12-17. Native AOT compiles C# to native code without a JIT and already excludes what cannot work that way, such as loading or generating code at run time. SafeSharp should stay a subset of the C# that works with it: SafeSharp ⊂ C# that works with Native AOT ⊂ C#. Programs must still compile unchanged with the official C# compiler.

Native AOT still has a garbage collector, and two variables can refer to the same object. So it is no guide for memory: the ownership rules follow Rust.

1. Filter for new features, from now on: SafeSharp does not support a feature or a member of the .NET library that does not work with Native AOT. Passing the filter is necessary, not sufficient. This applies to M7 in particular.
2. Third target in the differential tests: every accepted program builds with Native AOT without trimming or AOT warnings, and gives the same result as with .NET and SafeSharp.
3. Benchmarks against Native AOT: size of the executable, time to start, memory and speed.
4. Where .NET programs would use reflection, for example for JSON, look at code that is generated at compile time first.

Points 2 and 3 need the Native AOT compiler package of .NET, which is not installed. It was approved on 2026-12-23 (ADR-0029, 2.5), for the pinned runtime version, restored by NuGet with a lock file. Point 2 runs for the examples and one fixture for each feature family, each night and on request, not for every fixture on every push (2.6; WP-06 in docs/DIRECTION.md). Until a run exists, no document claims a result against Native AOT.

## After M5 — Self-hosting
Long-term goal, not a commitment and not part of v0.1. It does not change the scope, order or gates of M2 to M5. [ADR-0004](decisions/ADR-0004-self-hosting.md) has the reasons, invariants and open questions. Since 2026-12-23 (ADR-0029, direction 8) the goal ends with step 2, which comes after v0.1; steps 3 and 4 are no longer planned, because Roslyn decides what valid C# is.
1. Language features that a compiler needs, including a recursion and stack-depth contract.
2. Native middle end: reads versioned MIR from the Roslyn frontend, verifies it, checks ownership and borrowing, emits LLVM IR. Gate: same diagnostics and LLVM IR as the .NET version on the full suite; malformed MIR rejected.
3. Not planned since 2026-12-23: own frontend for the subset. Gate: same accept or reject decisions as Roslyn plus the allowlists, with every difference explained.
4. Not planned since 2026-12-23: fixpoint. Gate: the .NET-hosted and native compilers emit identical LLVM IR for the compiler's own source, and the full suite passes with the native compiler.

## Agent roles (owner may split between Claude Code and another agent)
- Architect/coordinator: ADRs, scope, integration, milestone acceptance. Owner approves semantic changes.
- Frontend: Roslyn and whitelist/lowering, deterministic spans.
- Analysis: typed MIR verification, ownership, loans, drop correctness.
- Backend: LLVM emission, allocator/ABI, verification and linking.
- Independent verifier: translated Rust tests, differential fuzz/property tests, review soundness.
- Documentation/examples: spec updates, how to run, benchmarks and release notes.
For parallel work: interfaces and versioned spec before branching, separate worktrees/branches and file ownership if available. Do not spawn many agents on same files or let each invent incompatible IR. Keep tasks small, define tests and integration points. Independent reviewer should challenge implementation; no circular self-validation. Repeatedly inspect actual outputs; no assumptions about whether agents have executed commands.

## Operating loop
At start of each session: read CLAUDE.md, STATUS.md, relevant docs/ADRs; inspect git status/build, identify smallest next gate. Plan, then execute within permission boundaries. For each change: write tests, implement, run actual tests, inspect results, review negative paths, update spec if deliberate, update status. Avoid giant generated diffs. Maintain TODOs with an explicit decision/tracking issue and fail-closed behavior. Record actual failures and skipped tests, no fake green. Use explicit review handoff with diffs and reproduction commands. Document decisions rather than relying on chat history.

## Definition of done for POC (M1–M4)
- C# implementation of compiler core using Roslyn and own MIR/borrow checker, native LLVM backend (not Rust backend). Source unchanged across targets.
- One target platform with pinned toolchain; real build output and native executable, no CLR/tracing GC verified. Compiler can run via dotnet; generated binary cannot require dotnet.
- Correct scalar behavior, restricted owner types, move checking, lexical loans and drop logic within defined feature set; arrays if M4 achieved. Rejection for every unsupported path. No production safety claims.
- Automated C# compatibility/semantic differential suite, Rust-equivalent accepted/rejected ownership suite with provenance, IR verification, allocation/drop tests, optimized and unoptimized native tests, documented coverage and limitations.
- Example projects, CLI instructions, reproducible benchmarks if run, design spec, status, third-party licensing. Independent review finding status documented.
- No claim of complete Rust safety or all C# compatibility. No unsupported feature silently lowered. A valid POC can be small and still meet the objective.

## Portfolio/public positioning (when ready)
Describe it as "an experimental ownership-checked, GC-free native systems language that is a strict source-compatible subset of C#." Demonstrate same .cs file both targets, actual diagnostics, disassembly/LLVM, measurable memory behavior and reproducible verification. Explain AI-assisted workflow accurately; owner must be able to explain algorithms, tradeoffs, LLVM hazards and safety limitations. Do not present test coverage as a theorem. Public repo, license chosen by owner, upstream attributions and contributor docs when appropriate; no publishing without authorization.
