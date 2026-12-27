# Direction

The working plan of SafeSharp since 2026-12-23. Read it after CLAUDE.md. The decisions behind it, with their reasons, are in [ADR-0029](decisions/ADR-0029-decisions-and-direction.md). The owner can change anything here.

CLAUDE.md stands above this file. Where the two differ, CLAUDE.md applies, and the difference is an error here.

This file is edited only when something is merged into `main`, by the session that merges. A session on a work branch writes its record to `docs/log/` (see "Rules for sessions").

## Where the project is
- In `main` since 2026-12-23: M0 to M6, M8, the first two steps of M7, arrays of objects, and collections of objects with generic code for any type (ADR-0021, WP-11, merged on 2026-12-23). Two targets, Windows x64 and Linux x64. The pin is .NET 11 (SDK 11.0.101) and C# 15 since WP-01 was merged on 2026-12-23. CI runs the full suite on both for every pushed branch. The MIR verifier proves that lent objects stay in their place since WP-05, merged on 2026-12-23. One Windows test failed now and then in CI: unlimited recursion that ends with an access violation instead of a stack overflow. A cause of that status is corrected, but whether it was this one is not known (WP-16).
- In `main` since 2026-12-27, when the owner asked for the merge: everything of v0.1 except the release (WP-17), and after it interfaces as constraints (ADR-0034), files, sockets and threads (ADR-0036 to ADR-0038), the API of `examples/v02`, the middle end in the subset (ADR-0041), and structs, unions, results and options with objects (ADR-0030). The preparation of v0.1 followed on the same day: `main` is at c70c50b, the candidate for the release. What is left: the release of v0.1, and the measurements on a quiet computer. Record: [log](log/2026-12-24-claude-safesharp-sessions-management-54013c-ue8hng.md).
- One branch on GitHub has commits that are not in `main`, after WP-11 was merged on 2026-12-23: `claude/adr21-step1-generic-code-985b01-e7aluf`, another implementation of step 1 of ADR-0021. It changes the same code in another way, so it cannot be merged as well. What its tests found is corrected in `main`, and 42 of its fixtures are taken over (ADR-0021, "The parallel implementation of step 1"). Whether it is deleted is for the owner to decide.
- One question waits for the owner, and nothing depends on it: when WP-18 is done (ADR-0035, "Open questions"). ADR-0029, section 5, lists the few actions that need the owner's hands.

## The goal: v0.1
One release that a C# programmer can try and a reviewer can check.

| Part | What it means |
| --- | --- |
| Language | Everything in `main`; all of M7: collections of objects, strings created at run time, `StringBuilder`, collections of strings; unions of values, `Option<T>` and `Result<T, E>`; programs of more than one file |
| Text | UTF-8 input and output under the environment contract of ADR-0031; buffered output |
| Flagship | One program of several files that is a real tool: it reads JSON from the standard input and writes it formatted, or an error with line and column. Same source on .NET, with Native AOT and natively |
| Evidence | CI green on both hosts; the examples and one fixture for each feature family also built with Native AOT; measurements against .NET, Native AOT and Rust in docs/benchmarks.md; an independent review of the whole, with its findings fixed or listed |
| Documents | README, docs/01 and docs/diagnostics.md say what v0.1 is and is not; docs/STATUS.md fits on a few screens |

Not in v0.1, however attractive: inheritance, exceptions, delegates and lambdas, LINQ, `async`, threads, `Span<T>`, foreign functions, static fields that change, interfaces, unions with owners, a third target, a newer LLVM, optimization attributes, a NuGet package before the owner publishes one.

**The flagship decides.** It is written first, as ordinary C# that runs on .NET and avoids what the list above excludes (WP-17a). What SafeSharp rejects in it is the list of what the language still needs. A member of .NET or a feature that neither the flagship nor an accepted ADR needs is not added.

**v0.1 has more than this plan.** Interfaces as constraints, files, sockets, threads, and structs, unions and results with objects were finished before the release. The candidate since 2026-12-27 is the state of the branch with version 0.1.0, not 30c6950, whose version is 0.1.0-m7. The buffered output became one system call for each write ([ADR-0040](decisions/ADR-0040-output-buffer.md)). The owner can decide otherwise until the release.

