# ADR-0022: Continuous integration on GitHub Actions

Status: accepted on 2026-12-22, when it was merged into `main` at the owner's request to merge every branch that can be merged. Proposed on 2026-12-21; the owner approved building the workflow that day ("Yes, start the GitHub Actions workflow session"), on the branch `claude/ci-github-actions-52ae3b`. Branch protection is still the owner's decision. With the merge, it settles decision 8 of [ADR-0015](ADR-0015-linux-x64-target.md), "a GitHub Actions workflow on `ubuntu-24.04`". Extends [ADR-0002](ADR-0002-toolchain.md) for the runners.

## Context
Until now the full suite (`dotnet test SafeSharp.slnx`) ran only on the owner's Windows laptop, one run at a time under the 50% CPU limit of `tests/CpuLimit.cs`, and on Claude Code cloud VMs (Ubuntu 24.04). Every branch waited for the laptop. The repository is public, so GitHub-hosted runners cost nothing.

The laptop finds LLVM 19.1.0 in a .NET SDK workload pack, MSVC through `vswhere` and the Windows SDK in `Windows Kits\10\Lib` (ADR-0002). A runner has another Visual Studio and no workload pack. On Linux, `tools/linux/bootstrap.sh` already restores the LLVM pack from NuGet and checks it against `docs/toolchain-lock.json`.

## Decision
### What runs where
`.github/workflows/ci.yml` runs on every push to a branch, on pull requests and by hand (`workflow_dispatch`). It has two jobs.

| Job | Runner | .NET SDK 10.0.401 | rustc 1.92.0 | LLVM 19.1.0 | Linker | Command |
| --- | --- | --- | --- | --- | --- | --- |
| Windows x64 | `windows-2025` | zip from `builds.dotnet.microsoft.com`, SHA-512 in the workflow | rustup | `tools/windows/bootstrap.ps1` | MSVC and Windows SDK of the image, by the compiler's discovery | `tools/windows/bootstrap.ps1 test --no-build --logger trx` |
| Linux x64 | `ubuntu-24.04` | `tools/cloud/setup.sh`, not as root | `tools/cloud/setup.sh` (rustup) | `tools/linux/bootstrap.sh` | gcc and GNU ld of the image | `tools/linux/bootstrap.sh test --no-build --logger trx` |

Both jobs build with `dotnet restore --locked-mode` and `dotnet build`, Debug, before the tests. `windows-2025` and not `windows-latest`: `-latest` moves to a newer Windows Server without notice. The label `windows-2025-vs2026` is deprecated since 2026-12-01. On 2026-12-21 `windows-2025` still ran that image (`win25-vs2026`, Visual Studio 2026 18.13), but GitHub has announced its move to Visual Studio 2027. So the Windows job writes the MSVC and Windows SDK that the compiler finds, with their hashes, into its summary.

### Pins and checks
Each tool is checked against a value in the repository before anything uses it. A mismatch fails the job.
- **.NET SDK.** Windows: `dotnet-sdk-10.0.401-win-x64.zip` with the SHA-512 of the .NET release metadata of 10.0.12 (`release-notes/10.0/10.0.12/release.json` in `github.com/dotnet/core`, whose value for linux-x64 is the one in `toolchain-lock.json`). Linux: `tools/cloud/setup.sh`, which checks its own SHA-512. Each job then checks that `dotnet` on `PATH` is that SDK and that `dotnet --version` is 10.0.401: the images also have 10.0.405, which `rollForward: latestPatch` of `global.json` would accept.
- **rustc.** rustup installs 1.92.0. The job checks `release` and `commit-hash` of `rustc -vV` against `rustOracle` in `toolchain-lock.json`.
- **LLVM on Linux.** `tools/linux/bootstrap.sh`, unchanged (ADR-0015).
- **LLVM on Windows.** `tools/windows/bootstrap.ps1` does the same as the Linux script: `dotnet restore` of `tools/windows/llvm-pack` downloads `Microsoft.NETCore.App.Runtime.AOT.win-x64.Cross.android-arm` 10.0.12, the package with the name and version of the laptop's workload pack. The script checks the `.nupkg` against the SHA-512 of the NuGet catalog, the hash that NuGet recorded next to it, and the build named in `Microsoft.NETCore.App.MonoCrossAOT.versions.txt`. It copies `opt.exe` and `llc.exe` into `artifacts/llvm-win-x64/10.0.12/bin`, checks the SHA-256 of each copy, runs `--version` (LLVM 19.1.0, and `x86-64` for llc), and passes the folder to the compiler as `SAFESHARP_LLVM_BIN`. The values are `llvm.nuget` in `toolchain-lock.json`.
- **NuGet packages of the build.** `--locked-mode` makes restore check every package against the content hash in the `packages.lock.json` files.
- **MSVC and the Windows SDK.** Discovered, not pinned, as on the laptop (ADR-0002). No test reads `toolchain-lock.json` or compares an MSVC or Windows SDK version or hash, so the runner's other MSVC cannot be hidden by a weakened test.
- **Actions.** Only `actions/checkout` and `actions/upload-artifact`, each pinned to a full commit SHA with its version in a comment. No other third-party code, no secrets, `permissions: contents: read` and `persist-credentials: false`.

