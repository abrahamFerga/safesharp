# SafeSharp status

Last updated: 2026-12-21.

- Milestone: M0 to M6 complete. The programs in `examples/m5` and `examples/m6` show what the language can do: an expression calculator, a word counter with a generic hash table, a particle simulation, a balanced search tree, and a simulation that moves nodes between lists.
- M6 was committed and merged into `main` on 2026-12-18, at the owner's request.
- Next: the basic .NET library (M7 in docs/04). Work on it has started in a separate copy. Nothing of it is in this repository yet.
- Linux x64 (ADR-0015): steps 2 and 3 are implemented and were merged into `main` on 2026-12-21, at the owner's request. On Linux they were tested on a Claude Code cloud VM. On Windows, another Claude session ran the full suite three times at the owner's request. The first run had one intermittent failure of `NestingTests`. The cause was a flaw in the test, which also fails on `main`. The test was corrected with this work. The other two runs had the predicted counts, the last one on the corrected test. See "Results". The compiler builds `examples/m1/Return42.cs` for Linux; every program that needs a runtime function fails with SS300. Next for Linux: step 4, the runtime on glibc.
- Blockers: none.

## Decisions waiting for the owner
- Whether to keep or remove seven packages of the .NET SDK in the NuGet cache of this user, version 10.0.12, among them the Native AOT compiler. They were downloaded by accident on 2026-12-17, when a test program was started with `dotnet run file.cs`. Nothing uses them.
- Whether to allow the Native AOT compiler package of .NET for the comparison that docs/04 plans.
- Linux x64 as a second native target, so that the suite can also run on Linux: [ADR-0015](decisions/ADR-0015-linux-x64-target.md) was accepted on 2026-12-18, together with the merge of M6, the downloads on the VM and a local Linux (`tools/linux`). Steps 2 and 3 are in `main` since 2026-12-21. Still open: an optional GitHub Actions workflow.

The owner delegated all decisions about the language on 2026-12-16. ADR-0001 to ADR-0003 and ADR-0005 to ADR-0014 were accepted under that authority and can be changed at any time. These are the ones that shape the language most:
- `in` protects everything behind a reference, not only the variable as in C# (ADR-0009).
- A possible `null` needs a proof or a `!`, where C# only warns. An object that leaves a field must be replaced before anything can see the gap (ADR-0014).
- Strings are only literals, and only ASCII can be read or written (ADR-0011).
- Type parameters need the constraint `unmanaged` (ADR-0013).

## Environment
Windows 11 Pro x64, 32 logical processors, 31 GB RAM. .NET SDK 10.0.401. rustc 1.92.0, used only as a judge in tests. Visual Studio 2026 with MSVC 14.51. LLVM 19.1.0 `opt` and `llc` come from a .NET SDK workload pack; there is no other LLVM or Clang installation. No global software was installed. Exact versions and hashes: `toolchain-lock.json`.

Local Linux (ADR-0015): the Docker image `safesharp-linux-dev`, built from `tools/linux/Dockerfile` on 2026-12-18. Ubuntu 24.04.5, .NET SDK 10.0.401, gcc 13.3.0, GNU ld 2.42, glibc 2.39; the base image is pinned by digest. In it, the Linux build of the same LLVM pack ran and linked a hand-written `Return42` as a PIE that exits with 42 at O0 and O3. The compiler, which targets Linux since 2026-12-21, has not run in this image yet.

Cloud: `tools/cloud/setup.sh` prepares a Claude Code cloud VM (Ubuntu 24.04). It installs the .NET SDK 10.0.401, checked against its SHA-512, and rustc 1.92.0 through rustup. It runs as the setup script of a cloud environment, or from the SessionStart hook in `.claude/settings.json`, which does nothing outside the cloud. The environment must allow `builds.dotnet.microsoft.com`, which is not on the default allowlist. Tested on 2026-12-19 in the image `mcr.microsoft.com/dotnet/sdk:10.0.401-noble-amd64` with its own SDK hidden: the script installed the SDK, and the 547 unit tests passed on Linux. On 2026-12-21 it ran on a real cloud VM, as root, after `builds.dotnet.microsoft.com` was added to the environment's allowed hosts: it installed the SDK into `/opt/dotnet-10.0.401` and checked its SHA-512. rustc 1.92.0 was already the default there, so the rustup step did not run. Not tested: the rustup step and runs without root.

Cloud VM of 2026-12-21: Ubuntu 24.04.5 LTS, kernel 6.18.44-fc-v3140, x86_64, 4 vCPU, 15 GiB RAM, no swap. `ulimit -s` 8192, `ulimit -c` 0, `core_pattern` `core`, `vm.max_map_count` 65530. gcc 13.3.0-6ubuntu2~24.04.1 (`x86_64-linux-gnu`), GNU ld 2.42, glibc 2.39-0ubuntu8.12, rustc 1.92.0, git 2.43.0, clang 18.1.3 (not used). Details: ADR-0015, "Implementation of steps 2 and 3".

