# ADR-0015, step 9: independent review of the Linux target

Date: 2026-12-22. Branch: `claude/adoring-einstein-kr2mko`. Requested through another Claude session ("Cloud VM test capacity"), with the owner away. This file is the record that CLAUDE.md asks for: what was done, exact commands and results, failures, open questions, exclusions and next steps. `docs/STATUS.md` and ADR-0015 were not edited, because the owner's merge rewrites both; what they need is listed under "For the owner's merge".

## What was reviewed

The Linux target with steps 5 (the program thread) and 6 (the checked heap on `mmap`) merged. Eight independent reviewers, each a fresh agent with its own git worktree that had not seen the code being written, looked at:

1. The runtime on glibc (`LlvmRuntime.Linux.cs`, `LlvmRuntime.cs`): the write and read loops (EINTR, EAGAIN with poll, EPIPE and SIGPIPE), line ends, failure messages and exit statuses (ADR-0019), the 64 MiB thread and the pthread calls, the single heap, the glibc declarations, and LLVM attributes.
2. The checked heap on `mmap` (`tests/SafeSharp.IntegrationTests/CheckedHeap.cs`): does it catch what it claims?
3. The toolchain and the CLI on Linux: linking with gcc and ld, the environment, the identity check of the output path (step 7), `tools/linux/bootstrap.sh` and `tools/cloud/setup.sh`.
4. Planted bugs in the runtime (56 mutants), the exit statuses 141, 139 and 134, step 8's guard, and the known gap that the tests accepted 134 both for the runtime's `_exit(134)` and for SIGABRT.
5. to 8. The fixes of this step, in four rounds (see "Reviews of the fixes").

## Environment

Claude Code cloud VM: Ubuntu 24.04.5, kernel 6.18.44-fc-v4990, x86_64, 4 vCPU, 15 GiB RAM, running as root. gcc 13.3.0-6ubuntu2~24.04.1, GNU ld 2.42, glibc 2.39-0ubuntu8.12, .NET SDK 10.0.401 in `/opt/dotnet-10.0.401`, rustc 1.92.0, LLVM 19.1.0 from the pack that `tools/linux/bootstrap.sh` fetched and checked earlier (no download in this step). `vm.max_map_count` 65530, `ulimit -c` 0, `core_pattern` `core`.

## How the code under review was made

```bash
git merge --ff-only origin/main                                   # 30f9b74
git merge --no-ff origin/claude/intelligent-planck-yk4hma         # step 6: 1fba8c9, merged as bee3e4a
git merge --no-ff origin/claude/beautiful-clarke-cxjkqk           # step 5: ebad809, merged as f7e2a23
```

Conflicts: `docs/STATUS.md`, ADR-0015 and `README.md` took `main`'s side. `HostTarget.cs` keeps both `InvalidAccess` and `StackExhaustion`. `Harness.cs` keeps `CommandInHost` and drops `ExceptionOf`. The trees of `src`, `tests`, `tools`, `examples` and `SafeSharp.slnx` at f7e2a23 were compared with `git rev-parse HEAD:<path>` against the trees the requesting session gave; all five matched.

## Results of the full suite

Command, from the repository, with the results outside it:

```bash
tools/linux/bootstrap.sh test --logger "trx;LogFilePrefix=<name>" --results-directory <scratch folder>
```

| Run | Commit | Unit tests | Integration tests |
| --- | --- | --- | --- |
| Before the review | f7e2a23 | 582 passed, 0 failed, 0 skipped (59 s) | 1,372 passed, 0 failed, 15 skipped of 1,387 (11 min 19 s) |
| After the review | 0924f4f | 582 passed, 0 failed, 0 skipped (51 s) | 1,419 passed, 0 failed, 15 skipped of 1,434 (8 min 9 s) |
| Launcher everywhere | 635081b | 582 passed, 0 failed, 0 skipped (1 min 3 s) | 1,433 passed, 0 failed, 15 skipped of 1,448 (9 min 45 s) |
| Final, after reviews 5 to 8 | 4948059 | 582 passed, 0 failed, 0 skipped (1 min 6 s) | 1,433 passed, 0 failed, 15 skipped of 1,448 (9 min 15 s) |

The 15 skipped tests are Windows-only and are not counted as passed. The map-count tests of the checked heap run here because `vm.max_map_count` is 65530; they skip at 398,000 or more, and Ubuntu 24.04 ships 1,048,576.