## What changed on 2026-12-23
1. **The compiler trusts the person who runs it.** Work on the output path (`-o`) stops. Findings about races, links, special files, other allocators or root are written into "Known limits", where the owner sees them; they are not gates.
2. **v0.1 is the target,** see above.
3. **One notion of how a value is copied:** Copy, Share (strings) or Move (owners), computed from the parts of a type by one function. ADR-0030.
4. **Inference stops where a body is hidden.** Inferred contracts become visible and tested (WP-07). Interfaces, delegates and separate libraries need declared contracts first.
5. **One reference library,** `SafeSharp.Core`, namespace `SafeSharp`, for what .NET lacks.
6. **The environment is part of the contract:** .NET in globalization-invariant mode, UTF-8 console. ADR-0031.
7. **More than one file.** ADR-0032.
8. **Self-hosting ends at the middle end.** Stage 2 of ADR-0004 is the goal after v0.1 and the yardstick for the language. A frontend of our own is not planned: Roslyn decides what valid C# is.
9. **Records and parallel work:** a log file for each session, a short STATUS, reserved ADR numbers, CI as the evidence of a gate, and two rounds of review before what is left goes to "Known limits".
10. **The MIR verifier closes its gap** before collections lend elements (WP-05). It came otherwise: ADR-0021 was implemented at the same time as this plan was written, and is in `main` without it. WP-05 followed on the same day and is in `main`.

## Work packages
A package is done when its gate passed in CI on both hosts and it is merged into `main`. "Files" are the ones a package owns; touching others needs a reason in the log.

### Tools and records
These do not change the lowering and can run next to each other.