Repository: public at https://github.com/abrahamFerga/safesharp since 2026-12-18, under the MIT license (`LICENSE`). Only `main` is pushed.

## Completed
- M1: official C# compilation, allowlists, typed MIR with verifier, LLVM IR, native executables at O0 and O3, commands `check`, `emit-mir`, `emit-llvm` and `build`.
- M2: sealed classes with `int` and `bool` fields, moves, move checking on the control flow graph, insertion of every free, ownership rules in the MIR verifier.
- M3: `ref`, `ref readonly` and `in` references to `int` and `bool` variables and fields, loans that last until the end of a block or call, loan rules in the MIR verifier.
- M4: `int[]` with one owner, zero initialization, `Length`, checked indexing, references to elements, a defined end for programs that fail, and preliminary [benchmarks](benchmarks.md).
- M5: all numeric types, operators, conversions and loops, `switch`, structs, enums, members of classes and structs, generics, strings, console input and output, recursion, owners inside of owners, replacing and borrowing owners, references through references, and separate loans for different fields.
- M6: owners that can be `null`, proofs that there is an object before each use, moves out of fields and references, references that move on along lists and trees, and freeing structures of any size without recursion.
- ADR-0001 to ADR-0015. ADR-0004 (self-hosting direction) and ADR-0015 (Linux x64) were accepted by the owner. Nothing of ADR-0004 is implemented yet.
- ADR-0015, steps 2 and 3 (2026-12-21, on a branch): `NativeTarget` and the target as a parameter of the emitter, inline stack probes in every function of a Linux module, the bootstrap of LLVM for Linux (`tools/linux/bootstrap.sh`), discovery and linking with gcc on Linux, host names in the tests, an ELF reader, and the Linux checks of `GateTests`. The runtime fails closed on Linux until step 4.

## Results
### Linux x64, step 6 of ADR-0015: `CheckedHeap` on `mmap` (2026-12-21)
Written by one session on the branch `claude/admiring-cannon-p08icz`, from `main` at 0de5afe. Its VM had no .NET SDK, so it checked the heap's IR only with the VM's LLVM 18 and never compiled the C#. Another session compiled and tested it on the branch `claude/intelligent-planck-yk4hma`, which starts with those three commits. The design, its deviations from the ADR, the measurements and the review are in ADR-0015, "Implementation of step 6".

The VM: a Claude Code cloud VM like the one below. Ubuntu 24.04.5, kernel 6.18.44-fc-v3140, .NET SDK 10.0.401 in `/opt/dotnet-10.0.401`, LLVM 19.1.0 from `tools/linux/bootstrap.sh`, gcc 13.3.0-6ubuntu2~24.04.2, GNU ld 2.42, glibc 2.39-0ubuntu8.13. `vm.max_map_count` 65530, `vm.overcommit_memory` 0, `core_pattern` `core`; the bootstrap sets `ulimit -c 0`.

Commands, Debug configuration:

~~~bash
dotnet build SafeSharp.slnx
tools/linux/bootstrap.sh test --no-build --logger trx --results-directory <a folder outside the repository>
~~~

Before the full run, the unit tests and `--filter "FullyQualifiedName~CheckedHeapLinuxTests"` ran alone.

- The C# compiled at the first attempt, with warnings as errors. Nothing of the heap or its tests had to change.
- `CheckedHeapLinuxTests`: 51 passed at O0 and O3, in 8 seconds. Five deliberate mutations of the heap were each caught (ADR-0015).
- The two SHA-256 values of the instrumented Windows module were recomputed with the real code of 0de5afe and match.

#### On the branch, without step 4
6 minutes 56 seconds; the two suites run at the same time.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 560 | 0 | 0 |
| Integration | 788 | 477 | 7 |

| Class | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| CheckedHeapLinuxTests | 51 | 0 | 0 |
| CheckedHeapTests | 45 | 180 | 0 |
| CliTests | 35 | 0 | 1 |
| DifferentialFixtureTests | 61 | 156 | 0 |
| ElfReaderTests | 3 | 0 | 0 |
| FailingFixtureTests | 0 | 68 | 0 |
| GateTests | 4 | 8 | 0 |
| LlvmToolchainTests | 9 | 0 | 0 |
| NegativeFixtureTests | 356 | 0 | 0 |
| NestingTests | 27 | 27 | 0 |
| ProcessRunnerTests | 1 | 0 | 0 |
| RandomOwnershipTests | 0 | 4 | 0 |
| RandomProgramTests | 0 | 1 | 0 |
| ReviewRegressionTests | 6 | 1 | 6 |
| RustOracleTests | 182 | 0 | 0 |
| SourceTextTests | 8 | 0 | 0 |
| StackTests | 0 | 10 | 0 |
| TextTests | 0 | 22 | 0 |

