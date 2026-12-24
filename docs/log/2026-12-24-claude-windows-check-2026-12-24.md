# 2026-12-24, `claude/windows-check-2026-12-24`: the tests and the benchmarks on the owner's Windows computer

A Claude Code session on the owner's laptop, from ddb4354, the head of `claude/safesharp-sessions-management-54013c-ue8hng`. Nothing is merged, and that branch is unchanged.

## The request
The owner, on 2026-12-24: run the Windows tests, above all to see whether `Files_behave_as_on_dotnet` passes with the correction of `OpenFile`, which had never run on Windows; then the benchmarks, after a question; then this record. ".NET is the reference: correct the runtime, not the expectation."

## The computer
AMD Ryzen 9 9955HX, 32 logical processors, of which the tests use 16; 31 GB of memory; Windows 11 Pro 10.0.26300, NTFS. SDK 11.0.101, rustc 1.92.0 (ded5c06cf), LLVM 19.1.0 from `tools/windows/bootstrap.ps1`, MSVC 14.51.36231 of Visual Studio 2026, Windows SDK 10.0.26100.0. Nothing was installed outside of `artifacts/`.

## `Files_behave_as_on_dotnet`: failed on ddb4354, corrected in c012763 and b64521c
On ddb4354 it still failed, at the same place as in CI on 7370dcd: for `folder/`, .NET says `NotFound` and the native program said `AccessDenied`.

The correction in ddb4354 changes what "path not found" means. But Windows never said "path not found" here. Its error depends on how the path is written. Measured with `CreateFileW` and the arguments of the runtime:

| Path of a folder that exists | As written | Its full path | .NET |
| --- | --- | --- | --- |
| `folder` | 5, access denied | 5 | `AccessDenied` |
| `folder/` | **5** | **3, path not found** | `NotFound` |
| `folder\` | 3 | 3 | `NotFound` |
| `./`, `../`, `folder/../folder/` | **5** | **3** | `NotFound` |
| `/`, `C:/` | 5 | 3 | `AccessDenied`, corrected by .NET |

.NET always opens the full path. Now the runtime does too, with `GetFullPathNameW`, and then corrects the root of a drive as .NET does. Paths that start with `\\?\` or `\??\` stay as they are, as in .NET; otherwise `\\?\C:\Windows\.\win.ini` would open here and not there. ADR-0036 is corrected.

### Independent review
A separate agent that did not write the change reviewed c012763 on this computer: about 4,400 short paths compared as full paths, 1,400 texts around the size of the buffer, and programs on .NET and at O0 and O3. No memory error, no error in the LLVM IR. It found:

| Finding | Result |
| --- | --- |
| **`//?/C:/` and `//./C:/` had become `NotFound`,** .NET says `AccessDenied`. New with c012763; `\\?\C:\` was wrong before it too | corrected in b64521c |
| `1:\` and other "drives" that are not letters were `AccessDenied`, .NET says `NotFound` | corrected in b64521c |
| A short name such as `DIR~1` of a folder whose name ends with a dot means another folder for .NET | rare; in ADR-0036, "Known differences" |
| A path of 1,024 characters or more that is short without its `.` and `..` opens on .NET only | in ADR-0036, "Known differences" |
| Untrue sentences in the comment and in ADR-0036 on shares, long paths and prefixes | corrected |

The same agent then reviewed b64521c: no error in the code, no path that was right before and is wrong now, with every character from U+0020 to U+007F in the place of the drive letter. It named three imprecise sentences in ADR-0036, which are corrected; that last change is one of documents only.

`Files_behave_as_on_dotnet` has 23 more commands, for these forms and those of the table above.

The table of the runtime in the port of the middle end is written again with `SAFESHARP_UPDATE_RUNTIME=1`. Before that, `The_table_of_the_runtime_is_up_to_date` failed as it should; after a new build it passes without the variable.

## `A_server_behaves_as_on_dotnet`: failed on ddb4354, the expected text is corrected in b9c3af4
It failed on the output of .NET itself, before any native program started. The case "20 MB to a client that does not read" came with 4cd7d3b, after the last commit that had run on Windows, and its text was measured on Linux. Linux takes a part of the bytes, so the write is `TimedOut`. Windows takes all of them at once, so the write succeeds. .NET and the native programs at O0 and O3 gave the same result in three runs each.

**This changes an expectation,** against the letter of the request, in a commit of its own. No change of the runtime could make the test pass, because .NET itself did not give the expected text. On Windows the case therefore no longer shows that a write has one limit for all its parts; the case with many writes still ends with `TimedOut` there.

## Results
| Commit | Tests | Passed | Failed | Skipped |
| --- | --- | ---: | ---: | ---: |
| ddb4354 | `FileTests`, `SocketTests`, `ThreadTests` | 21 | **2** | 0 |
| ddb4354 | `MiddleEndTests` | 13 | 0 | 0 |
| ddb4354 | `CheckedHeapTests` | 369 | 0 | 0 |
| **b64521c** | all unit tests | **1,480** | **0** | **0** |
| **b64521c** | all integration tests, 2,749 | **2,484** | **0** | **265** |

- The two failures are `Files_behave_as_on_dotnet` and `A_server_behaves_as_on_dotnet`. The Windows job of CI on ddb4354 (run 51604756962) failed in the same two with the same output: 2,482 passed, 2 failed, 265 skipped. Its Linux job passed.
- Skipped on Windows: 260 are for Linux only; the 3 of `NativeAotTests` need `SAFESHARP_NATIVE_AOT=1`; 2 of `SeveralFilesTests` need the privilege to create symbolic links.
- The integration tests ran in seven processes, at most three at a time, each test once; the seven classes that depend on time (`SocketTests`, `ThreadTests`, `StackTests`, `ApiTests`, `ProcessRunnerTests`, `ProgramLauncherTests`, `WindowsRuntimeTests`) ran alone at the end. The parts add up to the 2,749 of `dotnet test --list-tests`. Other programs used the computer at the same time.
- One failure on the way: an earlier form of the correction had `align 1` in the runtime, which `Windows_runtime_is_complete_and_calls_only_what_it_declares` forbids (2 of 1,480 unit tests). It now reads through a packed structure.
- After b64521c only documents and the two Rust programs of the benchmarks changed.
- CI on 8fe0af3 (run 51615444166) passed on both hosts. Windows: the same counts as here. Linux: 1,480 unit tests passed; of 2,749 integration tests 2,670 passed, 0 failed and 79 were skipped.
- Commands: `dotnet restore SafeSharp.slnx --locked-mode`, `dotnet build SafeSharp.slnx --no-restore` (0 warnings), `dotnet test tests/SafeSharp.UnitTests --no-build`, and `dotnet test tests/SafeSharp.IntegrationTests --no-build --filter ...` for each part, with `DOTNET_ROOT` and `SAFESHARP_LLVM_BIN` set.

## Two findings about the tools
- **With the README's SDK folder, the tests fail in a deep folder.** `bootstrap.ps1 sdk` puts the SDK into `artifacts/`. The harness gives the C# compiler every reference with its full path on the command line. In this worktree the SDK's folder has 105 characters, so the references alone need 34,941 characters, and Windows allows 32,767: `The filename or extension is too long`, in every test that compiles for .NET. The first run here failed for this reason only and is not counted. The tests then ran with the copy of the same SDK in `~/.local/share/safesharp` (25,789 characters). Not corrected; a response file (`csc @file`) in `ManagedOracle.Compile` would do it.
- **The benchmark program downloads `Microsoft.AspNetCore.App.Runtime`,** for Windows and Linux, although only its Native AOT side needs a package at all: the .NET SDK adds the runtime packs of every framework to the restore of `tools/native-aot`. Found with a restore against an empty source, which downloads nothing. The environment variable `DisableTransitiveFrameworkReferenceDownloads=true` leaves ASP.NET Core and Windows Desktop out; 9 packages remain. Not changed in the project.

## Benchmarks
Measured on f1c2059, after the tests and with the owner's go-ahead. Tables, versions and how to read them: [docs/benchmarks.md](../benchmarks.md), "Results on Windows, 2026-12-24".

- **The computer was not quiet.** The owner was asked twice to quit WSL with Docker, `rae_control`, ChatGPT, Chrome and Discord, and then decided: "Measure with them open". Other programs used 32.5 % of all processor time during the main run and 34.6 % during the API run. ADR-0035 asks that nothing else runs, so its gate for WP-18, "raw numbers from a quiet computer", is not met for Windows. The older results of 2026-12-16 stay in the document for that reason.
- Commands, one after the other: `dotnet run --project tests/SafeSharp.Benchmarks -c Release --no-build -- artifacts/benchmarks.md` (58 minutes) and the same with `api artifacts/benchmarks-api.md` (34 minutes). Both ended with 0, so every output and every answer agreed.
- **The Rust programs for files and threads could not run on any system.** They called their function `run`, but the harness calls `program`. On Windows they also ended their output with `\n`, where .NET writes `\r\n`. Corrected in f1c2059. Until then the main benchmark stopped with an error before its last two parts, so there are no results on Linux for them.
- `POST /format` is the slowest of all seven servers here too: 1,261 requests per second, against 3,255 to 7,835. Not investigated.
- Downloaded: the 9 packages of Native AOT 11.0.1, with the variable above. tokio, axum, hyper and `Microsoft.AspNetCore.App.Runtime` were not downloaded; the ASP.NET Core side of the API uses the framework of the SDK.

## Not done
- A measurement on the quiet computer.
- The API with 16, 64 and 1,024 connections, and the long run for memory (`api-long`); neither was asked for.
- Paths on real network shares, mapped drives and removable media.
