# 2026-12-23, `claude/adr20-step3-pin-move-10llk0`: the move of the pin to .NET 11 (WP-01), and ADR-0028

A Claude Code cloud session. Package: WP-01 of docs/DIRECTION.md, step 3 of ADR-0020. Also ADR-0028, which the owner asked for in the same session.

## The requests
- "Do it!": the owner's go-ahead for the move of the pin that ADR-0020 proposed (SDK 10.0.401 to 11.0.101, C# 12 to C# 15, no unions yet).
- "What about error handling? Could you start that in parallel to the other work? Something similar to rust? Do we need union types for that?": ADR-0028.
- "Merge it to main when CI and review pass."

## What was done
- f5de808, the move: `global.json` 11.0.101, `net11.0` for every project, the Roslyn package 5.12.0 and the lock files, `LanguageVersion.CSharp15` and the reference pack of `net11.0` in the frontend, `/langversion:15` for the managed oracle of the tests, the SDK in `tools/cloud/setup.sh`, `.github/workflows/ci.yml` (the Windows zip and its SHA-512) and `tools/linux/Dockerfile`, `docs/toolchain-lock.json`. The syntax allowlist rejects two features of C# 13 and 14 that passed it: the escape `\e` and instance operators. 18 negative fixtures for C# 13 to 15.
- 29a8f25 and later: ADR-0028.
- An independent review of ten agents (read-only, each with one area), then ec71e75 with its corrections:
  - .NET 11 converts an out-of-range `float` or `double` to `sbyte`, `byte`, `short`, `ushort` and `char` to the nearest value, and NaN to 0. .NET 9 and 10 went through `int`, which the frontend copied. `MethodLowerer.ConvertTo` now converts directly; the backend's `llvm.fptosi.sat` and `llvm.fptoui.sat` already saturate to the target type. ADR-0008 says it.
  - `ReferenceAssemblies` takes the reference pack of the .NET version that the SDK of the build bundles (recorded in an assembly attribute), not that of the running runtime.
  - The syntax allowlist rejects properties that mix an automatic and a written accessor, and no longer rejects `\e` text in raw interpolated strings.
  - Two fixtures for C# 13 and 14 more (`csharp13_lock_object`, `csharp14_mixed_automatic_accessors`); the expected output of `conversions_through_int` and `compound_assignment_with_floating_point` from .NET 11.0.1.
  - The Windows job of CI logs its processor and AVX-512 support, to test the hypothesis of a research agent about `StackTests` (see "CI").
  - Documents: ADR-0008, ADR-0019, ADR-0020, ADR-0022, ADR-0028, README, docs/benchmarks.md, docs/STATUS.md.
- 76a90df: merged `main` at cb31e63 (ADR-0027, ADR-0029, docs/DIRECTION.md and this log folder) into the branch. Conflicts in docs/decisions/README.md and docs/STATUS.md, resolved with `main`'s text; in the README's table, the rows of ADR-0020 and ADR-0028 were then updated (ADR-0020 accepted by ADR-0029 except its section 5, with the pin moved; ADR-0028 accepted with option A, not implemented).
- The second review (a workflow of six agents: a reviewer and a verifier for each of the code, the toolchain documents and docs/STATUS.md) of ec71e75. Its findings and what became of them are under "Review".
- c78d99a, after the merge:
  - The gate of WP-01: `differential/m5/floating_point_to_integer_at_the_borders`, `double` and `float` to each of the nine integer types just inside and just outside each border, NaN, both infinities, -0, tiny values, and two lines of constant casts. `conversions_through_int` became `conversions_to_small_integers` (ADR-0029: "a name that is still true").
  - ADR-0029's decisions in ADR-0020 (status, step 3, the Windows gate) and in ADR-0028 (option A only: sections 1 to 5 and 7 rewritten for the union, with `Option<T>`; sections 6 and 8 kept). ADR-0008: "like the pinned .NET". docs/01: the rule of conversions.
  - The corrections of the second review: a pure `ReferenceAssemblies.PackDirectory` with a test for a runtime folder of another patch; two negative fixtures, `csharp13_ref_struct_interface` and `csharp14_partial_event`; the documents.
  - docs/STATUS.md, this file, and docs/DIRECTION.md as the session that merges.