Against the run of steps 2 and 3 below, 51 tests are new and pass, and 45 tests of `CheckedHeapTests` pass that failed when gcc linked the Windows heap. Those 45 are fixtures that use no runtime function; they ran on the Linux heap and allocated nothing. Why the 477 failures fail; each was read from the test results:
- 465 stop with SS300 "the native runtime function '…' is not implemented for x86_64-unknown-linux-gnu yet" (step 4): 180 in `CheckedHeapTests`, 155 in `DifferentialFixtureTests`, 68 in `FailingFixtureTests`, 27 in `NestingTests`, 22 in `TextTests`, 8 in `StackTests`, 4 in `RandomOwnershipTests` and 1 in `RandomProgramTests`.
- 8 of `GateTests`: `safesharp emit-llvm` ends with 3 for the examples of M2 to M6, for the same reason.
- 2 of `StackTests` end with 139 where the status of Windows is expected (step 5).
- 2 expect a status that does not fit in 8 bits (step 8): `negative_exit_code` and `Optimization_level_3_runs_the_optimizer`.

The 7 skipped tests are the Windows-only ones of the run below.

#### Merged with step 4 (049dce7), locally
A local branch that is not pushed. The code merged without conflicts; only STATUS.md and ADR-0015 conflicted, and the merge kept this branch's text of both. 8 minutes 7 seconds.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 575 | 0 | 0 |
| Integration | 1,268 | 15 | 7 |

| Class | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| CheckedHeapLinuxTests | 51 | 0 | 0 |
| CheckedHeapTests | 221 | 4 | 0 |
| CliTests | 35 | 0 | 1 |
| DifferentialFixtureTests | 212 | 5 | 0 |
| ElfReaderTests | 3 | 0 | 0 |
| FailingFixtureTests | 68 | 0 | 0 |
| FixtureRuleTests | 1 | 0 | 0 |
| GateTests | 12 | 0 | 0 |
| LinuxRuntimeTests | 17 | 0 | 0 |
| LlvmToolchainTests | 9 | 0 | 0 |
| NegativeFixtureTests | 356 | 0 | 0 |
| NestingTests | 54 | 0 | 0 |
| ProcessRunnerTests | 1 | 0 | 0 |
| RandomOwnershipTests | 4 | 0 | 0 |
| RandomProgramTests | 1 | 0 | 0 |
| ReviewRegressionTests | 6 | 1 | 6 |
| RustOracleTests | 182 | 0 | 0 |
| SourceTextTests | 8 | 0 | 0 |
| StackTests | 5 | 5 | 0 |
| TextTests | 22 | 0 | 0 |

None of the 15 failures comes from the heap:
- 5 of `StackTests` (step 5). `Unlimited_recursion_ends_the_program` and `Unlimited_recursion_with_large_frames_ends_the_program` end with 139 at O0 and O3 where the status of Windows is expected. `Very_deep_recursion_works` ends with 139 at O0, on the main thread's 8 MiB.
- 10 expect a status that does not fit in 8 bits (step 8). In `DifferentialFixtureTests`: `negative_exit_code` (255 instead of -1), `array_borrowed_by_functions` (0 instead of 256), `owner_borrowed_twice_for_reading` (101 instead of 357), `owner_moved_and_assigned_again` (211 instead of 1235) and `list_reversed` (65 instead of 321). In `CheckedHeapTests`, the last four of these, with the same statuses; their counters balance at O0 and O3 (2/2, 1/1, 5/5 and 5/5). And `Optimization_level_3_runs_the_optimizer` (24 instead of -1000).

Also with step 4 merged:
- The heap matches step 4's declarations. The 297 Linux modules contain only the eight declarations of ADR-0015's "Declarations of a Linux module". `_exit`, `write` and `__errno_location` are written exactly as the heap expects, so it declares none of them a second time. All 297 instrumented modules pass `opt -passes=verify`.
- `vm.max_map_count`: at most 32,753 live objects. 32,753 passed; 32,754 ended with 125 and `checked heap: mprotect failed, errno 12`.
- The fixture with the most live objects at once is `m6/classes_that_contain_each_other`, with 53, so 130 of the 65,530 mappings. The largest of all programs on the heap is `StackTests.Frees_every_object_of_deep_structures`, with 1,500 live objects, so 3,024 mappings or 4.6 % of the limit.

