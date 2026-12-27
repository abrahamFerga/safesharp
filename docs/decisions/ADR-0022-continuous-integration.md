# ADR-0022: Continuous integration on GitHub Actions

Status: accepted on 2026-12-22, when it was merged into `main` at the owner's request to merge every branch that can be merged. Proposed on 2026-12-21; the owner approved building the workflow that day ("Yes, start the GitHub Actions workflow session"), on the branch `claude/ci-github-actions-52ae3b`. Branch protection is still the owner's decision. With the merge, it settles decision 8 of [ADR-0015](ADR-0015-linux-x64-target.md), "a GitHub Actions workflow on `ubuntu-24.04`". Extends [ADR-0002](ADR-0002-toolchain.md) for the runners.

## Context
Until now the full suite (`dotnet test SafeSharp.slnx`) ran only on the owner's Windows laptop, one run at a time under the 50% CPU limit of `tests/CpuLimit.cs`, and on Claude Code cloud VMs (Ubuntu 24.04). Every branch waited for the laptop. The repository is public, so GitHub-hosted runners cost nothing.

The laptop finds LLVM 19.1.0 in a .NET SDK workload pack, MSVC through `vswhere` and the Windows SDK in `Windows Kits\10\Lib` (ADR-0002). A runner has another Visual Studio and no workload pack. On Linux, `tools/linux/bootstrap.sh` already restores the LLVM pack from NuGet and checks it against `docs/toolchain-lock.json`.

## Decision
### What runs where
`.github/workflows/ci.yml` runs on every push to a branch, on pull requests and by hand (`workflow_dispatch`). It has two jobs.

| Job | Runner | .NET SDK 11.0.101 | rustc 1.92.0 | LLVM 19.1.0 | Linker | Command |
| --- | --- | --- | --- | --- | --- | --- |
| Windows x64 | `windows-2025` | zip from `builds.dotnet.microsoft.com`, SHA-512 in the workflow | rustup | `tools/windows/bootstrap.ps1` | MSVC and Windows SDK of the image, by the compiler's discovery | `tools/windows/bootstrap.ps1 test --no-build --logger trx` |
| Linux x64 | `ubuntu-24.04` | `tools/cloud/setup.sh`, not as root | `tools/cloud/setup.sh` (rustup) | `tools/linux/bootstrap.sh` | gcc and GNU ld of the image | `tools/linux/bootstrap.sh test --no-build --logger trx` |

Both jobs build with `dotnet restore --locked-mode` and `dotnet build`, Debug, before the tests. `windows-2025` and not `windows-latest`: `-latest` moves to a newer Windows Server without notice. The label `windows-2025-vs2026` is deprecated since 2026-12-01. On 2026-12-21 `windows-2025` still ran that image (`win25-vs2026`, Visual Studio 2026 18.13), but GitHub has announced its move to Visual Studio 2027. So the Windows job writes the MSVC and Windows SDK that the compiler finds, with their hashes, into its summary. Since 2026-12-23 it also writes the processor and whether it has AVX-512, because a stack overflow ended differently on one runner (ADR-0020, "Step 3 as carried out").