- The third review (six agents again: a reviewer and a verifier for the records, the ADRs, and the code with the fixtures) of c78d99a. Its findings are under "Review".
- f972a1a, with the corrections of the third review:
  - The border fixture gained the largest `double` below 2^31 and 2^32 (and the doubles just above -2^31 - 1 and just above -1), which it had claimed and lacked, and 15 lines of conversions to an enum of each of the eight underlying types. So it now has the largest `float` and `double` below 2^31, 2^32, 2^63 and 2^64.
  - `ReferenceAssemblies.Load(runtimeDirectory, packVersion)` takes its inputs, and a new unit test gives it a .NET root with a runtime 11.0.99 and the packs 11.0.1 and 11.0.99, and checks that it loads only the file of 11.0.1 and names the folder it expected when the pack is missing. The test of `PackDirectory` normalizes the temporary path that it expects.
  - The rule of conversions in docs/01 and ADR-0008 now separates the run time (toward zero, then the smallest or largest value, NaN to 0) from constants, which the official compiler folds: CS0221 out of range, 0 inside `unchecked`. ADR-0008 also says which constant expressions are errors.
  - The documents: ADR-0020, ADR-0028, docs/DIRECTION.md, docs/STATUS.md, `tools/cloud/setup.sh`, and this file.
- A check of those corrections (six agents: a checker and a verifier for each of the three areas) found all 22 corrected and confirmed six new findings, all low. See "Review".
- d176fab, with the corrections of that check:
  - The border fixture converts all its values, not 15 of them, to the eight enums: the enums had values just inside few of their borders, where ADR-0020 and the fixture's metadata said every border. 182 lines.
  - The new test of `Load` normalizes its temporary folder, like the test of `PackDirectory`.
  - ADR-0008: .NET 9 and 10 took the lowest bits of the `int` that the value converts to, rounded toward zero, not of the nearest `int`.
  - This file: which suites ran in worktrees, the counts of the merge condition, and run 51270385043.
- A check of d176fab (three checkers, and a verifier for each of the two areas with a finding) found the six corrected and confirmed two new findings, both low, both in this file. See "Review".
- The last commit changes only this file and one sentence of docs/STATUS.md ("two checks"): those two corrections, commits named by their hash where this file said "the last commit", and CI run 51285159688 of d176fab.

## Commands and results
Environment: a Claude Code cloud VM, Ubuntu 24.04, kernel 6.18.44, x86_64, 4 vCPU. SDK 10.0.401 in `/opt/dotnet-10.0.401` (runtime 10.0.12). SDK 11.0.101 from `dotnet-sdk-11.0.101-linux-x64.tar.gz`, checked against the SHA-512 of `builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json`, in `~/.local/share/safesharp/dotnet-11.0.101` (runtime 11.0.1, `csc` 5.12.0-1.26569.104). rustc 1.92.0. LLVM 19.1.0 from the pack 10.0.12, fetched by `tools/linux/bootstrap.sh` into `artifacts/`. The Docker client is installed, its daemon is not running, and starting it needs the owner, so the image was not built.

For each run with SDK 11: `T=$HOME/.local/share/safesharp/dotnet-11.0.101; export PATH=$T:$PATH DOTNET_ROOT=$T`. For the run of 5d22681 with SDK 10, the same with `/opt/dotnet-10.0.401`, in a worktree of 5d22681, whose `global.json` does not accept 11.0.101.

### The full suite on Linux
`tools/linux/bootstrap.sh test`:

| Commit | SDK | Unit | Integration passed | Failed | Skipped | Of | Time |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 5d22681 (`main`) | 10.0.401 | 1,026 | 1,786 | 0 | 66 | 1,852 | 14 min 17 s |
| f5de808 | 11.0.101 | 1,035 | 1,801 | 3 | 66 | 1,870 | |
| ec71e75 (a worktree of f5de808 with the corrections; its `src/` and `tests/` differ from ec71e75 only by a comment in `LinuxRuntimeTests.cs`) | 11.0.101 | 1,039 | 1,806 | 0 | 66 | 1,872 | 11 min 1 s |
| c78d99a, before it was committed | 11.0.101 | 1,040 | 1,810 | 0 | 66 | 1,876 | 10 min 40 s |

The suites ran one at a time, on 4 vCPU: those of 5d22681 and f5de808 in detached worktrees of their commits, that of ec71e75 in the worktree of f5de808 with the corrections, and that of c78d99a in the main checkout before the commit. All unit tests passed in each run. The 66 skipped tests are the same in every run (compared by name), each Windows only with its reason. The three failures of f5de808 were the two fixtures that expected the conversions of .NET 10, and `RandomProgramTests`, which failed for 12 seeds: its generator casts values such as `1e300` between all numeric types; it passed with the correction of the conversion alone. The run of c78d99a has one unit test more (`Takes_the_reference_pack_by_the_version_of_the_sdk_not_of_the_runtime`) and four integration tests more: two for the border fixture and one for each new negative fixture.

### The MIR of the corpus
For each `*.cs` file under `tests/fixtures`, `examples` and `tests/SafeSharp.Benchmarks/programs`: `dotnet safesharp.dll emit-mir <file> -o <file>.mir --diagnostics-format json`, three processes at a time, keeping the MIR, the JSON diagnostics written to standard output and the exit status, with a CLI built at 5d22681 by SDK 10.0.401 and one built by SDK 11.0.101 at each of f5de808, ec71e75, c78d99a and f972a1a. The two scripts were outside the repository; they are under "The scripts" below.
- f5de808 against 5d22681, over the 809 files of 5d22681: 398 accepted and 411 rejected both times; every MIR is the same byte for byte. The JSON diagnostics differ in one file, `differential/m7/names_of_the_library_in_the_program`, whose two warnings CS0436 name `System.Runtime, Version=11.0.0.0` instead of `10.0.0.0`.
- ec71e75 against 5d22681, over its 829 files: the 809 files give the same results, except the MIR of the two fixtures of the conversion change, which is intended, and the CS0436 file. The 20 new files are all rejected; their only errors are SS100, beside the warnings CS9266 (mixed accessors) and CS0649 (the union).
- c78d99a, over its 832 files (6 min 8 s): against 5d22681, the same as ec71e75; the renamed fixture is compared under both names. Against ec71e75, every one of the 829 shared files gives the same MIR, diagnostics and exit status. The 3 new files: the border fixture is accepted without a diagnostic, and the two new negative fixtures are rejected with SS100 alone. So the 22 negative fixtures of C# 13 to 15 give only SS100 errors, beside the warnings CS9266 and CS0649.
- f972a1a, over the same 832 files (6 min 46 s), against c78d99a: the same exit status and diagnostics for all, and the same MIR for all but the border fixture, whose source changed. d176fab and the last commit change nothing under `src/`, so their CLI is that of f972a1a; in d176fab only the border fixture changed again.

