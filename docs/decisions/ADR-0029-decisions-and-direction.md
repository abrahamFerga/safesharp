# ADR-0029: The decisions of 2026-12-23, and the direction after M8

Status: accepted on 2026-12-23, under the authority that the owner gave that day: "Check all the decision to be taken for the project. You take them … If you think the project should take a different direction, or a different architecture or something write it down for other agents to work on it." The owner can change every line of it. It changes documents only; no code, pin or setting changed with it. [docs/DIRECTION.md](../DIRECTION.md) is the working plan that follows from it, and the place where sessions look for their next task.

## Context
Open decisions were in four places: "Decisions waiting for the owner" in docs/STATUS.md, the "Open questions" and "Decisions for the owner" of the ADRs, the proposals ADR-0020, ADR-0021, ADR-0026, ADR-0027 and ADR-0028, and the two review records of step 9 of ADR-0015. This ADR answers all of them in one place, so that no session waits for an answer.

Read for it, on `main` at b3cd387: CLAUDE.md, docs/01 to docs/05, docs/STATUS.md, every ADR, both records in docs/reviews, and the sizes of the sources. Also read, because they were being written the same day: the branches `claude/adr20-step3-pin-move-10llk0` (the move of the pin, and ADR-0028), `claude/amazing-thompson-g1kxn9` (the trial of ADR-0004) and `claude/trigger-more-agents-fd0fa8-ue9bhj` (the first green CI run on both hosts, merged into this branch).