#### Merged with step 5 (1310161), locally
Step 5 contains step 4. A merge in a separate working tree that is not pushed. 8 minutes 10 seconds.
- **Conflict.** Besides STATUS.md and ADR-0015, `tests/SafeSharp.IntegrationTests/HostTarget.cs` conflicts: step 6 adds `InvalidAccess` and step 5 adds `StackExhaustion` at the same place. The resolution is to keep both properties, as this merge did.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 578 | 0 | 0 |
| Integration | 1,285 | 10 | 7 |

- Against the merge with step 4: `LinuxRuntimeTests` has 29 tests instead of 17, and `StackTests` passes all 10, among them `Frees_every_object_of_deep_structures` on the checked heap and the program's thread. All other classes have the counts of the table above.
- The 10 failures are the step 8 failures above: 5 in `DifferentialFixtureTests`, 4 in `CheckedHeapTests` (counters balance), and `Optimization_level_3_runs_the_optimizer`.
- `CheckedHeapLinuxTests` 51 passed, `CheckedHeapTests` 221 passed, `RandomOwnershipTests` 4 passed.

Also with step 5 merged:
- The heap matches step 5's declarations. Every one of the 297 Linux modules declares the five `pthread_*` functions and `_exit`, `write`, `signal`, `__errno_location` and `poll`; the 199 that declare `calloc` also declare `mallopt`. None of the new six is one that the heap declares, and the three that it shares are in its exact text. Instrumented, all 297 contain each declaration once and pass `opt -passes=verify`.
- `main` is still `define i32 @main()`, which the heap renames. It starts the program's thread from inside `checked_program`; the heap's counters are written after the join. The runtime of step 5 calls no `calloc` or `free` of its own, so the counters remain the program's.
- `vm.max_map_count`: the thread adds three mappings: its stack of 64 MiB, its guard of 64 KiB, and glibc's `[heap]` of 132 KiB from `brk`. A program has 27 + 2 × live mappings: 29 for 1 live object, 3,029 for 1,501. So at most 32,751 objects can be live: 32,751 passed (65,529 mappings), and 32,752 ended with 125 and `checked heap: mprotect failed, errno 12`.

Not verified:
- On Windows, only this branch alone ran, see below.
- `vm.overcommit_memory` 2, where three tests are skipped.
- Other kernels: the merging of freed mappings relies on how Linux merges them, which no interface promises.
- Whether a crash helper in a piped `core_pattern` respects `ulimit -c 0`; this VM writes no pipe.

#### Windows x64
Reported by the owner's Windows session and relayed by another Claude session; this session did not observe the run. A clean detached checkout of 6816633, Debug, Windows 11 Pro x64, SDK 10.0.401, no `SAFESHARP_*` variables, 2026-12-21, 6.5 minutes:

~~~powershell
dotnet test SafeSharp.slnx --logger trx --results-directory <a folder outside the repository>
~~~

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 560 | 0 | 0 |
| Integration | 1,207 | 0 | 65 |

These are exactly the predicted counts. The integration suite has 1,272 tests, 51 more than before.

| Class | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| CheckedHeapLinuxTests | 2 | 0 | 49 |
| CheckedHeapTests | 225 | 0 | 0 |
| CliTests | 23 | 0 | 13 |
| DifferentialFixtureTests | 217 | 0 | 0 |
| ElfReaderTests | 0 | 0 | 3 |
| FailingFixtureTests | 68 | 0 | 0 |
| GateTests | 12 | 0 | 0 |
| LlvmToolchainTests | 9 | 0 | 0 |
| NegativeFixtureTests | 356 | 0 | 0 |
| NestingTests | 54 | 0 | 0 |
| ProcessRunnerTests | 1 | 0 | 0 |
| RandomOwnershipTests | 4 | 0 | 0 |
| RandomProgramTests | 1 | 0 | 0 |
| ReviewRegressionTests | 13 | 0 | 0 |
| RustOracleTests | 182 | 0 | 0 |
| SourceTextTests | 8 | 0 | 0 |
| StackTests | 10 | 0 | 0 |
| TextTests | 22 | 0 | 0 |

- The two passed tests of `CheckedHeapLinuxTests` are the cases of `The_Windows_module_is_unchanged`. The pinned SHA-256 values held on Windows, so the Windows heap is unchanged for both modules.
- `CheckedHeapTests` passed all 225; it expects `0xC0000005` through `HostTarget.InvalidAccess`.
- Every skip reason starts with "Linux only":
  - In `CheckedHeapLinuxTests`, 35 "the heap on mmap", 8 "MAP_NORESERVE of Linux", 4 "SIGSEGV of the Linux heap" and 2 "vm.max_map_count of Linux".
  - In `CliTests`, 7 "the LLVM of the bootstrap", 4 "the GCC driver", 1 "variables of gcc, ld and the dynamic loader" and 1 "Windows also finds LLVM in the packs of the .NET SDK".
  - The 3 tests of `ElfReaderTests`.