### Pins and checks
Each tool is checked against a value in the repository before anything uses it. A mismatch fails the job.
- **.NET SDK.** Windows: `dotnet-sdk-11.0.101-win-x64.zip` with the SHA-512 of the .NET release metadata of 11.0.1 (`builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json`, read on 2026-12-23, whose value for linux-x64 is the one in `toolchain-lock.json`). Since WP-02 (2026-12-24), `tools/windows/bootstrap.ps1 sdk` does it, with the hash in `toolchain-lock.json`. Linux: `tools/cloud/setup.sh`, which checks its own SHA-512. Each job then checks that `dotnet` on `PATH` is that SDK and that `dotnet --version` is 11.0.101, since `rollForward: latestPatch` of `global.json` would accept a later 11.0.1xx of the image. Until step 3 of [ADR-0020](ADR-0020-csharp-15-unions.md) (2026-12-23) the SDK was 10.0.401, from the metadata of 10.0.12, and the images also had 10.0.405.
- **rustc.** rustup installs 1.92.0. The job checks `release` and `commit-hash` of `rustc -vV` against `rustOracle` in `toolchain-lock.json`.
- **LLVM on Linux.** `tools/linux/bootstrap.sh`, unchanged (ADR-0015).
- **LLVM on Windows.** `tools/windows/bootstrap.ps1` does the same as the Linux script: `dotnet restore` of `tools/windows/llvm-pack` downloads `Microsoft.NETCore.App.Runtime.AOT.win-x64.Cross.android-arm` 10.0.12, the package with the name and version of the laptop's workload pack. The script checks the `.nupkg` against the SHA-512 of the NuGet catalog, the hash that NuGet recorded next to it, and the build named in `Microsoft.NETCore.App.MonoCrossAOT.versions.txt`. It copies `opt.exe` and `llc.exe` into `artifacts/llvm-win-x64/10.0.12/bin`, checks the SHA-256 of each copy, runs `--version` (LLVM 19.1.0, and `x86-64` for llc), and passes the folder to the compiler as `SAFESHARP_LLVM_BIN`. The values are `llvm` in `toolchain-lock.json`.
- **NuGet packages of the build.** `--locked-mode` makes restore check every package against the content hash in the `packages.lock.json` files.
- **MSVC and the Windows SDK.** Discovered, not pinned, as on the laptop (ADR-0002). No test reads `toolchain-lock.json` or compares an MSVC or Windows SDK version or hash, so the runner's other MSVC cannot be hidden by a weakened test.
- **Actions.** Only `actions/checkout` and `actions/upload-artifact`, each pinned to a full commit SHA with its version in a comment. No other third-party code, no secrets, `permissions: contents: read` and `persist-credentials: false`.

### The NuGet build of the Windows LLVM pack is not the laptop's
**Since WP-02 (2026-12-24)** the laptop uses the NuGet package too ([ADR-0029](ADR-0029-decisions-and-direction.md), 2.4). `toolchain-lock.json` has only its values, and the Windows job no longer compares signatures. This section is the record of the difference. The laptop's workload pack had these SHA-256 values: `opt.exe` `11346723BE36D5BE88943A804004570C430D3DADD69BC5857195C9B9EEA9DCBB`, `llc.exe` `EA42AB185D6651ED417CC3E94A2AF2DBB26604A15AE37621927C4FB44E7EA2F7`. Without the signatures, both builds have `opt.exe` `37D26CD4FAA8C209FFB51DEB2B3611E2634056ED100CCA2981D08A58FAD2AE76`, `llc.exe` `B1BBB21FF09A710A30A6D0263E417507C70578BED6EE525B319847245037ECFA`.

The first run stopped in the bootstrap: the SHA-256 of `opt.exe` from NuGet was not the laptop's. Both packages are called 10.0.12, but they are two builds. The laptop's workload pack names commit `f3c422da807f2a8698a7b1b95cb1badd4572ac4c` of `dotnet/dotnet` (2026-08-18) in its versions file, and its files were signed on 2026-08-18. The NuGet package names `95017c711e6afc1085133d440e42b4bd78155701` (2026-08-22), the same commit as the Linux package of ADR-0015. In the NuGet catalog, `opt.exe` and `llc.exe` are each 40 bytes longer or shorter than the laptop's files.

The laptop's values stay as they are. `llvm.nuget` records the NuGet build separately: `catalogSha512` from the NuGet catalog, read on 2026-12-21, and the SHA-256 of `opt.exe` and `llc.exe`, taken on a runner from the package whose SHA-512 had matched. This is the same provenance as the Linux hashes of ADR-0015.

The code is the same. `signtool verify /pa /v` reports the hash of a file without its signature. For the laptop's files it reports `37D26CD4…AE76` for `opt.exe` and `B1BBB21F…ECFA` for `llc.exe` (`llvm.nuget.authenticodeSha256`), and on the runner exactly the same values for the NuGet copies, with valid signatures. So the two builds differ only in their Authenticode signatures. The Windows job shows this comparison in its summary on every run. The bootstrap does not check it, because the SHA-256 of the whole file already fixes it.