Integration tests per class (passed, failed, skipped):

| Class | f7e2a23 | 0924f4f |
| --- | --- | --- |
| CheckedHeapLinux | 51, 0, 0 | 73, 0, 0 (new tests) |
| CheckedHeap | 225, 0, 0 | 225, 0, 0 |
| Cli | 35, 0, 1 | 35, 0, 1 |
| DifferentialFixture | 216, 0, 1 | 216, 0, 1 |
| ElfReader | 3, 0, 0 | 3, 0, 0 |
| ExitStatus | 5, 0, 0 | 5, 0, 0 |
| FailingFixture | 68, 0, 0 | 68, 0, 0 |
| FileIdentity | 5, 0, 0 | 5, 0, 0 |
| FixtureRule | 1, 0, 0 | 1, 0, 0 |
| Gate | 12, 0, 0 | 14, 0, 0 (new tests) |
| LinuxRuntime | 40, 0, 0 | 47, 0, 0 (new tests) |
| LlvmToolchain | 9, 0, 0 | 9, 0, 0 |
| NegativeFixture | 356, 0, 0 | 356, 0, 0 |
| Nesting | 54, 0, 0 | 54, 0, 0 |
| ProcessRunner | 1, 0, 0 | 1, 0, 0 |
| RandomOwnership | 4, 0, 0 | 4, 0, 0 |
| RandomProgram | 1, 0, 0 | 1, 0, 0 |
| ReviewRegression | 36, 0, 5 | 47, 0, 5 (new tests) |
| RustOracle | 182, 0, 0 | 182, 0, 0 |
| SourceText | 8, 0, 0 | 8, 0, 0 |
| Stack | 10, 0, 0 | 10, 0, 0 |
| Text | 22, 0, 0 | 27, 0, 0 (new tests) |
| WindowsRuntimeOnLinux | 28, 0, 0 | 28, 0, 0 |
| WindowsRuntime | 0, 0, 8 | 0, 0, 8 |

With the launcher everywhere (635081b and 4948059, the same per class), every class has the counts of 0924f4f, and the new class `ProgramLauncherTests` adds 14 passed, 0 failed, 0 skipped. Both runs were concurrent with a reviewer's narrow test runs on the same 4 CPUs.

The 47 new cases of the review: 22 of `CheckedHeapLinuxTests`, 2 of `GateTests`, 7 of `LinuxRuntimeTests` (one of them a new row of an existing theory), 11 of `ReviewRegressionTests` and 5 of `TextTests`. No test of the baseline is missing from the final run. The final run took 9 min 11 s in all, the build included.

## Findings

Severity: a defect is wrong behaviour of the product or its tools; a test gap is behaviour that is right but that a planted bug could break without a failing test; a note needs no change now.

### Fixed

