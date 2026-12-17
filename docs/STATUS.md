# SafeSharp status

Last updated: 2026-12-16.

- Milestone: M0 to M4 complete. This is the proof of concept of docs/04.
- Next: M5, in progress on the local branch `m5`. Nothing of it is on `main` yet.
- Blockers: none.

## Decisions waiting for the owner
- Choose a license.
- ADR-0001 to ADR-0003 and ADR-0005 to ADR-0007 are still marked as proposed. The owner delegated these decisions to the work on M5. ADR-0005 departs from docs/02: there are no drop flags.

## Environment
Windows 11 Pro x64, 32 logical processors, 31 GB RAM. .NET SDK 10.0.401. rustc 1.92.0, used only as a judge in tests. Visual Studio 2026 with MSVC 14.51. LLVM 19.1.0 `opt` and `llc` come from a .NET SDK workload pack; there is no other LLVM or Clang installation. No global software was installed. Exact versions and hashes: `toolchain-lock.json`.

## Completed
- M1: official C# compilation, allowlists, typed MIR with verifier, LLVM IR, native executables at O0 and O3, commands `check`, `emit-mir`, `emit-llvm` and `build`.
- M2: sealed classes with `int` and `bool` fields, moves, move checking on the control flow graph, insertion of every free, ownership rules in the MIR verifier.
- M3: `ref`, `ref readonly` and `in` references to `int` and `bool` variables and fields, loans that last until the end of a block or call, loan rules in the MIR verifier.
- M4: `int[]` with one owner, zero initialization, `Length`, checked indexing, references to elements, a defined end for programs that fail, and preliminary [benchmarks](benchmarks.md).
- ADR-0001 to ADR-0007. ADR-0004 (self-hosting direction) was accepted by the owner; nothing of it is implemented.

## Results
Command: `dotnet test SafeSharp.slnx`, Debug configuration, 2026-12-16, about 70 seconds.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 295 | 0 | 0 |
| Integration | 665 | 0 | 0 |

What the suites contain:
- **Gates:** the seven files in `examples/`, unchanged, through `dotnet build` and natively at O0 and O3. The executables have no CLR header, import only KERNEL32.dll and run with an empty environment.
- **Fixtures:** 89 programs compared across .NET, native O0 and native O3, and 253 programs that must be rejected with a given code and line. 21 programs must fail in the same way: an exception on .NET, the matching message and exit status 134 natively. The official compiler confirms which of them are valid C#.
- **Rust:** 114 of these fixtures have a hand-written Rust equivalent. rustc must accept it, or reject it for the matching reason.
- **Memory:** every accepted fixture from M2 on runs on a checked heap that counts allocations and makes freed memory inaccessible.
- **Random tests:** each run generates 40 scalar programs, 60 programs with objects, 60 that also have arrays, and 16,000 control flow graphs.

Larger checks, not part of the suite:
- **Random programs with owners only (M2):** 2,500 programs, 1,072 accepted. No disagreement with .NET, rustc or the checked heap.
- **Random scalar programs (M1):** 4,500 programs, no disagreement with .NET.
- **Random programs with references (M3):** 3,000 programs: 1,030 accepted and compared with .NET and the checked heap, 1,617 rejected for the same reason as by rustc, and 353 rejected only by SafeSharp, because they replace a live owner. No disagreement.
- **Random programs with arrays (M4):** 4,000 programs with objects, half of them also with arrays: 1,148 accepted and compared with .NET and the checked heap, 85 that end with the same failure on every target, 2,363 rejected for the same reason as by rustc, and 404 rejected only by SafeSharp, because they replace a live owner. No disagreement. A first run of the same programs, while other tests overloaded the machine, reported at least one failure that did not occur again. Its message was not kept, so the cause is not proven.
- **Injected faults:** 235 deliberate faults, one at a time. Of 177 in the M1 to M3 code, tested with the M3 suite, the tests noticed 176. The survivor disables an internal check that only matters if the compiler itself has another bug. One of the 176 makes the analysis run forever and was noticed by the time limit. Of 58 in the M4 code and in places named by reviews, the tests noticed 55. Each of the 3 survivors disables a check that the other allowlist repeats.

An earlier set of 33 faults for M1 was much less flattering: the tests caught only 10. The fixtures, unit tests and generators were extended because of that.

## Independent review
- M1 and M2: reviewed by separate agents that had not written the code. The M2 review found no memory-safety defect and no wrongly accepted program. All reported defects were fixed or documented.
- M3: reviewed by a separate agent that had not written the code. It found no wrongly accepted memory error, no miscompilation and no gap in the MIR verifier. It found one violation of the language contract: programs nested deeper than about 1,200 levels were accepted although the official compiler cannot compile them. The limit is now 250 levels, because `dotnet build` on a busy machine once failed at 500. It also found missing verifier tests, which were added, and two wrong claims in ADR-0006, which were corrected.
- All of M0 to M3 was reviewed again afterwards, source, tests and documents. That found a verifier rule that a later simplification had weakened for reference parameters (the compiler never generates such MIR), and the parser limit described in ADR-0001.
- M4: reviewed by a separate agent that had not written the code. It found no wrongly accepted program, no difference from .NET and no wrong failure, with 230 hand-written programs, 6,700 random ones, 32,000 mutated sources and about 193,000 mutated MIR programs. It found one gap in the MIR verifier: a type with a meaningless extra part was accepted, for example a `bool` that also names a class. The compiler never generates such types. The verifier now rejects them. It also found that random programs that fail ran only on the checked heap, and incorrect statements in ADR-0005 to ADR-0007. All of this was corrected.

## Known limits
- One platform: Windows x64. Process exit status is the only observable output.
- No sanitizer builds; the available LLVM tools do not include the runtimes. The checked heap covers heap memory only, not the stack.
- rustc checks translated programs. The upstream Rust test suite is not used, because it would have to be downloaded.
- Passing tests are evidence, not proof. There is no claim of soundness, safety or performance. The benchmarks are preliminary.
- The Roslyn frontend, LLVM, the C runtime and the linker are trusted.
- Analysis time and code size can grow faster than the source, for example with many early returns while many owners are live (ADR-0005).
- A failing program (index out of range, negative length, out of memory) ends with exit status 134 and a message natively, while .NET throws an exception. Nothing is freed after a failure.
- A method that only reads an array must take it and give it back. Borrowing a whole array is not supported yet.

## Not supported, rejected with a diagnostic
Passing a reference on to another function, references to references, rebinding, reference returns, `out`, references to objects, non-lexical lifetimes, separate loans for different fields, owner fields inside classes, replacing a live owner, recursion, arrays of anything but `int`, array initializers, `foreach`, strings, structs, generics, exceptions, threads, and the .NET library.