### Results
- `dotnet test` writes one TRX file per test project (`--logger trx`). The job uploads them as an artifact for 30 days.
- `tools/ci/summarize-tests.ps1` writes passed, failed, skipped and any other outcome per project and per class into the job summary, and lists failed tests. Skipped tests are never counted as passed. It fails if a test project has no TRX file, more than one, no results, or results that disagree with the counters of the TRX file.
- No step has `continue-on-error`, and no test is filtered out. A red job means that a check, the build or a test failed. Before steps 4 to 8 of ADR-0015 were merged, `main` was red on Linux, and those failures were real. The first run with steps 2 to 9 of ADR-0015, on 997c0d4 (run 51094465546), was still red on Linux, for another reason: 36 crash tests of the checked heap did not finish within 60 seconds, probably because the runner pipes core dumps to `systemd-coredump` (see "What CI does not prove"). Since the merge of the hardening of ADR-0015 on 2026-12-22 (d88d12f), the bootstrap sets a core file size limit of exactly 1 byte, at which the kernel aborts a dump to a pipe. That this ends the timeouts is not confirmed in CI yet.
- A `concurrency` group per ref cancels a run when a newer commit of the same branch arrives; runs of `main` are never cancelled. Time limits: 60 minutes for Windows and 30 for Linux, at least twice the times of the runs of 2026-12-21 below. Since 2026-12-22 that no longer holds: on b0590d4, with steps 2 to 9 of ADR-0015 and with M7 and M8, the Windows job took 37 minutes and the Linux job 29 (see "Open questions").

## Results of the first runs (2026-12-21)
All on GitHub-hosted standard runners with 4 logical processors: Windows with 16 GiB, Linux with 15 GiB. The Windows tests use 2 of the 4 processors (`tests/CpuLimit.cs`); the Linux tests use all 4.

