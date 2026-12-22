# SafeSharp status

Last updated: 2026-12-22.

- Milestone: M0 to M6 complete. The programs in `examples/m5` and `examples/m6` show what the language can do: an expression calculator, a word counter with a generic hash table, a particle simulation, a balanced search tree, and a simulation that moves nodes between lists.
- M6 was committed and merged into `main` on 2026-12-18, at the owner's request.
- Next: the basic .NET library (M7 in docs/04). Work on M7 and M8 is on the branches `m7`, `m7s3` and `m8`, which are pushed and not merged into `main`. Step 9 of ADR-0015 waits for the owner's decisions on its two branches (see "Decisions waiting for the owner"). After them: merge what the owner accepts, with the updates that the review's record lists under "For the owner's merge" and `main` lacks, and run the full suite on Windows and on Linux on the result; no commit contains both branches yet. Then close step 9.
- Linux x64 (ADR-0015): steps 2 and 3 are implemented and were merged into `main` on 2026-12-21, at the owner's request. On Linux they were tested on a Claude Code cloud VM. On Windows, another Claude session ran the full suite three times at the owner's request. The first run had one intermittent failure of `NestingTests`. The cause was a flaw in the test, which also fails on `main`. The test was corrected with this work. The other two runs had the predicted counts, the last one on the corrected test. See "Results". Steps 4, 7 and 8 followed the same day; see the next bullet.
- Linux x64, steps 4, 7 and 8 (2026-12-21): done in parallel on three branches and merged into `main` together the same day, at the owner's request. Step 4 brings the runtime on glibc and the line end as a MIR statement, step 7 the identity check of the output path and the Linux versions of the review tests, and step 8 tests that expect only exit statuses that Linux can report. Linux x64 now builds the same programs as Windows. Each step passed the full suite on Windows before the merge, and the merge passed it again: 575 unit tests, and 1,215 passed and 62 Linux-only skipped of 1,277 integration tests. On Linux the merge ran in the local image, which has no rustc; every failure there belongs to step 5 or 6, or needs rustc. See "Results". Steps 5 and 6 were merged after them, on 2026-12-22, and two sessions worked on step 9; see the next bullets.
- Linux x64, step 5 (2026-12-21): done on the branch `claude/beautiful-clarke-cxjkqk` after step 4, and merged into `main` on 2026-12-22, at the owner's request. Linux programs run on a thread with a stack of 64 MiB and a guard of 64 KiB, so deep recursion no longer depends on `ulimit -s`; a thread that cannot start ends the program with `safesharp: cannot start the main thread` and 134. A program that allocates keeps one heap, a correction from the independent review; a program now needs about 70 MiB of address space. On the cloud VM all 578 unit tests passed on the branch, and 1,010 of 1,251 integration tests passed, 234 failed and 7 were skipped; every failure belonged to step 6 or 8. Windows modules are unchanged. The owner's Windows session ran the full suite on 1310161 and reported the predicted counts, with no failures.
- Errors of reading and writing (2026-12-21): the owner decided that they become failures with a message and status 134, as .NET ends with 134 on them, except a closed pipe ([ADR-0019](decisions/ADR-0019-errors-of-reading-and-writing.md)). The part for Linux was implemented on the same branch, after step 5: `safesharp: cannot write the output` and `safesharp: cannot read the input`. The part for Windows was measured on Windows and implemented on 2026-12-22 as the owner chose: as .NET does there, a program without a usable standard output drops its output, and one without a standard input reads the end of it. The owner's Windows session reported that the suite passed on 5b92f13 (2026-12-22). Both parts were merged into `main` with step 5 on 2026-12-22, at the owner's request.
- Linux x64, step 6 (2026-12-21): done on the branch `claude/intelligent-planck-yk4hma`, from `main` at 0de5afe, and merged into `main` on 2026-12-22, at the owner's request. The checked heap of the tests runs on Linux, on `mmap`; the Windows heap is unchanged. On a cloud VM all 560 unit tests passed on the branch, and 788 of 1,272 integration tests passed, 477 failed and 7 were skipped; every failure belonged to step 4, 5 or 8. The owner's Windows session ran the full suite on 6816633 and reported the predicted counts, with no failures.
- Linux x64, step 9 (2026-12-22): two cloud sessions worked on it at the owner's request, each on its own branch, both on GitHub. On `claude/adr15-step9-random-tests`, one ran the random tests at scale on Linux: 44,000 programs about ownership, each also checked by rustc, 10,000 random programs and 4,000,000 random control flow graphs. It found no SafeSharp bug; the four failures were bugs in the test code, each fixed there with a test (record: `docs/reviews/adr-0015-step9-random-tests.md` on that branch). Its `src` is unchanged. Besides tests, it adds the fixture `m6/hold_while_reference_moves_on`, a few sentences of ADR-0014 on holds and rebound references, and a correction of docs/02-architecture.md, which in `main` says that a `Hold` keeps its object until the statement has used it: in the declaration of a reference, it keeps it as long as that reference. The branch was pushed with the owner's approval after its record was written; the record's question about pushing now says so, but its statements that its commits and f2a544b are local are out of date. On `claude/adoring-einstein-kr2mko`, the other made an independent review of the Linux target; it fixed two defects there (see "Known limits") and closed gaps in the tests (record: `docs/reviews/adr-0015-step9-review.md` on that branch; summary under "Independent review"). At the owner's answer to its first question, it then made every native program of the tests on Linux run through the launcher of `LinuxRuntimeTests`, so that a test tells the runtime's exit with 134 from SIGABRT. Neither branch is merged into `main`; merging each is the owner's decision. The code of the merge of steps 5 and 6, run as trial merges, passed the full suite on Windows and on Linux, with only the tests of the other system skipped; see "Results".
- Blockers: none.

## Decisions waiting for the owner
- Whether to keep or remove seven packages of the .NET SDK in the NuGet cache of this user, version 10.0.12, among them the Native AOT compiler. They were downloaded by accident on 2026-12-17, when a test program was started with `dotnet run file.cs`. Nothing uses them.
- Whether to allow the Native AOT compiler package of .NET for the comparison that docs/04 plans.
- Linux x64 as a second native target, so that the suite can also run on Linux: [ADR-0015](decisions/ADR-0015-linux-x64-target.md) was accepted on 2026-12-18, together with the merge of M6, the downloads on the VM and a local Linux (`tools/linux`). Steps 2, 3, 4, 7 and 8 are in `main` since 2026-12-21, and steps 5 and 6 since 2026-12-22. Still open: whether to merge the GitHub Actions workflow. The owner approved building it on 2026-12-21; it is on the branch `claude/ci-github-actions-52ae3b`, with ADR-0022, and not merged.
- Step 9 of ADR-0015: whether to merge each of its two branches, which are on GitHub: `claude/adr15-step9-random-tests` at 952633e, with the random tests at scale, and `claude/adoring-einstein-kr2mko` at 1996098, with the independent review; 1996098 adds to b02d2c8 only the Windows run of b02d2c8 in its record. Each holds its record in `docs/reviews`.
- The questions of these records are about `main` as well, whether or not a branch is merged:
  - `docs/reviews/adr-0015-step9-random-tests.md` asks whether ADR-0009 should list moves among what makes a method change its object, as ADR-0014 and the code do, and whether a move already rejected with SS210 should still make the method count as changing its object. It also asks whether the Windows runtime should treat a short write as an error, as 946f17e made it (ADR-0019, "Deviation from .NET"); ADR-0019 now lists this under "Open questions". It notes that `NullableOwnerGenerator` keeps the moves of values that it does not write, which can mark a reference as moved in about one seed in 30,000; this caused no failure.
  - `docs/reviews/adr-0015-step9-review.md` asks seven questions under "Open: questions for the owner". The owner answered the first on 2026-12-22: "run every native program of the tests through the launcher". This is done on the branch: on Linux every native program of the tests runs through the launcher, with `--report` wherever a status above 128 is expected. Six are open: a `mallopt` that returns 0, the `keypad_xmit` bytes that .NET writes on a terminal (ADR-0011), `-o` on a link to a regular file, `-Wl,--fatal-warnings` for the link, a SIGSEGV handler in the checked heap, and `tar --no-same-owner` in `tools/cloud/setup.sh`. ADR-0015 lists them under "Open questions".

The owner delegated all decisions about the language on 2026-12-16. ADR-0001 to ADR-0003 and ADR-0005 to ADR-0014 were accepted under that authority and can be changed at any time. These are the ones that shape the language most:
- `in` protects everything behind a reference, not only the variable as in C# (ADR-0009).
- A possible `null` needs a proof or a `!`, where C# only warns. An object that leaves a field must be replaced before anything can see the gap (ADR-0014).
- Strings are only literals, and only ASCII can be read or written (ADR-0011).
- Type parameters need the constraint `unmanaged` (ADR-0013).

## Environment
Windows 11 Pro x64, 32 logical processors, 31 GB RAM. .NET SDK 10.0.401. rustc 1.92.0, used only as a judge in tests. Visual Studio 2026 with MSVC 14.51. LLVM 19.1.0 `opt` and `llc` come from a .NET SDK workload pack; there is no other LLVM or Clang installation. No global software was installed. Exact versions and hashes: `toolchain-lock.json`.

Local Linux (ADR-0015): the Docker image `safesharp-linux-dev`, built from `tools/linux/Dockerfile` on 2026-12-18. Ubuntu 24.04.5, .NET SDK 10.0.401, gcc 13.3.0, GNU ld 2.42, glibc 2.39; the base image is pinned by digest. In it, the Linux build of the same LLVM pack ran and linked a hand-written `Return42` as a PIE that exits with 42 at O0 and O3. On 2026-12-21 the full suite of the merge of steps 4, 7 and 8 ran in this image, in Docker with `--cpus=16`; see "Results". The image has no rustc, so every test that needs rustc fails there. In its containers on this machine, `core_pattern` is a pipe to `/wsl-capture-crash`, a setting of the WSL kernel that Docker uses, not of the image, and `ulimit -c 0` does not stop that pipe: programs that end with SIGSEGV leave dumps on Windows, in `%LOCALAPPDATA%\Temp\wsl-crashes` (see "Known limits").

