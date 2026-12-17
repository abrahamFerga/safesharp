# 04 — Roadmap, agent workflow and immediate implementation task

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

Proposed next, by value for realistic programs:
1. Nullable owners (`Node?`) with checks for `null`, for lists and trees. Freeing a long list must not recurse.
2. Arrays of owners and owners as type arguments.
3. Strings that are created at run time.
4. Non-lexical loans.

The original list of candidates:

Candidates ordered by value: copyable structs, more numeric types, generic monomorphization, Option/Result, vector, borrowed slices, strings, native library/FFI ABI with explicit contracts; advanced lifetime inference/reborrowing planned independently. Choose based on real example program, design docs and tests. NLL needs formal constraint/CFG design. Concurrency only once single-threaded safety and ownership of captured state established.
A practical v0.1 demo can be a library/kernel with unchanged managed/native source. Do not delay release until a complete standard library; describe limitations honestly.

## After M5 — Self-hosting
Long-term goal, not a commitment and not part of v0.1. It does not change the scope, order or gates of M2 to M5. [ADR-0004](decisions/ADR-0004-self-hosting.md) has the reasons, invariants and open questions.
1. Language features that a compiler needs, including a recursion and stack-depth contract.
2. Native middle end: reads versioned MIR from the Roslyn frontend, verifies it, checks ownership and borrowing, emits LLVM IR. Gate: same diagnostics and LLVM IR as the .NET version on the full suite; malformed MIR rejected.
3. Own frontend for the subset. Gate: same accept or reject decisions as Roslyn plus the allowlists, with every difference explained.
4. Fixpoint. Gate: the .NET-hosted and native compilers emit identical LLVM IR for the compiler's own source, and the full suite passes with the native compiler.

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