### The border fixture
- At c78d99a: `csc` 5.12.0 at C# 15 against `net11.0`, run on .NET 11.0.1: 88 lines, exit 0; that output is the fixture's `expectedOutput`. `safesharp build --opt 0` and `--opt 3`: both executables print the same 88 lines byte for byte. The same source with `csc` of 10.0.401 at C# 12 against `net10.0`, run on .NET 10.0.12: the columns for `int`, `uint`, `long` and `ulong` are the same as on 11.0.1, and 67 of the 88 lines differ, all in the columns of the small types. The message of c78d99a and this file at c78d99a said 69: that was the count of `diff`, whose hunks also hold two lines that are the same on both runtimes; the third review found it. `bootstrap.sh test --filter` for it, `conversions_to_small_integers` and `compound_assignment_with_floating_point`: 6 passed of 6.
- At f972a1a: 107 lines, and on .NET 10.0.12 83 of them differed (70 lines of numbers, 13 of the 15 lines of enums).
- In d176fab: 182 lines, the expected output again from .NET 11.0.1, and both native executables print the same bytes. Each line of an enum is the same as the integer columns of its value, on .NET 11.0.1 and on .NET 10.0.12. On .NET 10.0.12, compared line by line, 140 of the 182 lines differ: 70 of the 90 lines of integers, in the columns of `sbyte` to `char`, and 70 of the 90 lines of enums, in the columns of the enums of `sbyte`, `byte`, `short` and `ushort`. The two lines of constants are the same on both runtimes. So the fixture tells the two rules apart. On .NET 10.0.12, the columns of `sbyte` to `char` are, on all 90 lines of integers, the lowest bits of the `int` column.
- The commands. .NET 11: `$T/dotnet exec $T/sdk/11.0.101/Roslyn/bincore/csc.dll -nologo -noconfig -nostdlib+ -t:exe -langversion:15 -nullable:enable -checked- -out:fx.dll $(ls $T/packs/Microsoft.NETCore.App.Ref/11.0.1/ref/net11.0/*.dll | sed 's/^/-r:/') fx.cs`, a `fx.runtimeconfig.json` of `{"runtimeOptions":{"tfm":"net11.0","framework":{"name":"Microsoft.NETCore.App","version":"11.0.1"}}}`, and `DOTNET_ROOT=$T $T/dotnet fx.dll`. .NET 10: the same with `/opt/dotnet-10.0.401`, `sdk/10.0.401`, `-langversion:12`, the pack `10.0.12/ref/net10.0` and the framework `net10.0` 10.0.12. Native: `dotnet safesharp.dll build fx.cs -o fx0 --opt 0` and `--opt 3`, with `SAFESHARP_LLVM_BIN` set to the LLVM of `artifacts/`.
- The constant conversions, measured with `csc` 5.12.0 at C# 15: `(sbyte)300.7`, `(int)(0.0 / 0.0)`, `(byte)-1.5` and `(int)(char)1e10` give CS0221; `unchecked((sbyte)300.7)` and `unchecked((int)(0.0 / 0.0))` give 0; `(sbyte)127.9` gives 127 and `(byte)-0.9` 0. `int.MaxValue + 1` gives CS0220, `1 / 0` CS0020 also inside `unchecked`, and `1.0 / 0.0` an infinity.
- At f972a1a, `bootstrap.sh test --filter` for `FrontendTests`, the border fixture and the two newest negative fixtures: 23 unit tests and 4 integration tests passed, none failed or skipped.
- In d176fab, the same filter: 23 unit tests and 4 integration tests passed, none failed or skipped. The three tests of the reference pack also passed with `TMPDIR=/tmp//claude-0/…/tmpd/`, a path that is not normalized, with which the checker and its verifier saw the test of `Load` of f972a1a fail.

### ADR-0028, as accepted
The listing of section 2, a stand-in `Failure` whose methods throw, and the program of section 3, copied from the ADR byte for byte: `csc` 5.12.0 at C# 15 compiles them without diagnostics, and on .NET 11.0.1 the program writes `8080`, `missing port`, `bad port`, `bad port` and `True 3 True`, exit 0.

## CI
Read with `gh api repos/abrahamFerga/safesharp/actions/runs/<id>` and `…/jobs/<id>/logs`.

