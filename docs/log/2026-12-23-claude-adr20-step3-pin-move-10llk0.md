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
- 76a90df: merged `main` at cb31e63 (ADR-0027, ADR-0029, docs/DIRECTION.md and this log folder) into the branch. Conflicts in docs/decisions/README.md and docs/STATUS.md, resolved with `main`'s text.
- The second review (a workflow of six agents: a reviewer and a verifier for each of the code, the toolchain documents and docs/STATUS.md) of ec71e75. Its findings and what became of them are under "Review".
- The last commit, after the merge:
  - The gate of WP-01: `differential/m5/floating_point_to_integer_at_the_borders`, `double` and `float` to each of the nine integer types just inside and just outside each border, the largest `float` and `double` below 2^31, 2^32, 2^63 and 2^64, NaN, both infinities, -0, tiny values, and two lines of constant casts. `conversions_through_int` became `conversions_to_small_integers` (ADR-0029: "a name that is still true").
  - ADR-0029's decisions in ADR-0020 (status, step 3, the Windows gate) and in ADR-0028 (option A only: sections 1 to 5 and 7 rewritten for the union, with `Option<T>`; sections 6 and 8 kept). ADR-0008: "like the pinned .NET". docs/01: the rule of conversions.
  - The corrections of the second review: a pure `ReferenceAssemblies.PackDirectory` with a test for a runtime folder of another patch; two negative fixtures, `csharp13_ref_struct_interface` and `csharp14_partial_event`; the documents.
  - docs/STATUS.md, this file, and docs/DIRECTION.md as the session that merges.

## Commands and results
Environment: a Claude Code cloud VM, Ubuntu 24.04, kernel 6.18.44, x86_64, 4 vCPU. SDK 10.0.401 in `/opt/dotnet-10.0.401` (runtime 10.0.12). SDK 11.0.101 from `dotnet-sdk-11.0.101-linux-x64.tar.gz`, checked against the SHA-512 of `builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json`, in `~/.local/share/safesharp/dotnet-11.0.101` (runtime 11.0.1, `csc` 5.12.0-1.26569.104). rustc 1.92.0. LLVM 19.1.0 from the pack 10.0.12, fetched by `tools/linux/bootstrap.sh` into `artifacts/`. The Docker client is installed, its daemon is not running, and starting it needs the owner, so the image was not built.

For each run with SDK 11: `T=$HOME/.local/share/safesharp/dotnet-11.0.101; export PATH=$T:$PATH DOTNET_ROOT=$T`. For the run of 5d22681 with SDK 10, the same with `/opt/dotnet-10.0.401`, in a worktree of 5d22681, whose `global.json` does not accept 11.0.101.

### The full suite on Linux
`tools/linux/bootstrap.sh test`:

| Commit | SDK | Unit | Integration passed | Failed | Skipped | Of | Time |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 5d22681 (`main`) | 10.0.401 | 1,026 | 1,786 | 0 | 66 | 1,852 | 14 min 17 s |
| f5de808 | 11.0.101 | 1,035 | 1,801 | 3 | 66 | 1,870 | |
| ec71e75 (in a worktree; differs only by a comment) | 11.0.101 | 1,039 | 1,806 | 0 | 66 | 1,872 | 11 min 1 s |
| the last commit, before it was committed | 11.0.101 | 1,040 | 1,810 | 0 | 66 | 1,876 | 10 min 40 s |

All unit tests passed in each run. The 66 skipped tests are the same in every run (compared by name), each Windows only with its reason. The three failures of f5de808 were the two fixtures that expected the conversions of .NET 10, and `RandomProgramTests`, which failed for 12 seeds: its generator casts values such as `1e300` between all numeric types. The last run has one unit test more (`Takes_the_reference_pack_by_the_version_of_the_sdk_not_of_the_runtime`) and four integration tests more: two for the border fixture and one for each new negative fixture.