- Not run on Windows: this branch merged with step 4 or 5. Merged, the counts should be those of the other steps plus these 51 tests: 2 passed and 49 skipped.

### Linux x64, steps 2 and 3 of ADR-0015 (2026-12-21)
Cloud VM above, commit 6731bd4 of the branch `claude/beautiful-clarke-cxjkqk`. Command, after `tools/cloud/setup.sh` and with the SDK on `PATH`:

~~~bash
tools/linux/bootstrap.sh test --logger trx
~~~

It ran `dotnet test SafeSharp.slnx`, Debug configuration, in 5 minutes 56 seconds: 46 seconds of unit tests, 5 minutes 1 second of integration tests.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 560 | 0 | 0 |
| Integration | 692 | 522 | 7 |

The run before the independent review, on commit dce7489, had 560 unit tests passing and 685 passed, 522 failed and 7 skipped of 1,214 integration tests. The review added 7 tests to `CliTests`; nothing else changed in the counts.

Integration tests by class:

| Class | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| CheckedHeapTests | 0 | 225 | 0 |
| CliTests | 35 | 0 | 1 |
| DifferentialFixtureTests | 61 | 156 | 0 |
| ElfReaderTests | 3 | 0 | 0 |
| FailingFixtureTests | 0 | 68 | 0 |
| GateTests | 4 | 8 | 0 |
| LlvmToolchainTests | 9 | 0 | 0 |
| NegativeFixtureTests | 356 | 0 | 0 |
| NestingTests | 27 | 27 | 0 |
| ProcessRunnerTests | 1 | 0 | 0 |
| RandomOwnershipTests | 0 | 4 | 0 |
| RandomProgramTests | 0 | 1 | 0 |
| ReviewRegressionTests | 6 | 1 | 6 |
| RustOracleTests | 182 | 0 | 0 |
| SourceTextTests | 8 | 0 | 0 |
| StackTests | 0 | 10 | 0 |
| TextTests | 0 | 22 | 0 |

What this shows, and nothing more:
- The slice of ADR-0015 passes: `GateTests` with `m1/Return42.cs` builds with `dotnet build` and natively at O0 and O3, all three exit with 42, the executables run with an empty environment, and the ELF checks pass. Three other examples without runtime functions (`m1/Sum.cs`, `m3/Arguments.cs`, `m3/Scope.cs`) passed the same gate; they are not claimed as part of the slice.
- The M1 fixtures with invalid syntax (`invalid_syntax`) and with an unsupported construct (for example `unsupported_dynamic`) are rejected for the intended reason, like all 356 negative fixtures.
- The 182 tests of the Rust oracle pass with rustc 1.92.0 on Linux.

Why the 522 failures fail. Each was read from the test results; none is counted as passed:
- 473 need a runtime function and stop with SS300 "the native runtime function '…' is not implemented for x86_64-unknown-linux-gnu yet (ADR-0015)", as intended until step 4. 8 of them are the gates of the examples from M2 to M6; `GateTests` reports only the exit status 3 of `safesharp emit-llvm`, and running `safesharp build` by hand shows the SS300 for `allocate`, `allocate_array` or `free`.
- 45 tests of the checked heap fail when gcc links the checked heap, which still calls `VirtualAlloc`, `VirtualFree`, `SetErrorMode`, `ExitProcess`, `_ui64toa` and `_write` of Windows (step 6).
- 2 of `StackTests` (`Unlimited_recursion_with_large_frames_ends_the_program` at O0 and O3) end with 139, SIGSEGV, where the test expects `0xC00000FD` of Windows (step 5).
- 2 expect an exit status that does not fit in 8 bits: `negative_exit_code` gets 255 instead of -1, and `Optimization_level_3_runs_the_optimizer` gets 24 instead of -1000 (step 8).

The 7 skipped tests apply to Windows only, each with its reason: `Ignores_linker_options_injected_through_the_environment` (variables of `link.exe`; Linux has its own test), the four cases of `Libraries_in_the_current_directory_are_not_linked`, `Source_cannot_be_overwritten_through_an_equivalent_path` and `Processes_that_leave_their_output_open_are_bounded_by_the_timeout`. Their Linux versions are step 7.

Checks outside the suite:
- The Windows module of every source in `tests/fixtures` and `examples` was emitted by the compiler before and after the change: all 297 are identical byte for byte; the other 356 sources are rejected before emission.
- Two builds of `Return42` were identical. Every value of `docs/toolchain-lock.json` that the bootstrap checks was changed once on purpose; each time the bootstrap stopped and left the checked copy alone.