| Run | Commit | Job | Result | Unit passed / failed / skipped | Integration passed / failed / skipped | Job time | Test step |
| --- | --- | --- | --- | --- | --- | --- | --- |
| [50910926863](https://github.com/abrahamFerga/safesharp/actions/runs/50910926863) | 85b654e | Windows | stopped by the bootstrap: `opt.exe` is not the laptop's | | | | |
| [50910926863](https://github.com/abrahamFerga/safesharp/actions/runs/50910926863) | 85b654e | Linux | red, as expected for `main` | 560 / 0 / 0 | 692 / 522 / 7 | 7 min 43 s | 6 min 58 s |
| [50913301163](https://github.com/abrahamFerga/safesharp/actions/runs/50913301163) | f6d4328 | Windows | stopped by the bootstrap on `llc.exe`, not recorded yet; the package checks passed | | | | |
| [50913684628](https://github.com/abrahamFerga/safesharp/actions/runs/50913684628) | 4c19c29 | Windows | green | 560 / 0 / 0 | 1,205 / 0 / 16 | 27 min 42 s | 26 min 27 s |
| [50913684628](https://github.com/abrahamFerga/safesharp/actions/runs/50913684628) | 4c19c29 | Linux | red by a flaw of the workflow, corrected since (see "Test coverage") | | | | |
| [50914098819](https://github.com/abrahamFerga/safesharp/actions/runs/50914098819) | cfb4ea3, the workflow on step 4 of ADR-0015 (049dce7), on a temporary branch | Windows | green | 575 / 0 / 0 | 1,206 / 0 / 33 | 23 min 49 s | 22 min 36 s |
| [50919043225](https://github.com/abrahamFerga/safesharp/actions/runs/50919043225) | 7670b57, the same with the corrected Linux checks, on the temporary branch | Linux | red, as expected for step 4 | 575 / 0 / 0 | 993 / 239 / 7 | 7 min 41 s | 7 min 6 s |

- Windows on `main` has exactly the laptop's counts (STATUS.md): 560 unit tests, and 1,205 passed and 16 Linux-only skipped of 1,221 integration tests, with MSVC 14.52.37025 (`link.exe` 14.52.37032.0) instead of the laptop's 14.51.36231, and the Windows SDK 10.0.26100.0, whose `libucrt.lib` and `kernel32.lib` have other hashes than the laptop's.
- Linux on `main` has exactly the counts of the cloud VM (STATUS.md), class by class: 560 unit tests, and 692 passed, 522 failed and 7 skipped integration tests. The failures are the ones that steps 4 to 8 of ADR-0015 address.
- Windows on step 4 has the counts of a TRX file from another session's laptop run on 049dce7: 575 unit tests, and 1,206 passed and 33 skipped integration tests.
- Linux on step 4 has the counts expected for 049dce7: 575 unit tests, and 993 passed, 239 failed and 7 skipped integration tests. The temporary branch was deleted afterwards; its runs stay visible.
- The Linux runner: image `ubuntu24` 20261129.29.1, Ubuntu 24.04.5, kernel 7.0.0-1020-azure, gcc 13.3.0-6ubuntu2~24.04.1, GNU ld 2.42, glibc 2.39-0ubuntu8.12, `ulimit -s` 16384, `vm.max_map_count` 262144. Its `core_pattern` pipes to `systemd-coredump` with a fixed limit, so the `ulimit -c 0` of the bootstrap may not stop core dumps of the programs that the tests crash on purpose; this was not checked. (2026-12-22: by the kernel source it does not; see "What CI does not prove".) The Windows runner: image `win25-vs2026` 20261213.340.1, Windows Server 2025.

## Runs on `main` (2026-12-22)
These are the first runs on the branch `main` itself, after the merges of that day. The job time and the test step are from GitHub's timestamps; the time of the integration tests is the one that `dotnet test` reported.

| Run | Commit | Job | Result | Unit passed / failed / skipped | Integration passed / failed / skipped | Job time | Test step | Integration tests |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| [51094465546](https://github.com/abrahamFerga/safesharp/actions/runs/51094465546) | 997c0d4: steps 2 to 9 of ADR-0015, ADR-0019 and this ADR | Windows | green | 586 / 0 / 0 | 1,236 / 0 / 217 | 30 min 47 s | 29 min 16 s | 29 min 5 s |
| [51094465546](https://github.com/abrahamFerga/safesharp/actions/runs/51094465546) | 997c0d4 | Linux | red: 36 crash tests of the checked heap did not finish | 586 / 0 / 0 | 1,400 / 36 / 17 | 28 min 32 s | 27 min 43 s | 27 min 38 s |
| [51108532964](https://github.com/abrahamFerga/safesharp/actions/runs/51108532964) | b0590d4: also M7 and M8 | Windows | green | 974 / 0 / 0 | 1,475 / 0 / 217 | 37 min 25 s | 36 min 6 s | 35 min 51 s |
| [51108532964](https://github.com/abrahamFerga/safesharp/actions/runs/51108532964) | b0590d4 | Linux | red: the same 36 tests | 974 / 0 / 0 | 1,639 / 36 / 17 | 29 min 2 s | 28 min 9 s | 28 min 2 s |

- The 217 skipped tests on Windows are those for Linux only. On Linux, 15 of the 17 skipped tests are the Windows-only tests that the cloud VM also skips. The other 2 are `Live_objects_give_their_mappings_back` at O0 and O3, which skips when `vm.max_map_count` is too large for its rounds.
- All 36 failures on Linux, in both runs, are tests of `CheckedHeapTests` and `CheckedHeapLinuxTests` that expect a program to crash. Each ended with "did not finish within 60 seconds". They pass on the cloud VM. See "What CI does not prove".
- The Linux job used 28.5 and then 29 of its 30 minutes.
- Neither run has the merges made on the owner's computer after b0590d4 on 2026-12-22, among them the hardening of ADR-0015.

## Alternatives
- `actions/setup-dotnet`: one more action, and it installs through `dotnet-install` without a hash pinned in this repository.
- `dotnet workload install` on the Windows runner: it changes the runner's SDK, and the pack would still not be the laptop's build.
- Keeping only the laptop's LLVM hashes: impossible, NuGet does not have that build.
- The Docker image of `tools/linux/Dockerfile` for Linux: closer to the local Linux, but `tools/cloud/setup.sh` on the runner also tests that script without root, which had not been tested.
- Caching NuGet packages: one more action and a cache to trust; every run restores from nuget.org instead.

## Consequences
- Every pushed branch gets the full suite on both systems without the laptop.
- The Windows job does not reproduce the laptop byte for byte: another MSVC and Windows Server, and another build of the same LLVM version. A difference between the laptop and CI is a finding to explain, not to hide.
- Pull requests from branches of this repository run twice, once for the push and once for the merge commit.
- `tests/CpuLimit.cs` also limited the Windows tests to half of the runner's processors, until 2026-12-27 (see the last section).
- `tools/cloud/setup.sh` exits with 0 when it has problems, so the Linux job checks its results itself.

## Invariants
- Every action is pinned to a full commit SHA.
- Nothing downloaded is used before a check against a value in the repository, except what rustup and NuGet check themselves: rustup checks its downloads against its own manifest, and NuGet checks packages against the `packages.lock.json` files.
- A job is green only if every step passed.

## Test coverage
- The bootstrap failed closed twice on a runner: on the laptop's hash of `opt.exe`, and on a value of `llc.exe` that was not recorded yet. The second time the package checks passed, so the catalog SHA-512 and the versions file were confirmed on a real download.
- `tools/ci/summarize-tests.ps1` was run on the two TRX files of a full Windows run, and on copies with a missing project, a failed and a timed-out result, and counters that disagree.
- The step that describes the Windows runner was run on the laptop with the laptop's LLVM folder: it found MSVC 14.51.36231 and the Windows SDK 10.0.26100.0, with every hash in `toolchain-lock.json`.
- A flaw of the workflow itself made the Linux job red twice although rustc was right: `rustc -vV | grep -qx …` under `pipefail`. `grep -q` stops reading at the first match, so rustc can die of SIGPIPE before it writes its last line, and the pipe fails. The checks now read the whole output first. `tools/cloud/setup.sh` had the same pattern in `find_sdk` (`dotnet --list-sdks | grep -q`); on 2026-12-22, 9fd4866 changed it to `grep -c`, which reads the whole output.

## What CI does not prove
- That the laptop gives the same results: other MSVC, other Windows Server, another build of LLVM 19.1.0.
- Anything about images that GitHub has not built yet: `windows-2025` and `ubuntu-24.04` change every week or two, and the workflow does not pin them.
- Soundness. Tests do not prove it (CLAUDE.md).
- The local Linux image of ADR-0015: the Linux job uses the gcc, ld and glibc of the runner image.
- The cloud VM: the Linux job runs the tests as a normal user, where the VM runs them as root. The runner's `core_pattern` pipes to `systemd-coredump`, where the VM's is `core` and the local image's is a pipe to `/wsl-capture-crash`. The runner's `vm.max_map_count` of 262,144, against 65,530 on the VM, skips `Live_objects_give_their_mappings_back` at O0 and O3.
- That the core dumps of the programs that the tests crash on purpose are stopped on the Linux runner. For a `core_pattern` that is a pipe, the kernel ignores the core file size limit, except that a limit of exactly 1 byte aborts the dump (`fs/coredump.c`; ADR-0015, "Core dumps of intentional crashes"). So `ulimit -c 0` does not stop a dump to `systemd-coredump`. The first run on the branch `main` (51094465546, on 997c0d4) had 36 timeouts of crash tests of the checked heap on Linux, and the run on b0590d4 (51108532964) the same 36. STATUS.md gives dumps through `systemd-coredump` as the likely cause. Since the hardening of ADR-0015 was merged on 2026-12-22, `tools/linux/bootstrap.sh test`, which the Linux job runs, sets the soft and hard core file size limit to 1 byte with `prlimit`, and fails if `prlimit` is missing or the limit is not 1 byte afterwards. Not yet run on a runner: that this ends the 36 timeouts is a hypothesis from the kernel source.
- That the Windows tests of the hardening of ADR-0015 pass on `windows-2025`. They make files of Unix sockets, WSL reparse points with `FSCTL_SET_REPARSE_POINT`, a folder with an entry that denies listing it, and named pipes, and they read the devices of volumes with `QueryDosDevice`. They have run only on the laptop.
- The 6 cases of `Linux_special_files_are_not_replaced` that make devices with `mknod`. The Linux job runs the tests as a normal user, so they will be skipped there with "Linux as root only: mknod needs CAP_MKNOD"; the test came with the hardening and has not run in CI yet. They need root, which the cloud VM and the local image have. They have run only in the local image, and not since the block device of the tests became 0:0 (81fa48f; ADR-0015, "Hardening after the merge of steps 4, 7 and 8").
- That GitHub's runners and logs can be trusted. They are infrastructure of GitHub and Microsoft. A pull request from a fork runs its own code on them, with a read-only token and no secrets.

## Open questions
Answered on 2026-12-23 by [ADR-0029](ADR-0029-decisions-and-direction.md), 2.1 to 2.4. CI becomes a required check: `main` only moves to a commit on which both jobs passed; the owner turns the setting on. A CI run on both hosts is the evidence of a gate; a run on the laptop is no longer required. The laptop takes LLVM from NuGet, like CI. The limits stay at 30 and 60 minutes: the run on 5d22681 took 12 and 31, and they are raised when a job of `main` uses more than three quarters of its limit twice in a row.

- Whether CI becomes a required check of `main` (branch protection).
- Whether the laptop should also take LLVM from NuGet, so that both use the same bytes.
- The time limits, after more runs. On b0590d4 the Linux job took 29 of its 30 minutes, and the Windows job 37 of its 60. In that Linux job, 36 tests waited 60 seconds each for a program that did not end.

## The limit of the Windows job, 2026-12-24
Raised from 60 to 90 minutes. On f027d16 (run 51523650886) every test passed, and the job was stopped at 60 minutes while it uploaded the results. The runners differ in speed: the unit tests, about 1,400 each time, took 3.5, 5.4 and 7.2 minutes in three runs of that day, and the integration tests 36, 51 and 58 minutes. If the suite keeps growing, it should be split over two jobs instead.

Raised from 90 to 150 minutes on 2026-12-27. The job took 84 minutes on 40c17ee (run 52092076718) and was stopped at 90 on e7891c9 (run 52105405629), with the same code.

## The tests use every processor of the runners, 2026-12-27
The suite is not split. The tests held back processors in two places, which is right on the laptop and wrong on a runner, where nothing else runs:
- `tests/CpuLimit.cs` bound the Windows tests and every process that they start to 2 of the 4 processors. The Linux tests always had 4.
- `Load` of the integration tests, which runs most fixtures and random programs, starts work for at most half of the processors at a time, on every system. At the end of a run, when mostly such classes are left, the others wait.

`SAFESHARP_TEST_PROCESSORS=all`, which `ci.yml` sets for both jobs, lifts both limits. Without it nothing changes, so the laptop keeps half of its processors free. Any other value fails the tests. No test is removed, skipped or filtered.

What was measured. Job times are from GitHub's timestamps, test times from the job logs:

| Run | Windows job | Windows unit / integration tests | Linux job | Linux unit / integration tests |
| --- | --- | --- | --- | --- |
| 52077880973 | 73 min | 16.4 / 71 min | 32 min | 4.4 / 30.9 min |
| 52092076718 | 84 min | 18.8 / 82 min | 30 min | 4.9 / 28.8 min |
| 52105405629 | cancelled at 90 min | 9.6 min / not finished | 53 min | 7.6 / 52.1 min |

The TRX files of the runs could not be read from the session that made this change, so the times per class are from a Linux VM with 4 processors, which other work used at the same time:
- Full suite without the setting: 62 minutes, 2,400 unit and 3,450 passed / 71 skipped integration tests. Not one long test but `Load` shaped the end: `NegativeFixtureTests` waited or ran for 38 minutes of the 62, `GateTests` took 20, `RandomOwnershipTests` 17, `ReferenceLivenessPortTests` 15 and `MiddleEndTests` 12.
- Five classes that use `Load` (`NegativeFixtureTests`, `DifferentialFixtureTests`, `MiddleEndTests`, `ResultObjectProgramTests`, `RandomLibraryTests`) alone: 22.4 minutes without the setting, on average on 1.7 of 4 processors, although the computer had 20% idle; 17.9 minutes with it, on 2.2. The processor time was the same, 38 and 39 minutes.
- Full suite with the setting: 36 minutes, with the same counts. The other work was not the same as in the first run, so the two times do not measure the gain.

What to expect: with twice the processors, the 82 minutes of the integration tests become about 41 if the processors were always busy, so a Windows job of 45 to 50 minutes on a runner like that of 52092076718, and up to an hour on a slow one. This was an estimate. The first run with the setting, on c70c50b (run 52170177083), took 57 minutes on Windows, with 7.7 for the unit and 55.7 for the integration tests, and 45 on Linux; no test timed out. The limits stay at 150 and 60 minutes until some runs have shown the new times. If the Windows job still takes more than an hour, splitting it over two jobs is the next step.

Risk: more processes at the same time. `Load` exists because Windows refuses to start processes when there are far too many; with 4 processors it now allows 4 instead of at most 2. The time limits of the tests (1 minute for a program, 2 to 6 for a build) are unchanged.

The summary of a job now also has the minutes of each class, so that its log shows where the time goes without the TRX files.