### The MIR of the corpus
For each `*.cs` file under `tests/fixtures`, `examples` and `tests/SafeSharp.Benchmarks/programs`: `dotnet safesharp.dll emit-mir <file> -o <file>.mir --diagnostics-format json`, keeping the MIR, the JSON diagnostics and the exit status, with a CLI built at 5d22681 by SDK 10.0.401 and one built by SDK 11.0.101 at each of f5de808, ec71e75 and the last commit. The script was outside the repository.
- f5de808 against 5d22681, over the 809 files of 5d22681: 398 accepted and 411 rejected both times; every MIR is the same byte for byte. The JSON diagnostics differ in one file, `differential/m7/names_of_the_library_in_the_program`, whose two warnings CS0436 name `System.Runtime, Version=11.0.0.0` instead of `10.0.0.0`.
- ec71e75 against 5d22681, over its 829 files: the 809 files give the same results, except the MIR of the two fixtures of the conversion change, which is intended, and the CS0436 file. The 20 new files are all rejected; their only errors are SS100, beside the warnings CS9266 (mixed accessors) and CS0649 (the union).
- The last commit, over its 832 files (6 min 8 s, 3 in parallel): against 5d22681, the same as ec71e75; the renamed fixture is compared under both names. Against ec71e75, every one of the 829 shared files gives the same MIR, diagnostics and exit status. The 3 new files: the border fixture is accepted without a diagnostic, and the two new negative fixtures are rejected with SS100 alone. So the 22 negative fixtures of C# 13 to 15 give only SS100 errors, beside the warnings CS9266 and CS0649.

### The border fixture
- `csc` 5.12.0 at C# 15 against `net11.0`, run on .NET 11.0.1: 88 lines, exit 0; that output is the fixture's `expectedOutput`. `safesharp build --opt 0` and `--opt 3`: both executables print the same 88 lines byte for byte.
- The same source with `csc` of 10.0.401 at C# 12 against `net10.0`, run on .NET 10.0.12: the columns for `int`, `uint`, `long` and `ulong` are the same as on 11.0.1; 69 of the 88 lines differ in the small types. So the fixture tells the two rules apart.
- `bootstrap.sh test --filter` for it, `conversions_to_small_integers` and `compound_assignment_with_floating_point`: 6 passed of 6.

### ADR-0028, as accepted
The listing of section 2, a stand-in `Failure` whose methods throw, and the program of section 3, copied from the ADR byte for byte: `csc` 5.12.0 at C# 15 compiles them without diagnostics, and on .NET 11.0.1 the program writes `8080`, `missing port`, `bad port`, `bad port` and `True 3 True`, exit 0.

## CI
Read with `gh api repos/abrahamFerga/safesharp/actions/runs/<id>` and `…/jobs/<id>/logs`.

| Run | Commit | Linux x64 | Windows x64 |
| --- | --- | --- | --- |
| 51252086385 | f5de808 | failed: 1,035 unit; 1,793 passed, 3 failed, 74 skipped of 1,870 | failed: 1,035 unit; 1,627 passed, 5 failed, 238 skipped of 1,870 |
| 51260190150 | ec71e75 | passed: 1,039 unit; 1,798 passed, 0 failed, 74 skipped of 1,872 | passed: 1,039 unit; 1,634 passed, 0 failed, 238 skipped of 1,872 |