### Windows x64, this change
Reported by another Claude session that ran it at the owner's request; this session did not observe these runs. Commit a850b7b, a clean detached checkout, Debug, Windows 11 Pro x64, SDK 10.0.401, no `SAFESHARP_*` variables, 2026-12-21. Command, twice:

~~~powershell
dotnet test SafeSharp.slnx --logger trx --results-directory <a folder outside the repository>
~~~

| Run | Time | Unit passed / failed / skipped | Integration passed / failed / skipped |
| --- | --- | --- | --- |
| 1 | 4 min 7 s | 560 / 0 / 0 | 1,204 / 1 / 16 |
| 2 | 4 min 11 s | 560 / 0 / 0 | 1,205 / 0 / 16 |

- In run 1, the 16 skipped tests were the Linux-only ones: 13 in `CliTests` and 3 in `ElfReaderTests`, each with the reason "Linux only". All 9 `LlvmToolchainTests` passed in both runs, including the two tests that turn the output of `opt` and `llc` into `\n` first.
- The failure of run 1: `NestingTests.The_deepest_accepted_program_behaves_like_dotnet` with `open: "Not(c && "` found 11,999 as the deepest accepted depth, outside the expected 50 to 250. This branch does not change `NestingTests.cs`, the frontend, the IR or the analyses. The 27 cases of that test passed six times when run alone, on the same commit. Later the same session reproduced the failure on `main` (8657047), without this branch; see the run on 8359e0c below.
- Its probable cause, an inference of that session, since the diagnostics of the failing run were not kept: the search counts every result without SS103 as accepted. At depth 6,000, its first step, Roslyn's parser can run out of stack and report CS8078 instead of SS103, depending on how far the JIT has optimized the parser. With `DOTNET_TieredCompilation=0` that session saw SS103 at every depth up to 11,999. This session confirmed in `NestingTests.cs` that only SS103 counts as too deep. The program was rejected in every probe; no wrongly accepted program was seen.
- Corrected on 2026-12-21 at the owner's request, after these runs: the search counts a depth as accepted only without any error, as too deep with SS103 or CS8078, and fails on any other error. It also requires that the first rejected depth is rejected by SS103, so the limit is SafeSharp's and not the parser's. On Linux the same JIT effect appeared: in a new process, `safesharp check` of the `Not(c && ` program got SS103 at depth 6,000 and CS8078 with CS5001 at 11,999, and SS103 at 11,999 with `DOTNET_TieredCompilation=0`. With the first step of the search moved to 12,000 for a trial, the old search reported 23,999 for `(int)(long)(`, and the corrected one passed its checks in all 27 cases. On Linux every case of this test still fails afterwards, when the program runs natively, because it allocates an array (step 4). On Windows the correction passed; see the run on 8359e0c below.

On 8359e0c, after the correction: reported by the same session, at the owner's request; this session did not observe these runs. A clean detached checkout, Debug, Windows 11 Pro x64, SDK 10.0.401, 2026-12-21. The machine was busy with other programs. The two suites ran at the same time:

~~~powershell
dotnet build SafeSharp.slnx
dotnet test tests/SafeSharp.UnitTests --no-build
dotnet test tests/SafeSharp.IntegrationTests --no-build
~~~

| Commit | Time | Unit passed / failed / skipped | Integration passed / failed / skipped |
| --- | --- | --- | --- |
| 8359e0c | 347 s for both | 560 / 0 / 0 | 1,205 / 0 / 16 |

- All 54 `NestingTests` passed. The 16 skipped tests are the Linux-only ones: 13 in `CliTests` and 3 in `ElfReaderTests`.
- The failing case alone, `open: "Not(c && "` of `The_deepest_accepted_program_behaves_like_dotnet`, ran four times, each in a new test process, four processes at once, with `--filter 'FullyQualifiedName~The_deepest_accepted&DisplayName~Not\(c'`:
  - On `main` (8657047), with the old test, it failed 4 times out of 4. The deepest accepted depth was reported as 11,999 three times and 11,906 once.
  - On 8359e0c, with the corrected test, it passed 4 times out of 4.
- Also on `main`, `safesharp check` of that program in a new process got SS103 at depth 4,500, and CS8078 with CS5001 at 6,000 and at 7,500.
- So the failure occurs on `main` without this branch. The CS8078 results fit the probable cause above: the old search counts them as accepted. The diagnostics of the original failing run were not kept, so they are still unknown, but the same failure can now be produced on demand on `main`.