What the reading showed, beyond the single questions:
- **The core is sound work.** The contract (a strict subset of C#), the three oracles, the MIR with its own verifier, the library written in the subset, the differential and random tests, the injected faults and the ADR before each implementation are right, and stay.
- **The records outgrew the code.** The compiler is 610 KB in 61 files. Its two test projects are 954 KB, and the fixtures another 554 KB. The documents are 800 KB, of which docs/STATUS.md is 166 KB and ADR-0015 another 166 KB. CLAUDE.md tells every session to read the status first.
- **Five days went to the edge, not the centre.** From 2026-12-18 to 2026-12-22 most of the work was the Linux target and then the output path: FIFOs, junctions, reparse tags of WSL, `/dev/stdout` as root. In the same days the language gained arrays of objects and three designs. A program still has one file, cannot join two strings and cannot keep an object in a list.
- **Parallel sessions collide in shared files.** Two lines of work used the same ADR numbers (0015 to 0018), and merges of docs/STATUS.md lost text that a later commit had to restore (61edb89).
- **Gates waited for one laptop.** "Windows: not run" blocks a merge, although CI runs the full suite on both hosts for every pushed branch.
- **Safety rests on the frontend in one known place.** ADR-0025 says that the MIR verifier does not check that a call with a lent object as `this` leaves the object in its place. Collections of objects (ADR-0021) lend elements everywhere.
- **Contracts are inferred from bodies.** Whether a method changes its object, lends its result, and lends it exclusively, is inferred over the call graph (ADR-0009, ADR-0025). That works while the compiler sees every body. Nothing says what happens when it does not.

## Decision
### 1. The proposals
| ADR | Decision |
| --- | --- |
| [ADR-0026](ADR-0026-arrays-of-owners.md), arrays of objects | **Accepted.** It is implemented, reviewed twice, in `main`, and CI passes on both hosts. |
| [ADR-0021](ADR-0021-owners-as-type-arguments.md), owners as type arguments | **Accepted as written.** It is the next work on the language, in its own order of implementation. |
| [ADR-0027](ADR-0027-runtime-strings.md), strings created at run time | **Accepted as written.** Counted, shared strings are the right design: a string cannot change and refers to nothing, so counting is complete and deterministic. |
| [ADR-0020](ADR-0020-csharp-15-unions.md), C# 15 unions | **Accepted,** except section 5 (unions with owners), which is a sketch written before M8 and is designed again with ADR-0030. Its ten decisions are below. |
| ADR-0028, errors that a caller can handle (on `claude/adr20-step3-pin-move-10llk0`) | **Accepted with option A only:** `Result<T, E>` is a C# 15 union. The struct of option B is not built. Its seven decisions are below. |

**ADR-0020, "Decisions for the owner":**
1. C# 15 and .NET 11: yes. The owner said "Do it!" on 2026-12-23.
2. When: now. The branches it waited for are merged.
3. The downloads: approved with 1. SDK 11.0.1xx, the packages that a restore for `net11.0` needs, and the image or archive for the local Linux.
4. On Windows the SDK comes from the zip archive, checked against its SHA-512, into a folder of the user that is not under `%LOCALAPPDATA%`; `tools/windows/bootstrap.ps1` does it. No installer and no change to `C:\Program Files\dotnet`. CLAUDE.md prefers local tools.
5. The compiler itself runs on `net11.0`.
6. Step 1 (C# 14 under SDK 10) is not done. Step 3 measured C# 13 to 15 together: the same MIR for the whole corpus.
7. LLVM comes from NuGet on every host, see 2.4.
8. Phase 1 as proposed: unions of values, and no empty union.
9. `Option<T>` and `Result<T, E>` are unions, see ADR-0028 below.
10. The Native AOT compiler package is approved, see 2.6. Phase 1 measures unions with Native AOT; it does not argue.

**The first CI run of the move of the pin failed, and what is decided about it.** Run 51252086385 on f5de808 failed on both hosts while this ADR was written. On Linux 3 of 1,870 integration tests failed, on Windows 5; the unit tests passed (1,035).
- On both hosts: the fixtures `conversions_through_int` and `compound_assignment_with_floating_point`, and `RandomProgramTests.Random_programs_agree_on_every_target` with 12 seeds. In both fixtures the native results are the recorded ones and only the managed side changed. Where .NET 10 gave `44` for 300.7 converted to `sbyte` or to `byte`, .NET 11 gives `127` and `255`; for 70000.2 it gives `32767` as a `short` and `65535` as a `ushort`, and for -1.5 it gives `0` as a `byte`. That looks like the nearest value of the small type, where ADR-0008 says that a type smaller than `int` takes the lowest bits of the result for `int`.
- **Decision: the pinned runtime is the reference.** C# leaves the result of such a conversion unspecified, so .NET decides, and SafeSharp follows the version that it pins. WP-01 measures the rule on .NET 11 for every pair of types that the subset converts, with NaN and the infinities, then amends ADR-0008 and docs/01, changes the emitter, and records the results again. The order matters: the rule is written before a recorded result changes. ADR-0008's note "like .NET 9 or later" becomes "like the pinned .NET". The fixture `conversions_through_int` gets a name that is still true.
- On Windows also: `StackTests.Unlimited_recursion_ends_the_program` at levels 0 and 3 ended with the status -1073741819 (access violation) where -1073741571 (stack overflow) is expected. **This does not come from the pin.** The same two tests failed in the same way in run 51258137430, on this ADR's own first commit, 39a3595, which changes documents only and still has .NET 10. They passed in the runs of `main` on b3cd387 (51249566145) and of `claude/amazing-thompson-g1kxn9` (51254643052), on the same runner image (`windows-2025-vs2026`, 20261213.340.1), within the same 90 minutes. So the test fails now and then on Windows, with the code that is in `main`. No record before this one mentions it.
- **Decision: the stack test is its own work, WP-16, and it comes first.** The status is not a detail: `0xC00000FD` is the evidence that a full stack ends at its guard page. An access violation in its place means that the evidence is missing for that run, and nobody knows yet why. No expectation changes, and the test is neither skipped nor repeated until it passes, before the cause is written down. If the cause is in the native program or its runtime, it is an error to fix and to review; if it is in how Windows reports the end of a stack, the test and ADR-0010 say so.
- Nothing was changed for either finding in this session; the branch of the pin belongs to another session, and the stack test needs a Windows machine. The move of the pin stays decided. It is not merged before CI is green on both hosts.

**ADR-0028, "Decisions for the owner":**
1. Option A. One type, not two: the struct of option B would hold values only, as phase 1 of the union does, and would be replaced a few weeks later. What blocked A on 2026-12-23 is gone: the pin moves, and the downloads and the Native AOT package are approved. Until phase 1 is in `main`, programs use `bool` with `out`, as today.
2. The reference library for the managed target: yes, see direction 5.
3. The namespace is `SafeSharp`. The name of the project stays provisional; a rename before a release is a mechanical change.
4. Names: the case types `Ok<T>`, `Err<E>`, `Some<T>` and `None`. In the body of the union `IsOk`, `IsErr`, `Unwrap()` and `UnwrapErr()`, and the matching members of `Option<T>`. No `Value`, `HasValue` or `TryGetValue`. Before any of it is written, the three questions that ADR-0028 could not measure are measured with the C# 15 compiler: static `Ok` and `Err` next to the case types, `is` patterns on `this` in a union's body, and a member named `Value`.
5. Empty results are rejected at compile time, with the rule of phase 1 for empty unions, and the tag is still checked at run time.
6. The failures as proposed: `result has no value`, `result has no error`, and `InvalidOperationException` on .NET.
7. `Option<T>` for values comes in the same step. `C?` stays the option of an object.

Notes on the open questions of the accepted proposals:
- ADR-0021, taking an element out of a `List<T>` and exchanging two elements: answered in principle. A static helper in the reference library (direction 5), not an inference that `var p = list[i]; list.RemoveAt(i);` moves. It is added when an example needs it, with an amendment of ADR-0021.
- ADR-0027, section 6 (the minus sign, members that use the culture, ASCII in literals and output): it stands until ADR-0031 (direction 6) replaces it. Nothing in steps 1 to 5 of ADR-0027 changes.

### 2. The questions in docs/STATUS.md, the reviews and ADR-0015, ADR-0019 and ADR-0022
| # | Question | Decision | Reason |
| --- | --- | --- | --- |
| 2.1 | Raise CI's time limits? | No. 30 minutes for Linux and 60 for Windows stay. They are raised when a job of `main` uses more than three quarters of its limit twice in a row. | The runs on 5d22681 and b3cd387 took 12 and 11 minutes on Linux and 31 and 41 on Windows. The 29 minutes of Linux before were 36 tests that waited 60 seconds each. Three quarters of the Windows limit are 45 minutes, so the Windows job is the one to watch. |
| 2.2 | CI as a required check of `main`? | Yes: `main` only moves to a commit on which both jobs passed. | The runs of `main` are green since 5d22681. The setting needs the owner, see section 5, and it waits for WP-16: with a test that fails now and then, a required check would stop `main` at random. |
| 2.3 | Whose run is the evidence of a gate? | CI's, on both hosts. A run on the owner's laptop is welcome and no longer required. | CI runs the full suite for every pushed branch, with pinned tools that are checked before use. The laptop was the bottleneck. |
| 2.4 | LLVM from NuGet on the laptop too (ADR-0020 decision 7, ADR-0022)? | Yes. One source on every host: the pack 10.0.12 from NuGet, checked by hash when it is fetched. Discovery stops looking in `C:\Program Files\dotnet\packs`; it takes `SAFESHARP_LLVM_BIN` or the folder of the bootstrap. | Today the laptop takes the newest workload pack that reports 19.1.0, whatever its bytes are. A pin that is not enforced is not a pin. |
| 2.5 | The Native AOT compiler package? | Approved: the ILCompiler packages of the pinned runtime version, restored by NuGet with a lock file. Nothing is installed outside the NuGet cache. | docs/04 planned the comparison on 2026-12-17. Native AOT is the closest thing to SafeSharp that exists: C# to native code, with a collector. No comparison says more. |
| 2.6 | How much runs with Native AOT? | The examples, one fixture for each feature family, and the benchmarks, in a job of its own that runs each night and on request. Not every fixture on every push. | A Native AOT build takes many seconds for each program. |
| 2.7 | The seven packages 10.0.12 in the NuGet cache of the laptop? | Remove them. | Nothing uses them, and after the move of the pin they are the wrong version. |
| 2.8 | On Windows, `-o` in a folder that the user cannot list? | Still refused (SS300). | Fail closed. The case is rare, and allowing it opens the file by name. |
| 2.9 | On Linux, links at the output path, and `-o /dev/stdout` as root? | The rule stays: the type is judged after following links, and a link to a regular file is replaced. New: `-o -` writes to the standard output for `emit-mir` and `emit-llvm`; `build -o -` and `-o -` with `--diagnostics-format json` are usage errors. The message for a refused device or FIFO names `-o -`. | People name `/dev/stdout` because the command has no other way to write there. Give them the way, instead of more rules about paths. See direction 1. |
| 2.10 | Writing into a special file in place? | No. | Nobody asked for it. |
| 2.11 | Should ADR-0009 list moves among what makes a method change its object? | Yes. Done with this ADR. | ADR-0014 and the code already do. |
| 2.12 | Should a move that SS210 rejects still make the method count as changing its object? | Yes, as today. | An effect must depend on the body alone, not on which errors were reported. A second message after a real error is acceptable. |
| 2.13 | Should a short write stay a failure on Windows, where .NET goes on? | Yes. | Going on would drop output without a word. ADR-0019 documents the difference. |
| 2.14 | The moves that `NullableOwnerGenerator` keeps for values it does not write? | Left as it is. | It makes about one program in 30,000 more careful than needed and has caused no failure. It is fixed when it does. |
| 2.15 | A `mallopt` that returns 0? | The program goes on, with the arenas that the allocator has. The test that expects the failure changes. | One arena saves address space under a low `RLIMIT_AS`. It is no part of safety or of the equivalence with .NET. Ending every program under another allocator for it is too strict. This differs from the review's recommendation. |
| 2.16 | The `keypad_xmit` bytes that .NET writes on a terminal? | ADR-0011 now says that "the same bytes" holds for pipes and files. Done with this ADR. No code. | |
| 2.17 | `-Wl,--fatal-warnings`? | Yes. | The linker is pinned in CI and in the bootstrap, and a warning about an executable stack or a writable code segment belongs to what the output promises. A warning on another binutils is a finding to look at. |
| 2.18 | A SIGSEGV handler in the checked heap of the tests? | No. | The launcher already tells signals from exits. A handler is more code in a test tool, for a nicer message. |
| 2.19 | `tar --no-same-owner` in `tools/cloud/setup.sh`? | Yes. | As root, an archive must not choose the owner of a system folder. |
| 2.20 | The local tags `m8-start` and `m7-m8-staging`? | Keep them, and push them to GitHub as `archive/m8-start` and `archive/m7-m8-staging`. | Keeping costs nothing and deleting cannot be undone. On GitHub they survive the laptop. |
| 2.21 | A message for stack exhaustion (ADR-0010, ADR-0015)? | Not before v0.1. | It needs a second stack for a signal handler on Linux and a handler on Windows: trusted code for a message. |
| 2.22 | Sanitizer builds, and a toolchain that can make them (ADR-0002, ADR-0015)? | Not now. Looked at again when foreign functions or threads come. | The checked heap of the tests finds what the heap can show. The pinned LLVM has no sanitizer runtimes, and a second LLVM is a second thing to trust. |

### 3. Open questions of the earlier ADRs
Most were answered by later work and only looked open.

| ADR | Question | Answer |
| --- | --- | --- |
| 0001 | Which rejected constructs come next | Answered by M5 to M8; from now on docs/DIRECTION.md says it. |
| 0002 | A second target | ADR-0015. |
| 0003 | Output, stack depth, traps for division | ADR-0011, ADR-0010, ADR-0007 and ADR-0008. |
| 0004 | Recursion; closed sum types; text; the MIR file format; who starts LLVM; checking a checker that checks itself | ADR-0010; C# 15 unions (ADR-0020); UTF-16 strings (ADR-0027) with UTF-8 at the edge of the process (direction 6). The last three stay open until stage 2 starts, see direction 8. |
| 0005, 0006 | Overwriting owners, owners in owners, reborrowing, loans of fields | ADR-0009 and ADR-0025. |
| 0007 | A whole array as a parameter; other element types | ADR-0009; ADR-0008 and ADR-0026. |
| 0007 | The source location in a failure message | Yes, `file:line` after the message. Not scheduled before v0.1; it changes the expected text of every failing fixture, so it is one change of its own. |
| 0008 | `checked`; `switch` expressions and constant patterns | `checked`: backlog. `switch` expressions come with phase 1 of ADR-0020, for unions first; constant patterns follow there. |
| 0009 | Nullable owners, arrays of owners, loans that end early | ADR-0014, ADR-0026, ADR-0025. |
| 0009 | Should a method be able to declare that it does not change its object? | Not for methods whose body the compiler sees. First the inferred contract becomes visible and tested (direction 4). Declared contracts come where a body is hidden. |
| 0010 | A message for stack exhaustion | 2.21. |
| 0011 | Strings at run time; floating-point numbers as text; text outside ASCII | ADR-0027; the last two with ADR-0031 (direction 6). |
| 0011 | Buffered output | Yes, see WP-10 in docs/DIRECTION.md: flushed when the buffer is full, before each read of the input, before a failure message and at the end. |
| 0012 | Interfaces as constraints; more than one source file | ADR-0034, after v0.1; ADR-0032, part of v0.1 (direction 2). |
| 0013 | Owners as type arguments; `IComparable<T>` | ADR-0021; ADR-0034. |
| 0014 | `string?`; patterns that declare a variable | ADR-0027. A pattern variable for an object lends it, as reading a place into a variable does since ADR-0025; it never moves without a rule that says so. ADR-0030 writes that rule for unions with owners. |
| 0025 | Should the MIR verifier prove that a lent object stays in its place? | Yes, before collections lend elements. See direction 10. |
| 0025 | `Span<T>`; conditional expressions that lend; assigning through the original variable | After v0.1; backlog. |
| 0026 | Arrays of arrays and of collections; `Array.Fill`, `Copy`, `Sort` for objects | Step 7 of ADR-0021; no. |

### 4. Direction
Ten changes. Each says what changes and why. docs/DIRECTION.md turns them into work packages.

**1. The compiler trusts the person who runs it. Work on the output path stops.**
What SafeSharp protects: the people who run a program that it accepted, against memory errors that the source could cause; and the claim that such a program behaves as on .NET. What it does not protect: the machine of the developer against the developer. The command runs with the developer's rights on paths that the developer chose, like every compiler. A file that changes between a check and a rename, an allocator from `LD_PRELOAD`, a link that root points at `/dev`: these are outside. Such findings are written into "Known limits" in docs/STATUS.md, where the owner sees them and can reopen any of them. They are not gates, and no merge waits for them. The checks that exist stay, with their tests.

**2. v0.1 is a defined target, and the language comes first.**
v0.1 is: everything in `main` today; all of M7 (collections of objects, strings created at run time, `StringBuilder`, collections of strings); unions of values with `Option<T>` and `Result<T, E>`; programs of more than one file; UTF-8 input and output; buffered output; one flagship program that a C# programmer would recognize as a real tool; measurements against .NET, Native AOT and Rust; and an independent review of the whole. Both targets, green in CI. Features outside this list wait, however attractive. docs/DIRECTION.md has the order.

**3. One notion of how a value is copied, computed from its parts.**
Today a type is a value (copied) or an owner (moved), and ADR-0027 adds strings (copied, and counted). ADR-0020 phase 2, results with objects, tuples and pairs with objects all ask the same question from different sides. The answer is one rule, ADR-0030:
- **Copy:** every part is a number, `bool`, `char`, an enum, or Copy itself. Assignment copies bits.
- **Share:** it has a string, or a Share part, and no Move part. Assignment copies and counts.
- **Move:** it has an owner, a Move part, or a type parameter without `unmanaged`. Assignment moves.

One function in `SafeSharp.IR` computes the kind from the fields, at any depth, for structs, unions, tuples and type arguments; lowering, the analyses, the verifier and the emitter all ask it. ADR-0027 already requires this for structs with strings. A struct with an owner then moves like an object, and the hidden copies that C# makes of structs (ADR-0012) are rejected for it. This lifts "a struct cannot contain an owner" in the one place where it is decided, instead of once per feature.

**4. Inference stops where the compiler cannot see a body.**
Inferred contracts stay inside one compilation; they are why programs need no annotations today. Two rules are added:
- **The inferred contract is visible.** A command prints, for each method, whether it changes its object, what it lends and how. Tests keep these printed contracts for the examples and the library, so that a change of a body that changes what callers may do shows up in a review, not as a new error somewhere else.
- **A hidden body needs a declared contract.** Interface members, delegates and separately compiled libraries are not designed before their ADR says how the contract is written in valid C# and checked against each body. ADR-0034 does this for interfaces. The attribute `System.Diagnostics.Contracts.PureAttribute` of .NET is a candidate for "does not change its object", because it needs no library of our own.

**5. One reference library, `SafeSharp.Core`.**
Everything that .NET lacks and SafeSharp needs lives in one assembly with the namespace `SafeSharp`: first `Option<T>` and `Result<T, E>`, later helpers for operations that only make sense with owners, such as taking an element out of a list. The managed target references the assembly; the native target compiles the same source, as it does for the library today (ADR-0023). Only `Failure` differs between the two. ADR-0028 section 6 has the design. It becomes a NuGet package when v0.1 is released, not before.

**6. The environment is part of the contract: invariant globalization and UTF-8.**
docs/01 asks for an environment contract and never got one for text. ADR-0011 and ADR-0027 work around cultures one member at a time: the minus sign of 95 cultures, ASCII only, no member that compares text. The contract becomes: **the managed reference is .NET in globalization-invariant mode, with UTF-8 as the encoding of the console.** In that mode every culture formats and compares as the invariant culture does, so the minus sign is `-`, and members that use the culture can be supported with one meaning. Native programs write and read UTF-8; an unpaired surrogate becomes U+FFFD, as in .NET's encoder. Literals outside ASCII become valid. The compiler itself already builds with `InvariantGlobalization`. ADR-0031 measures first what .NET 11 does in that mode on both hosts, and how the tests give a managed program a UTF-8 console on Windows; until it is accepted, ADR-0011 and section 6 of ADR-0027 stand.

**7. Programs have more than one file.**
`safesharp build a.cs b.cs` and a folder of sources, one compilation, one native program. `partial` stays rejected. ADR-0032, part of v0.1. A language whose programs are one file is a demo.

**8. Self-hosting ends at the middle end.**
ADR-0004 planned four stages. Stage 2, the analyses and the emitter written in the subset and compiled by the compiler, stays the goal after v0.1, and it is the yardstick for what the language needs next. The trial of 2026-12-23 (`ReferenceLiveness` in SafeSharp) confirms the order of this ADR: what stood in its way were collections of owners and sum types, not ownership rules. **Stages 3 and 4, a frontend of our own and the fixpoint, are no longer planned.** Roslyn is the judge of what valid C# is; that is the first rule of the project. A second parser, binder and overload resolution would be a second definition of C#, months of work whose every difference from Roslyn is a way for the two targets to disagree. The compiler on .NET with Roslyn stays the product. Whoever wants the stages back writes an ADR with the evidence of stage 2.

Changed on 2026-12-23 by [ADR-0035](ADR-0035-apis-and-benchmarks.md), accepted by the owner: after v0.1, interfaces and a small API come first, and stage 2 follows them. Stages 3 and 4 stay out of the plan.

**9. Records that sessions can read, and work that does not collide.**
- Each session writes its record as a new file in `docs/log/`: what was done, exact commands and results, failures, what was not verified, the next task. Nobody edits another session's file. In docs/STATUS.md the session adds one bullet at the top that sums the record up and links it. CLAUDE.md's rule that every session updates the status still holds; the detail just no longer sits in a file that every branch rewrites.
- docs/STATUS.md becomes the summary of `main`, at most 150 lines. Its history moves to `docs/log/`. Nothing is deleted.
- An ADR has the decision. What happened during the implementation goes to the log. ADR-0015 is split in that way.
- ADR numbers for planned work are reserved in docs/decisions/README.md.
- One work package, one branch, one session. Each step of an ADR is merged when its own gate passes, not at the end of the ADR.
- A change to an analysis, the MIR verifier, the emitter or a runtime gets an independent review, and its corrections get one more. A memory error or a wrong result is always fixed and reviewed again. Any other finding that is left after the second round goes to "Known limits".
- What a session may do without asking stays as CLAUDE.md says: commits and pushes need the owner's approval, and `main` moves at the owner's request. This ADR does not change those rules; section 5 has a recommendation that only the owner can act on.

**10. The verifier closes its known gap before more is built on it.**
In MIR, `this` of a class is an ordinary exclusive reference to the place of the object, and only the frontend ensures that no callee replaces or takes what is there. MIR gets a reference to an object that is not a reference to its place: through it, fields can be read and written, and the object itself can be neither replaced nor taken. The verifier then proves what ADR-0025 leaves to the frontend. This comes before step 3 of ADR-0021, where `list[i]` lends an element of every collection.

### 5. What needs the owner's hands
The decisions are taken. These actions cannot be done from a session, or should not be:
1. **Branch protection of `main`** (2.2): require the checks `Windows x64` and `Linux x64`. In the repository settings, or `gh api -X PUT repos/abrahamFerga/safesharp/branches/main/protection` with `required_status_checks` set to these two contexts. It changes how every session reaches `main`, so the owner turns it on. Not before WP-16 is done: the stack test of section 1 failed in two of four Windows runs on 2026-12-23, and a required check would have blocked all merges on those.
2. **On the laptop:** remove the seven packages (2.7), push the two tags as `archive/…` (2.20), and install SDK 11 through the bootstrap (ADR-0020 decision 4). Any session on that computer may do these with this ADR as its approval.
3. **Publishing:** a NuGet package and a release remain the owner's, when v0.1 passes its gate.
4. **The name.** "SafeSharp" stays the working name. Before a release somebody must check that the name is free as a package and a trademark. That is a search and a judgement that the owner should own.
5. **CLAUDE.md.** This session did not change it: the rules about what a session may do without asking are the owner's, and a session should not rewrite them for itself or for others. Three changes are recommended:
   - Under "Read first", add docs/DIRECTION.md, so that every session finds the plan.
   - Replace "Immediate action", which still describes M0 and M1, with one sentence that points to docs/DIRECTION.md.
   - Decide whether a session may commit and push to its own `claude/*` branch without asking each time. Cloud sessions lose their work when the machine goes away, and every session so far asked and got a yes. `main` would stay as it is: only at the owner's request.

## Alternatives
- **Answer each question where it stands and change no direction.** Less to read. But the questions kept coming from the same sources: reviews of the edge of the system, and records that every session rewrote. Answering them one by one would not stop the next twenty.
- **Stop features and harden what exists until a review finds nothing.** Reviews of the output path found something each time, and each fix had its own review. The safety that matters is in the analyses, the verifier and the emitter; that is where review time now goes.
- **Option B of ADR-0028 now, the union later.** Two implementations and two sets of tests for a type that holds only values either way.
- **Keep all four stages of self-hosting as a goal.** It costs nothing to keep a sentence. But a goal that contradicts the first rule of the project misleads the sessions that read it.
- **Declared contracts everywhere, as Rust has them.** Explicit and stable. C# has no syntax for them on classes, programs would need attributes from a library on every method, and what is accepted today would need rewriting. Inference inside a compilation and declarations at its borders gets most of the benefit.
- **Reference counting for objects, to accept more of C#.** It would undo what the borrow checker proves about objects that change (ADR-0005). Shared objects that nothing can change are a possible later feature, as strings are; they are in the backlog.
- **A newer LLVM, or the official builds.** Nothing needs them. The packs from NuGet are small, pinned by hash and the same on every host.

## Consequences
- No decision waits for the owner. The actions in section 5 wait for the owner's hands.
- The next sessions work from docs/DIRECTION.md. The order is: finish the move of the pin; close the verifier's gap; collections of objects; strings; unions; more than one file; the flagship program; v0.1.
- Some review findings stay unfixed on purpose. "Known limits" grows, and "Decisions waiting" stays empty.
- One test of `main` fails now and then on Windows, and it is a test of the trusted part (section 1). Until WP-16 is done, a red Windows job needs a look at which test failed, and the invariant "`main` is green" below is a goal.
- The move of the pin is not a change of tools only: .NET 11 converts floating point to small integers differently, and the native target follows (section 1). WP-01 is larger than its branch assumed.
- ADR-0028 changes before it is merged: option A, and its sections 2 to 5 and 7 describe a struct that is not built. Its sections 6 and 8 stay.
- One code change is decided and not made: 2.4, work package WP-02. The small ones, 2.9, 2.15, 2.17 and 2.19, were made on 2026-12-23 as WP-03.
- docs/STATUS.md and ADR-0015 keep their size until WP-04, which waits for the branches that are open today, so that no merge loses text again.

## Invariants
- Roslyn decides what valid C# is. No other parser or binder does.
- Every fact that memory safety depends on can be checked on MIR by the verifier, without the frontend. Where that is not true yet, it is listed as a gap with a work package.
- An inferred contract never crosses the border of a compilation.
- A type's kind (Copy, Share or Move) is computed from its parts by one function.
- A gate is passed by a CI run on both hosts.
- `main` is green.

## Test coverage
None; this ADR changes documents. Each work package in docs/DIRECTION.md names its gate.

## Open questions
- Whether globalization-invariant mode of .NET 11 does what direction 6 assumes for every member that ADR-0027 names, and how a managed program gets a UTF-8 console on Windows in the tests. ADR-0031 measures both before anything relies on them.
- How a pattern over a union with an owner case decides between lending and moving. ADR-0030, with rustc as the judge of `match` by value and by reference.
- How a contract is declared on an interface member in valid C#. ADR-0034.
- Why unlimited recursion sometimes ends with an access violation on Windows, with the code of `main` (section 1). WP-16.
- The final name of the project.