| WP | What | Files | Gate |
| --- | --- | --- | --- |
| WP-16 | **Done:** the gate passed on af1884c, 50 passes in a row on each of two runners (run 51558678024). **The stack test on Windows. Corrected in part on 2026-12-23,** see ADR-0010, "The end of the stack on Windows": every Windows program keeps 20 KB of stack for handling its overflow. The failures below were not reproduced. What is left is the gate: 50 passes in a row on the Windows runner, through a workflow that is started by hand. The text below is from before. `StackTests.Unlimited_recursion_ends_the_program` ended with `0xC0000005` instead of `0xC00000FD` at levels 0 and 3 in two of the twelve Windows jobs of CI that had finished on 2026-12-23 by 07:40 UTC (51252086385 and 51258137430); it passed in the other ten, also with the code of `main` before the move of the pin. The Windows job logs its processor since WP-01: 51260190150 passed on an Intel Xeon Platinum 8573C with AVX-512 and 51271118698 on an AMD EPYC 7763 without, so AVX-512 alone does not decide it; the processors of the two failures are not known. Reproduce it: run the test many times on the Windows runner, through a workflow that is started by hand, or on the laptop. Find where the stack ends when the status is wrong. Things to rule out, none of them verified: the end of the stack is reached inside a system function, such as the allocator that `Deep` calls twice, which handles the overflow and returns, so that the guard page is gone at the next call; memory is short while other tests run, and Windows cannot commit the next page of the stack; a frame that passes the guard page without touching it. Then fix the program, the runtime or the test, and write the cause into ADR-0010. Do not skip the test, repeat it until it passes, or accept both statuses without the cause. A change to the emitter or the runtime gets an independent review. | `StackTests.cs`, `LlvmRuntime.Windows.cs`, `LlvmEmitter.cs`, ADR-0010, perhaps a workflow started by hand | The cause is written down with its evidence; `StackTests` passes 50 times in a row on the Windows runner |
| WP-01 | **Done:** the move of the pin (ADR-0020 step 3), merged into `main` on 2026-12-23. Floating point converts to small integer types as on .NET 11 (ADR-0008, docs/01); ADR-0029's decisions are in ADR-0020 and ADR-0028 (option A). Record: [docs/log/2026-12-23-claude-adr20-step3-pin-move-10llk0.md](log/2026-12-23-claude-adr20-step3-pin-move-10llk0.md). | — | CI green on both hosts on the merged commit; the corpus as recorded; `differential/m5/floating_point_to_integer_at_the_borders` |
| WP-02 | **Done,** merged into `main` on 2026-12-27. **One LLVM for every host** (ADR-0029, 2.4). Discovery takes `SAFESHARP_LLVM_BIN` or the bootstrap's folder and no longer looks in `C:\Program Files\dotnet\packs`. `tools/windows/bootstrap.ps1` also sets up the laptop, with SDK 11 from the zip. One set of LLVM hashes in `toolchain-lock.json`. After WP-01. | `NativeToolchain.cs`, `tools/windows`, `docs/toolchain-lock.json`, README, ADR-0002 | CI; a test that a pack in `Program Files` is not found |
| WP-03 | **Done:** small decided changes (ADR-0029, 2.9, 2.15, 2.17, 2.19), merged into `main` on 2026-12-23: `-o -` for `emit-mir` and `emit-llvm`; a `mallopt` that returns 0 is ignored; `-Wl,--fatal-warnings`; `tar --no-same-owner`. Record: [docs/log/2026-12-23-claude-safesharp-sessions-management-54013c.md](log/2026-12-23-claude-safesharp-sessions-management-54013c.md). | — | CI |
| WP-04 | **Done,** merged into `main` on 2026-12-27. **Records.** docs/STATUS.md becomes the summary of `main` in at most 150 lines; its "Results" and "Independent review" move to `docs/log/` by date, unchanged. ADR-0015 keeps its decision; its implementation sections move to `docs/log/`. Nothing is deleted. Done by the session that merges, after the open branches of 2026-12-23 are in `main`. | docs only | Every moved paragraph is found again by `git grep` |
| WP-06 | **Done,** merged into `main` on 2026-12-27. **Native AOT as the third target** (ADR-0029, 2.5 and 2.6). Report what the hosts lack first. A test class builds the examples and one fixture for each feature family with Native AOT and compares the output; a workflow runs it each night and on request. After WP-01. | new test class, new workflow, lock file | The job is green; no trimming or AOT warning; differences are findings |
| WP-07 | **Done,** merged into `main` on 2026-12-27. **Printed contracts** (direction 4). `safesharp contracts <files>` prints for each method whether it changes its object, what it lends and how. Golden files for the examples and the library. | `SafeSharp.Cli`, read-only access to `MethodEffects` and `LentObjects`, new tests | CI; a changed body in a test changes the printed contract |
| WP-08 | **Done,** merged into `main` on 2026-12-27. **More than one file.** ADR-0032 first: `safesharp build a.cs b.cs`, a folder, diagnostics with file names, fixtures that are folders. `partial` stays rejected. | `CSharpProgram.cs`, `RoslynFrontend.cs`, `SafeSharp.Cli`, the fixture loader | ADR accepted; CI; an example of several files on both targets |
| WP-09 | **Done,** merged into `main` on 2026-12-27. **The environment contract.** ADR-0031 first, with measurements on .NET 11 on both hosts: what globalization-invariant mode does for each member that ADR-0011 and ADR-0027 name, and how a managed program gets a UTF-8 console in the tests. Then: the managed side of the tests runs in that mode; the runtimes write and read UTF-8; literals outside ASCII. | ADR; then `Harness.cs`, `LlvmRuntime.*.cs`, `SubsetSyntaxValidator.cs` | ADR accepted and reviewed; differential fixtures with text outside ASCII on both hosts |
| WP-10 | **Done,** merged into `main` on 2026-12-27. **Buffered output.** Flushed when the buffer is full, before each read of the input, before a failure message and at the end. The output before a failure stays what .NET writes. | `LlvmRuntime.*.cs`, their tests | CI; the failing fixtures unchanged; a measurement before and after |
| WP-17a | **Done,** merged into `main` on 2026-12-27. **The flagship, on .NET first.** `examples/v01/`: the JSON tool as ordinary C# 15 of several files, with inputs and expected outputs, running on .NET. A file next to it lists every diagnostic that `safesharp check` reports for it today. No test of the suite uses it yet. | `examples/v01/` | It runs on .NET; the list exists |

### The language
These change the lowering, the analyses or the emitter. **At most two sessions at a time,** one in each lane. Each step of an ADR is merged when its own gate passes.