| # | Finding | Kind | Commits | Evidence |
| --- | --- | --- | --- | --- |
| T1 | `build`, `emit-mir` and `emit-llvm` replaced an existing output that is not a regular file: a FIFO, a socket, a device or a link to one (on a folder the rename fails). As root, `-o /dev/null` would have replaced the device. Now SS300 "the output file '…' exists and is not a regular file", exit 3, at both checks of the path. | Defect | e81299a (red), 1dcca0c (fix), b3de04d | The red test failed 8 of 8. Mutants: without the type check 8 tests fail; with `st_mode` read at offset 28 instead of 24, 4 fail; without the type check just before the rename, 2 fail. |
| T3 | `tools/cloud/setup.sh`: under `pipefail`, `grep -q` stops at its first match, `ldconfig -p` dies of SIGPIPE, and the script reported libicu as missing although it was installed. As root it then ran `apt-get`, which fails when the network is closed. | Defect, low | 9fd4866, 057f577 | Wrongly missing in 7 of 300 runs here and in 35 of 300 in a reviewer's worktree with `grep -q`; 0 of 300 with `grep -c … >/dev/null`. |
| T2 | The Linux gate (`AssertLinuxExecutable`) accepted a loadable segment that is writable and executable, and an executable without `DF_1_PIE`. | Test gap | c3b703d (red), 4d929c7, 057f577 | The red test failed 2 of 2 ("No exception was thrown"). GNU ld 2.42, gold 1.16 and lld 18.1.3 all set `DF_1_PIE` and write no such segment for `Return42`. |
| R3 | No test closed the reader while the program waited in poll for a non-blocking output. | Test gap | f86dabf, 057f577 | A mutant that fails when `revents` is not `POLLOUT` failed only the new test, at O0 and O3. The first version of the test did not wait for .NET's own writing thread; fixed after review. |
| R4 | No test showed that the program thread has 64 MiB of stack end to end. | Test gap | f86dabf, 057f577 | A frame of the test takes 8,144 bytes at O0; 8,238 frames run and 8,239 end with 139. The test runs 8,000 frames and expects 139 at 8,500, which bounds the stack to between 62 and 66 MiB. |
| F1 | The heap's guard page behind an object was not tested while the next object is live. | Test gap | e9a0625 | Mutant M1b (no gap, fit kept) passed every test except one that depends on `vm.max_map_count`; the new test fails with it 4 times. |
| F2 | Freed pages could be given out again. | Test gap | e9a0625 | Mutant M3 (a one-slot cache of a freed size) passed; the new test fails with it. |
| F3 | Seven of the eight checks in the heap's `free` never ran. | Test gap | e9a0625 | Each of the seven mutants that drop one check passed; each now fails exactly its own forged-header case. The eighth, `%some_pages`, is implied by the others (a comment now says so). |
| F7 | `madvise` at the free was not tested. | Test gap | e9a0625 | Mutant M7 passed; `Freed_pages_are_released` (with `mincore`) fails with it. |
| F5h | The use-after-free and double-free tests had no control, and SIGSEGV has other causes. | Test gap | e9a0625 | Each now runs the program without the error first. |
| F4h | The heap's documentation claimed more than it does: 98 is not given for every bad free, and a write into a header is reported only if it makes the header invalid. | Documentation | e9a0625, 057f577 | A reviewer showed a plausible forged header (size 8,192) passing and one of 12,288 decommitting a live neighbour. |
| M-F1 | The 134 gap: tests accepted SIGABRT where the runtime must exit by itself. | Test gap | 7f36892 | The launcher's new `--report` runs the program as its child and records `exited N` or `signaled N`. A mutant that calls `abort()` after the message failed 1 test (the check of declarations) and now fails 28, and 29 with the test of `mallopt`; one that lets glibc's `free` abort now also fails the test of a closed standard error. The test of real errors shows directly that .NET ends with signal 6. |
| M-F2 | A program that never writes to standard output must still ignore SIGPIPE before its failure message. | Test gap | 7f36892 | A mutant that ignored SIGPIPE only in programs that write standard output passed every test; it fails the new test twice. |
| M-F3 | Strings of 256 characters and more (the runtime's chunk) were never written in one call by any test or fixture. Shared by both hosts. | Test gap | 5d6630d, d63c8f3 | A mutant that drops the full chunk and one that flushes at 257 (one byte past the buffer) passed every test. The differential test caught the second only because the overflow happened to crash at O0, so a scenario of the fake system now checks the chunks of 257 characters directly: `write 1 256`, then `write 1 1`, at O0 and O3. |
| M-F5 | The runtime's path for a `mallopt` that refuses never ran. | Test gap | 89004d8 | A mutant that ignores the result passed; it fails the new test. |
| Q1 | Outside `LinuxRuntimeTests`, every test that expected the runtime's 134 accepted SIGABRT, and every test that expected SIGSEGV (139) accepted an exit with 139. | Test gap | 42c7799 (red), 8856368 | See "Every native program through the launcher". |

### Open: questions for the owner

All answered on 2026-12-23 in [ADR-0029](../decisions/ADR-0029-decisions-and-direction.md), 2.9 and 2.15 to 2.19: 2, the program goes on when `mallopt` returns 0; 3, ADR-0011 says so; 4, the rule stays and `-o -` writes to the standard output; 5, yes; 6, no; 7, yes. The notes under "Open: notes, no change made" are outside what the compiler protects (ADR-0029, direction 1) and stay as they are.

1. **The 134 distinction outside the runtime tests.** Answered by the owner on 2026-12-22: run every native program of the tests through the launcher. Done in 42c7799 and 8856368, see "Every native program through the launcher".
2. **`mallopt` returning 0.** An allocator put in with `LD_PRELOAD` that does not know `M_ARENA_MAX` makes every program that allocates end with "cannot start the main thread", although the thread could start. Keep that (fail closed, now tested), or carry on with glibc's default arenas? Recommended: keep it, and give the cause its own message. Neither ADR-0015 nor STATUS mentions `mallopt`, `M_ARENA_MAX` or the one-arena heap; the decision belongs there.
3. **Output on a terminal (R2).** On a terminal with a capable `TERM`, .NET writes `keypad_xmit` (`ESC[?1h ESC=`) before the program's output; the native program writes only the program's bytes. ADR-0011's "the same bytes" holds for pipes and files. Recommended: say so in ADR-0011, no code change.
4. **Links to regular files.** `stat` follows links, so `-o link` replaces a link to a regular file (not the source) with a regular file, and leaves the target alone. That includes `-o /dev/stdout` when the standard output is a regular file: as root, the system's `/dev/stdout` link is then replaced. GNU ld does the same. Refusing a link as the last component (with `lstat`) would also refuse links that are meant to be replaced. The new test `Linux_output_that_is_a_link_to_a_regular_file_is_replaced_as_a_link` pins today's behaviour; a reviewer proposed refusing at least links in `/dev` instead. Recommended: an ADR decision, then change the test if needed.
5. **`-Wl,--fatal-warnings` for the link.** Warnings of ld (for example about an executable stack) are dropped today. Making them errors is stricter but could break builds on other binutils.
6. **A SIGSEGV handler in the checked heap** that writes its own message, so that the crash tests tell the heap's guard from other crashes. Today only the status 139 and the controls show it.
7. **`tools/cloud/setup.sh` as root** extracts the SDK with the archive's owner (uid 2001), so `/opt/dotnet-10.0.401` belongs to an unknown user. `tar --no-same-owner` would fix it. Not changed, since it changes how a system folder is installed.

### Open: notes, no change made

- The identity check of step 7 can still be beaten by a race (`renameat2` with `RENAME_EXCHANGE` between the check and the rename); ADR-0015 documents this. A reviewer also saw temporary files left in the source folder by such a race.
- SIGTERM or SIGINT during `build` leave the temporary file and an orphaned gcc.
- On overlayfs, a source in the upper layer and the same file seen through the merged view are not recognised as one file.
- Output names within 37 bytes of `NAME_MAX` fail with a message that names the temporary file, not the output.
- `tools/linux/bootstrap.sh`: `CDPATH` can change its `cd`, an unknown argument is ignored, and two runs at once share the `.partial` download. `setup.sh` reads `$HOME` under `set -u`.
- An access just in front of a heap object is not detected (no guard page there); writing element 0 of `new bool[0]` is not detected, since a 1-byte allocation backs it.
- The 139 tests of unlimited recursion do not prove the guard page or the stack probes: guard size 0 or no probes still end with 139. The guard size is pinned by the fake of the thread functions, the probes by `LlvmToolchainTests`.
- The check of the runtime's declarations looks only at `declare` lines; an `@llvm.trap` (SIGILL, 132) would pass it unnoticed. Step 8's guard refuses 129 to 192 for fixtures.
- A `seccomp` filter that refuses `clone3` stops the thread from starting; .NET fails there too.
- With `--report`, a program that the tests kill at their time limit is a child of the launcher. .NET kills both, but the program stays a zombie for a few seconds, until PID 1 reaps it. Nothing leaks; before, .NET reaped it itself.
- Reading `/proc/<pid>/task/*/syscall` needs the access of a debugger, which Yama `ptrace_scope` 2 or higher and some containers refuse even to a parent; the poll test then fails with a clear message instead of passing or hanging.

## Mutation review

56 mutants of `LlvmRuntime.Linux.cs`, `LlvmRuntime.cs`, `LlvmEmitter.cs` and step 8's guard, each checked to change the emitted IR; two more made IR that `opt` refused and are not counted. Before this step:

- 48 were killed by the existing tests.
- 2 were killed only by the check of the runtime's declarations: `_exit(134)` replaced by `abort()`, and by `exit()`. The second is equivalent: the runtime uses no stdio buffers and no `atexit`.
- 1 (glibc's `free` aborting) was killed, but not by the test of a closed standard error.
- 1 (guard size 0) passed the stack tests and was killed by the fake of the thread functions.
- 4 survived: SIGPIPE ignored only by programs that write standard output, the two chunk mutants of `safesharp_write_text`, and `mallopt`'s result ignored.

After this step, every mutant except the equivalent `exit()` fails at least one test of its behaviour. After the launcher change below, the `abort()` mutant also fails 96 tests outside `LinuxRuntimeTests`. The exit statuses 141 (with `/usr/bin/yes` as the control) and the three mutants of step 8's guard were already sound.

The heap reviewer's 12 mutants of `CheckedHeap.cs`, run against the new tests: all killed except `%some_pages`, which is implied by the other checks.

## Reviews of the fixes

Each fix was reviewed by a fresh agent before the push, in four rounds; the last commit, 0924f4f, applies the fourth round's proposals.

- Review 1, of T1 (e81299a, 1dcca0c): approve with notes. It found that the test's comment wrongly claimed `-o /dev/stdout` was refused, and that the check just before the rename had no test of the type. Both fixed in b3de04d.
- Review 2, of f86dabf, c3b703d, 4d929c7, 9fd4866 and e9a0625: request changes for f86dabf, approve with notes for the rest. In .NET, two threads of the runtime wait in poll from the start, so the poll test closed the pipe before .NET's writer waited; the stack test bounded the stack only to between 47 and 70 MiB; the heap's documentation overclaimed. Fixed in 057f577. It also noted that e9a0625's message overstates what survived before: the simplest no-guard and reuse mutants were already caught by older tests; M1b, M3, M7 and the seven checks of `free` were the survivors.
- Review 3, of b3de04d, 057f577, 7f36892, 5d6630d and 89004d8: approve with notes for all five. With `abort()` after the message, 29 tests now fail with "signaled 6" where "exited 134" is expected. The flush-at-257 mutant was caught only by a crash at O0; the launcher's parent could return without waiting; `Report.Pid` parsed any first line; and several comments claimed too much (rename(2) fails on a folder rather than replacing it). Fixed in d63c8f3. The documentation of `mallopt` and the links in `/dev` are questions 2 and 4.
- Review 4, of d63c8f3: approve with notes. The new row of the fake system catches chunk bugs deterministically through the output or the call log at each level, also one with consistent 128-byte chunks that the differential test misses. But the new comment in `CliApplication` wrongly claimed that the check names the output where the rename would name the temporary file (.NET's error already names the output), an old test comment still said rename(2) replaces a folder, and the heap's summary lost what lies in front of the first object. 0924f4f applies the reviewer's proposals as written and puts the call log first in the scenario's assertion; it was not reviewed again.

## Every native program through the launcher

The owner's answer to question 1. On Linux, .NET reports a process that signal N ended as 128 + N, the same as an exit with that status, so outside `LinuxRuntimeTests` a test that expected the runtime's failure status 134 accepted SIGABRT, and one that expected SIGSEGV accepted an exit with 139.

- `ProgramLauncher` holds the C launcher that `LinuxRuntimeTests` used, compiled once per test process. `NativeProgram.Run` starts native programs on Linux through its `--report` and gives a program that signal N ended the exit code -N, which no exit status can be; an exit keeps its status, a timeout stays a timeout, and anything else fails the test. On Windows it is `ProcessRunner.Run`, as before.
- `NativeProgram.Execute` uses it, and so do the tests that started native programs themselves: `StackTests`, `TextTests`, the gate, `WindowsRuntimeOnLinuxTests`, the checked heap under a `ulimit`, and the stack test of `LinuxRuntimeTests`. `HostTarget.InvalidAccess` and `StackExhaustion` are -11 on Linux.
- Under `--report`, when the launcher's child cannot apply an option or start the program, it sends the reason through a close-on-exec pipe, and the launcher ends the report with it instead of `exited N`, so that its own 125 or 126 is never taken for the program's status (the checked heap's tests expect 125). Should that write fail, the child ends itself with SIGKILL, which no test expects. A program is named by its full path.
- Evidence: `ProgramLauncherTests` (42c7799) failed for SIGABRT, SIGSEGV and SIGTERM before the change (134, 139 and 143 were reported as exits) and passes after it. With `abort()` planted after the failure message, `TextTests`, `FailingFixtureTests`, `CheckedHeapTests` and `RandomOwnershipTests` had 0 failures; now 96 tests fail: 20, 68, 6 and 2. A program that cannot be started, or an option the launcher cannot apply, fails the test with the launcher's reason.
- Not changed: the tests of `LinuxRuntimeTests` that watch a program through its streams start the launcher themselves, with a report wherever they expect a status above 128. .NET's own results (the managed half of every comparison) still report a signal as 128 + N; step 8's guard of the fixtures' statuses stays for them. Every child of .NET starts with SIGPIPE ignored, with or without the launcher.

Reviews of this change, each by a fresh subagent in its own worktree:

- Review 5, of 8856368: approve with notes. It found the over-read of a long reason in the launcher's C (a reason of 512 bytes or more wrote stack bytes into the report), that a failed write of the child's reason let the parent's `exited 125` pass for the program's status, and that the address-space test of `LinuxRuntimeTests` expected 131 (also SIGQUIT's 128 + 3) from a launcher run without a report. It also noted that a failed compile of the launcher was cached for the test process, that relative program paths were resolved differently from .NET, that SIGHUP's -1 is also `ProcessRunner`'s code for a program that had not ended, that the test of the time limit allowed only 2 s, and that `replace()` closed the descriptor it had just set up after `--close-output` (older). Tests in eb45e5b, red before the fix in 8399872. With `abort()` planted, it saw the same 96 failures, each "Expected (134, ...) Actual (-6, ...)", and no test that expects 134 kept passing.
- Review 6, of 8399872: approve with notes. All six earlier points held up: the new tests failed before the fix for their reasons (111 non-text bytes in the report of a long reason), the reason fits its buffer, the parent cannot block in its read of the pipe, and 400 runs that alternated a launcher failure with a program that exits 125 itself gave correct reports. It found that the launcher's own failure could still surface as -9 instead of failing the test, and that the control of the closed-pipe test (`/usr/bin/yes`, 141) was a second launcher run without a report that expected a status above 128, which the commit of eb45e5b had wrongly called the only one. Tests in beed54a, fix in 635081b: `signaled 9` fails the test, the control requires `signaled 13`. It also noted that the doc of `HostTarget.Signaled` was imprecise about a program stopped at the time limit (it keeps 137, or -1), that a resource limit too low for `execv` itself shows as the program's ending (now in the doc), and that the time-limit test gave an unclear failure if the program did not start in 5 s. This reviewer broke the rule against downloads: a `dotnet run` of a file-based app fetched six runtime packs from nuget.org into the NuGet cache. It deleted them and the `runfile` folder it had created; I checked that none of them is left. NuGet's index and vulnerability files in its http-cache, which every restore refreshes, were left.
- Review 7, of 635081b: approve with notes. No test expects SIGKILL, and nothing sets `RLIMIT_CPU`; the closed-pipe control guards the pid it reads (with the launcher's own pid, `/usr/bin/yes` would seem to ignore SIGPIPE). It asked for a message that names SIGKILL instead of saying that the launcher reported nothing, for the doc to add that a limit too low makes `execv` fail with E2BIG, for the summary of `WriteIntoClosedPipe`, and for the time-limit test to give its clear message also for an empty pid file. Tests in 636f925, fix in 4948059.
- Review 8, of 4948059: approve with notes. The new arm takes no report that an earlier one accepts, and every report of `signaled 9` fails the test, the others with the general message. Its four notes stay open, as they change only messages and comments, and every case still fails the test:
  - A report with only `signaled 9` (the child wrote neither its pid nor its reason) gets the general message instead of the SIGKILL one; `[.., string ending] when Number(ending, "signaled ") is Killed` would take it.
  - The SIGKILL message reads as a complete list of causes; "or something killed the program, for example the system for lack of memory" would not.
  - The summary of `LinuxRuntimeTests.WriteIntoClosedPipe` says "closes its output", which could be read as `--close-output`; it closes the reading end of the pipe, and it leaves out `--default-sigpipe`.
  - A report that ends with the launcher's reason gets "the launcher did not report how X ended", although it did and X never started (older than this change).

Not changed, from reviews 5 and 6: every native test on Linux now needs `/usr/bin/gcc` for the launcher, as `LinuxRuntimeTests` already did; `SAFESHARP_LINKER` does not replace it there. A program that leaves a descendant holding its pipes still times out, and that descendant is not killed (older). If the launcher started with two or more of descriptors 0 to 2 closed, every run would fail closed; .NET always provides them.

## Windows

**Run of e61de84 (the review without the launcher change),** reported by the session "Cloud VM test capacity" from the owner's Windows machine: `dotnet test SafeSharp.slnx --disable-build-servers --logger trx` in a clean detached checkout, 2026-12-22 12:38 to 12:45 UTC, on at most 16 of 32 logical processors; Windows 11 x64, .NET SDK 10.0.401, LLVM 19.1.0, MSVC link.exe.

- Unit tests: 582 passed, 0 failed, 0 skipped of 582 (1 min 2 s).
- Integration tests: 1,231 passed, 0 failed, 203 skipped of 1,434 (6 min 27 s).
- Compared test by test with a Windows run of 44552f0, whose source, tests and tools equal f7e2a23's (582 unit; 1,226 passed, 0 failed, 161 skipped of 1,387): 47 tests added, 0 removed, 0 outcomes changed. The 5 cases of `TextTests.Long_strings_are_written_whole` passed; the other 42 were skipped, each as "Linux only": `CheckedHeapLinuxTests` 22, `ReviewRegressionTests` 11, `LinuxRuntimeTests` 7, `GateTests` 2. Every skip in the run is "Linux only". This is the prediction exactly.

**Run of b02d2c8 (the launcher everywhere),** reported by the same session from the same machine with the same command, in a clean detached checkout, 2026-12-22 14:13 to 14:20 UTC, on at most 16 of 32 logical processors. `NativeProgram.Run` calls `ProcessRunner.Run` on Windows, `HostTarget`'s Windows statuses are unchanged, and the launcher is compiled only when a Linux test first asks for it.

- Unit tests: 582 passed, 0 failed, 0 skipped of 582 (1 min 13 s).
- Integration tests: 1,231 passed, 0 failed, 217 skipped of 1,448 (6 min 38 s).
- Compared test by test with the Windows run of e61de84: 14 tests added, all of `ProgramLauncherTests`, all skipped as "Linux only" (8 "signals of Linux", 6 "processes of Linux"); 0 removed, 0 outcomes changed. Every skip in the run is "Linux only". This is the prediction exactly: Windows runs as before.

## For the owner's merge

- ADR-0015: taking `main`'s side in the conflicts dropped the sections "Implementation of step 5" (at ebad809, lines 348 to 397) and "Implementation of step 6" (at 1fba8c9, from line 254). They belong in the merged ADR. Its list of steps (lines 189, 190 and 239) and STATUS still say that steps 5 and 6 are not merged, and line 323 says "exactly these eight" while 14 declarations are checked.
- ADR-0015: the list of the gate's checks (lines 163 to 166 and 232) lacks the two new checks; the text on the identity check (lines 368 and 372) says only `st_dev` and `st_ino` are read, and the layout test now also checks `st_mode`.
- STATUS: the known limit about an output that is not a regular file (line 446) is fixed; the test counts change.
- ADR-0015 and STATUS: the one-arena heap (`mallopt(M_ARENA_MAX, 1)`) and what happens when glibc refuses it are not described (question 2).
- ADR-0015 line 466 says SIGABRT is ruled out because the tests check the message and the runtime declares no `abort`. Neither ruled it out (see M-F1); the launcher's `--report` now does, in every native test on Linux. The same line says that "a launcher that reports whether the program exited or was killed would close it": that is now done. Line 120 says that .NET's end with SIGABRT is "to be confirmed by the first run": `Errors_of_the_system_end_the_program_like_on_dotnet` now confirms "signaled 6" on every run.
- ADR-0015 lines 140 and 143: the tests see SIGSEGV as -11 on Linux, no longer 139, and `HostTarget` holds -11 for stack exhaustion and an invalid access. STATUS does not describe the launcher yet.

## Exclusions

- The Windows runs were of e61de84 and b02d2c8, on the branch; the merge with `main` has not run on Windows.
- The suite ran only on this cloud VM, as root. Runs without root, under Yama `ptrace_scope` 2 or higher, and with a larger `vm.max_map_count` were not tried.
- No test of `tools/cloud/setup.sh` as a whole: it installs into `/opt`. Its changed pieces were run alone.
- The review was of the Linux target. The compiler's front end, MIR and ownership analysis were out of scope.

## Next steps

1. The owner's answers to questions 2 to 7 above; question 1 is done. The four open notes of review 8, if wanted.
2. Merge with the sections of steps 5 and 6 restored in ADR-0015, and STATUS updated.
3. A Windows run of the merge.