| Run | Commit | Linux x64 | Windows x64 |
| --- | --- | --- | --- |
| 51252086385 | f5de808 | failed: 1,035 unit; 1,793 passed, 3 failed, 74 skipped of 1,870 | failed: 1,035 unit; 1,627 passed, 5 failed, 238 skipped of 1,870 |
| 51260190150 | ec71e75 | passed: 1,039 unit; 1,798 passed, 0 failed, 74 skipped of 1,872 | passed: 1,039 unit; 1,634 passed, 0 failed, 238 skipped of 1,872 |
| 51271118698 | c78d99a | passed: 1,040 unit; 1,802 passed, 0 failed, 74 skipped of 1,876 | passed: 1,040 unit; 1,638 passed, 0 failed, 238 skipped of 1,876 (36 min 47 s) |
| 51280896609 | f972a1a | passed: 1,041 unit; 1,802 passed, 0 failed, 74 skipped of 1,876 (11 min 21 s) | passed: 1,041 unit; 1,638 passed, 0 failed, 238 skipped of 1,876 (23 min 8 s) |
| 51285159688 | d176fab | passed: 1,041 unit; 1,802 passed, 0 failed, 74 skipped of 1,876 (18 min 36 s) | passed: 1,041 unit; 1,638 passed, 0 failed, 238 skipped of 1,876 (37 min 33 s) |