Cloud: `tools/cloud/setup.sh` prepares a Claude Code cloud VM (Ubuntu 24.04). It installs the .NET SDK 10.0.401, checked against its SHA-512, and rustc 1.92.0 through rustup. It runs as the setup script of a cloud environment, or from the SessionStart hook in `.claude/settings.json`, which does nothing outside the cloud. The environment must allow `builds.dotnet.microsoft.com`, which is not on the default allowlist. Tested on 2026-12-19 in the image `mcr.microsoft.com/dotnet/sdk:10.0.401-noble-amd64` with its own SDK hidden: the script installed the SDK, and the 547 unit tests passed on Linux. On 2026-12-21 it ran on a real cloud VM, as root, after `builds.dotnet.microsoft.com` was added to the environment's allowed hosts: it installed the SDK into `/opt/dotnet-10.0.401` and checked its SHA-512. rustc 1.92.0 was already the default there, so the rustup step did not run. Not tested: the rustup step and runs without root.

Cloud VM of 2026-12-21: Ubuntu 24.04.5 LTS, kernel 6.18.44-fc-v3140, x86_64, 4 vCPU, 15 GiB RAM, no swap. `ulimit -s` 8192, `ulimit -c` 0, `core_pattern` `core`, `vm.max_map_count` 65530. gcc 13.3.0-6ubuntu2~24.04.1 (`x86_64-linux-gnu`), GNU ld 2.42, glibc 2.39-0ubuntu8.12, rustc 1.92.0, git 2.43.0, clang 18.1.3 (not used). Details: ADR-0015, "Implementation of steps 2 and 3".

Repository: public at https://github.com/abrahamFerga/safesharp since 2026-12-18, under the MIT license (`LICENSE`). Besides `main`, branches of work in progress are pushed. The merge of steps 4, 7 and 8 was pushed to `main` on GitHub on 2026-12-21, at the owner's request. When this was written, the merges of steps 5 and 6 (fb975e5 and 12e7cdc) were not pushed: `main` on GitHub was still at 30f9b74, and pushing them waits for the owner. Steps 2 to 5 of ADR-0015 were done on `claude/beautiful-clarke-cxjkqk`, step 6 on `claude/intelligent-planck-yk4hma` and step 7 on `claude/adoring-einstein-kr2mko`. Step 8 was done on the local branch `claude/adr15-step8-exit-status-4ab337`, which is not pushed.

