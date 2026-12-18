# SafeSharp status

Last updated: 2026-12-17.

- Milestone: M0 to M5 complete. The language is large enough for the programs in `examples/m5`: an expression calculator, a word counter with a generic hash table, and a particle simulation.
- Next: nullable owners (`Node?`), then arrays of owners. docs/04 has the proposed order.
- Blockers: none.

## Decisions waiting for the owner
- Choose a license.
- Whether to publish the repository. It only exists on this machine and has no remote.
- Linux x64 as a second native target, so that the suite can also run on Linux: [ADR-0015](decisions/ADR-0015-linux-x64-target.md) was accepted on 2026-12-18, and nothing of it is implemented. Still open: committing M6 to `main`, downloads on the VM, a local Linux to develop on, and an optional GitHub Actions workflow.

The owner delegated all decisions about the language on 2026-12-16. ADR-0001 to ADR-0003 and ADR-0005 to ADR-0013 were accepted under that authority and can be changed at any time. These are the ones that shape the language most:
- `in` protects everything behind a reference, not only the variable as in C# (ADR-0009).
- There is no `null`, so there are no linked lists or trees yet (ADR-0009).
- Strings are only literals, and only ASCII can be read or written (ADR-0011).
- Type parameters need the constraint `unmanaged` (ADR-0013).

## Environment
Windows 11 Pro x64, 32 logical processors, 31 GB RAM. .NET SDK 10.0.401. rustc 1.92.0, used only as a judge in tests. Visual Studio 2026 with MSVC 14.51. LLVM 19.1.0 `opt` and `llc` come from a .NET SDK workload pack; there is no other LLVM or Clang installation. No global software was installed. Exact versions and hashes: `toolchain-lock.json`.

## Completed
- M1: official C# compilation, allowlists, typed MIR with verifier, LLVM IR, native executables at O0 and O3, commands `check`, `emit-mir`, `emit-llvm` and `build`.
- M2: sealed classes with `int` and `bool` fields, moves, move checking on the control flow graph, insertion of every free, ownership rules in the MIR verifier.
- M3: `ref`, `ref readonly` and `in` references to `int` and `bool` variables and fields, loans that last until the end of a block or call, loan rules in the MIR verifier.
- M4: `int[]` with one owner, zero initialization, `Length`, checked indexing, references to elements, a defined end for programs that fail, and preliminary [benchmarks](benchmarks.md).
- M5: all numeric types, operators, conversions and loops, `switch`, structs, enums, members of classes and structs, generics, strings, console input and output, recursion, owners inside of owners, replacing and borrowing owners, references through references, and separate loans for different fields.
- ADR-0001 to ADR-0013. ADR-0004 (self-hosting direction) was accepted by the owner; nothing of it is implemented.

## Results
Command: `dotnet test SafeSharp.slnx`, Debug configuration, 2026-12-17, about 100 seconds.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 425 | 0 | 0 |
| Integration | 1,049 | 0 | 0 |

What the suites contain:
- **Gates:** the ten files in `examples/`, unchanged, through `dotnet build` and natively at O0 and O3, with the same output and exit status. The executables have no CLR header, import only KERNEL32.dll and run with an empty environment.
- **Fixtures:** 194 programs compared across .NET, native O0 and native O3, and 300 programs that must be rejected with a given code and line. 48 programs must fail in the same way: the same output, then an exception on .NET, and the matching message and exit status 134 natively. The official compiler confirms which of them are valid C#.
- **Rust:** 159 of these fixtures have a hand-written Rust equivalent. rustc must accept it, or reject it for the matching reason.
- **Memory:** every accepted fixture from M2 on runs on a checked heap that counts allocations and makes freed memory inaccessible.
- **Random tests:** each run generates 100 programs with every type, operator and statement, 180 programs about ownership in C# and Rust, and 16,000 control flow graphs.
- **Stack:** deep recursion, and programs that run out of stack.

Larger checks of M5, not part of the suite:
- **Random programs:** 1,000 programs on the final version, and 3,000 on versions before it, compared with .NET at O0 and O3. No disagreement.
- **Random programs about ownership:** 1,500 programs on the final version, and 4,950 on versions before it, judged by SafeSharp and rustc function by function. The accepted ones also ran on .NET, natively and on the checked heap. No disagreement.
- **Injected faults:** 26 deliberate faults in the M5 code, one at a time. The first run, without the unit tests, missed 4: a jump that keeps loans alive, two faults in the rule about objects that an expression replaces, and loans that are lost where paths join. Existing unit tests notice the last one. New tests cover the others, and the tests now notice all 26.