### The NuGet build of the Windows LLVM pack is not the laptop's
The first run stopped in the bootstrap: the SHA-256 of `opt.exe` from NuGet was not the laptop's. Both packages are called 10.0.12, but they are two builds. The laptop's workload pack names commit `f3c422da807f2a8698a7b1b95cb1badd4572ac4c` of `dotnet/dotnet` (2026-08-18) in its versions file, and its files were signed on 2026-08-18. The NuGet package names `95017c711e6afc1085133d440e42b4bd78155701` (2026-08-22), the same commit as the Linux package of ADR-0015. In the NuGet catalog, `opt.exe` and `llc.exe` are each 40 bytes longer or shorter than the laptop's files.

The laptop's values stay as they are. `llvm.nuget` records the NuGet build separately: `catalogSha512` from the NuGet catalog, read on 2026-12-21, and the SHA-256 of `opt.exe` and `llc.exe`, taken on a runner from the package whose SHA-512 had matched. This is the same provenance as the Linux hashes of ADR-0015.

The code is the same. `signtool verify /pa /v` reports the hash of a file without its signature. For the laptop's files it reports `37D26CD4…AE76` for `opt.exe` and `B1BBB21F…ECFA` for `llc.exe` (`llvm.nuget.authenticodeSha256`), and on the runner exactly the same values for the NuGet copies, with valid signatures. So the two builds differ only in their Authenticode signatures. The Windows job shows this comparison in its summary on every run. The bootstrap does not check it, because the SHA-256 of the whole file already fixes it.

### Results
- `dotnet test` writes one TRX file per test project (`--logger trx`). The job uploads them as an artifact for 30 days.
- `tools/ci/summarize-tests.ps1` writes passed, failed, skipped and any other outcome per project and per class into the job summary, and lists failed tests. Skipped tests are never counted as passed. It fails if a test project has no TRX file, more than one, no results, or results that disagree with the counters of the TRX file.
- No step has `continue-on-error`, and no test is filtered out. A red job means that a check, the build or a test failed. On Linux, `main` is red until steps 4 to 8 of ADR-0015 are merged; those failures are real.
- A `concurrency` group per ref cancels a run when a newer commit of the same branch arrives; runs of `main` are never cancelled. Time limits: 60 minutes for Windows and 30 for Linux, at least twice the times below.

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
- The Linux runner: image `ubuntu24` 20261129.29.1, Ubuntu 24.04.5, kernel 7.0.0-1020-azure, gcc 13.3.0-6ubuntu2~24.04.1, GNU ld 2.42, glibc 2.39-0ubuntu8.12, `ulimit -s` 16384, `vm.max_map_count` 262144. Its `core_pattern` pipes to `systemd-coredump` with a fixed limit, so the `ulimit -c 0` of the bootstrap may not stop core dumps of the programs that the tests crash on purpose; this was not checked. The Windows runner: image `win25-vs2026` 20261213.340.1, Windows Server 2025.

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
- `tests/CpuLimit.cs` also limits the Windows tests to half of the runner's processors.
- `tools/cloud/setup.sh` exits with 0 when it has problems, so the Linux job checks its results itself.

## Invariants
- Every action is pinned to a full commit SHA.
- Nothing downloaded is used before a check against a value in the repository, except what rustup and NuGet check themselves: rustup checks its downloads against its own manifest, and NuGet checks packages against the `packages.lock.json` files.
- A job is green only if every step passed.

## Test coverage
- The bootstrap failed closed twice on a runner: on the laptop's hash of `opt.exe`, and on a value of `llc.exe` that was not recorded yet. The second time the package checks passed, so the catalog SHA-512 and the versions file were confirmed on a real download.
- `tools/ci/summarize-tests.ps1` was run on the two TRX files of a full Windows run, and on copies with a missing project, a failed and a timed-out result, and counters that disagree.
- The step that describes the Windows runner was run on the laptop with the laptop's LLVM folder: it found MSVC 14.51.36231 and the Windows SDK 10.0.26100.0, with every hash in `toolchain-lock.json`.
- A flaw of the workflow itself made the Linux job red twice although rustc was right: `rustc -vV | grep -qx …` under `pipefail`. `grep -q` stops reading at the first match, so rustc can die of SIGPIPE before it writes its last line, and the pipe fails. The checks now read the whole output first. `tools/cloud/setup.sh` has the same pattern in `find_sdk` (`dotnet --list-sdks | grep -q`), where a failure would only mean installing the SDK again.

## What CI does not prove
- That the laptop gives the same results: other MSVC, other Windows Server, another build of LLVM 19.1.0.
- Anything about images that GitHub has not built yet: `windows-2025` and `ubuntu-24.04` change every week or two, and the workflow does not pin them.
- Soundness. Tests do not prove it (CLAUDE.md).
- The local Linux image of ADR-0015: the Linux job uses the gcc, ld and glibc of the runner image.
- That GitHub's runners and logs can be trusted. They are infrastructure of GitHub and Microsoft. A pull request from a fork runs its own code on them, with a read-only token and no secrets.

## Open questions
- Whether CI becomes a required check of `main` (branch protection).
- Whether the laptop should also take LLVM from NuGet, so that both use the same bytes.
- The time limits, after more runs.