## Completed
- M1: official C# compilation, allowlists, typed MIR with verifier, LLVM IR, native executables at O0 and O3, commands `check`, `emit-mir`, `emit-llvm` and `build`.
- M2: sealed classes with `int` and `bool` fields, moves, move checking on the control flow graph, insertion of every free, ownership rules in the MIR verifier.
- M3: `ref`, `ref readonly` and `in` references to `int` and `bool` variables and fields, loans that last until the end of a block or call, loan rules in the MIR verifier.
- M4: `int[]` with one owner, zero initialization, `Length`, checked indexing, references to elements, a defined end for programs that fail, and preliminary [benchmarks](benchmarks.md).
- M5: all numeric types, operators, conversions and loops, `switch`, structs, enums, members of classes and structs, generics, strings, console input and output, recursion, owners inside of owners, replacing and borrowing owners, references through references, and separate loans for different fields.
- M6: owners that can be `null`, proofs that there is an object before each use, moves out of fields and references, references that move on along lists and trees, and freeing structures of any size without recursion.
- ADR-0001 to ADR-0015, and ADR-0019. ADR-0004 (self-hosting direction), ADR-0015 (Linux x64) and ADR-0019 (errors of reading and writing) were accepted by the owner. Nothing of ADR-0004 is implemented yet.
- ADR-0015, steps 2 and 3 (2026-12-21, merged into `main` the same day): `NativeTarget` and the target as a parameter of the emitter, inline stack probes in every function of a Linux module, the bootstrap of LLVM for Linux (`tools/linux/bootstrap.sh`), discovery and linking with gcc on Linux, host names in the tests, an ELF reader, and the Linux checks of `GateTests`. Until step 4, the runtime failed closed on Linux.
- ADR-0015, step 4 (2026-12-21, merged into `main` the same day): `WriteLine` lowers to the MIR statement `write_line_end`, which the backend writes as `\r\n` on Windows and `\n` on Linux; the runtime on glibc (`write`, `read`, `poll`, `signal`, `__errno_location`, `calloc`, `free`, `_exit`), which repeats partial writes, waits on a full non-blocking output and ignores SIGPIPE; the host's line end in the tests of text, fixtures and failing programs; and `LinuxRuntimeTests` and `FixtureRuleTests`. Details and every difference from .NET: ADR-0015, "Implementation of step 4".
- ADR-0015, step 5 (2026-12-21, merged into `main` on 2026-12-22, at the owner's request): on Linux, `main` ignores SIGPIPE and runs the program on a thread with a stack of 64 MiB and a guard of 64 KiB (`pthread_attr_setstacksize`, `pthread_attr_setguardsize`, `pthread_create`, `pthread_join`), and returns its status; every failure of these calls ends with a message and 134. A program that allocates first calls `mallopt(M_ARENA_MAX, 1)`, so that the thread keeps the heap of the first thread. `HostTarget.StackExhaustion` (139 on Linux) in `StackTests`, and new `LinuxRuntimeTests` for the stack and the thread. Windows modules are unchanged. Details: ADR-0015, "Implementation of step 5".
- ADR-0015, step 6 (2026-12-21, merged into `main` on 2026-12-22, at the owner's request): the checked heap of the tests on `mmap` for Linux (`CheckedHeap`), `HostTarget.InvalidAccess` (139 on Linux) in `CheckedHeapTests`, and the new `CheckedHeapLinuxTests`. The Windows heap is unchanged. Details: ADR-0015, "Implementation of step 6".
- ADR-0015, step 7 (2026-12-21, merged into `main` the same day): on Linux, `emit-mir`, `emit-llvm` and `build` refuse an output path whose existing file is the source, through `FileIdentity`, a P/Invoke of glibc's `stat` and `fstat` that is bound to the glibc the process has loaded; the Linux versions of the review regression tests; `HostTarget.Shell` and `FileIdentityTests`. Details: ADR-0015, "Implementation of step 7".
- ADR-0015, step 8 (2026-12-21, merged into `main` the same day): tests no longer expect exit statuses that Linux cannot report or would confuse with a signal. Five fixtures, the O3 review test, the random programs and `NestingTests` write their results; `negative_exit_code` is Windows-only through a `"platforms"` marker that the fixture loader honors; `ExitStatusTests` guards the rule.
- ADR-0019 on Linux (2026-12-21, on the branch `claude/beautiful-clarke-cxjkqk`, after step 5, and merged into `main` with it on 2026-12-22): an error of writing other than `EPIPE`, a `write` of 0 bytes and a failed `poll` end the program with `cannot write the output` and 134; an error of reading other than `EINTR` ends it with `cannot read the input` and 134; an error while writing a failure message is ignored. Tests compare .NET and the native program at O0 and O3 in 7 cases on the real system, and run 16 scenarios on a fake system. Reviewed by a separate agent; its findings are corrected.
- ADR-0019 on Windows (2026-12-22, on the same branch, at the owner's choice of 2026-12-22, and merged into `main` with step 5 the same day): before the first write, `GetStdHandle` and a `WriteFile` of zero bytes decide whether the output is written or dropped, as .NET does; a missing standard input is the end of it; `_write` and `_read` errors other than a closed pipe end the program with a message and 134, read through `_get_doserrno`. After the independent review, a `_write` of fewer bytes than asked also ends the program, where .NET goes on, because the native program writes other pieces than .NET (946f17e). Unit tests, a fake system on Linux (`WindowsRuntimeOnLinuxTests`) and module checks here; the owner's Windows session reported that the suite, with the 8 `WindowsRuntimeTests`, passed on 5b92f13.

## Results
### The merge of steps 5 and 6 into main (2026-12-22)
The owner asked for both merges on 2026-12-21 at 22:08 -05:00 (2026-12-22, 03:08 UTC): "Merge them". Merge commit fb975e5 (2026-12-22, 07:46 -05:00) merges `claude/beautiful-clarke-cxjkqk` at ebad809, with step 5 and ADR-0019, into `main` at 30f9b74. Merge commit 12e7cdc (08:15 -05:00) then merges `claude/intelligent-planck-yk4hma` at 1fba8c9, with step 6. Their messages list the conflicts and how they were resolved. Three trial merges have the same code: for each, `git rev-parse` gives the same trees of `src`, `tests`, `tools`, `examples` and `SafeSharp.slnx` as for 12e7cdc. These are `src` 51eb689, `tests` cbb2484, `tools` 74103b8, `examples` a1dea66 and `SafeSharp.slnx` 2052bd5; the trials differ from 12e7cdc only in README.md and docs. No branch or tag holds 44552f0, nor 02cfa20, which is cited below.

| Trial | Made from | Where it is | Run on |
| --- | --- | --- | --- |
| 44552f0 | 30f9b74, then step 6 (1fba8c9), then step 5 (5b92f13) | a local commit, not on GitHub | Windows |
| f2a544b | 30f9b74, then step 6 (1fba8c9), then step 5 (5b92f13) | on GitHub, in the history of `claude/adr15-step9-random-tests` | Linux |
| f7e2a23 | 30f9b74, then step 6 (1fba8c9), then step 5 (ebad809) | on GitHub, in the history of `claude/adoring-einstein-kr2mko` | Linux |

5b92f13 and ebad809 differ only in documentation. The commit that adds this record changes, outside the documentation, only comments and one printed message of `tools/cloud/setup.sh`.

Windows: the trial 44552f0, run by the session that made the merges, on the owner's Windows 11 Pro x64 machine, 2026-12-21 from 21:02 to 21:08 -05:00 (2026-12-22, 02:02 to 02:08 UTC). A clean detached checkout, on at most 16 of the 32 logical processors. Command:

~~~powershell
dotnet test SafeSharp.slnx --disable-build-servers --logger trx --results-directory <a folder outside the repository>
~~~

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 582 | 0 | 0 |
| Integration | 1,226 | 0 | 161 |

- The integration suite has 1,387 tests and took 5 min 27 s. Every skipped test has a reason that starts with "Linux only:".
- Test by test, the integration tests are those of the Windows runs of `main`'s code (02cfa20; 30f9b74 differs from it only in documentation, comments and a message of `tools/cloud/setup.sh`), of step 5 (5b92f13) and of step 6 (6816633) taken together, less 5 that step 5's branch removed: no test is missing or extra, and each has the outcome it had in the run it comes from. The 5 are old scenarios of `LinuxRuntimeTests` that ADR-0019 changed to expect a failure. The 582 unit tests are those of the run of 5b92f13, with the same outcomes.
- So the prediction of step 6's Windows run below holds: merged, its 51 tests add 2 passed and 49 skipped.

Linux: the trials f2a544b and f7e2a23 ran with `tools/linux/bootstrap.sh test` on Claude Code cloud VMs (Ubuntu 24.04.5 x64), on 2026-12-22 (UTC). This session did not observe them; the counts come from the records of step 9:
- f2a544b, by the cloud session of step 5: 582 unit tests passed; 1,372 passed, 0 failed and 15 skipped of 1,387 integration tests. Source: `docs/reviews/adr-0015-step9-random-tests.md` at 590361f, the lines "On f2a544b: 582" and "On f2a544b: 1,372, 0 and 15 of 1,387".
- f7e2a23, by the cloud session of the review of step 9: 582 unit tests passed, 0 failed, 0 skipped, in 59 s; 1,372 passed, 0 failed and 15 skipped of 1,387 integration tests, in 11 min 19 s. Source: `docs/reviews/adr-0015-step9-review.md` at e61de84, the row "Before the review" of the table under "Results of the full suite".
- The 15 skipped tests are Windows-only. Before the merge, the Linux runs of step 5's branch had 234 failures, each belonging to step 6 or step 8 (see the Linux records of step 5 and ADR-0019 below); none is left.
- The VMs have rustc, and the trials have step 6. So on f7e2a23, all 182 `RustOracleTests`, the 4 `RandomOwnershipTests` and all 225 `CheckedHeapTests` passed (the review's table per class). In the Linux run of the merge of steps 4, 7 and 8 below, which had neither, 182, 4 and 223 of them failed.

Found during the merges: step 5's test `Programs_that_allocate_need_no_address_space_beyond_their_stack_and_heap` in `LinuxRuntimeTests` expects the exit status 131 (a sum modulo 251), which step 8's rule refuses for fixtures: `ExitStatus.IsPortable` refuses 129 to 192. ADR-0015 records this ("Implementation of step 8", "The guard"); the test is unchanged in `main`. On the review's branch of step 9 it also requires the launcher's report `exited 131` (eb45e5b), so that SIGQUIT (128 + 3) cannot pass it.

Not done:
- The merge commits fb975e5 and 12e7cdc were not run themselves. 12e7cdc has the code of the trials; fb975e5 has step 5 without step 6, and its code was not run.
- No Linux run on this machine: Docker Desktop's Linux engine here answered every request with "500 Internal Server Error".
- None of the step 9 commits of the two branches is in `main`.

### The two branches of step 9 of ADR-0015, on Windows x64 and Linux (2026-12-22)
Windows: run by the session that made the merges of steps 5 and 6, on the same machine and with the same command as the Windows run of the trial 44552f0 above: e61de84 from 07:38 to 07:45 -05:00, 590361f from 07:52 to 08:01 -05:00, and b02d2c8 from 09:13 to 09:20 -05:00. Neither branch is merged; see "Decisions waiting for the owner".

| Commit | Branch | Unit passed / failed / skipped | Integration passed / failed / skipped |
| --- | --- | --- | --- |
| 590361f | `claude/adr15-step9-random-tests` | 586 / 0 / 0 | 1,231 / 0 / 161 |
| e61de84 | `claude/adoring-einstein-kr2mko` | 582 / 0 / 0 | 1,231 / 0 / 203 |
| b02d2c8 | `claude/adoring-einstein-kr2mko` | 582 / 0 / 0 | 1,231 / 0 / 217 |

Compared test by test with the Windows run of 44552f0 above:
- 590361f has 586 unit and 1,392 integration tests. It adds 4 unit tests, all of `RandomMirTests`, and 5 integration tests: 1 of `CheckedHeapTests`, 1 of `DifferentialFixtureTests` and 3 of `RandomOwnershipTests`. All passed. Nothing is removed, and no outcome changed.
- e61de84 has 582 unit and 1,434 integration tests. It adds 47 integration tests: the 5 cases of `TextTests.Long_strings_are_written_whole` passed, and 42 were skipped as "Linux only:", as the review predicted. Nothing is removed, and no outcome changed.
- b02d2c8, the review's branch after the launcher change, compared test by test with the run of e61de84: it adds 14 integration tests, all of `ProgramLauncherTests`, all skipped as "Linux only:", as the review predicted. Nothing is removed, and no outcome changed.
- 952633e, the tip of `claude/adr15-step9-random-tests`, differs from 590361f only in its record, which now holds the Windows run above.
- 1996098, the tip of `claude/adoring-einstein-kr2mko`, differs from b02d2c8 only in its record, which now holds the Windows run of b02d2c8 above.

On Linux, as the records of the branches report:
- a8a8637, whose code is that of 590361f: 586 unit tests passed; 1,377 passed, 0 failed and 15 skipped of 1,392 integration tests.
- 0924f4f, whose code is that of e61de84: 582 unit tests passed; 1,419 passed, 0 failed and 15 skipped of 1,434 integration tests.
- 4948059, whose code is that of b02d2c8: 582 unit tests passed; 1,433 passed, 0 failed and 15 skipped of 1,448 integration tests.

### Linux x64, step 6 of ADR-0015: `CheckedHeap` on `mmap` (2026-12-21)
Written by one session on the branch `claude/admiring-cannon-p08icz`, from `main` at 0de5afe. Its VM had no .NET SDK, so it checked the heap's IR only with the VM's LLVM 18 and never compiled the C#. Another session compiled and tested it on the branch `claude/intelligent-planck-yk4hma`, which starts with those three commits. The design, its deviations from the ADR, the measurements and the review are in ADR-0015, "Implementation of step 6".

The VM: a Claude Code cloud VM like the one in "Environment". Ubuntu 24.04.5, kernel 6.18.44-fc-v3140, .NET SDK 10.0.401 in `/opt/dotnet-10.0.401`, LLVM 19.1.0 from `tools/linux/bootstrap.sh`, gcc 13.3.0-6ubuntu2~24.04.2, GNU ld 2.42, glibc 2.39-0ubuntu8.13. `vm.max_map_count` 65530, `vm.overcommit_memory` 0, `core_pattern` `core`; the bootstrap sets `ulimit -c 0`.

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

The 7 skipped tests are the Windows-only ones of the run of steps 2 and 3 below.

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
- On Windows, only this branch alone ran, see below. Merged with steps 4 and 5, as the trial merge 44552f0, it passed the full suite there later, with 161 Linux-only tests skipped (see "The merge of steps 5 and 6 into main").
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

### Linux x64, ADR-0019 (2026-12-21)
The cloud VM in "Environment", commit 90b1bcb of the branch `claude/beautiful-clarke-cxjkqk`, in a clean checkout, with the same command as for step 4 below; the commit after it changes only documentation. It ran in 7 minutes 30 seconds.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 579 | 0 | 0 |
| Integration | 1,021 | 234 | 7 |

Compared test by test with the run of step 5: the same 234 tests fail, for the reasons given there (steps 6 and 8), and every class but `LinuxRuntimeTests` has the same outcomes. `LinuxRuntimeTests` has 40 tests, all passing: 7 cases of the real system are new (5 against .NET, 2 of the native program only), and the scenarios of the fake system went from 12 to 16, with 5 of the old ones expecting a failure now. The new unit test pins the functions that write and read. An earlier run on f871350, before the review, had 1,018 passed, the same 234 failed and 7 skipped of 1,259; f871350 has the code of faa675e, which follows the record of the Windows run of step 5 on the branch.

Checks outside the suite:
- The Windows module of every source in `tests/fixtures` and `examples`, emitted by the compiler of f871350, is identical byte for byte to that of step 5: 297 modules; the other 356 sources are rejected before emission, as before. The runtime has not changed since; the independent review found the same.
- The final tests, run against the runtime of step 5: the unit test and 14 of the 40 `LinuxRuntimeTests` fail, as they should.
- .NET 10.0.12 throws an `UnauthorizedAccessException` for a standard output or input opened in the wrong direction, and an `IOException` with the message of a sharing violation for an empty non-blocking input; these end with 134. With standard input closed it waits forever (ADR-0019).

### ADR-0019 on Windows, checked on Linux (2026-12-22)
Cloud VM above, in clean checkouts, with the same command as for step 4 below.
- Commit 946f17e, after the review; it ran in 7 minutes 13 seconds. Unit: 582 passed, 0 failed, 0 skipped. Integration: 1,049 passed, 234 failed, 15 skipped of 1,298. Compared test by test with the run on c2e3122, the only changes are the 28 new `WindowsRuntimeOnLinuxTests`, which pass, and the new name of one `WindowsRuntimeTests` case, which is skipped here with a reason; the 234 failures are the same tests as on 90b1bcb.
- Commit c2e3122, before the review; 6 minutes 49 seconds. Unit: 582 passed, 0 failed, 0 skipped. Integration: 1,021 passed, 234 failed, 15 skipped of 1,270. The only changes from 90b1bcb were the 8 new `WindowsRuntimeTests`, skipped here.
- `WindowsRuntimeOnLinuxTests` failed only in the scenario of a short write before the change of 946f17e. Each of 20 mutations of the runtime made 1 to 22 of its 28 tests fail (list in ADR-0019).

Checks outside the suite, all on the cloud VM, on c2e3122 and again on 946f17e:
- The Linux modules of all 297 accepted sources in `examples` and `tests/fixtures` are identical to those of the commit before ADR-0019's part for Windows.
- Of the 297 Windows modules, the 109 of programs that write changed (4 of them also read), only in `write_bytes`, `read_input`, the new functions, their globals and the three declarations; the other 188 are identical. The 356 other sources are rejected, as before.
- All 297 Windows modules pass `opt -passes=verify`, `opt default<O3>` and `llc` at O0 and O3 into COFF objects. Nothing was linked: this needs MSVC's libraries, which are only on Windows.

### Windows x64, ADR-0019 (2026-12-22)
Reported by the owner's Windows session; this session did not observe the run. A clean detached worktree at 5b92f13, Windows 11 Pro 10.0.26300 x64, SDK 10.0.401, 2026-12-22 from 01:50 UTC, 5.9 minutes (unit 55 s, integration 5 min 38 s), with `tests/CpuLimit.cs` holding the tests to 16 of 32 processors. Command:

~~~powershell
dotnet test SafeSharp.slnx --disable-build-servers --logger trx
~~~

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 582 | 0 | 0 |
| Integration | 1,215 | 0 | 83 |

- All 8 `WindowsRuntimeTests` ran and passed: `Standard_handles_are_used_as_on_dotnet` for (output, input) = (Usable, Usable), (Missing, Usable), (Invalid, Usable), (WrongDirection, Usable), (Usable, Missing), (Usable, Invalid) and (Usable, WrongDirection), and `Writing_to_a_closed_pipe_is_ignored_as_on_dotnet`.
- The prediction was 1,214 passed and 84 skipped. It was wrong by one test: `WindowsRuntimeOnLinuxTests.The_fake_replaces_exactly_what_the_module_declares` only emits the Windows module and compares its declarations, needs no Linux, and ran and passed on Windows. The other 27 cases of that class were skipped.
- All 83 skipped tests are "Linux only:" with a reason: 40 in `LinuxRuntimeTests`, 27 in `WindowsRuntimeOnLinuxTests`, 13 in `CliTests` and 3 in `ElfReaderTests`.
- So the native programs, linked with the static C runtime, matched .NET 10 on Windows in every case of `WindowsRuntimeTests`, and every other test that writes passed with the new `write_bytes`. Cases that only the fake system covers stay untested on Windows (ADR-0019, "Known gaps"). The 109 Windows programs that write now also call `GetStdHandle`, `WriteFile` and `_get_doserrno`, so every text, fixture and failure test on Windows exercises the change.

### Linux x64, step 5 of ADR-0015 (2026-12-21)
Cloud VM above, commit f1631d4 of the branch `claude/beautiful-clarke-cxjkqk`, in a clean checkout, with the same command as for step 4 below; the commit after it changes only comments and documentation. It ran in 7 minutes 13 seconds: 1 minute 7 seconds of unit tests and 7 minutes 1 second of integration tests, side by side. The run on 6dd23f2, before the correction from the review, had the same outcome for every test that both have.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 578 | 0 | 0 |
| Integration | 1,010 | 234 | 7 |

Compared test by test with the run of step 4 on 52c393e, exactly 17 outcomes changed, and none for the worse: the 12 new `LinuxRuntimeTests` pass (the stack under a `ulimit -s` of 1 MiB, a program that allocates under an address space of 96 MiB, and a thread that cannot start, each at O0 and O3, and six scenarios with fakes of the pthread functions), and 5 `StackTests` that failed for step 5 pass now: both tests of unlimited recursion at O0 and O3 with 139, and `Very_deep_recursion_works` at O0. Of the unit tests, 3 are new, the five cases of `Linux_programs_that_write_ignore_broken_pipes_before_anything_else` were renamed to `Linux_programs_ignore_broken_pipes_before_anything_else`, now that every Linux program ignores SIGPIPE, and the expectations of five more were changed for the thread (the module of `Return42`, the comparison of both targets, the declarations of Linux modules, and the two tests that allow only glibc); all pass.

| Class | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| CheckedHeapTests | 2 | 223 | 0 |
| CliTests | 35 | 0 | 1 |
| DifferentialFixtureTests | 212 | 5 | 0 |
| ElfReaderTests | 3 | 0 | 0 |
| FailingFixtureTests | 68 | 0 | 0 |
| FixtureRuleTests | 1 | 0 | 0 |
| GateTests | 12 | 0 | 0 |
| LinuxRuntimeTests | 29 | 0 | 0 |
| LlvmToolchainTests | 9 | 0 | 0 |
| NegativeFixtureTests | 356 | 0 | 0 |
| NestingTests | 54 | 0 | 0 |
| ProcessRunnerTests | 1 | 0 | 0 |
| RandomOwnershipTests | 0 | 4 | 0 |
| RandomProgramTests | 1 | 0 | 0 |
| ReviewRegressionTests | 6 | 1 | 6 |
| RustOracleTests | 182 | 0 | 0 |
| SourceTextTests | 8 | 0 | 0 |
| StackTests | 9 | 1 | 0 |
| TextTests | 22 | 0 | 0 |

Why the 234 failures fail, read from the test results:
- 228 fail when gcc links the checked heap of the tests (step 6): 223 of `CheckedHeapTests`, all 4 of `RandomOwnershipTests`, and `StackTests.Frees_every_object_of_deep_structures`. The same tests as after step 4.
- 6 expect a status that does not fit in 8 bits (step 8), the same 6 as after step 4: `array_borrowed_by_functions`, `owner_borrowed_twice_for_reading`, `owner_moved_and_assigned_again`, `negative_exit_code`, `list_reversed` and `Optimization_level_3_runs_the_optimizer`.

The 7 skipped tests are the Windows-only ones of step 4 (step 7).

Checks outside the suite:
- The Windows module of every source in `tests/fixtures` and `examples` was emitted by the compilers of 6dd23f2 and of f1631d4 and compared with those of `main` (0de5afe): all 297 are identical byte for byte, and the other 356 sources are rejected before emission, as before.
- A C program with the same attributes, on glibc 2.39, got a read-write stack mapping of 64 MiB and a separate guard of 64 KiB, and `_exit` on its thread ended the process while `main` waited in `pthread_join` (ADR-0015).
- The imports of all 594 Linux executables of f1631d4 (297 sources at O0 and O3) are within the gate's list: the pthread functions in all of them, `mallopt` in the 398 whose program allocates before optimization. At O3, LLVM now removes the allocations of 17 more programs than with the compiler of step 4, because it inlines them into the program's thread; details in ADR-0015.
- On f1631d4, each of the four mutations that only the Linux integration tests caught in the review fails the unit test of the whole thread function.
- A program that allocates 100,000 objects, compiled by f1631d4, ran at O0 and O3 under an address space of 70 MiB and more, and ended with `cannot start the main thread` at 66 MiB and less and `out of memory` at 68 MiB.

### Windows x64, step 5 of ADR-0015 (2026-12-21)
Reported by the owner's Windows session; this session did not observe the run. A clean detached checkout of 1310161, no `SAFESHARP_*` variables, Debug, Windows 11 Pro x64, SDK 10.0.401, 2026-12-21, 6.9 minutes, with the machine at 17% CPU when it started. Command:

~~~powershell
dotnet test SafeSharp.slnx --logger trx --results-directory <a scratch folder>
~~~

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 578 | 0 | 0 |
| Integration | 1,206 | 0 | 45 |

These are exactly the predicted counts: the reported run of step 4, plus the 12 new `LinuxRuntimeTests`, which are skipped there. Per class, read from the TRX file by that session (passed, failed, skipped):

| Class | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| CheckedHeapTests | 225 | 0 | 0 |
| CliTests | 23 | 0 | 13 |
| DifferentialFixtureTests | 217 | 0 | 0 |
| ElfReaderTests | 0 | 0 | 3 |
| FailingFixtureTests | 68 | 0 | 0 |
| FixtureRuleTests | 1 | 0 | 0 |
| GateTests | 12 | 0 | 0 |
| LinuxRuntimeTests | 0 | 0 | 29 |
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

Every skipped test is Linux-only. The skip reasons of `LinuxRuntimeTests`: 18 "the fake replaces functions of glibc", 3 "Windows has no SIGPIPE", 2 "RLIMIT_AS and the arenas of glibc's malloc", 2 "threads of glibc", 2 "ulimit -s and threads of glibc", 1 "non-blocking descriptors and poll are of Linux" and 1 "the headers are those of glibc". All 10 `StackTests` pass, with `0xC00000FD` for stack exhaustion, as before.

### Steps 4, 7 and 8 of ADR-0015 merged (2026-12-21)
Merge commits 5a90610, which merges step 7 into step 4 (049dce7), and f9ba2af, which merges step 8. Both runs below tested the tree of f9ba2af as commit 02cfa20. Before `main` moved, the message of the merge of step 7 was corrected, which gave both merge commits new hashes; the trees did not change. The commit after the merge changes only documentation, comments and a message of `tools/cloud/setup.sh`. The session that merged ran both suites in the owner's Windows session and read the counts from the TRX files.

Windows: a clean detached checkout, Debug, Windows 11 Pro x64, SDK 10.0.401, no `SAFESHARP_*` variables. The machine's load was 43% at the start, and no other test run was active. 10.1 minutes in all; the two suites ran at the same time. Command:

~~~powershell
dotnet test SafeSharp.slnx --logger trx --results-directory <a folder outside the repository>
~~~

| Suite | Time | Passed | Failed | Skipped |
| --- | --- | --- | --- | --- |
| Unit | 3 min 21 s | 575 | 0 | 0 |
| Integration | 9 min 40 s | 1,215 | 0 | 62 |

These are the counts predicted before the run. The 1,277 integration tests are the 1,221 of steps 2 and 3, plus 18 of step 4 (`FixtureRuleTests` and 17 `LinuxRuntimeTests`), 33 of step 7 and the 5 `ExitStatusTests` of step 8. The 62 skipped tests are the Linux-only ones, each with a reason that starts with "Linux only": 24 in `ReviewRegressionTests`, 17 in `LinuxRuntimeTests`, 13 in `CliTests`, 5 in `FileIdentityTests` and 3 in `ElfReaderTests`.

Linux: the local image `safesharp-linux-dev` (see "Environment"), which has no rustc, in Docker with `--cpus=16`, half of the processors. The container cloned a git bundle of the branch and checked out 02cfa20. Command in the container:

~~~bash
tools/linux/bootstrap.sh test --logger trx --results-directory <a folder outside the repository>
~~~

| Suite | Time | Passed | Failed | Skipped |
| --- | --- | --- | --- | --- |
| Unit | 2 min 10 s | 575 | 0 | 0 |
| Integration | 3 min 16 s | 855 | 415 | 7 |

These are the counts predicted before the run, for each class as well. Only these classes differ from the run of step 4 on the cloud VM below:

| Class | Passed | Failed | Skipped | Step 4, cloud VM |
| --- | --- | --- | --- | --- |
| DifferentialFixtureTests | 216 | 0 | 1 | 212 / 5 / 0 |
| ExitStatusTests (step 8) | 5 | 0 | 0 | |
| FileIdentityTests (step 7) | 5 | 0 | 0 | |
| ReviewRegressionTests | 36 | 0 | 5 | 6 / 1 / 6 |
| RustOracleTests | 0 | 182 | 0 | 182 / 0 / 0 |

Why the 415 failures fail. Each was read from the test results; none is counted as passed:
- 186 need rustc, which the image does not have: the 182 of `RustOracleTests`, and the 4 of `RandomOwnershipTests`, which stop at the Rust oracle ("An error occurred trying to start process 'rustc'") before any program runs. So step 8's changes to `RandomOwnershipTests` had not run on Linux then. They have since, with steps 5 and 6 merged: all 4 passed on Linux in the trial merge f7e2a23 (see "The merge of steps 5 and 6 into main"). The same pieces do pass on Linux elsewhere: running a failing program in the managed host in `FailingFixtureTests`, and comparing a result that is written with `RandomProgramTests` and `NestingTests`. On a host with rustc, `RustOracleTests` would pass, as in the run of step 4, and `RandomOwnershipTests` would fail at the checked heap (step 6); predicted, not run.
- 224 for step 6: the 223 failures of `CheckedHeapTests` and `StackTests.Frees_every_object_of_deep_structures` fail when gcc links the checked heap. Its only undefined symbols are `_write`, `VirtualAlloc`, `VirtualFree`, `_ui64toa`, `ExitProcess` and `SetErrorMode` of Windows.
- 5 of `StackTests` for step 5: `Unlimited_recursion_ends_the_program` and `Unlimited_recursion_with_large_frames_ends_the_program`, at O0 and O3, end with 139 where they expect `0xC00000FD` of Windows; `Very_deep_recursion_works` at O0 ends with 139 where it expects 7.

None of the 6 failures that the run of step 4 gave to step 8 remains. The 7 skipped tests apply to Windows only, each with its reason: `negative_exit_code` in `DifferentialFixtureTests` ("negative_exit_code applies to windows only: …"), `Ignores_linker_options_injected_through_the_environment` in `CliTests`, and in `ReviewRegressionTests` the four cases of `Libraries_in_the_current_directory_are_not_linked` and `Source_cannot_be_overwritten_through_an_equivalent_path`. The run of step 4 also skipped 7, but its seventh was the timeout test, which runs on Linux since step 7.

What step 8 left to check on Linux (ADR-0015, "Implementation of step 8", now "Checked on Linux"):
- `negative_exit_code` is skipped with its reason, and does not run.
- The five changed fixtures pass in `DifferentialFixtureTests`, with `\n` as the line end of the output. Their Rust versions need rustc and did not run.
- `Optimization_level_3_runs_the_optimizer`, `RandomProgramTests`, all 54 `NestingTests` and all 5 `ExitStatusTests` pass.
- Not checked: `RandomOwnershipTests` and the cases of the five fixtures in `CheckedHeapTests`, which need rustc and step 6.

Predicted, not run: on a host with rustc 1.92.0, such as the cloud VM, 575 unit tests pass, and of the 1,277 integration tests 1,037 pass, 233 fail and 7 are skipped. That is 182 more passes in `RustOracleTests`; 228 of the failures belong to step 6 (223 in `CheckedHeapTests`, 4 in `RandomOwnershipTests` and 1 in `StackTests`) and 5 to step 5.

The 5 programs of `StackTests` that ended with SIGSEGV left 5 dumps of 8.2 to 12.3 MiB, 47 MiB in all, in `%LOCALAPPDATA%\Temp\wsl-crashes` on Windows, although the bootstrap sets `ulimit -c 0`. They were removed.

### Linux x64, step 4 of ADR-0015 (2026-12-21)
Cloud VM above, commit 52c393e of the branch `claude/beautiful-clarke-cxjkqk`, in a clean checkout; the commit after it changes only documentation and the message of `tools/cloud/setup.sh`. Command, after `tools/cloud/setup.sh` and with the SDK on `PATH`:

~~~bash
tools/linux/bootstrap.sh test --logger trx --results-directory <a folder outside the repository>
~~~

It ran `dotnet test SafeSharp.slnx`, Debug configuration, in 7 minutes 40 seconds: 46 seconds of unit tests, 6 minutes 39 seconds of integration tests. The run before the independent review, on 7d36b34, had the same result for each of the 1,239 integration tests and the 575 unit tests.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 575 | 0 | 0 |
| Integration | 993 | 239 | 7 |

Integration tests by class, and the change since steps 2 and 3:

| Class | Passed | Failed | Skipped | Passed before |
| --- | --- | --- | --- | --- |
| CheckedHeapTests | 2 | 223 | 0 | 0 |
| CliTests | 35 | 0 | 1 | 35 |
| DifferentialFixtureTests | 212 | 5 | 0 | 61 |
| ElfReaderTests | 3 | 0 | 0 | 3 |
| FailingFixtureTests | 68 | 0 | 0 | 0 |
| FixtureRuleTests (new) | 1 | 0 | 0 | |
| GateTests | 12 | 0 | 0 | 4 |
| LinuxRuntimeTests (new) | 17 | 0 | 0 | |
| LlvmToolchainTests | 9 | 0 | 0 | 9 |
| NegativeFixtureTests | 356 | 0 | 0 | 356 |
| NestingTests | 54 | 0 | 0 | 27 |
| ProcessRunnerTests | 1 | 0 | 0 | 1 |
| RandomOwnershipTests | 0 | 4 | 0 | 0 |
| RandomProgramTests | 1 | 0 | 0 | 0 |
| ReviewRegressionTests | 6 | 1 | 6 | 6 |
| RustOracleTests | 182 | 0 | 0 | 182 |
| SourceTextTests | 8 | 0 | 0 | 8 |
| StackTests | 4 | 6 | 0 | 0 |
| TextTests | 22 | 0 | 0 | 0 |

301 more tests pass than after steps 2 and 3: 18 new tests and 283 that failed before. No test that passed before fails now. The estimate before this step was about 280: 155 differential fixtures, 68 failing fixtures, 27 of `NestingTests`, 22 of `TextTests` and 8 gates. The differences:
- 151 differential fixtures pass, not 155. Four more fail on their exit status: three are in ADR-0015's table of large statuses, and `list_reversed` (321) is not.
- Not in the estimate: 4 of `StackTests`, 2 of `CheckedHeapTests` and `RandomProgramTests` now pass.

Why the 239 failures fail. Each was read from the test results; none is counted as passed:
- 223 of `CheckedHeapTests` and all 4 of `RandomOwnershipTests` (step 6). All 227 fail when gcc links the checked heap, which still calls `VirtualAlloc`, `VirtualFree`, `SetErrorMode`, `ExitProcess`, `_ui64toa` and `_write` of Windows. For `The_checked_heap_refuses_programs_with_too_many_objects`, that is an exception of the toolchain instead of the failure that it expects. The two that pass, `Running_out_of_memory_ends_the_program` at O0 and O3, do not link the checked heap.
- 6 of `StackTests`. Step 5: `Unlimited_recursion_ends_the_program` and `Unlimited_recursion_with_large_frames_ends_the_program`, at O0 and O3, end with 139 (SIGSEGV), where the tests still expect `0xC00000FD` of Windows; `Very_deep_recursion_works` at O0 ends with 139, because the main thread has 8 MiB of stack, not the 64 MiB of step 5; it passes at O3. Step 6: `Frees_every_object_of_deep_structures` fails when gcc links the checked heap.
- 6 expect an exit status that does not fit in 8 bits (step 8). .NET and the native program agree in each case; only the expected value is wrong on Linux. `array_borrowed_by_functions` expects 256 and gets 0, `owner_borrowed_twice_for_reading` 357 and 101, `owner_moved_and_assigned_again` 1235 and 211, `negative_exit_code` -1 and 255, `list_reversed` 321 and 65, and `Optimization_level_3_runs_the_optimizer` -1000 and 24.

The 7 skipped tests apply to Windows only, as after steps 2 and 3: `Ignores_linker_options_injected_through_the_environment`, the four cases of `Libraries_in_the_current_directory_are_not_linked`, `Source_cannot_be_overwritten_through_an_equivalent_path` and `Processes_that_leave_their_output_open_are_bounded_by_the_timeout`. Step 7 added Linux versions of `Libraries_in_the_current_directory_are_not_linked` and `Source_cannot_be_overwritten_through_an_equivalent_path`, and made the timeout test run on Linux as well. `Ignores_linker_options_injected_through_the_environment` has had a Linux counterpart in `CliTests` since steps 2 and 3.

Checks outside the suite:
- The Windows module of every source in `tests/fixtures` and `examples` was emitted by the compiler of `main` (0de5afe) and by the compiler of 52c393e: all 297 are identical byte for byte; the other 356 sources are rejected before emission, as before. The MIR text of `emit-mir` changes on both hosts by design: `write_line_end` instead of `write const "\r\n"`.
- All 297 sources emit for Linux now, where only 66 did before, and every Linux module passes `opt -passes=verify`. The six programs of `examples/m5` and `examples/m6` ran natively at O0 and O3 with the recorded output and status.
- The imports of all 594 Linux executables (297 sources at O0 and O3) are within the gate's list; none imports `memset`, `memcpy` or `memmove`. Details in ADR-0015.
- Five deliberate mutations of the runtime and three of the fixtures were each caught by the tests (ADR-0015).

### Windows x64, step 4 of ADR-0015 (2026-12-21)
Run by the session that later merged steps 4, 7 and 8, in the owner's Windows session, which read the counts from the TRX files: commit 049dce7, a clean detached checkout, Debug, Windows 11 Pro x64, SDK 10.0.401, no `SAFESHARP_*` variables, 8.1 minutes. The machine's load was 58% at the start; another session's test run had just ended. Command:

~~~powershell
dotnet test SafeSharp.slnx --logger trx --results-directory <a folder outside the repository>
~~~

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 575 | 0 | 0 |
| Integration | 1,206 | 0 | 33 |

These are the counts predicted before the run: the 1,205 passed and 16 skipped of the run on 8359e0c, plus `FixtureRuleTests`, which runs on Windows, and the 17 `LinuxRuntimeTests`, which are skipped there with a reason. The 33 skipped tests are the Linux-only ones: 17 in `LinuxRuntimeTests`, 13 in `CliTests` and 3 in `ElfReaderTests`.

### Linux x64, step 7 of ADR-0015 (2026-12-21)
Linux versions of the review regression tests, and the identity check of the output path. Details: ADR-0015, "Implementation of step 7". Branch `claude/adoring-einstein-kr2mko`, on top of `main` (0de5afe); the other steps ran in other sessions and were not in it.

What changed:
- On Linux, `emit-mir`, `emit-llvm` and `build` refuse an output path whose existing file is the source: `stat` of the path, which follows symbolic links, against `fstat` of the open source and `stat` of the source's path, before the output is produced and again just before the rename. SS300, exit status 3. Before, `-o link/p.cs` through a symbolic link to the source's folder exited with 0 and replaced the source. A symbolic link to the source and a hard link are refused too. Every error other than a missing file fails closed, and so does every host other than Windows and Linux x64.
- `FileIdentity`, a P/Invoke of glibc's `stat` and `fstat`, is new trusted code in the compiler. The layout of `struct stat` was checked against the headers of glibc 2.39 and with gcc; a test repeats that on every Linux run. A resolver binds it to the glibc that the process has loaded: otherwise .NET loaded a `libc.so.6` planted next to the compiler.
- Tests: 33 new test cases and three changed tests; see the table in ADR-0015. Nothing of step 7 needs a runtime function, so no test waits for step 4.
- Older glibc (before 2.33: Ubuntu 20.04, Debian 11, RHEL 8) has no exported `stat`; every output command fails closed there with SS300.

Command on the cloud VM (the same kind as below), commit af3b470, after `tools/cloud/setup.sh` and with the variables that the bootstrap prints:

~~~bash
tools/linux/bootstrap.sh test --logger "trx;LogFilePrefix=full" --results-directory <a folder outside the repository>
~~~

It ran `dotnet test SafeSharp.slnx`, Debug: 56 seconds of unit tests, 7 minutes 23 seconds of integration tests.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 560 | 0 | 0 |
| Integration | 726 | 522 | 6 |

This was the prediction before the run. The run before the independent review, on 880cb64, had 560 unit tests passing and 721 passed, 522 failed and 6 skipped of 1,249 integration tests, also as predicted; the review added 5 test cases. Per class, only two rows differ from the run of steps 2 and 3 below:

| Class | Passed | Failed | Skipped | Before |
| --- | --- | --- | --- | --- |
| FileIdentityTests (new) | 5 | 0 | 0 | |
| ReviewRegressionTests | 35 | 1 | 5 | 6 / 1 / 6 |

Every other class has the counts of the table below. The 522 failures have the same causes as there, and were read again from the test results: 473 need a runtime function, which is SS300 until step 4 (the 8 failing gates stop at `emit-llvm`; by hand, `allocate` for `m2/Box`, `allocate_array` for the 2 programs of `m4` and `free` for the 3 of `m5` and the 2 of `m6`); 45 programs on the checked heap cannot be linked, because it calls functions of Windows (step 6); 2 of `StackTests` end with SIGSEGV, 139, where the test expects the status of Windows (step 5); 2 expect a status that does not fit in 8 bits (step 8), among them `Optimization_level_3_runs_the_optimizer`, the one failure of `ReviewRegressionTests`.

The 6 skipped tests apply to Windows only: `Ignores_linker_options_injected_through_the_environment` in `CliTests`, and in `ReviewRegressionTests` the four cases of `Libraries_in_the_current_directory_are_not_linked` and `Source_cannot_be_overwritten_through_an_equivalent_path`. The timeout test is no longer skipped on Linux; it runs `/bin/sh -c "sleep 90 &"`.

Deliberate mutations, each alone, on the final code: removing the identity check, comparing only the paths, using `lstat` instead of `stat`, removing the first or the second check, treating every error as a missing file (in `FileIdentity` or in the command line), no comparison with the source's path, `stat` of the source's path instead of `fstat`, reading `st_ino` at the wrong offset, removing the resolver, keeping the tools' work directory, and passing the environment to the tools were all caught. Two survived, as expected: comparing only the inode (a test would need two file systems with equal inode numbers), and running the tools in the caller's directory (gcc never searches it by itself). Details and reasons: ADR-0015.

Windows: reported by another Claude session that ran the suite in the owner's Windows session; this session did not observe the run. Commit accbe51, a clean detached checkout, Debug, Windows 11 Pro x64, SDK 10.0.401, no `SAFESHARP_*` variables, 2026-12-21, 8.2 minutes. Command:

~~~bash
dotnet test SafeSharp.slnx --logger trx --results-directory <a scratch folder>
~~~

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 560 | 0 | 0 |
| Integration | 1,209 | 0 | 45 |

That session read the counts from the two TRX files. They are the counts predicted before the run: 1,254 integration tests, against 1,221 before step 7, of which 1,205 passed and 16 were skipped. What changes on Windows:
- `CliApplication.Publish` takes the open source as a parameter, and `RefuseSource` returns at once on Windows. The source is opened as before.
- `A_failure_after_partial_output_publishes_nothing` opens a source next to the output and expects two files.
- `Processes_that_leave_their_output_open_are_bounded_by_the_timeout` and `ProcessRunnerTests` get their shell from `HostTarget.Shell`, the same `cmd /d /c` commands as before.
- New on both hosts: the 4 cases of `Source_spellings_with_dots_are_refused_by_the_command_line`.
- New and skipped on Windows, with the reason "Linux only": 24 cases in `ReviewRegressionTests` and 5 in `FileIdentityTests`. The skip reasons of `Libraries_in_the_current_directory_are_not_linked` and `Source_cannot_be_overwritten_through_an_equivalent_path` name the Linux tests.

Not verified: a change of the output path between the second check and the rename; see ADR-0015.

`./p.cs` and `d/../p.cs` exit with 2, not 3 as ADR-0015 planned, because the command line refuses them before the identity check. The owner kept exit 2 on 2026-12-21; see ADR-0015, "Implementation of step 7", "Deviations from the decision above".

### Windows x64, step 8 of ADR-0015 (2026-12-21)
Branch `claude/adr15-step8-exit-status-4ab337`, on `main` at 0de5afe. Tests that expected an exit status that Linux cannot report (outside 0 to 255), or would confuse with a signal (129 to 192), now write the value and return a small status; `negative_exit_code` is Windows-only; random programs write their result; a guard checks the rule. What changed and why: ADR-0015, "Implementation of step 8". Linux had not run it before the merge with step 4; its first Linux run is the run of the merge, above.

Command, on commit 69aa70b, the last commit that changes code, with only documentation uncommitted. Debug, Windows 11 Pro x64, SDK 10.0.401, no `SAFESHARP_*` variables. The machine's load was 32% at the start, and no other test run was active:

~~~powershell
dotnet test SafeSharp.slnx --logger trx --results-directory <a folder outside the repository>
~~~

| Suite | Time | Passed | Failed | Skipped |
| --- | --- | --- | --- | --- |
| Unit | 2 min 9 s | 560 | 0 | 0 |
| Integration | 6 min 38 s | 1,210 | 0 | 16 |

6 minutes 47 seconds in all. The prediction was 560 unit tests, and 1,210 passed and 16 skipped of 1,226 integration tests:
- 1,226 is the 1,221 of steps 2 and 3 plus the 5 new tests of `ExitStatusTests`, which all passed.
- The 16 skipped tests are the Linux-only ones, as before: 13 in `CliTests` and 3 in `ElfReaderTests`.
- `negative_exit_code` ran and passed: it is Windows-only, so Windows runs it. On Linux it will be skipped.
- No other test was added or removed. Changed tests keep their names, except the guard's own tests, which are new.
- No unit test changed; none of them starts a process or compares an exit status.

Runs of single classes before that, on the commits where they changed:
- Fixture classes, checked heap, Rust oracle and review regressions together, on 6b829da: 1,066 passed. `owner_types_of_different_sizes` and `ExitStatusTests`, on 45eb745: 7 passed.
- `RandomProgramTests` and `RandomOwnershipTests`, on 69aa70b: 5 passed. `NestingTests`, on 6b829da: 54 passed, twice.

Not checked on the branch: Linux. Every changed test that writes its result needed `WriteLine`, which only step 4 brings to Linux. See the run of the merge, above.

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

The 7 skipped tests apply to Windows only, each with its reason: `Ignores_linker_options_injected_through_the_environment` (variables of `link.exe`; Linux has its own test), the four cases of `Libraries_in_the_current_directory_are_not_linked`, `Source_cannot_be_overwritten_through_an_equivalent_path` and `Processes_that_leave_their_output_open_are_bounded_by_the_timeout`. Step 7 added Linux versions of `Libraries_in_the_current_directory_are_not_linked` and `Source_cannot_be_overwritten_through_an_equivalent_path`, and made the timeout test run on Linux as well.

Checks outside the suite:
- The Windows module of every source in `tests/fixtures` and `examples` was emitted by the compiler before and after the change: all 297 are identical byte for byte; the other 356 sources are rejected before emission.
- Two builds of `Return42` were identical. Every value of `docs/toolchain-lock.json` that the bootstrap checks was changed once on purpose; each time the bootstrap stopped and left the checked copy alone.

### Windows x64, steps 2 and 3 of ADR-0015 (2026-12-21)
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

### Windows x64, before ADR-0015 (2026-12-17 and 2026-12-18)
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
- ADR-0015, step 7 (2026-12-21): the P/Invoke of `stat` and `fstat` and the identity check were reviewed adversarially by a separate agent that had not written the code, in its own copy, on 880cb64. It tried about thirty spellings and arrangements of the output path, among them `/proc/self/cwd`, chains of links, a bind mount, the source given as `/dev/stdin`, long paths and unusual bytes; none replaced the source. It found two defects, both corrected with a test that failed first:
  - A planted `libc.so.6` was still loaded when the host names the compiler's folder as a folder of native files, for example without `safesharp.deps.json`. The search-path attribute was replaced by a resolver that binds the loaded glibc.
  - Only the open source was compared, so a source that an editor saved by rename during the compile could be destroyed through a link. The source's path is now compared too.
  - It also found three test gaps, now closed, and a wrong comment. Its notes on older glibc, on the window before the rename and on the code SS300 are recorded in ADR-0015. Not covered: `EACCES` (the VM runs as root), self-contained and single-file layouts, Windows.

- ADR-0015, step 4 (2026-12-21): reviewed by a separate agent that had not written the code, on commit 7d36b34. It checked every declaration and constant against glibc's ABI for x86-64, the control flow of the write loop, of the wait with `poll` and of the read, and every switch over MIR statements. It rebuilt its own compiler at 0de5afe and found the Windows module of all 297 emitted sources identical. It compiled all 594 Linux objects and found no import outside the gate's list. It ran the new tests, wrote 200,000 lines into a non-blocking pipe while stopping and continuing the program 30 times, and tried 18 mutations of the runtime. 17 were caught. The survivor, `uge` replaced by `eq` at the end of the write loop, differs only if `write` reports more bytes than it was given. It found no unsoundness, no hang, no wrong declaration and no change on Windows. What it found, and what was done:
  - Errors of the system other than `EINTR`, `EAGAIN` and `EPIPE`: the native program ignores them when writing and reads -1 when reading, while .NET on Linux ends with 134. The reviewer measured it for `/dev/full`, a closed output, an injected `EIO`, an input that is a directory and an empty non-blocking input. It rated the case of reading a blocker, because the program then computes on input that it did not get, and a later read can still get data. Not changed: the request for step 4 asked to ignore errors of writing as ADR-0011 says, and to record a decision that turns out to be wrong instead of guessing. It was recorded in ADR-0015, "Open questions of step 4", as a question for the owner. ADR-0019, merged into `main` with step 5, makes such errors failures.
  - A failed `poll` and a `write` that returns 0 end the write, where .NET writes again. Both were already recorded in ADR-0015.
  - `FixtureRuleTests` did not see a `\r` in the text of an interpolated string, nor a character computed at run time. It now scans the text of interpolated strings; a `\r` planted there is reported. A computed character stays beyond it, which its comment now says. A gap there fails closed, because the output of .NET is compared as well.
  - Two comments named a test class that does not exist. Corrected.
  - At O3, LLVM adds attributes such as `nocapture`, `readonly` and `nofree` to the declarations of `write` and `read` by itself. Recorded in ADR-0015.
  - Documentation that was not yet updated for step 4 when it reviewed. Updated, except where steps 6 to 8, then on other branches, owned the text. Step 8, merged together with this step, marked `negative_exit_code` and changed `list_reversed`.
- ADR-0015, step 8 (2026-12-21): reviewed by a separate agent that had not written the change, on 0de5afe..6b829da. It built and ran the changed fixtures at O0 and O3 and type-checked their Rust versions with rustc 1.92.0. It found no blocking defect, and every changed test still proves what it proved. What it found, and what was done:
  - A fixture marked `["linux"]` was skipped on Windows without failing any check. Every marker is now pinned.
  - Statuses 129 to 192 can mean a signal on Linux. The guard now refuses them, and `owner_types_of_different_sizes` changed. The owner kept this rule on 2026-12-21.
  - The managed output of a failing random program was not checked. Corrected.
  - Not changed: a program that can fail and does not runs twice under .NET, and `CheckedHeapTests` reads a fixture inside `Assert.All`, where a skip would become a failure. Details: ADR-0015, "Implementation of step 8".
- The merge of steps 4, 7 and 8 of ADR-0015 (2026-12-21): reviewed on 02cfa20, before `main` moved, by separate agents that had not made the merge, read-only. Five reviewers looked at the mechanics of the merge, exit statuses on Linux, line ends and output, a prediction of the counts, and the documentation, and a critic looked for what was missing. The reviews of the mechanics and of exit statuses reported three defects; a separate verifier checked each of them and found it real. No other agent checked the documentation review, the prediction or the critic; the two runs matched the prediction for every class. Before `main` moved, two more agents checked the corrected documentation against the test results, git and the code, and a verifier confirmed each of their findings; all were corrected. Both merges, recomputed with `git merge-tree`, give the same tree for every code file, and no hunk of any step was lost. What it found, and what was done:
  - Step 8's rule for exit statuses on Linux was written before step 4's `LinuxRuntimeTests` existed. They expect 141 from `/usr/bin/yes`, the control for SIGPIPE, and twice 134 without a visible message. ADR-0015 now names these exceptions and why they are safe today, and says that they were not put to the owner; see "Implementation of step 8", "The guard".
  - Step 8's list "To check on Linux" predicted results that a merge without step 6 cannot give. It is now "Checked on Linux", with what the run of the merge showed.
  - The message of the merge commit of step 7 said that its full suite passed on Linux, where it had 522 failures, all of which belong to steps 4, 5, 6 and 8, which were not in that branch. Corrected before `main` moved.
  - Statements made stale by the merge in STATUS.md, ADR-0015, ADR-0002, ADR-0003, README.md, `docs/toolchain-lock.json` and `tools/cloud/setup.sh`. Corrected. Not changed: the comment at line 133 of `LinuxRuntimeTests.cs` still said that ADR-0015 records the errors of reading and writing as a question for the owner. Step 5's branch, which worked on these errors, had the same line. Gone since step 5 was merged on 2026-12-22: the comment now describes ADR-0019.
  - On Linux, as root, `-o` that names an existing special file replaces it. Found by reading, and confirmed by trying; see "Known limits". It is older than the merge.
  - Not covered: a Linux host with rustc, so step 8's changes to `RandomOwnershipTests` have not run on Linux. They have run since: with steps 5 and 6 merged, all 4 passed on Linux; see "The merge of steps 5 and 6 into main" in "Results".
- ADR-0015, step 5 (2026-12-21): reviewed by a separate agent that had not written the code, on commit 6dd23f2. It checked the five pthread declarations against glibc's ABI for x86-64, the alignment of the attributes in the assembly at O0 and O3, that the status is read after `pthread_join` at O3, and with `strace` that SIGPIPE is ignored before the stack is mapped and that the mapping is 64 MiB with a guard of 64 KiB. A failure on the program's thread ended the whole process with its message and 134; 600 runs of a program that writes gave no wrong result; the programs ran with `ulimit -s` unlimited and as low as the loader allows; a frame of 684 KB was probed page by page and ended with 139. It emitted the Windows module of all 297 sources before and after the commit with its own harness: identical. It tried 27 mutations; 26 were caught, four of them only by the Linux integration tests and two only by the unit tests. It found no blocker. What it found, and what was done:
  - Should-fix: a program that allocates needed about 190 MiB of address space, because glibc's `malloc` gives a second thread an arena of its own. Under a lower `RLIMIT_AS` it ended with `out of memory`, where it ran under 16 MiB before. Corrected in f1631d4: `mallopt(M_ARENA_MAX, 1)` before the thread starts, in programs that allocate; a test runs such a program under 96 MiB. Recorded as a deviation in ADR-0015.
  - Nit: the unit test did not pin the control flow, so on a Windows host nothing caught a skipped call or a returned result of `pthread_create` or `pthread_join`. The unit test now compares the whole function.
  - Nit: the store of 0 into the status before the thread starts was dead; removed. The fake pthread functions ended with `abort`, whose 134 equals the status of a failure; they now end with 99. A comment said that every function has stack probes; it now says every function of the module.
  - Nit: a failure of `pthread_join` says `cannot start the main thread` after the program ran. glibc cannot fail that join; kept and recorded in ADR-0015.
  - Nit: no test shows that more than 32 MiB of stack can be used. Not added, because a recursion of fixed depth would depend on the frame sizes at O0 and O3; recorded in ADR-0015 with the checks that do exist.
  - Not verified by the reviewer: Windows, other versions of glibc, `vm.overcommit_memory=2`, and the full suite.
- ADR-0019 on Linux (2026-12-21): reviewed by a separate agent that had not written the code, on commit f871350 (the code of faa675e). No blockers. It measured the native program against .NET 10.0.12 at O0 and O3 in the cases of the tests and more, including a write error in the middle of a long output under `RLIMIT_FSIZE` (the same bytes, MD5 checked, and 134 on both sides), verified all 297 Linux modules at O0 and O3, found the Windows modules unchanged, and ran 20 mutations of the runtime: all were caught by `LinuxRuntimeTests`. Details in ADR-0019.
  - Should-fix: with standard input closed, .NET waits forever, and with standard output closed it fails on a pipe of its own runtime, not on the closed descriptor. Confirmed; those rows now run only the native program, and standard output and input opened in the wrong direction are new rows against .NET.
  - Should-fix: stale documentation, among it `docs/diagnostics.md`, which also lacked the message of step 5. Corrected.
  - Nit: two mutations, in code this change did not touch, survived the unit test: `poll` giving up after `EINTR`, and a partial write counted as complete. The unit test now pins both and fails for both.
  - Nits not done: a real-system row for a write that fails after part of the output, a `poll` that reports `POLLERR` or `POLLHUP`, and the output assertion of rows whose standard output is not a pipe; reasons in ADR-0019.
  - Not verified by the reviewer: Windows, reading from a terminal, `EINTR` in .NET, and a `poll` that keeps reporting ready while `write` keeps failing with `EAGAIN`.
- ADR-0019 on Windows (2026-12-22): reviewed by a separate agent that had not written the code, on c2e3122, against the sources of .NET 10 and of the Universal C runtime; nothing could run on Windows. No error in the IR; Linux modules identical and Windows modules verified.
  - Blocker: `WindowsRuntimeTests` expected `\n` at the end of the native program's message on standard error, which the C runtime writes as `\r\n`. Fixed in 946f17e.
  - Should-fix: .NET on Windows does not write the rest after a short write. The native program now fails after a short write, because it cannot write the same bytes as .NET; see "Deviation from .NET" in ADR-0019.
  - Should-fix: `WindowsRuntimeTests` would not catch 10 of the 20 mutations in the report. Its fake system became `WindowsRuntimeOnLinuxTests`, which catches all 20 mutations tried afterwards.
  - Should-fix: the closed-pipe test could wait without a limit. Fixed.
  - Nits: a handle of a type that the C runtime does not recognize (a known gap); .NET's unhandled exception, which Windows records (it now runs in the host of the harness); inherited handles of the test process (documented); stale documents (corrected).
  - Not verified by the reviewer: anything on Windows, linking with the C runtime, interactive consoles.
- ADR-0015, step 9 (2026-12-22): reviewed in a cloud session on `claude/adoring-einstein-kr2mko`, on f7e2a23, a trial merge whose code is that of `main` (see "Results"). Four agents that had not written the code looked at the runtime on glibc, the checked heap on `mmap`, the toolchain and the command line on Linux, and planted bugs; four more reviewed the fixes (reviews 1 to 4 of its record). Record: `docs/reviews/adr-0015-step9-review.md` at 1996098. The fixes are only on that branch. What it found in the code of `main`:
  - Two defects; see "Known limits".
  - Thirteen test gaps, among them: no test or fixture writes a string of 256 characters or more in one call, on either host; the tests accept SIGABRT where the runtime must end with 134 itself (ADR-0015, "The guard"); the path of a `mallopt` that refuses never runs; seven of the eight checks of the checked heap's `free` never run. Comments of `CheckedHeap.cs` claim more than the heap checks.
  - Mutations: of 56 mutants of the Linux runtime, the emitter and step 8's guard, the tests that the review ran killed 48. `abort()` and `exit()` in place of `_exit(134)` were caught only by the check of the declarations, and the second is equivalent; glibc's `free` aborting was caught, but not by the test of a closed standard error; a guard of size 0 was caught only by the fake thread functions. 4 survived: SIGPIPE ignored only by programs that write standard output, two mutants of the chunks of `safesharp_write_text`, and the result of `mallopt` ignored. The record does not name the tests it ran. They cannot have included `main`'s unit tests of the emitter, which compare the text that five of these mutants change (found by reading, not run): both replacements of `_exit(134)`, the guard, the call that ignores SIGPIPE in programs that write nothing, and the check of `mallopt`'s result.
  - Notes, not changed: overlayfs (see "Known limits"); SIGTERM or SIGINT during `build` leave the temporary file and an orphaned gcc; an output name within 37 bytes of `NAME_MAX` fails with a message that names the temporary file; `tools/linux/bootstrap.sh` follows `CDPATH`, ignores an unknown argument, and two runs at once share its `.partial` download. The record has more.
  - The owner's answer to its first question (2026-12-22): on Linux, every native program of the tests runs through the launcher, with `--report` wherever a status above 128 is expected. Through `NativeProgram.Run`, a program that signal N ended gets the exit code -N, which no exit status can be, and SIGKILL fails the test. With `abort()` planted after the failure message, `TextTests`, `FailingFixtureTests`, `CheckedHeapTests` and `RandomOwnershipTests` failed no test before this change and 96 after it. Four more agents reviewed this change (reviews 5 to 8 of the record) and approved it with notes; four notes of review 8, on messages and comments, stay open.
  - Not covered by the review: runs without root, the front end, MIR and the ownership analysis. It did not run on Windows; the session that made the merges has run e61de84 and b02d2c8 there since (see "Results").

## Known limits
- One complete platform: Windows x64. Linux x64 builds the same programs since steps 4, 7 and 8 of ADR-0015, and runs them with a stack of 64 MiB since step 5. Since step 6, the checked heap of the tests also runs on Linux, on `mmap`. With steps 5 and 6, the full suite passed on Linux cloud VMs, with 15 Windows-only tests skipped (see "Results"). Step 9 is on two branches that are not merged; see "Decisions waiting for the owner". On Linux, stack exhaustion and invalid accesses both end with 139, and exit statuses have 8 bits.
- A `write` of 0 bytes or a failed `poll` on Linux, and a `_write` of fewer bytes than asked on Windows, end the program with a message and 134, where .NET writes again or goes on (ADR-0019).
- On Linux, the identity check of the output path (ADR-0015, step 7) does not see a change of the path between its last check and the rename. On overlayfs, it does not recognise a source in the upper layer and the same file seen through the merged view as one file; found by the independent review of step 9, not changed.
- On Linux, `-o` that names an existing file which is not a regular file replaces it with a regular file that holds the output: the output is written to a temporary file next to it and renamed over it. Tried on 2026-12-21 as root, in a throwaway container of the local image, with `emit-mir`: a character device made with `mknod`, a FIFO and the container's own `/dev/null` each became a regular file of 98 bytes, and the command exited with 0. As a normal user, `-o /dev/zero` fails with SS300, because the temporary file cannot be created in `/dev`, and leaves the device alone. The cloud VM and the local image run as root. The review of step 9 fixed this on `claude/adoring-einstein-kr2mko`, which is not merged: there the commands stop with exit 3 and "exists and is not a regular file".
- `tools/cloud/setup.sh` can report libicu as missing although it is installed: under `pipefail`, `grep -q` stops at its first match, and `ldconfig -p` can then die of SIGPIPE. As root, the script then runs `apt-get`, which fails when the network is closed. The review of step 9 fixed this on `claude/adoring-einstein-kr2mko`, which is not merged.
- Since step 7 of ADR-0015, `emit-mir`, `emit-llvm` and `build` fail with SS300 on hosts other than Windows and Linux x64. On Linux they need glibc 2.33 or later; older glibc, such as Ubuntu 20.04, Debian 11 or RHEL 8, fails closed with SS300. Since step 5, `build` needs glibc 2.34 or later: every Linux program calls `pthread_create`, `pthread_join`, `pthread_attr_setstacksize` and `pthread_attr_setguardsize`, which glibc has in `libc.so.6` since 2.34 (ADR-0015, "Stack"), and the link adds no `-lpthread`. With glibc 2.33 the link is expected to fail; not tried.
- `negative_exit_code` runs on Windows only, because Linux cannot report the status -1 (ADR-0015, step 8). On Linux no test compares a result outside 0 to 255 through the exit status; random programs and `NestingTests` compare their results through the output.
- In the local image on this machine, where Docker runs on the WSL kernel, a native program that crashes leaves a dump on Windows, in `%LOCALAPPDATA%\Temp\wsl-crashes`: `ulimit -c 0` does not stop the pipe of `core_pattern` to `/wsl-capture-crash`. A Linux run of the suite leaves one for each program that crashes: 5 in the run of the merge of steps 4, 7 and 8, 47 MiB in all.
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
- The checked heap of the tests is limited to 200,000 objects for each program. On Linux, each live object also needs two of the mappings that `vm.max_map_count` allows. At 65,530, as on the cloud VMs, at most 32,751 objects can be live at once; a program that keeps more live ends with 125 (ADR-0015, "Implementation of step 6", "`vm.max_map_count`").
- Proofs about `null` are local to a method and follow only direct comparisons. A comparison that is stored in a `bool` variable proves nothing.
- Loans last until the end of the block. Some programs that rustc accepts need an extra block.

## Not supported, rejected with a diagnostic
`?.`, `??` and `??=`, `string?` and nullable values such as `int?`, `out` parameters of owner types and properties with a body that return owners, comparing two references, arrays of owners or strings, owners as type arguments, moving an owner out of a field that cannot be `null`, strings that are created at run time, writing floating-point numbers, inheritance, interfaces, static fields, nested types, delegates and lambdas, pattern matching, tuples, `checked`, exceptions, threads, reference returns, binding a reference to another variable, non-lexical lifetimes, more than one source file, and the .NET library except for `Console.Write`, `Console.WriteLine`, `Console.Read` and `Math.Sqrt`.