| WP | What | Before it | Gate |
| --- | --- | --- | --- |
| WP-05 | **Done:** references to objects in MIR (direction 10), merged into `main` on 2026-12-23. A reference to an object is not a reference to its place, and the verifier rejects every way to replace or take the object through it (ADR-0025, "References to objects"). Record: [docs/log/2026-12-23-claude-safesharp-sessions-management-54013c.md](log/2026-12-23-claude-safesharp-sessions-management-54013c.md). | — | Verifier tests with MIR written by hand; every fixture keeps its verdict and output; independent review |
| WP-11 | **Done:** collections of objects, ADR-0021, steps 1 to 8, merged into `main` on 2026-12-23, without WP-05, which was planned before its step 3. Record: [docs/log/2026-12-23-claude-amazing-thompson-g1kxn9.md](log/2026-12-23-claude-amazing-thompson-g1kxn9.md). | — | The gates of ADR-0021; CI green on both hosts on the merged commit |
| WP-12 | **Done,** merged into `main` on 2026-12-27. **Strings created at run time:** ADR-0027, steps 1 to 8. Lane B. | Step 1 of WP-11 in `main` (done) | The gates of ADR-0027 |
| WP-13 | **Done,** merged into `main` on 2026-12-27. **Collections of strings, and the next members.** ADR-0033 first: strings as type arguments and keys (ADR-0027, "What part 4 needs"), `Console.ReadLine`, and the string members that the flagship uses. Lane A. | WP-11, WP-12 | ADR accepted; its gates |
| WP-14 | **Done,** merged into `main` on 2026-12-27. **Unions of values:** ADR-0020, sections 2 to 4, with `switch` expressions and type patterns. First measure with the C# 15 compiler what ADR-0020 and ADR-0028 could only infer. Lane B. | WP-01, WP-12 | The gate of phase 1, with the Native AOT run of WP-06 |
| WP-15 | **Done,** merged into `main` on 2026-12-27. **`SafeSharp.Core`** with `Option<T>` and `Result<T, E>` as unions: ADR-0028, option A. Lane B. | WP-14 | Its fixtures on .NET, natively and with Native AOT; the flagship uses it |
| WP-17 | **Waits for the owner:** the release. The text is in [releases/v0.1.0.md](releases/v0.1.0.md). **v0.1.** The flagship is accepted unchanged and runs on both targets; measurements against .NET, Native AOT and Rust; an independent review of everything since M6; README and docs; the list of known limits. The owner releases. | everything above | The table "The goal: v0.1" |

Lane A: WP-05, WP-11, WP-13. Lane B: WP-12, WP-14, WP-15. If WP-16 ends in a change to the emitter or a runtime, it is merged before the lanes start. A session in one lane merges `main` into its branch each day that `main` moved.

### After v0.1, in this order
Changed on 2026-12-23 by [ADR-0035](decisions/ADR-0035-apis-and-benchmarks.md), which the owner accepted: a small API comes before self-hosting.

1. **Interfaces as constraints,** without boxing, with declared contracts. ADR-0034. This brings `IComparable<T>`, `IDisposable`, sorting of objects and keys of a program's own types.
2. **An API that answers requests over the network,** and what it needs: files, sockets, threads. WP-19 to WP-24 below.
3. **The middle end in the subset:** stage 2 of ADR-0004, starting from the trial in `examples/self-hosting`.
4. Then, as examples ask for them: shared objects that nothing can change; `file:line` in failure messages; `checked`; an analyzer that shows the diagnostics in the editor; `Span<T>`; calling methods of the object in a constructor; more members of `HashSet<T>`.

In the other lane, when two sessions work: **kinds, and unions with owners.** ADR-0030 (it may be written earlier): structs, tuples and unions that contain owners, the hidden copies of C# rejected for them, patterns that lend, results with objects and strings.