- On Linux, CI skips 8 tests more than the cloud VM: 6 that need `mknod` as root, and 2 that need a higher `vm.max_map_count` (docs/STATUS.md, the bullet on 5d22681).
- The 3 failures of f5de808 on Linux are those of the table above. On Windows the same 3, and `StackTests.Unlimited_recursion_ends_the_program` at O0 and O3, which ended with `0xC0000005` instead of `0xC00000FD`.
- The LLVM IR of that program for Windows is the same byte for byte with the CLI of 5d22681 at SDK 10.0.401 and with that of ec71e75 at SDK 11.0.101 (on the cloud VM, through a small tool outside the repository that calls `RoslynFrontend.Compile` and `LlvmEmitter.Emit` with `NativeTarget.WindowsX64` from each build, on a copy of the test's program; 18,146 bytes).
- A research agent proposed AVX-512 as the cause: larger exception frames, so that handling the overflow overflows again. The Windows job of 51260190150 ran on an "INTEL(R) XEON(R) PLATINUM 8573C; AVX-512F True" and passed `StackTests`, 10 of 10. And run 51258137430 on 39a3595 of `main`, at SDK 10.0.401, failed the same two cases. So the failure is not caused by the move, and the processor does not decide it by itself. It is WP-16. ADR-0020, "Step 3 as carried out", has the details.
- 51271118698: the skipped tests are the same as in 51260190150 on each host (compared by name). The Windows job ran on an "AMD EPYC 7763 64-Core Processor; AVX-512F False", image win25-vs2026 20261213.340.1, and passed `StackTests`, 10 of 10.
- All the runs of CI on 2026-12-23 that had finished by 07:40 UTC, twelve, listed with `gh api "repos/abrahamFerga/safesharp/actions/runs?created=2026-12-23"`: `StackTests.Unlimited_recursion_ends_the_program` failed on Windows in two (51252086385 and 51258137430) and passed in ten. One of those ten, 51270385043 on `claude/amazing-thompson-g1kxn9`, failed for other reasons: four tests of its own fixtures on Windows, and 135 unit tests on Linux; `StackTests` passed there on Windows, 13 of 13.
- 51280896609: the skipped tests are the same as in 51271118698 on each host (compared by name). The Windows job ran on an "AMD EPYC 9V45 96-Core Processor; AVX-512F True", the same image, and passed `StackTests`, 10 of 10. It finished at 08:18 UTC, after the time to which docs/DIRECTION.md and docs/STATUS.md count the Windows jobs.
- 51285159688: the skipped tests are the same as in 51271118698 on each host (compared by name). The Windows job ran on an "AMD EPYC 7763 64-Core Processor; AVX-512F False", the same image, and passed `StackTests`, 10 of 10.
- The run of the last commit: on GitHub, under the commit. `main` moves to that commit only after both of its jobs pass (see "The merge").

## Review
The first review (ten agents) and its corrections are in ADR-0020, "Step 3 as carried out", and in the message of ec71e75.

The second review, of ec71e75: 14 findings, of which the verifiers confirmed 11 and refuted 3.
- Confirmed, code: `Binds_against_the_reference_pack_of_the_pinned_runtime` could not tell the pack of the SDK from the folder of the runtime, which were the same version on the VM and in CI. Corrected: `PackDirectory(runtimeDirectory, packVersion)` is a pure function, the test checks that every loaded file is under it, and a new test gives it a runtime folder of 11.0.99.
- Confirmed, documents: the Windows stack failure was blamed on AVX-512 although run 51260190150 passed on AVX-512 and 51258137430 failed without the move (ADR-0020, ci.yml comment); ADR-0019 and ADR-0020 said .NET 10.0.12 "ran the program to its end" with standard input closed, which holds only for a program that does not read; the README said discovery searches "the SDK's packs folder" where the code searches `C:\Program Files\dotnet\packs`; ADR-0020 and docs/STATUS.md listed four features of C# 13 and 14 without a fixture, and missed `ref struct` interfaces and partial events, which now have fixtures; docs/benchmarks.md named `benchmarks/Program.cs`, which is `tests/SafeSharp.Benchmarks/Program.cs`; ADR-0028 called decisions 4 to 10 of ADR-0020 open; four findings in docs/STATUS.md (lines that said CI had not run on the merges, "Not tested: the rustup step and runs without root", the ADR-0028 bullet, and the setup paragraph of the results, which named SDK 11 also for the run of 5d22681). All corrected; the results moved into this file.
- Refuted: a missing `ReferencePackVersion` attribute gives an internal compiler error (only in a build that turns off `GenerateAssemblyInfo`, which nothing does, and it fails closed); the README hides that the 10.0.16 LLVM pack carries the pinned build (what it says is true; the measurement is now in ADR-0020, attributed); the Local Linux paragraph of docs/STATUS.md (wording).
- The verifier of the code also ran 61 values through every conversion with probes, at O0 and O3, with tiered compilation off and with AVX-512 and AVX2 turned off in the JIT: native and managed agreed byte for byte.

The third review, of c78d99a: 26 findings, of which the verifiers confirmed 21, refuted 4 and could not decide 1, which was corrected too. Each confirmed finding is corrected in f972a1a.
- Records: the counts of the Windows stack failure in docs/DIRECTION.md ("two of five") and docs/STATUS.md ("two of four"), now two of twelve; the open branches in docs/DIRECTION.md, which missed that `claude/amazing-thompson-g1kxn9` now carries ADR-0021 and touches `StackTests.cs`; 69 for 67 lines; the largest `double` below 2^31 and 2^32, claimed and missing; the bullet of docs/STATUS.md that said every feature of C# 13 to 15 that passed is rejected; "Nothing of … ADR-0020 … is implemented" in docs/STATUS.md; `tools/cloud/setup.sh`, which sent readers of the SDK 11 runs to docs/STATUS.md instead of docs/log/; the row of ec71e75 and the merge of 76a90df in this file; and the procedures that left docs/STATUS.md and were not here (the worktrees, `RandomProgramTests`, the scripts and the commands of the border fixture).
- ADRs: the rule of conversions without the constants (docs/01, ADR-0008); ADR-0028, which put `Result` and `Option` in the step of phase 1, where ADR-0020 puts them after it (WP-15); 69 and the largest `double` in ADR-0020; ADR-0028, which made CS8509 an error, where ADR-0020 gives it a code of its own; five stale references in ADR-0028; and, undecided by the verifier, "measured before ADR-0029 was written" in ADR-0028 (the probes ran while ADR-0029 was written; now "the same day").
- Code and fixtures: the constants again, with ADR-0008's lines on `unchecked` and on constant expressions; 67; the largest `double`; the test of the reference pack, which could not catch a `Load` that takes the version of the runtime folder (only `PackDirectory` was tested); the same test with a temporary path that is not normalized; and the conversions of `float` and `double` to enums, which the subset accepts and the fixture lacked. The reviewer checked the rest: the fixture's output with tiered compilation off and with AVX-512 and AVX2 off, every `float` and the doubles at 2^63 and 2^64 as exact neighbours, the rename, the two new negative fixtures at C# 12 to 15, and all 22 at C# 12 against ADR-0020.
- Refuted: that this file moved `main` to another commit than the one it says (it did not say so); that "two independent reviews" in docs/STATUS.md was stale (true at c78d99a; now three); that this file and ADR-0028 disagree on who asked for ADR-0028 (both can be true); that partial indexers lack a fixture (they are one feature with partial properties, and that fixture covers it).

The check of those corrections, of f972a1a (a checker and a verifier for each of the records, the ADRs, and the code with the fixtures): each of the 22 findings is corrected, with evidence for each. Six new findings, all low, all confirmed by the verifiers, and corrected in d176fab:
- The enums of the border fixture had values just inside 5 of their 16 borders for `double` and 7 for `float` (where -2^31 and -2^63 came from the rounding to `float`), where ADR-0020 and the fixture's metadata said every border. Now they get every value of the fixture.
- The new test of `Load` failed with a temporary path that is not normalized, the fault that the third review had found in the test of `PackDirectory`.
- ADR-0008 described .NET 9 and 10 as taking the lowest bits of the nearest `int`: `(byte)300.7` was 44, the lowest bits of 300, and `(byte)-0.9` was 0. It is the `int` rounded toward zero and saturated.
- This file said every suite ran in a detached worktree of its commit; two did not.
- This file made the merge wait for the Linux counts "above", which were those of c78d99a, one unit test fewer than f972a1a.
- This file said 51270385043 failed for four tests of its own fixtures; on Linux it also failed 135 unit tests.
The checkers also measured, among other things: all twelve Windows jobs and their `StackTests` rows; the remote branches; the scripts quoted here against the ones that ran; the commands of the border fixture, run again as written; the conversions of constants; and the Linux job of the run on f972a1a (1,041 unit; 1,802 passed, 74 skipped of 1,876, the same 74 skipped tests by name as 51271118698).

The check of d176fab (the same three areas; five agents, as one area had nothing to verify): each of the six findings is corrected, with evidence for each, including the test of `Load` with a temporary path that is not normalized, the fixture's 182 lines on .NET 11.0.1 and natively at O0 and O3, and the rule of .NET 10 on all 90 lines of integers. Two new findings, both low, both confirmed by the verifiers, both in this file, and corrected in the last commit:
- "The last commit" still credited the corrections of the third review and a run of the corpus, which f972a1a holds, after d176fab had become the last commit. This file now names each commit by its hash.
- "5 of their 16 borders" (also in the message of d176fab) held for the `double` half of the old enum lines; the `float` half had 7.

## Not verified
- The Docker image with SDK 11: not built.
- The laptop: SDK 11 is not installed there, and the LLVM pack of its workload is the one that discovery finds (WP-02).
- The benchmarks: not measured again.
- Native AOT: not run.
- The complete list of features of C# 13 to 15 against the fixtures.
- The 10.0.16 LLVM pack: the second review measured its Authenticode hashes; this session did not repeat it.

## The merge
At the owner's request, "Merge it to main when CI and review pass": `main` moves from cb31e63 to the last commit of this branch, which holds this file, as a fast-forward with `git push origin HEAD:main`, only once CI on that commit has passed on both hosts with the counts of f972a1a (Linux: 1,041 unit; 1,802 passed, 0 failed, 74 skipped of 1,876, the same 74 skipped tests by name as in 51271118698; Windows: 1,041 unit; 1,638 passed, 0 failed, 238 skipped of 1,876), and `origin/main` is still cb31e63. If any of that fails, `main` stays where it is, and a later commit of this file says why. Its run is on GitHub under the commit.

## The scripts
`mir-corpus.sh <dotnet-root> <cli-dll> <out-dir>`, run from the repository:
```bash
# Runs emit-mir on every .cs file of tests/fixtures, examples and benchmark programs; records MIR, JSON diagnostics and exit code.
set -u
root=${ROOT:-<repository>}; dn=$1; cli=$2; out=$3
mkdir -p "$out"
export DOTNET_ROOT=$dn PATH=$dn:$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
cd "$root"
one() {
  f=$1; key=$(echo "$f" | tr '/' '_')
  dotnet "$cli" emit-mir "$f" -o "$out/$key.mir" --diagnostics-format json >"$out/$key.diag" 2>"$out/$key.err"
  echo $? >"$out/$key.code"
}
export -f one; export cli out
{ find tests/fixtures examples tests/SafeSharp.Benchmarks/programs -name '*.cs' | sort; } | xargs -P 3 -I{} bash -c 'one {}'
```

`compare-corpus.py <base-dir> <new-dir>`, which compares the exit status, the MIR and the diagnostics file by file, under the new name for the renamed fixture:
```python
import sys, os, collections
base, new = sys.argv[1], sys.argv[2]
REN = {"tests_fixtures_differential_m5_conversions_through_int.cs": "tests_fixtures_differential_m5_conversions_to_small_integers.cs"}
def files(d):
    return sorted({f.rsplit(".", 1)[0] for f in os.listdir(d) if f.endswith(".code")})
b, n = files(base), files(new)
def read(d, k, ext):
    p = os.path.join(d, k + "." + ext)
    return open(p, "rb").read() if os.path.exists(p) else None
nset = set(n)
shared, mir_diff, diag_diff, code_diff, accepted = 0, [], [], [], 0
for k in b:
    k2 = REN.get(k, k)
    if k2 not in nset:
        print("MISSING in new:", k); continue
    shared += 1
    cb, cn = read(base, k, "code"), read(new, k2, "code")
    if cb != cn: code_diff.append(k)
    if cb.strip() == b"0" and cn.strip() == b"0": accepted += 1
    if read(base, k, "mir") != read(new, k2, "mir"): mir_diff.append(k)
    if read(base, k, "diag") != read(new, k2, "diag"): diag_diff.append(k)
mapped = {REN.get(k, k) for k in b}
extra = [k for k in n if k not in mapped]
print(f"base {len(b)} files, new {len(n)} files, shared {shared}, accepted both {accepted}")
print("exit status differs:", code_diff)
print("MIR differs:", mir_diff)
print("diagnostics differ:", diag_diff)
print("new files:")
for k in extra:
    c = read(new, k, "code").strip().decode()
    import json
    try:
        d = json.loads(read(new, k, "diag") or b"{}").get("diagnostics", [])
    except Exception as e:
        d = [{"severity": "?", "code": str(e)}]
    errs = sorted({x["code"] for x in d if x.get("severity") == "error"}); warns = sorted({x["code"] for x in d if x.get("severity") == "warning"})
    print(f"  {k}: exit {c}, errors {errs}, warnings {warns}")
```

The tool for the Windows IR of the stack test's program, compiled with the `csc` of each SDK against its reference pack and the `SafeSharp.Frontend.Roslyn.dll`, `SafeSharp.Backend.LLVM.dll` and `SafeSharp.IR.dll` of each build, and run as `tool.dll p.cs p.ll`:
```csharp
using SafeSharp.Backend.LLVM;
using SafeSharp.Frontend.Roslyn;
static class Tool
{
    static int Main(string[] args)
    {
        var r = RoslynFrontend.Compile("p.cs", System.IO.File.ReadAllText(args[0]));
        if (r.Program is null) { foreach (var d in r.Diagnostics) System.Console.Error.WriteLine(d); return 1; }
        System.IO.File.WriteAllText(args[1], LlvmEmitter.Emit(r.Program, "p.cs", NativeTarget.WindowsX64));
        return 0;
    }
}
```

## Next
- WP-16, the stack test on Windows, comes first.
- WP-02: LLVM from NuGet on every host, and SDK 11 on the laptop from the zip through `tools/windows/bootstrap.ps1`.
- The owner, on the laptop: SDK 11.0.101 before the next run there (ADR-0029, section 5).

## Left out
- Unions (phase 1 of ADR-0020, WP-14) and `SafeSharp.Core` (WP-15).
- A Native AOT run of the border fixture (WP-06).