The prediction before the run, for comparison: 560 unit tests instead of 547, all passing. In the integration suite, every test that existed before should keep its result; the new tests that run on Windows are the two cases of `The_host_tools_verify_and_compile_the_module_of_each_target`, the second case of `Data_layout_matches_the_installed_llvm`, `Linux_functions_allocate_large_frames_page_by_page` and `Linux_stack_probes_survive_the_optimizer`, and 16 new Linux tests (3 in `ElfReaderTests` and 13 in `CliTests`) are reported as skipped. If the 1,200 earlier tests still pass, that is 1,221 integration tests: 1,205 passed and 16 skipped. 1,221 is also the total on Linux.

### Windows x64, before this change
Command: `dotnet test SafeSharp.slnx`, Debug configuration, 2026-12-17, about 6 minutes on 16 of the 32 logical processors.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 547 | 0 | 0 |
| Integration | 1,200 | 0 | 0 |

The run directly before this one had one failure: the test of `--version` still expected `0.1.0-m5`. Only that test was changed in between.

On 2026-12-18 the same command ran on the merge of M6 into `main` (358b9c7), in 359 seconds on 16 of the 32 logical processors: 547 unit and 1,200 integration tests passed, none failed and none were skipped.

What the suites contain:
- **Gates:** the twelve files in `examples/`, unchanged, through `dotnet build` and natively at O0 and O3, with the same output and exit status. The executables have no CLR header, import only KERNEL32.dll and run with an empty environment.
- **Fixtures:** 217 programs compared across .NET, native O0 and native O3, and 356 programs that must be rejected with a given code and line. 68 programs must fail in the same way: the same output, then an exception on .NET, and the matching message and exit status 134 natively. The official compiler confirms which of them are valid C#.
- **Rust:** 181 of these fixtures have a hand-written Rust equivalent. rustc must accept it, or reject it for the matching reason.
- **Memory:** every accepted fixture from M2 on runs on a checked heap that counts allocations and makes freed memory inaccessible.
- **Random tests:** each run generates 100 programs with every type, operator and statement, 240 programs about ownership in C# and Rust, and 40,000 control flow graphs. Of the 12,000 graphs with owners that can be `null`, up to 40 of each 4,000 are too large for the exact model and not checked.
- **Stack:** deep recursion, programs that run out of stack, and freeing lists and trees with a million nodes and more.

Larger checks of M6, not part of the suite:
- **Random programs about ownership:** 2,000 programs on the final version of the analyses, and 8,300 on versions before it, judged by SafeSharp and rustc function by function. The accepted ones also ran on .NET, natively and on the checked heap. Three programs were judged differently. In each case the test was wrong, not the compiler: the C# and the Rust version were not equivalent. Those three belong to the earlier 8,300. Of the last 2,000, one was not valid C# and so compared nothing; the other 1,999 agreed. The generator was corrected each time. After this run, only the line that is reported for errors of a constructor with an early `return` changed, and a run of 40 programs had no disagreement.
- **A gap in the random programs:** they did not find the wrong `foreach` loop below, because they had no arrays inside of objects. They have now. With the old bug put back, 8 of 200 programs fail.
- **Random control flow graphs:** 120,000 with owners that can be `null`. The analyses agreed with the exact model on all that it could check; 53 were too large for it.
- **Injected faults:** 75 deliberate faults in the M6 code, one at a time. The tests notice 68. Each of the other 7 disables a check that another one repeats, or only makes the compiler reject more.

Larger checks of M5, with the compiler of that time:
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

- M6: reviewed by a separate agent that had not written the code, with 792 hand-written programs, about 3,560 random functions, 1,400 accepted mutants of existing programs that ran, and more than 250,000 mutated sources that were only compiled. It found no access to freed memory, no double free and no leak, but these defects:
  - A miscompilation: a `foreach` loop over an array inside of an object went on with the array of another object if its reference moved on in the loop. Corrected: the loop has a reference of its own.
  - An internal compiler error for compound assignments to an indexer with an owner or a reference as argument. These are now rejected.
  - A constructor with an early `return` was rejected while a reference to one of its fields existed. Corrected.
  - A message that recommended `!` where it has no effect, and a statement in ADR-0014 that was too general. Both corrected.
  - The same agent checked the corrections in a second round and found no new errors: 116 new hand-written programs (86 accepted, all like .NET, and 30 rejected as documented or because of mistakes in the programs), 387 earlier programs again, 550 accepted mutants, 600 random functions and 20,000 mutated sources that were only compiled. Of the mutants, 543 did the same as on .NET and 7 were endless recursions; 4 of those exceeded the time limit and were judged by reading them.
  - Its remark that errors at an early `return` of a constructor named the constructor and not the `return` led to one more correction.
  - Known effect of a correction: a compound assignment to an indexer with a parameter of an owner type is now always rejected, also for the argument `null`, which worked before.
  - Not covered: hand-built MIR, whether each rejection of a random program was justified, and the order of `null` checks in 405 programs of the first round, which were not repeated.