- On Linux, CI skips 8 tests more than the cloud VM: 6 that need `mknod` as root, and 2 that need a higher `vm.max_map_count` (docs/STATUS.md, the bullet on 5d22681).
- The 3 failures of f5de808 on Linux are those of the table above. On Windows the same 3, and `StackTests.Unlimited_recursion_ends_the_program` at O0 and O3, which ended with `0xC0000005` instead of `0xC00000FD`.
- The LLVM IR of that program for Windows is the same byte for byte with the CLI of 5d22681 at SDK 10.0.401 and with that of ec71e75 at SDK 11.0.101 (on the cloud VM, through a small tool outside the repository that calls `RoslynFrontend.Compile` and `LlvmEmitter.Emit` with `NativeTarget.WindowsX64` from each build, on a copy of the test's program; 18,146 bytes).
- A research agent proposed AVX-512 as the cause: larger exception frames, so that handling the overflow overflows again. The Windows job of 51260190150 ran on an "INTEL(R) XEON(R) PLATINUM 8573C; AVX-512F True" and passed `StackTests`, 10 of 10. And run 51258137430 on 39a3595 of `main`, at SDK 10.0.401, failed the same two cases. So the failure is not caused by the move, and the processor does not decide it by itself. It is WP-16. ADR-0020, "Step 3 as carried out", has the details.
- The run of the last commit: on GitHub, under the commit. `main` was moved to that commit only after both of its jobs passed (see "The merge").

## Review
The first review (ten agents) and its corrections are in ADR-0020, "Step 3 as carried out", and in the message of ec71e75.

The second review, of ec71e75: 14 findings, of which the verifiers confirmed 11 and refuted 3.
- Confirmed, code: `Binds_against_the_reference_pack_of_the_pinned_runtime` could not tell the pack of the SDK from the folder of the runtime, which were the same version on the VM and in CI. Corrected: `PackDirectory(runtimeDirectory, packVersion)` is a pure function, the test checks that every loaded file is under it, and a new test gives it a runtime folder of 11.0.99.
- Confirmed, documents: the Windows stack failure was blamed on AVX-512 although run 51260190150 passed on AVX-512 and 51258137430 failed without the move (ADR-0020, ci.yml comment); ADR-0019 and ADR-0020 said .NET 10.0.12 "ran the program to its end" with standard input closed, which holds only for a program that does not read; the README said discovery searches "the SDK's packs folder" where the code searches `C:\Program Files\dotnet\packs`; ADR-0020 and docs/STATUS.md listed four features of C# 13 and 14 without a fixture, and missed `ref struct` interfaces and partial events, which now have fixtures; docs/benchmarks.md named `benchmarks/Program.cs`, which is `tests/SafeSharp.Benchmarks/Program.cs`; ADR-0028 called decisions 4 to 10 of ADR-0020 open; four findings in docs/STATUS.md (lines that said CI had not run on the merges, "Not tested: the rustup step and runs without root", the ADR-0028 bullet, and the setup paragraph of the results, which named SDK 11 also for the run of 5d22681). All corrected; the results moved into this file.
- Refuted: a missing `ReferencePackVersion` attribute gives an internal compiler error (only in a build that turns off `GenerateAssemblyInfo`, which nothing does, and it fails closed); the README hides that the 10.0.16 LLVM pack carries the pinned build (what it says is true; the measurement is now in ADR-0020, attributed); the Local Linux paragraph of docs/STATUS.md (wording).
- The verifier of the code also ran 61 values through every conversion with probes, at O0 and O3, with tiered compilation off and with AVX-512 and AVX2 turned off in the JIT: native and managed agreed byte for byte.

The third review, of the commit with the border fixture and the corrections above: recorded in the next commit of this file, after it ran.

## Not verified
- The Docker image with SDK 11: not built.
- The laptop: SDK 11 is not installed there, and the LLVM pack of its workload is the one that discovery finds (WP-02).
- The benchmarks: not measured again.
- Native AOT: not run.
- The complete list of features of C# 13 to 15 against the fixtures.
- The 10.0.16 LLVM pack: the second review measured its Authenticode hashes; this session did not repeat it.

## The merge
Not yet when this commit was made: the next commit of this file records the CI run of this commit, the third review and the merge.

## Next
- WP-16, the stack test on Windows, comes first.
- WP-02: LLVM from NuGet on every host, and SDK 11 on the laptop from the zip through `tools/windows/bootstrap.ps1`.
- The owner, on the laptop: SDK 11.0.101 before the next run there (ADR-0029, section 5).

## Left out
- Unions (phase 1 of ADR-0020, WP-14) and `SafeSharp.Core` (WP-15).
- A Native AOT run of the border fixture (WP-06).