Checks of earlier milestones, with the compiler of that time:
- **Random programs:** 4,500 scalar programs (M1), 2,500 with owners (M2), 3,000 with references (M3) and 4,000 with arrays (M4). No disagreement with .NET, rustc or the checked heap. A first run for M4, while other tests overloaded the machine, reported at least one failure that did not occur again. Its message was not kept, so the cause is not proven. A possible cause was found in M5: on a busy machine, the tests sometimes could not delete the file of a program that had just ended. They now try again.
- **Injected faults:** 235 deliberate faults. The tests noticed 231. Each of the 4 survivors disables a check that another one repeats, or that only matters if the compiler itself has another bug.

The first set of 33 faults, for M1, was much less flattering: the tests caught only 10. The fixtures, unit tests and generators were extended because of that.

## Independent review
- M1 and M2: reviewed by separate agents that had not written the code. The M2 review found no memory-safety defect and no wrongly accepted program. All reported defects were fixed or documented.
- M3: reviewed by a separate agent that had not written the code. It found no wrongly accepted memory error, no miscompilation and no gap in the MIR verifier. It found one violation of the language contract: programs nested deeper than about 1,200 levels were accepted although the official compiler cannot compile them. The limit is now 250 levels, because `dotnet build` on a busy machine once failed at 500. It also found missing verifier tests, which were added, and two wrong claims in ADR-0006, which were corrected.
- All of M0 to M3 was reviewed again afterwards, source, tests and documents. That found a verifier rule that a later simplification had weakened for reference parameters (the compiler never generates such MIR), and the parser limit described in ADR-0001.
- M4: reviewed by a separate agent that had not written the code. It found no wrongly accepted program, no difference from .NET and no wrong failure, with 230 hand-written programs, 6,700 random ones, 32,000 mutated sources and about 193,000 mutated MIR programs. It found one gap in the MIR verifier: a type with a meaningless extra part was accepted, for example a `bool` that also names a class. The compiler never generates such types. The verifier now rejects them. It also found that random programs that fail ran only on the checked heap, and incorrect statements in ADR-0005 to ADR-0007. All of this was corrected.
- M5: reviewed by a separate agent that had not written the code. In the first version of M5 it found two miscompilations, accepted programs with another result than on .NET: methods that change a `foreach` variable worked on a copy, and so did methods called on `readonly` struct fields in `init` accessors. These, a wrongly rejected `default` and the missing limit of 1,024 fields were corrected first. The second round found seven defects: four internal compiler errors for valid programs (operators of the program in conditions and in compound assignments, overloads that differ by enum arrays, and variables in their own initializers), one valid program that was rejected, a missing size limit for nested structs without fields, and one silent difference from .NET: characters outside of ASCII became `?`. All were fixed, and a third round on the fixed version ended without open findings:
  - 523 hand-written programs: 368 were accepted and did the same as on .NET, and 155 were rejected as intended, 21 of them also by the official compiler.
  - 800 random programs: 781 did the same as on .NET, and the official compiler rejects the other 19 too.
  - 62,868 mutated MIR programs, of which the verifier accepted 23,538, and about 38,600 mutated sources, of which 1,644 were accepted. No unsafe program was found among them. That is not a proof that there is none.
  - Not covered: other machines, code pages, cultures and versions of Windows, performance, and LLVM itself.

## Known limits
- One platform: Windows x64.
- No sanitizer builds; the available LLVM tools do not include the runtimes. The checked heap covers heap memory only, not the stack.
- rustc checks translated programs. The upstream Rust test suite is not used, because it would have to be downloaded.
- Passing tests are evidence, not proof. There is no claim of soundness, safety or performance. The benchmarks are preliminary and were measured with M4.
- The Roslyn frontend, LLVM, the C runtime and the linker are trusted.
- Analysis time and code size can grow faster than the source, for example with many early returns while many owners are live (ADR-0005).
- A failing program (wrong index, division by zero, negative length, out of memory) ends with exit status 134 and a message natively, while .NET throws an exception. Nothing is freed after a failure.
- Reading or writing a character outside of ASCII fails natively, but not on .NET (ADR-0011).
- Output is not buffered, so programs that write a lot are slow.
- Loans last until the end of the block. Some programs that rustc accepts need an extra block.

## Not supported, rejected with a diagnostic
`null`, arrays of owners or strings, owners as type arguments, moving an owner out of a field, strings that are created at run time, writing floating-point numbers, inheritance, interfaces, static fields, nested types, delegates and lambdas, pattern matching, tuples, `checked`, exceptions, threads, reference returns and rebinding, non-lexical lifetimes, more than one source file, and the .NET library except for `Console.Write`, `Console.WriteLine`, `Console.Read` and `Math.Sqrt`.