- ADR-0015, steps 2 and 3 (2026-12-21): reviewed against ADR-0015 by a separate agent that had not written the code. It rebuilt the compiler before and after the change and found the Windows module of all 297 emitted sources identical, ran all 66 sources that build for Linux through the gate's import rules at O0 and O3, tampered with each checked file and value of the bootstrap, and tried mutations of discovery and of the tools' environment. It found no blocker. What it found, and what was done:
  - Two new toolchain tests would probably fail on Windows: they matched the text output of `opt` and `llc` with `\n`, which is `\r\n` there according to the LLVM sources. Corrected; the tests turn the output into `\n` first. Not run on Windows.
  - The version check of discovery and the x86-64 check of `llc` had no test; removing them was not noticed. Tests added; removing either is now noticed.
  - The injection test could not see `LD_PRELOAD`. It now preloads a real library that marks each program that loads it; keeping `LD_PRELOAD` for the tools is now noticed.
  - The test of probes at O3 checked a single function without a frame. It now uses a program whose recursive function keeps a frame of about 8 KB at O3, and checks the assembly as well.
  - Discovery accepted a relative `SAFESHARP_LLVM_BIN` and dropped the reason why a tool could not run. Now the path must be absolute, and each rejection names its reason. That discovery trusts any folder whose tools report the right version, the NuGet cache's copy included, is documented in ADR-0015.
  - The bootstrap left a partial copy behind if copying failed. Corrected.
  - Documentation: steps 2 and 3 were called done before the Windows run that ADR-0015 requires; two examples were said to be in `m1`; the failing gates stop at `emit-llvm`, not `build`; the source can also be replaced through `emit-llvm` and `emit-mir`; two references pointed the wrong way; ADR-0002's invariant about the output path holds on Windows only; `libz.so.1` was missing from the README. All corrected.
  - Its observation that `%` on `double` imports `fmod@GLIBC_2.38`, and the finding while correcting the O3 test that a struct of 4,000 bytes imports `memset` at O3, are recorded in ADR-0015 for later steps.

## Known limits
- One complete platform: Windows x64. On Linux x64 only programs without runtime functions can be built (ADR-0015, steps 4 to 9 are open).
- On Linux, a command that writes its output (`build`, `emit-llvm`, `emit-mir`) through a symbolic link to the source's folder replaces the source; the identity check is step 7 of ADR-0015. Windows is not affected.
- No sanitizer builds; the available LLVM tools do not include the runtimes. The checked heap covers heap memory only, not the stack.
- rustc checks translated programs. The upstream Rust test suite is not used, because it would have to be downloaded.
- Passing tests are evidence, not proof. There is no claim of soundness, safety or performance. The benchmarks are preliminary and were measured with M4.
- The Roslyn frontend, LLVM, the C runtime and the linker are trusted.
- Analysis time and code size can grow faster than the source, for example with many early returns while many owners are live (ADR-0005).
- A failing program (wrong index, division by zero, negative length, out of memory) ends with exit status 134 and a message natively, while .NET throws an exception. Nothing is freed after a failure.
- Reading or writing a character outside of ASCII fails natively, but not on .NET (ADR-0011).
- Output is not buffered, so programs that write a lot are slow.
- `Last = Pop();` and `c.Last = c.Pop();` are rejected (SS202) if `Pop` can replace an object inside of its own object, for example the first node of a list. The compiler does not see that the object itself stays where it is. A variable helps: `int x = Pop(); Last = x;`.
- A moved variable that can be `null` stays moved, also if a comparison shows that the moved value was `null`. The same holds for the fields of an object in its constructor (ADR-0014).
- The checked heap of the tests is limited to 200,000 objects for each program.
- Proofs about `null` are local to a method and follow only direct comparisons. A comparison that is stored in a `bool` variable proves nothing.
- Loans last until the end of the block. Some programs that rustc accepts need an extra block.

## Not supported, rejected with a diagnostic
`?.`, `??` and `??=`, `string?` and nullable values such as `int?`, `out` parameters of owner types and properties with a body that return owners, comparing two references, arrays of owners or strings, owners as type arguments, moving an owner out of a field that cannot be `null`, strings that are created at run time, writing floating-point numbers, inheritance, interfaces, static fields, nested types, delegates and lambdas, pattern matching, tuples, `checked`, exceptions, threads, reference returns, binding a reference to another variable, non-lexical lifetimes, more than one source file, and the .NET library except for `Console.Write`, `Console.WriteLine`, `Console.Read` and `Math.Sqrt`.