| WP | What | Before it | Gate |
| --- | --- | --- | --- |
| WP-18 | **In `main` since 2026-12-27; the measurements on a quiet computer are missing.** **The benchmarks that are possible now:** everything measured again on .NET 11, a program with collections of objects, Native AOT as a fourth side, and the benchmark program on Linux (it runs on Windows only). v0.1 needs these measurements anyway (WP-17); this does them earlier. Changes tools only. | WP-06 for the part with Native AOT | docs/benchmarks.md with raw numbers from a quiet computer |
| WP-19 | **Done,** merged into `main` on 2026-12-27. **The API on .NET first:** `examples/v02/`, the managed side of the types of `SafeSharp.Core` that it needs, as a draft for ADR-0036 to ADR-0038, requests with expected answers, the Rust version, and the list of what SafeSharp rejects | WP-17, ADR-0034 | It runs on .NET; the list exists |
| WP-20 | **Done,** merged into `main` on 2026-12-27. **Resources and files:** ADR-0036 | WP-19 and interfaces in `main` | ADR accepted; every way to forget to close is rejected, also by the verifier with MIR written by hand; errors compared with .NET on both hosts; independent review |
| WP-21 | **Done,** merged into `main` on 2026-12-27. **Sockets:** ADR-0037 | WP-20 | The same, with connections that end early, are reset, stay silent or send one byte at a time |
| WP-22 | **In `main` since 2026-12-27; the measurements on a quiet computer are missing.** **The API on one thread** | WP-21 | The flagship gives the same bytes on .NET, with Native AOT and natively; broken requests; the long run without growing memory; the measurements |
| WP-23 | **Done,** merged into `main` on 2026-12-27. **Threads:** ADR-0038 | WP-20; the design reviewed first | rustc agrees with the verdicts about what can be sent and shared; stress tests on both hosts; the question of sanitizers (ADR-0029, 2.22) answered; independent review |
| WP-24 | **In `main` since 2026-12-27; the measurements on a quiet computer are missing.** **The API on several threads** | WP-22, WP-23 | As WP-22, with the measurements of many connections |

WP-18 does not wait for v0.1. The others do. Whether it is done as soon as WP-06 is done, or at the end of v0.1, is an open question of ADR-0035.

### Not planned
A frontend that replaces Roslyn. Reference counting or a collector for objects that change. More rules for the output path. A message for stack exhaustion. Sanitizer builds. A SIGSEGV handler in the checked heap. Option B of ADR-0028. Byte-for-byte equality with rustc's output.

## Rules for sessions
1. **Start.** Read CLAUDE.md, this file, the summary at the top of docs/STATUS.md and the ADR of your package. Run `git fetch origin` and look at the other branches and their files in `docs/log/`, to see what is taken. Inspect the machine and report what is missing.
2. **Take one package.** The one the owner gave you; otherwise the first free one whose "before it" is done. Your first commit is your log file, `docs/log/YYYY-MM-DD-<branch>.md`, with the package and "started". Push it as soon as you may (rule 8), so that the next session sees it.
3. **Your record is your log file:** what you did, the exact commands and their results, failures, what you did not verify, the next task and what you left out. In docs/STATUS.md, add one bullet at the top that sums it up and links the file; put nothing else there, so that merges stop losing text. Do not edit this file on a work branch, and never another session's log.
4. **An ADR before an implementation, a test before the code.** A new ADR takes its reserved number from docs/decisions/README.md, or the next free one, and adds its row there in the same commit. If two branches took one number, the second to be merged takes a new one.
5. **Questions.** A question about the language is decided in its ADR, under the authority that the owner delegated on 2026-12-16, and can be changed later. A finding outside what the compiler protects (direction 1) is a line in "Known limits". Everything else that needs the owner goes to "Decisions waiting for the owner" in docs/STATUS.md and to the first lines of your log, with your recommendation, and you go on with what does not depend on it.
6. **The gate is CI.** Push your branch; the run on both hosts is the evidence. Write its number into your log. A run on the laptop or on a cloud VM is welcome and proves nothing more.
7. **Review.** A change to an analysis, the MIR verifier, the emitter or a runtime gets an independent review by a session that did not write it, and its corrections get one more. A memory error or a wrong result is always fixed and reviewed again. Any other finding that is left after the second round goes to "Known limits". Documents and tools need no review.
8. **Commits and pushes follow CLAUDE.md:** they need the owner's approval, as your session got it. `main` moves only at the owner's request, to a commit that is green in CI. The session that merges updates this file and the summary in docs/STATUS.md.
9. **Everything in CLAUDE.md holds:** fail closed, no new syntax, no unjustified LLVM attributes, no claims without evidence, nothing outside the repository without the owner.
