# SafeSharp status

Last updated: 2026-12-24.

- WP-07 to WP-10, WP-12 to WP-15 and WP-17a (2026-12-24, branch `claude/safesharp-sessions-management-54013c-ue8hng`): not in `main`. Strings are created at run time, can be `null` as `string?`, and can be in arrays, structs, collections and keys (ADR-0027, ADR-0033). `StringBuilder` and `Console.ReadLine`. Unions of values with patterns and `switch` expressions (ADR-0020, ADR-0039); `Option<T>` and `Result<T, E>` (ADR-0028). Programs of several files (ADR-0032). UTF-8 input and output (ADR-0031), one system call for each write (ADR-0040). `safesharp contracts`. **The flagship in `examples/v01` runs natively,** with the results of .NET in all 83 cases. Independent reviews covered all but WP-07, WP-08, WP-17a and the second part of WP-13; two found wrong code around patterns, corrected. Results, decisions that the owner can reverse, and what is missing: [log](log/2026-12-24-claude-safesharp-sessions-management-54013c-ue8hng.md).
- WP-05, WP-03, a part of WP-16, limits for growing types, and a review of `main` (2026-12-23, branch `claude/safesharp-sessions-management-54013c`): merged into `main` at the owner's request ("Merge any changes to main"), as a fast-forward to a commit on which CI passed on both hosts. The MIR verifier now proves that a lent object stays in its place. `-o -` writes `emit-mir` and `emit-llvm` to the standard output. A Windows program keeps 20 KB of stack for handling its overflow. Programs whose types grow at each step are SS103 instead of using up the memory; a type that the source writes has at most 5 arrays inside each other, and a type consists of at most 1,000 types. The review of `main` at 7dc6761 found no memory error, no leak and no wrong result; it found four causes of internal compiler errors, five kinds of valid programs that were rejected, two wrong messages and four missing tests, all corrected. Each change had an independent review, except the last correction of the keys, see the log. [ADR-0035](decisions/ADR-0035-apis-and-benchmarks.md), accepted by the owner, plans a small API after v0.1. Record: [log/2026-12-23-claude-safesharp-sessions-management-54013c.md](log/2026-12-23-claude-safesharp-sessions-management-54013c.md).
- Owners as type arguments (WP-11, ADR-0021) and a trial of self-hosting (ADR-0004), 2026-12-23, branch `claude/amazing-thompson-g1kxn9`: merged into `main` at the owner's request ("Yes Merge."), as a fast-forward to a commit on which CI passed on both hosts. New are `List<Person>`, `Stack<Job>`, `Dictionary<int, Account>`, collections of collections, generic code for any type, and `out` for objects. All eight steps are implemented. Two rounds of independent review found no memory error and no wrong result; the corrections of the second had no review of their own. **WP-05, which was planned before step 3, is not done,** so only the frontend ensures that an element that a collection lends stays in its place. It is the next package of its lane. Record: [log/2026-12-23-claude-amazing-thompson-g1kxn9.md](log/2026-12-23-claude-amazing-thompson-g1kxn9.md).
- WP-01, the move of the pin to .NET 11 (step 3 of ADR-0020), and ADR-0028 (2026-12-23, branch `claude/adr20-step3-pin-move-10llk0`): merged into `main` at the owner's request ("Merge it to main when CI and review pass"), as a fast-forward to a commit on which CI passed on both hosts. The pin is SDK 11.0.101, Roslyn 5.12.0, `net11.0` and C# 15, without unions. .NET 11 converts an out-of-range `float` or `double` to the nearest value also for types smaller than `int`, and SafeSharp follows the pinned runtime (ADR-0008, docs/01); a fixture covers every pair of types at the borders, NaN and the infinities. The syntax allowlist now also rejects the three features of C# 13 and 14 that were found to pass it (`\e`, instance operators, properties that mix automatic and written accessors), and 22 negative fixtures cover features of C# 13 to 15; ADR-0020 lists those without a fixture, and that list was not checked against the complete list of features. ADR-0028 is accepted with option A: `Result<T, E>` and `Option<T>` become unions, after phase 1 of ADR-0020. Three independent reviews, and two checks of the corrections of the third; all their confirmed findings are corrected. Not done: WP-02, the Docker image with SDK 11, the benchmarks. The laptop needs SDK 11.0.101 before its next run. Record: [docs/log/2026-12-23-claude-adr20-step3-pin-move-10llk0.md](log/2026-12-23-claude-adr20-step3-pin-move-10llk0.md).
- Milestone: M0 to M6 and M8 complete, the first two of the three steps of M7, and the first two of the four parts of its last step: arrays of objects, `Item?[]` (ADR-0026), and collections of objects, `List<Person>`, with generic code for any type (ADR-0021). M8 adds loans that end at their last use, methods that return references, and methods, properties and indexers that lend an object without giving it away, such as `people[0]`. M7 adds `List<T>`, `Stack<T>`, `Queue<T>`, `Dictionary<K, V>`, `HashSet<T>` and more of `Math`, for numbers and structs. The programs in `examples/m5` to `examples/m7` show what the language can do: an expression calculator, a word counter, a particle simulation, a balanced search tree, a simulation that moves nodes between lists, a search for the shortest way across a map, a sorted list of measurements with undo, the Game of Life, and a workshop that keeps customers and jobs in collections. `examples/m8` keeps items on shelves and changes them where they are.
- M6 was committed and merged into `main` on 2026-12-18, at the owner's request. M7 and M8 were built on Windows on 2026-12-17 and 2026-12-18, in a separate copy of the repository, and pushed as the branches `m7`, `m8` and `m7s3`, each of which contains the one before. `m7s3` was merged into `main` on 2026-12-22, at the owner's request to merge every branch that can be merged. M7 and M8 were written before the Linux target, and the merge is their first run on Linux; see "Results". The local heads of these branches, with the corrections of both reviews of arrays of objects, were merged the same day on the owner's Windows computer (c8b3bf3; see the bullet on the local branches below). The four ADRs of M7 and M8 got new numbers on 2026-12-21, so that no number means two ADRs: they are ADR-0023 to ADR-0026 (see Completed).
- The merges of 2026-12-22 (9af7224 to b3b7de2) are on GitHub's `main`, with their record (5d22681), and CI passed on both hosts; see the bullet on CI below.
- Next: [docs/DIRECTION.md](DIRECTION.md) is the plan since 2026-12-23: the goal v0.1, the work packages and the rules for sessions that work at the same time. [ADR-0029](decisions/ADR-0029-decisions-and-direction.md) decided it, at the owner's request of that day to take every open decision and to write down a change of direction for other sessions. It answered everything that waited below, accepted ADR-0020 (except its section 5), ADR-0021, ADR-0026 and ADR-0027, and chose option A of ADR-0028. The order: finish the move of the pin (done, see the first bullet); the MIR verifier proves that a lent object stays in its place; collections of objects (ADR-0021; done before the package in front of it, see the first bullet); strings created at run time (ADR-0027); unions of values with `Option<T>` and `Result<T, E>`; programs of more than one file; a flagship program; v0.1. It changed documents only; nothing was built or tested for it. Two findings from CI of that day, both in ADR-0029, section 1. The first run of the move of the pin (51252086385, on `claude/adr20-step3-pin-move-10llk0`) failed on both hosts, because .NET 11 converts floating point to types smaller than `int` differently from .NET 10; the pinned runtime is the reference, and WP-01 has the work. And `StackTests.Unlimited_recursion_ends_the_program` fails now and then on Windows with the code of `main`: at levels 0 and 3 the program ended with `0xC0000005` instead of `0xC00000FD` in two of four Windows runs (51252086385 and 51258137430 failed, 51249566145 and 51254643052 passed). The cause is not known; WP-16 finds it first. Merged into `main` on 2026-12-23 at the owner's request ("Merge it and push"), as a fast-forward. CI on its first commit, 39a3595 (run 51258137430): Linux passed, with 1,026 unit tests and 1,778 integration tests passed, 0 failed and 74 skipped, of 1,852. Windows failed: 1,026 unit tests passed; 1,612 integration tests passed, 2 failed and 238 were skipped, of 1,852. The 2 are that stack test, which a change of documents cannot reach. The second commit, which corrected the record of the stack test, had not run in CI when it was merged. Record: [docs/log/2026-12-23-claude-awesome-ptolemy-ztjbjo.md](log/2026-12-23-claude-awesome-ptolemy-ztjbjo.md).
- Linux x64 (ADR-0015): steps 2 and 3 are implemented and were merged into `main` on 2026-12-21, at the owner's request. On Linux they were tested on a Claude Code cloud VM. On Windows, another Claude session ran the full suite three times at the owner's request. The first run had one intermittent failure of `NestingTests`. The cause was a flaw in the test, which also fails on `main`. The test was corrected with this work. The other two runs had the predicted counts, the last one on the corrected test. See "Results". Steps 4, 7 and 8 followed the same day; see the next bullet.
- Linux x64, steps 4, 7 and 8 (2026-12-21): done in parallel on three branches and merged into `main` together the same day, at the owner's request. Step 4 brings the runtime on glibc and the line end as a MIR statement, step 7 the identity check of the output path and the Linux versions of the review tests, and step 8 tests that expect only exit statuses that Linux can report. Linux x64 now builds the same programs as Windows. Each step passed the full suite on Windows before the merge, and the merge passed it again: 575 unit tests, and 1,215 passed and 62 Linux-only skipped of 1,277 integration tests. On Linux the merge ran in the local image, which has no rustc; every failure there belongs to step 5 or 6, or needs rustc. See "Results". Steps 5, 6 and 9 followed on 2026-12-22; see the next bullet.
- Linux x64, steps 5, 6 and 9, ADR-0019 on Linux and Windows, and CI (2026-12-22): merged into `main` at the owner's request to merge every branch that can be merged. The branches: `claude/adoring-einstein-kr2mko`, which already held `claude/beautiful-clarke-cxjkqk` (steps 5 and ADR-0019), `claude/intelligent-planck-yk4hma` and `claude/admiring-cannon-p08icz` (step 6), with the Linux launcher of native programs and the review of step 9 on top; `claude/adr15-step9-random-tests` (the random tests at scale, `docs/reviews/adr-0015-step9-random-tests.md`); and `claude/ci-github-actions-52ae3b` (ADR-0022). Full suite on the cloud VM, on the merge of CI: 586 of 586 unit tests passed; 1,438 integration tests passed, 0 failed and 15 skipped, all Windows only, of 1,453. On Windows, as the owner chose on 2026-12-22 and as .NET does there, a program without a usable standard output drops its output, and one without a standard input reads the end of it (ADR-0019). Before these merges, the code of the merge of steps 5 and 6 passed the full suite in trial merges, on Windows (44552f0) and on Linux (f2a544b and f7e2a23), with only the tests of the other system skipped; see "The merge of steps 5 and 6 into main" under "Results". CI ran the full suite on 997c0d4 (run 51094465546), which has these merges: it passed on Windows and failed on Linux; see the bullet on CI below.
- Hardening after the merge of steps 4, 7 and 8 of ADR-0015 (2026-12-21, on the branch `claude/linux-hardening-dd8794`, merged into `main` on 2026-12-22 in d88d12f): the review of that merge found that on Linux `-o` replaced an existing device, FIFO or socket, and that Linux test runs in the local image left core dumps on Windows. Now `-o` refuses an existing file that is not a regular file on both hosts, and `tools/linux/bootstrap.sh test` sets a core file size limit of 1 byte. On Linux, the review of step 9 had fixed the same defect on its own branch (T1 in its record); the merge kept the hardening's code and messages, and the tests of both. An independent review of the hardening found gaps on Windows, which are closed: named pipes behind IPC$ or a junction, the file of a Unix socket and the special files of WSL. Two findings of its two reviews wait for the owner; see "Decisions waiting for the owner". Nothing of the hardening after 7f97032 had run on Linux when this record was written, because Docker's Linux engine on this machine failed; see "Results".
- Local branches merged into `main` (2026-12-22): at the owner's request to merge every branch that can be merged, the Claude session on the owner's Windows computer merged the branches that existed only there into a copy of GitHub's `main` (b0590d4): local `main` with the merges of steps 5 and 6 (in 9af7224), the hardening (d88d12f), the corrections of both reviews of arrays of objects with ADR-0024 to ADR-0026 (c8b3bf3), and the proposals ADR-0021 (b9d6f97) and ADR-0020 (b3b7de2). On 2026-12-22 the owner asked to push them to GitHub's `main` once this record was committed. Full suite on Windows, on b3b7de2: 1,026 unit tests passed; 1,614 integration tests passed, 0 failed and 238 were skipped, all Linux only, of 1,852. When this record was written, none of these merges had run on Linux, and CI had not run on them; since then CI passed on both hosts on 5d22681 (the next bullet). See "Local branches merged into `main`" under "Results".
- CI on GitHub's `main`, 5d22681 (run 51232151251, 2026-12-23), passed on Windows and on Linux. It is the first green Linux run of `main`, the first full Linux run of the hardening and the first Linux run of the corrections of arrays of objects. Windows: 1,026 unit tests passed; 1,614 integration tests passed, 0 failed and 238 were skipped, of 1,852. Linux: 1,026 unit tests passed; 1,778 integration tests passed, 0 failed and 74 were skipped, of 1,852. Of the 74, 66 are for Windows only. The other 8 are Linux tests that did not run there: the 6 cases of `Linux_special_files_are_not_replaced` that make devices, because `mknod` needs root and the job runs as a normal user (ADR-0022), and `Live_objects_give_their_mappings_back` at O0 and O3, because of the runner's `vm.max_map_count`.
- The CI run before it, on b0590d4 (run 51108532964), passed on Windows and failed on Linux. Windows: 974 unit tests passed; 1,475 integration tests passed, 0 failed and 217 were skipped, of 1,692. Linux: 974 unit tests passed; 1,639 integration tests passed, 36 failed and 17 were skipped. The 36 are tests of the checked heap that expect a crash and did not finish within 60 seconds, as on 997c0d4. With the hardening's core file size limit of 1 byte, none of them failed on 5d22681.
- Blockers: none.

## Decisions waiting for the owner
No decision waits. On 2026-12-23 the owner asked a session to take every open decision, and [ADR-0029](decisions/ADR-0029-decisions-and-direction.md) has the answers and their reasons: to the list that stood here (CI's limits and the required check, the packages in the NuGet cache, the Native AOT compiler, `-o` on Windows and on Linux, the questions of both records of step 9, the ten decisions of ADR-0020 and the local tags), to the seven decisions of ADR-0028, and to the open questions of every ADR. The owner can change each of them.

What waits for the owner's hands, because a session cannot or should not do it (ADR-0029, section 5):
- Branch protection of `main`: require the checks `Windows x64` and `Linux x64`, so that `main` only moves to a commit that is green in CI. After WP-16: while the stack test fails now and then on Windows, a required check would stop merges at random.
- On the laptop: remove the seven packages 10.0.12 from the NuGet cache, push the tags `m8-start` and `m7-m8-staging` to GitHub as `archive/m8-start` and `archive/m7-m8-staging`, and install SDK 11 from the zip archive through `tools/windows/bootstrap.ps1`. A session on that computer may do these with ADR-0029 as its approval.
- CLAUDE.md: add docs/DIRECTION.md under "Read first", replace "Immediate action", which still describes M0 and M1, and decide whether a session may commit and push to its own `claude/*` branch without asking each time. The session of ADR-0029 did not change CLAUDE.md.
- Before a release: publishing, and a check that the name "SafeSharp" is free.

Decided on 2026-12-23 and not yet done, as work packages of docs/DIRECTION.md: LLVM from NuGet on every host (WP-02); the short STATUS and the log files (WP-04).

The owner delegated all decisions about the language on 2026-12-16. ADR-0001 to ADR-0003, ADR-0005 to ADR-0014 and ADR-0023 to ADR-0025 were accepted under that authority, and ADR-0021, ADR-0026 and ADR-0027 were proposed under it. On 2026-12-23, ADR-0029 accepted these three and ADR-0020, except its section 5 on unions with owners. All can be changed at any time. These are the ones that shape the language most:
- `in` protects everything behind a reference, not only the variable as in C# (ADR-0009).
- A possible `null` needs a proof or a `!`, where C# only warns. An object that leaves a field must be replaced before anything can see the gap (ADR-0014).
- Strings are only literals, and only ASCII can be read or written (ADR-0011).
- A type parameter has the constraint `unmanaged` and stands for values (ADR-0013), or no constraint and stands for anything; then a value of it moves, also when it is an `int` (ADR-0021).
- A method that returns an object from a field lends it instead of giving it away, and the compiler infers whether the loan is exclusive from what the caller does. A method with `in` can only lend for reading (ADR-0025).
- The library of .NET is replaced member by member, with the same results and failures. A loop over a dictionary has the order of .NET 10, which .NET does not document (ADR-0023, ADR-0024).

## Environment
Windows 11 Pro x64, 32 logical processors, 31 GB RAM. .NET SDK 10.0.401 when last reported; since step 3 of ADR-0020 the repository pins 11.0.101, which this laptop needs before its next run. rustc 1.92.0, used only as a judge in tests. Visual Studio 2026 with MSVC 14.51. LLVM 19.1.0 `opt` and `llc` come from a .NET SDK workload pack; there is no other LLVM or Clang installation. No global software was installed. Exact versions and hashes: `toolchain-lock.json`.

Local Linux (ADR-0015): the Docker image `safesharp-linux-dev`, built from `tools/linux/Dockerfile` on 2026-12-18. Ubuntu 24.04.5, .NET SDK 10.0.401, gcc 13.3.0, GNU ld 2.42, glibc 2.39; the base image is pinned by digest. In it, the Linux build of the same LLVM pack ran and linked a hand-written `Return42` as a PIE that exits with 42 at O0 and O3. On 2026-12-21 the full suite of the merge of steps 4, 7 and 8 ran in this image, in Docker with `--cpus=16`; see "Results". The image has no rustc, so every test that needs rustc fails there. In its containers on this machine, `core_pattern` is a pipe to `/wsl-capture-crash`, a setting of the WSL kernel that Docker uses, not of the image. The kernel ignores `ulimit -c 0` for such a pipe, and only a limit of exactly 1 byte stops it. `tools/linux/bootstrap.sh test` sets that limit with `prlimit` since the hardening, written on its branch on 2026-12-21 and merged into `main` on 2026-12-22 (d88d12f; ADR-0015, "Hardening after the merge of steps 4, 7 and 8"). Before, programs that ended with SIGSEGV left dumps on Windows, in `%LOCALAPPDATA%\Temp\wsl-crashes`. Since step 3 of ADR-0020 the Dockerfile adds SDK 11.0.101 on that base; nobody has built that version of the image yet.

Cloud: `tools/cloud/setup.sh` prepares a Claude Code cloud VM (Ubuntu 24.04). It installs the .NET SDK of `global.json`, checked against its SHA-512, and rustc 1.92.0 through rustup. The SDK was 10.0.401 until step 3 of ADR-0020 and is 11.0.101 since. On 2026-12-23 the Linux job of CI ran the script with 11.0.101, not as root: it installed the SDK into `~/.local/share/safesharp/dotnet-11.0.101`, which it does only after the SHA-512 matches, and rustc 1.92.0 through rustup. It runs as the setup script of a cloud environment, or from the SessionStart hook in `.claude/settings.json`, which does nothing outside the cloud. The environment must allow `builds.dotnet.microsoft.com`, which is not on the default allowlist. Tested on 2026-12-19 in the image `mcr.microsoft.com/dotnet/sdk:10.0.401-noble-amd64` with its own SDK hidden: the script installed the SDK, and the 547 unit tests passed on Linux. On 2026-12-21 it ran on a real cloud VM, as root, after `builds.dotnet.microsoft.com` was added to the environment's allowed hosts: it installed the SDK into `/opt/dotnet-10.0.401` and checked its SHA-512. rustc 1.92.0 was already the default there, so the rustup step did not run. Not tested: a run as root with 11.0.101.

Cloud VM of 2026-12-21: Ubuntu 24.04.5 LTS, kernel 6.18.44-fc-v3140, x86_64, 4 vCPU, 15 GiB RAM, no swap. `ulimit -s` 8192, `ulimit -c` 0, `core_pattern` `core`, `vm.max_map_count` 65530. gcc 13.3.0-6ubuntu2~24.04.1 (`x86_64-linux-gnu`), GNU ld 2.42, glibc 2.39-0ubuntu8.12, rustc 1.92.0, git 2.43.0, clang 18.1.3 (not used). Details: ADR-0015, "Implementation of steps 2 and 3".

CI ([ADR-0022](decisions/ADR-0022-continuous-integration.md), proposed on 2026-12-21 and merged into `main` on 2026-12-22): `.github/workflows/ci.yml` runs the full suite for every pushed branch and pull request on GitHub-hosted runners with 4 processors and 15 to 16 GiB, `windows-2025` (Visual Studio 2026 18.13, MSVC 14.52.37025) and `ubuntu-24.04`, with the pinned SDK, rustc and LLVM, each checked before use. On Windows LLVM comes from NuGet: another build of 10.0.12 than the laptop's workload pack, with other file hashes (`llvm.nuget` in `toolchain-lock.json`) but, by signtool, the same code. First runs: Windows 560 unit and 1,205 passed / 16 skipped integration tests, as on the laptop, in 28 minutes; Linux 560 unit and 692 passed / 522 failed / 7 skipped, as on the cloud VM, in 8 minutes. The Linux job has a limit of 30 minutes and the Windows job one of 60 (`timeout-minutes` in `ci.yml`). On `main`, CI ran on 997c0d4 (run 51094465546) and on b0590d4 (run 51108532964): Windows passed both times, and Linux failed both times, each time with 36 tests of the checked heap that did not finish within 60 seconds; see "Results" and "Known limits". On 997c0d4 the Linux job took 28.5 of its 30 minutes. When this record was written, CI had not run on the merges of the owner's Windows computer (9af7224 to b3b7de2); the owner asked on 2026-12-22 to push them. Since then CI passed on both hosts on 5d22681 (run 51232151251), which contains them.

Repository: public at https://github.com/abrahamFerga/safesharp since 2026-12-18, under the MIT license (`LICENSE`). Besides `main`, branches of work in progress are pushed. The merge of steps 4, 7 and 8 was pushed to `main` on GitHub on 2026-12-21, at the owner's request. Steps 2 to 5 of ADR-0015 were done on `claude/beautiful-clarke-cxjkqk`, step 6 on `claude/intelligent-planck-yk4hma` and step 7 on `claude/adoring-einstein-kr2mko`. Step 8 was done on the local branch `claude/adr15-step8-exit-status-4ab337`, which is not pushed. On 2026-12-22, at the owner's request, every pushed branch that could be merged was merged into `main`, among them `m7`, `m8` and `m7s3`; the branches were kept. The branches that had never been pushed were merged the same day, at the same request, by the Claude session on the owner's Windows computer, into a copy of GitHub's `main` at b0590d4, each in its own merge commit: local `main` with the merges of steps 5 and 6 (dca4036, merged in 9af7224); `claude/linux-hardening-dd8794` (b7e8004, in d88d12f), with output paths that are not regular files and a core file size limit of 1 byte for the tests; `claude/admiring-ardinghelli-73d404` (01b5733, in c8b3bf3), which holds the local heads of `m7`, `m8` and `m7s3` with the corrections of both reviews of arrays of objects and the new numbers ADR-0023 to ADR-0026; and the proposals ADR-0021 (4d2cdff, in b9d6f97) and ADR-0020 (12d7d5c, in b3b7de2). The merges of steps 5 and 6 made on that computer earlier on 2026-12-22 (fb975e5 and 12e7cdc) had not been pushed. `main` on GitHub merged the same branches separately, through the trial merges of the two branches of step 9 (bee3e4a and f7e2a23, c7ed99d and f2a544b), so fb975e5 and 12e7cdc joined this history only through 9af7224. On 2026-12-22 the owner asked to push them to GitHub's `main` once this record was committed.

## Completed
- M1: official C# compilation, allowlists, typed MIR with verifier, LLVM IR, native executables at O0 and O3, commands `check`, `emit-mir`, `emit-llvm` and `build`.
- M2: sealed classes with `int` and `bool` fields, moves, move checking on the control flow graph, insertion of every free, ownership rules in the MIR verifier.
- M3: `ref`, `ref readonly` and `in` references to `int` and `bool` variables and fields, loans that last until the end of a block or call, loan rules in the MIR verifier.
- M4: `int[]` with one owner, zero initialization, `Length`, checked indexing, references to elements, a defined end for programs that fail, and preliminary [benchmarks](benchmarks.md).
- M5: all numeric types, operators, conversions and loops, `switch`, structs, enums, members of classes and structs, generics, strings, console input and output, recursion, owners inside of owners, replacing and borrowing owners, references through references, and separate loans for different fields.
- M6: owners that can be `null`, proofs that there is an object before each use, moves out of fields and references, references that move on along lists and trees, and freeing structures of any size without recursion.
- M8: loans that end at their last use, methods and indexers that return references (`ref int First(ref int a, scoped ref int b)`), and lent objects: methods, properties and indexers that return an object that stays with its owner. Each method that lends is compiled in a version that lends for reading and one that lends for changes.
- M7, steps 1 and 2: a library written in the subset, compiled with the program and checked like it. `List<T>`, `Stack<T>`, `Queue<T>`, `Dictionary<K, V>`, `HashSet<T>` and `KeyValuePair<K, V>` for numbers, enums and structs, `foreach` over them, searching, sorting, and more of `Math`.
- M7, step 3, part 1: arrays of objects, such as `Node?[]` (ADR-0026). An element stays in its array: it is used in place, borrowed, lent to a variable, to a `foreach` loop or by a method, assigned, and taken out only by a method with a `ref` parameter that leaves `null`. Freeing an array frees its elements without recursion. Generic methods keep the `?` of the elements. The findings of its review, and of a second review of the corrections, are corrected (ed19c97 and 895f3f9, 2026-12-21, merged into `main` on 2026-12-22 in c8b3bf3), see Independent review.
- M7, step 3, part 2: owners as type arguments (ADR-0021, WP-11, 2026-12-23). `List<T>`, `Stack<T>`, `Queue<T>` and the values of `Dictionary<K, V>` can be objects, arrays and other collections; `list[i]`, `Peek()`, `map[key]` and loops lend an element, and `Pop`, `Dequeue`, `TryPop`, `TryDequeue` and `Remove(key, out var value)` give it away. Generic classes and methods without a constraint work for any type and are checked once. `T?`, and `out` for objects that can be `null`. Record: [log/2026-12-23-claude-amazing-thompson-g1kxn9.md](log/2026-12-23-claude-amazing-thompson-g1kxn9.md).
- The trial of ADR-0004 (2026-12-23): `ReferenceLiveness`, one analysis of the compiler, is written in SafeSharp in `examples/self-hosting` and gives the same results as the original. It is no step of ADR-0004.
- ADR-0001 to ADR-0015 and ADR-0019 to ADR-0026. ADR-0004 (self-hosting direction), ADR-0015 (Linux x64) and ADR-0019 (errors of reading and writing) were accepted by the owner, and ADR-0022 (CI) with its merge at the owner's request. ADR-0020 (C# 15 unions), ADR-0021 (owners as type arguments), ADR-0026 (arrays of objects) and ADR-0027 (strings created at run time) were proposals until 2026-12-23, when ADR-0029 accepted them, ADR-0020 without its section 5. Of ADR-0020 only step 3, the move of the pin, is done (WP-01, merged on 2026-12-23); ADR-0021 is implemented (WP-11, merged the same day), of ADR-0004 only a trial, and nothing of ADR-0027 or ADR-0028. ADR-0023 to ADR-0026 were ADR-0015 to ADR-0018 on the branches `m7`, `m8` and `m7s3` until 2026-12-21, when the local heads of those branches got the new numbers, so that no number means two ADRs: `main` has its own ADR-0015 (Linux x64 target). GitHub's older heads of those branches were merged into `main` first, on 2026-12-22, with the library as ADR-0023 and the other three still ADR-0016 to ADR-0018; the merge of the local heads the same day (c8b3bf3) gave those ADR-0024 to ADR-0026, and ADR-0016 to ADR-0018 are no longer used. Commit messages from before keep the old numbers.
- ADR-0015, steps 2 and 3 (2026-12-21, merged into `main` the same day): `NativeTarget` and the target as a parameter of the emitter, inline stack probes in every function of a Linux module, the bootstrap of LLVM for Linux (`tools/linux/bootstrap.sh`), discovery and linking with gcc on Linux, host names in the tests, an ELF reader, and the Linux checks of `GateTests`. Until step 4, the runtime failed closed on Linux.
- ADR-0015, step 4 (2026-12-21, merged into `main` the same day): `WriteLine` lowers to the MIR statement `write_line_end`, which the backend writes as `\r\n` on Windows and `\n` on Linux; the runtime on glibc (`write`, `read`, `poll`, `signal`, `__errno_location`, `calloc`, `free`, `_exit`), which repeats partial writes, waits on a full non-blocking output and ignores SIGPIPE; the host's line end in the tests of text, fixtures and failing programs; and `LinuxRuntimeTests` and `FixtureRuleTests`. Details and every difference from .NET: ADR-0015, "Implementation of step 4".
- ADR-0015, step 5 (2026-12-21, on the branch `claude/beautiful-clarke-cxjkqk`, merged into `main` on 2026-12-22): on Linux, `main` ignores SIGPIPE and runs the program on a thread with a stack of 64 MiB and a guard of 64 KiB (`pthread_attr_setstacksize`, `pthread_attr_setguardsize`, `pthread_create`, `pthread_join`), and returns its status; every failure of these calls ends with a message and 134. A program that allocates first calls `mallopt(M_ARENA_MAX, 1)`, so that the thread keeps the heap of the first thread. `HostTarget.StackExhaustion` (139 on Linux then; since step 9, SIGSEGV as the launcher reports it) in `StackTests`, and new `LinuxRuntimeTests` for the stack and the thread. Windows modules are unchanged. Details: ADR-0015, "Implementation of step 5".
- ADR-0015, step 6 (2026-12-21, on the branches `claude/admiring-cannon-p08icz` and `claude/intelligent-planck-yk4hma`, merged into `main` on 2026-12-22): `CheckedHeap` on `mmap`, so that the checked heap of the tests links and catches accesses after a free on Linux. Details: ADR-0015, "Implementation of step 6".
- ADR-0015, step 7 (2026-12-21, merged into `main` the same day): on Linux, `emit-mir`, `emit-llvm` and `build` refuse an output path whose existing file is the source, through `FileIdentity`, a P/Invoke of glibc's `stat` and `fstat` that is bound to the glibc the process has loaded; the Linux versions of the review regression tests; `HostTarget.Shell` and `FileIdentityTests`. Details: ADR-0015, "Implementation of step 7".
- ADR-0015, step 8 (2026-12-21, merged into `main` the same day): tests no longer expect exit statuses that Linux cannot report or would confuse with a signal. Five fixtures, the O3 review test, the random programs and `NestingTests` write their results; `negative_exit_code` is Windows-only through a `"platforms"` marker that the fixture loader honors; `ExitStatusTests` guards the rule.
- ADR-0015, step 9 (2026-12-22, on the branches `claude/adoring-einstein-kr2mko` and `claude/adr15-step9-random-tests`, merged into `main` the same day): an independent review of the Linux target and its fixes, among them a launcher through which every native program runs in the Linux tests, so that a program that a signal ended never passes as one that exited, and a CLI that refuses an existing output that is not a regular file (since the merge of the hardening on 2026-12-22, with the hardening's code; see below); and the random tests at scale. Records: `docs/reviews/adr-0015-step9-review.md` and `docs/reviews/adr-0015-step9-random-tests.md`. The random tests ran on Linux 44,000 programs about ownership, each also checked by rustc, 10,000 random programs and 4,000,000 random control flow graphs. They found no SafeSharp bug; the four failures were bugs in the test code, each fixed with a test. The branch of the random tests does not change `src`. Besides tests, it adds the fixture `m6/hold_while_reference_moves_on`, sentences of ADR-0014 on holds and rebound references, and a correction of docs/02-architecture.md: in the declaration of a reference, a `Hold` keeps its object as long as that reference, not only until the statement has used it. `claude/adr15-step9-random-tests` was pushed with the owner's approval after its record was written. The record's statements that its commits and the trial merge f2a544b are local are out of date: both are on GitHub, and in `main` since 2026-12-22. At the owner's answer to the first question of the review, every native program of the Linux tests runs through the launcher (`ProgramLauncher`), so that a test tells the runtime's exit with 134 from SIGABRT.
- ADR-0019 on Linux (2026-12-21, on the branch `claude/beautiful-clarke-cxjkqk`, after step 5, and merged into `main` with it on 2026-12-22): an error of writing other than `EPIPE`, a `write` of 0 bytes and a failed `poll` end the program with `cannot write the output` and 134; an error of reading other than `EINTR` ends it with `cannot read the input` and 134; an error while writing a failure message is ignored. Tests compare .NET and the native program at O0 and O3 in 7 cases on the real system, and run 16 scenarios on a fake system. Reviewed by a separate agent; its findings are corrected.
- ADR-0019 on Windows (2026-12-22, on the same branch, at the owner's choice of 2026-12-22, and merged into `main` with step 5 the same day): before the first write, `GetStdHandle` and a `WriteFile` of zero bytes decide whether the output is written or dropped, as .NET does; a missing standard input is the end of it; `_write` and `_read` errors other than a closed pipe end the program with a message and 134, read through `_get_doserrno`. After the independent review, a `_write` of fewer bytes than asked also ends the program, where .NET goes on, because the native program writes other pieces than .NET (946f17e). Unit tests, a fake system on Linux (`WindowsRuntimeOnLinuxTests`) and module checks; the owner's Windows session reported that the suite, with the 8 `WindowsRuntimeTests`, passed on 5b92f13.
- Hardening after the merge of steps 4, 7 and 8 of ADR-0015 (2026-12-21, on the branch `claude/linux-hardening-dd8794`, merged into `main` on 2026-12-22 in d88d12f): `emit-mir`, `emit-llvm` and `build` refuse an output path whose existing file is not a regular file, on both hosts, with SS300, for example "the output file '…' is a FIFO, not a regular file; -o must name a regular file or a path that does not exist". On Linux the type comes from the `stat` of step 7, which follows symbolic links. On Windows it comes from the spelling of the path, which knows devices, named pipes, IPC$ and mailslots, and then from the entry of the path in its folder, which `FileEntry`, a P/Invoke of `FindFirstFileExW`, reads without opening the file: a folder, the file of a Unix domain socket and the files that WSL makes for a FIFO and for devices. `tools/linux/bootstrap.sh test` sets a core file size limit of 1 byte with `prlimit`, so that crashing tests leave no dumps, and warns where the kernel ignores it. Details: ADR-0015, "Hardening after the merge of steps 4, 7 and 8".

## Results
### Local branches merged into `main` (2026-12-22)
At the owner's request to merge every branch that can be merged, the Claude session on the owner's Windows computer merged the branches that existed only on that computer into a copy of GitHub's `main` at b0590d4, one merge commit each, on 2026-12-22 (times -05:00):

| Merge | Time | Branch | Head | What it brings |
| --- | --- | --- | --- | --- |
| 9af7224 | 16:03 | local `main` | dca4036 | the merges of steps 5 and 6 made on this computer (fb975e5 and 12e7cdc), and the records of those merges and of the Windows runs of step 9 |
| d88d12f | 16:08 | `claude/linux-hardening-dd8794` | b7e8004 | 15 commits on 20dc7c4: output paths that are not regular files, and the core file size limit of 1 byte |
| c8b3bf3 | 16:18 | `claude/admiring-ardinghelli-73d404` | 01b5733 | 18 commits beyond b1301f3, the head of `m7s3` that `main` had merged: the corrections of both reviews of arrays of objects (ed19c97 and 895f3f9), one of which fixes a miscompilation, and ADR-0024 to ADR-0026 |
| b9d6f97 | 16:19 | `claude/adr21-owners-as-type-arguments-31b3c2` | 4d2cdff | ADR-0021, proposed; documents only |
| b3b7de2 | 16:20 | `claude/adr20-csharp15-unions-5ee58e` | 12d7d5c | ADR-0020, proposed and not accepted; documents only |

After these merges, every local branch and every branch on GitHub is contained in the history of b3b7de2 (checked with `git rev-list`). Besides the 5 merges, they bring 43 commits that were on no branch of GitHub when this record was written: local `main`, the hardening, the local heads of `m7`, `m8` and `m7s3` with the corrections of arrays of objects, and the proposals ADR-0020 and ADR-0021. Only the local tags of the staging history of M6 to M8 are not; see "Decisions waiting for the owner".

Conflicts and how they were resolved, as the merge messages record them:
- 9af7224: GitHub's `main` already held the code of fb975e5 and 12e7cdc, because the cloud session had merged the same branches. `HostTarget.cs` took GitHub's version, in which a program that signal N ended gives -N through the launcher; it replaces the 139 of dca4036. `src`, `tests`, `examples`, `.github`, `global.json` and `docs/toolchain-lock.json` are those of b0590d4; `tools/cloud/setup.sh` kept b0590d4's code and took dca4036's comments and its printed message.
- d88d12f: the review of step 9 had fixed the same Linux defect in another way. `CliApplication.cs`, `FileIdentity.cs` and `FileIdentityTests.cs` are the hardening's versions. They replace the review's `CheckOutput`, `FileIdentity.Describe` and `RegularFile`, which nothing in `src` or `tests` uses any more. `ReviewRegressionTests.cs` keeps every test of both sides; the review's three Linux tests of the output now expect the hardening's messages. `docs/diagnostics.md` took SS212 from `main` and SS300 from the hardening, and README.md took `main`'s Linux paragraph with the hardening's sentence on `prlimit`. The summary of `OutputPath.Check` was corrected.
- c8b3bf3: the code merged without conflicts. 12 files combine both sides, and the fixes of the cloud merge of M7 and M8 (b9574d1) are kept, among them the exit statuses 31, 71 and 40 of three fixtures, `return s & 127` in the generators, and the line ends in `StackTests` and `RandomLibraryTests`. In the documents, hunks that differed only in an ADR number took 01b5733's side. The references that `main` had added after b1301f3 were renumbered too.
- b9d6f97 and b3b7de2 change nothing outside `docs/`. The roadmap took item 1 from `main` and item 2 from the branch of ADR-0021. The repository (`global.json`, `docs/toolchain-lock.json`, `tools/cloud/setup.sh` and `ci.yml`) keeps SDK 10.0.401 until the owner decides on ADR-0020; the merge corrected ADR-0020 for what changed since it was written.
- In merges 1 to 4, the conflict hunks of this file took `main`'s side, and so did those of ADR-0015 in merges 1 and 2 and of README.md in merge 1. The facts of the other sides are ported after the merges, in this file and in the other documents.

Windows, targeted runs during the merges, Debug, on this computer:
- After d88d12f: `ReviewRegressionTests`, `FileEntryTests`, `FileIdentityTests` and `CliTests.Replaces_previous_output_on_success`: 131 passed, 0 failed and 61 skipped, all Linux only, of 192.
- After c8b3bf3: the unit tests, 1,026 passed of 1,026; and `ExitStatusTests`, `RandomOwnershipTests`, `StackTests`, `RandomLibraryTests` and `GateTests`: 41 passed, 0 failed and 2 skipped of 43.
- The build after d88d12f and after c8b3bf3 had 0 warnings and 0 errors.

Windows, the full suite of b3b7de2, in a clean worktree, Debug, on 16 of the 32 logical processors. Command:

~~~powershell
dotnet test SafeSharp.slnx --disable-build-servers --logger trx --results-directory <a folder outside the repository>
~~~

Result: 1,026 of 1,026 unit tests passed, in 2 minutes 59 seconds; 1,614 integration tests passed, 0 failed and 238 were skipped, of 1,852, in 14 minutes 17 seconds. The run took 14.8 minutes. All 238 skipped tests are Linux only, each with its reason; the largest groups are the checked heap on `mmap` (59), the Windows module run on Linux against a fake of the C runtime and kernel32 (27), the fake of functions of glibc (25) and the special files of Linux (18).

Not verified:
- Linux: none of these merges had run there when this record was written. Docker Desktop's Linux engine on this computer answers HTTP 500, so Linux evidence needs CI or a cloud VM, after a push, which the owner asked for on 2026-12-22. The hardening never had a full Linux run, and nothing of it after 7f97032 ran on Linux. The corrections of arrays of objects (ed19c97 and 895f3f9) never ran on Linux; the Linux run of b9574d1 below had the code of b1301f3.
- CI: it had not run since b0590d4. That the core file size limit of 1 byte ends its 36 timeouts on Linux is a hypothesis: the kernel skips a dump to a pipe at exactly that limit (fs/coredump.c), and CI's Linux job runs the tests through `tools/linux/bootstrap.sh test`, which sets it. Whether the Linux job then fits in its 30 minutes, with the tests that the hardening and the corrections of arrays of objects add to b0590d4, is not known. The runner differs from the cloud VM, for example in `core_pattern` and `vm.max_map_count` (see "CI on `main` before this merge" below). The hardening's Windows tests, which use files of Unix sockets, the reparse tags of WSL, a folder that cannot be listed and named pipes, have never run on `windows-2025`.

Added on 2026-12-23: CI ran on 5d22681 (run 51232151251) and passed on both hosts, the Linux job in 11 minutes 37 seconds and the Windows job in 30 minutes 49 seconds. This closes both points above, except for the 6 device cases of `Linux_special_files_are_not_replaced`, which need root and have still not run on Linux since the merge. The counts are at the top of this file.

### M7 and M8 merged into `main` (2026-12-22)
Merge commit b9574d1, of `main` with `m7s3` (M7 steps 1, 2 and 3a, and M8), on the cloud VM above, in a separate worktree. Command, with the SDK and rustc 1.92.0 on `PATH`:

```
tools/linux/bootstrap.sh test --logger trx --results-directory <folder>
```

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 974 | 0 | 0 |
| Integration | 1,677 | 0 | 15 |

The integration tests took 11 minutes 10 seconds, while an independent review used the same 4 processors. The 15 skipped tests are Windows-only, each with its reason: 8 `WindowsRuntimeTests`, 5 `ReviewRegressionTests`, 1 `CliTests` and the fixture `negative_exit_code`. Among the passing classes: `GateTests` 18 (the examples of `m1` to `m8`), `DifferentialFixtureTests` 266, `FailingFixtureTests` 107, `NegativeFixtureTests` 401, `RustOracleTests` 232, `CheckedHeapTests` 275, `RandomOwnershipTests` 9 (six kinds of programs against rustc), `RandomLibraryTests` 1 and `RandomMirTests` 20. The code was that of b9574d1 except two comments, which changed after the build.

A first run, before the last ports of the merge, had 5 failures: `ExitStatusTests` refused three fixtures of M7 and M8 that returned 131, 171 and 140, and the self-check of `NestedOwnerGenerator` from step 9 refused a statement of M8 that ends loans without writing anything. The merge changed these tests, and the run above is after the changes:
- `m7/object_array_element_taken` and `m7/object_array_elements_exchanged` write their result, 131 and 171, and return 31 and 71; `m8/returned_reference_from_parameter` returns 40 instead of 140. The Rust versions changed the same way. See the table of step 8 in ADR-0015.
- `LentObjectGenerator` and `ObjectArrayGenerator` write their result and return `result & 127`, as the other generators have since step 8.
- `NestedOwnerGenerator.Checked` lets a statement that writes nothing retire references; then exactly the loans that they held may end. It does not check `_broken`: a statement that writes nothing can still mark a reference whose loan it would have broken, which only means that the reference is used later and not retired. Verdicts are not affected.
- M8 changed the random draws of `NestedOwnerGenerator`, so seeds 4,182 and 4,680 of `Programs_that_failed_once_pass` no longer give the programs that failed in step 9. The bug they found is still guarded: the reviewer put back each of the three faults that step 9 fixed, and each time `The_nested_owner_generator_keeps_track_of_what_it_writes` failed.

The independent review of the merge found no blocker. Besides the points above, it found a reference to the library that still said ADR-0015 (corrected), and that `LlvmEmitter` writes the drop functions of arrays after `main`, which on Linux decides from the runtime functions in use which start functions to call. The drops of arrays use only `free`, so this is correct today, and it breaks silently if a drop ever needs one of those functions. Not changed.

Because the merge joined main's model of the heap in `RandomMirTests` with M8's ends of loans, `RandomMirTests` also ran on seeds 4,000 to 103,999, past those of the suite, on the code of b9574d1: 20 of 20 passed in 1,628 seconds.

```
SAFESHARP_MIR_SEED=4000 SAFESHARP_MIR_COUNT=100000 tests/SafeSharp.UnitTests/bin/Debug/net10.0/SafeSharp.UnitTests -class SafeSharp.UnitTests.RandomMirTests
```

Not run: Windows. CI runs the full suite on Windows for the push of `main`.

Added later on 2026-12-22: CI ran on b0590d4 (run 51108532964), whose code differs from b9574d1 only in one comment of `RandomOwnershipTests.cs`. Windows: 974 unit tests passed; 1,475 integration tests passed, 0 failed and 217 were skipped, of 1,692. Linux: 974 unit tests passed; 1,639 integration tests passed, 36 failed and 17 were skipped. As in the run below, the 36 failures are tests of `CheckedHeapTests` and `CheckedHeapLinuxTests` that expect a crash, and each ended with "did not finish within 60 seconds".

#### CI on `main` before this merge (997c0d4, run 51094465546)
The first run of CI on `main`, on the commit before this merge, on GitHub's `windows-2025` and `ubuntu-24.04`:

| Job | Unit | Integration passed | Failed | Skipped |
| --- | --- | --- | --- | --- |
| Windows x64 | 586 of 586 | 1,236 | 0 | 217 |
| Linux x64 | 586 of 586 | 1,400 | 36 | 17 |

The 217 skipped tests on Windows are those for Linux only. All 36 failures on Linux are tests of `CheckedHeapTests` and `CheckedHeapLinuxTests` that expect a program to crash, and each ended with "program.exe did not finish within 60 seconds". They pass on the cloud VM. The likely cause, not yet confirmed: the runner sends a crash to `systemd-coredump` through a pipe (`core_pattern` is `|/usr/lib/systemd/systemd-coredump ...`), for which the kernel ignores `ulimit -c 0`, and the checked heap reserves 1 TiB, part of which the dump then writes. The VM has `core_pattern` `core` and `ulimit -c 0`, so it writes no dump. The 2 more skips than on the VM are `Live_objects_give_their_mappings_back` at O0 and O3, which skips when `vm.max_map_count` is too large for its rounds. Not fixed in this merge. (Added later on 2026-12-22: the hardening, merged on the owner's Windows computer in d88d12f, makes the bootstrap set a core file size limit of exactly 1 byte, at which the kernel skips a dump to a pipe. Whether that ends these timeouts is not confirmed; see "Local branches merged into `main`" above.)

### The merge of steps 5 and 6 into main (2026-12-22)
Written on the owner's Windows computer, on local `main` (dca4036). The merge 9af7224 left this section and the next one out; they were put back after it on 2026-12-22.

The owner asked for both merges on 2026-12-21 at 22:08 -05:00 (2026-12-22, 03:08 UTC): "Merge them". Merge commit fb975e5 (2026-12-22, 07:46 -05:00) merges `claude/beautiful-clarke-cxjkqk` at ebad809, with step 5 and ADR-0019, into `main` at 30f9b74. Merge commit 12e7cdc (08:15 -05:00) then merges `claude/intelligent-planck-yk4hma` at 1fba8c9, with step 6. Their messages list the conflicts and how they were resolved. Three trial merges have the same code: for each, `git rev-parse` gives the same trees of `src`, `tests`, `tools`, `examples` and `SafeSharp.slnx` as for 12e7cdc. These are `src` 51eb689, `tests` cbb2484, `tools` 74103b8, `examples` a1dea66 and `SafeSharp.slnx` 2052bd5; the trials differ from 12e7cdc only in README.md and docs. No branch or tag holds 44552f0, nor 02cfa20, which is cited below.

| Trial | Made from | Where it is | Run on |
| --- | --- | --- | --- |
| 44552f0 | 30f9b74, then step 6 (1fba8c9), then step 5 (5b92f13) | a local commit, not on GitHub | Windows |
| f2a544b | 30f9b74, then step 6 (1fba8c9), then step 5 (5b92f13) | on GitHub, in the history of `claude/adr15-step9-random-tests` | Linux |
| f7e2a23 | 30f9b74, then step 6 (1fba8c9), then step 5 (ebad809) | on GitHub, in the history of `claude/adoring-einstein-kr2mko` | Linux |

Since 2026-12-22, f2a544b and f7e2a23 are also in the history of `main`, with the branches of step 9. 5b92f13 and ebad809 differ only in documentation. The commit that adds this record, dca4036, changes, outside the documentation, only comments and one printed message of `tools/cloud/setup.sh`.

Windows: the trial 44552f0, run by the session that made the merges, on the owner's Windows 11 Pro x64 machine, 2026-12-21 from 21:02 to 21:08 -05:00 (2026-12-22, 02:02 to 02:08 UTC). A clean detached checkout, on at most 16 of the 32 logical processors. Command:

~~~powershell
dotnet test SafeSharp.slnx --disable-build-servers --logger trx --results-directory <a folder outside the repository>
~~~

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 582 | 0 | 0 |
| Integration | 1,226 | 0 | 161 |

- The integration suite has 1,387 tests and took 5 min 27 s. Every skipped test has a reason that starts with "Linux only:". All 8 `WindowsRuntimeTests` passed.
- Test by test, the integration tests are those of the Windows runs of `main`'s code (02cfa20; 30f9b74 differs from it only in documentation, comments and a message of `tools/cloud/setup.sh`), of step 5 (5b92f13) and of step 6 (6816633) taken together, less 5 that step 5's branch removed: no test is missing or extra, and each has the outcome it had in the run it comes from. The 5 are old scenarios of `LinuxRuntimeTests` that ADR-0019 changed to expect a failure. The 582 unit tests are those of the run of 5b92f13, with the same outcomes.
- So the prediction of step 6's Windows run below holds: merged, its 51 tests add 2 passed and 49 skipped.

Linux: the trials f2a544b and f7e2a23 ran with `tools/linux/bootstrap.sh test` on Claude Code cloud VMs (Ubuntu 24.04.5 x64), on 2026-12-22 (UTC). This session did not observe them; the counts come from the records of step 9:
- f2a544b, by the cloud session of step 5: 582 unit tests passed; 1,372 passed, 0 failed and 15 skipped of 1,387 integration tests. Source: `docs/reviews/adr-0015-step9-random-tests.md` at 590361f, the lines "On f2a544b: 582" and "On f2a544b: 1,372, 0 and 15 of 1,387".
- f7e2a23, by the cloud session of the review of step 9: 582 unit tests passed, 0 failed, 0 skipped, in 59 s; 1,372 passed, 0 failed and 15 skipped of 1,387 integration tests, in 11 min 19 s. Source: `docs/reviews/adr-0015-step9-review.md` at e61de84, the row "Before the review" of the table under "Results of the full suite".
- The 15 skipped tests are Windows-only. Before the merge, the Linux runs of step 5's branch had 234 failures, each belonging to step 6 or step 8 (see the Linux records of step 5 and ADR-0019 below); none is left.
- The VMs have rustc, and the trials have step 6. So on f7e2a23, all 182 `RustOracleTests`, the 4 `RandomOwnershipTests` and all 225 `CheckedHeapTests` passed (the review's table per class). In the Linux run of the merge of steps 4, 7 and 8 below, which had neither, 182, 4 and 223 of them failed.

Found during the merges: step 5's test `Programs_that_allocate_need_no_address_space_beyond_their_stack_and_heap` in `LinuxRuntimeTests` expects the exit status 131 (a sum modulo 251), which step 8's rule refuses for fixtures: `ExitStatus.IsPortable` refuses 129 to 192. ADR-0015 records this ("Implementation of step 8", "The guard"). Since eb45e5b of the review of step 9, in `main` since 2026-12-22, the test also requires the launcher's report `exited 131`, so that SIGQUIT (128 + 3) cannot pass it.

Not done:
- The merge commits fb975e5 and 12e7cdc were not run themselves. 12e7cdc has the code of the trials; fb975e5 has step 5 without step 6, and its code was not run.
- No Linux run on this machine: Docker Desktop's Linux engine here answered every request with "500 Internal Server Error".
- None of the step 9 commits of the two branches is in `main`. (Both branches were merged into `main` later on 2026-12-22.)

### The two branches of step 9 of ADR-0015, on Windows x64 and Linux (2026-12-22)
Windows: run by the session that made the merges of steps 5 and 6, on the same machine and with the same command as the Windows run of the trial 44552f0 above: e61de84 from 07:38 to 07:45 -05:00, 590361f from 07:52 to 08:01 -05:00, and b02d2c8 from 09:13 to 09:20 -05:00. Neither branch was merged then. (Both were merged into `main` later on 2026-12-22: `main` reached 1996098 by fast-forward, and dbba9ec merged 952633e.)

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

### Hardening after the merge of steps 4, 7 and 8 of ADR-0015 (2026-12-21)
Branch `claude/linux-hardening-dd8794`, merged into `main` on 2026-12-22 in d88d12f. The last commit that changes code is 03d926e; the commit after it, b7e8004, changes only documentation. This section was written on the branch; the merge left it out, and it was put back on 2026-12-22. The runs below are of the branch, before the merge; for the merge, see "Local branches merged into `main`" above.

Windows: a clean detached clone of 03d926e, Debug, Windows 11 Pro x64, SDK 10.0.401, no `SAFESHARP_*` variables. It started when no other test run had been active for 60 seconds; the load was 9% at the start. 3.4 minutes in all. Command:

~~~powershell
dotnet test SafeSharp.slnx --disable-build-servers --logger trx --results-directory <a folder outside the repository>
~~~

| Suite | Time | Passed | Failed | Skipped |
| --- | --- | --- | --- | --- |
| Unit | 58 s | 575 | 0 | 0 |
| Integration | 3 min 13 s | 1,328 | 0 | 83 |

Predicted before the run: 575 unit tests pass, as on `main` of then, and there are 134 new integration tests, 1,411 in all. 113 of them run on Windows, in `ReviewRegressionTests` and the new `FileEntryTests`, and 21 apply to Linux only (20 in `ReviewRegressionTests` and 1 in `FileIdentityTests`), so 1,328 pass and 83 are skipped. These are the counts of the run, for each class as well: `ReviewRegressionTests` 124 passed and 44 skipped, `FileEntryTests` 6 passed, `FileIdentityTests` 6 skipped, and the other classes as on `main`. All 83 skipped tests apply to Linux only, each with a reason that starts with "Linux only".

The same command on 23c7a33, before the findings of the second review, in a clean clone with the load at 9%: 575 unit tests passed in 1 min 3 s, and 1,326 integration tests passed, 0 failed and 83 were skipped, of 1,409, in 3 min 55 s, also as predicted for each class. The 2 tests added after 23c7a33, in 822ccf0, run on Windows only.

Linux: not run. Docker's Linux engine on this machine answered every request with "500 Internal Server Error" (`docker ps`, `docker version`), while Docker Desktop and its WSL distribution were running; restarting it would stop the containers of other projects, which is the owner's decision. So neither the full suite through the new bootstrap nor the mutations planned for the final commit ran, and nothing after 7f97032 has run on Linux: not the move of glibc's resolver into `NativeLibraries` (5516625), not the block device 0:0 of the tests (81fa48f), not `FileEntryTests.Buffer_has_the_size_of_WIN32_FIND_DATAW`, which runs on both hosts, and not the warning of the bootstrap (23c7a33 and 03d926e). On 2026-12-22 that was still so, after the merge. Predicted for the local image, on the branch: 575 unit tests pass, and of the 1,411 integration tests 938 pass, 415 fail for the same reasons as on `main` of then (rustc, steps 5 and 6) and 58 are skipped. What did run on Linux, in the local image as root:
- 29846bf, the failing tests against the code before the change, with the bootstrap of then: the 18 cases of `Linux_special_files_are_not_replaced` and `Linux_output_type_is_checked_again_before_the_rename` failed; the 3 socket cases failed in the test's own setup, which 7f97032 corrected. This run, about 1.5 minutes at `--cpus=16`, overlapped a full Windows suite of another session that had started 2 minutes before, so for that time the test runs on this machine used more than half of its CPUs, against the owner's rule.
- 7f97032, by the first independent reviewer, at `--cpus=1`: `ReviewRegressionTests` and `FileIdentityTests`, 111 tests, 89 passed, 0 failed, 22 skipped (Windows only). Without the check of the type, all 20 new Linux tests failed for the intended reason; the other mutations are in ADR-0015, "Failing first, and mutations".
- Single programs that end with SIGSEGV, through `prlimit --core=1:1`: no dump in `%LOCALAPPDATA%\Temp\wsl-crashes`. With `ulimit -c 0`, a dump of 303,104 bytes; it was moved to the Recycle Bin. That folder held one file of another program, from before this work, and nothing else after every run of this work and of its reviewers.

Windows, targeted runs on the commits of the change: red runs at 29846bf, 7588130, 81fa48f and 822ccf0, each failing for the reason its tests name, and 17 mutations of the Windows code at 64d9d41, 5516625, 3a7f57b and 822ccf0, of which 16 were caught and one is equivalent on this build; details in ADR-0015, "Failing first, and mutations".

### Restored results of steps 5 and 6 and of ADR-0019
The six sections below, up to "Steps 4, 7 and 8 of ADR-0015 merged", were written on the branches of steps 5 and 6. The merges of those branches for the review of step 9 (f7e2a23 and bee3e4a) dropped them; they were put back unchanged on 2026-12-22, apart from notes marked "Added on 2026-12-22". Where they say that something is not merged, they describe the branch.

#### Linux x64, step 6 of ADR-0015: `CheckedHeap` on `mmap` (2026-12-21)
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
- On Windows, only this branch alone ran, see below. (Added on 2026-12-22: merged with steps 4 and 5, as the trial merge 44552f0, it passed the full suite there, with 161 Linux-only tests skipped; see "The merge of steps 5 and 6 into main" above.)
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
- Not run on Windows: this branch merged with step 4 or 5. Merged, the counts should be those of the other steps plus these 51 tests: 2 passed and 49 skipped. (Added on 2026-12-22: the trial merge 44552f0 confirmed this; see "The merge of steps 5 and 6 into main" above.)

#### Linux x64, ADR-0019 (2026-12-21)
Cloud VM above, commit 90b1bcb of the branch `claude/beautiful-clarke-cxjkqk`, in a clean checkout, with the same command as for step 4 below; the commit after it changes only documentation. It ran in 7 minutes 30 seconds.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 579 | 0 | 0 |
| Integration | 1,021 | 234 | 7 |

Compared test by test with the run of step 5: the same 234 tests fail, for the reasons given there (steps 6 and 8), and every class but `LinuxRuntimeTests` has the same outcomes. `LinuxRuntimeTests` has 40 tests, all passing: 7 cases of the real system are new (5 against .NET, 2 of the native program only), and the scenarios of the fake system went from 12 to 16, with 5 of the old ones expecting a failure now. The new unit test pins the functions that write and read. An earlier run on f871350, before the review, had 1,018 passed, the same 234 failed and 7 skipped of 1,259; f871350 has the code of faa675e, which follows the record of the Windows run of step 5 on the branch.

Checks outside the suite:
- The Windows module of every source in `tests/fixtures` and `examples`, emitted by the compiler of f871350, is identical byte for byte to that of step 5: 297 modules; the other 356 sources are rejected before emission, as before. The runtime has not changed since; the independent review found the same.
- The final tests, run against the runtime of step 5: the unit test and 14 of the 40 `LinuxRuntimeTests` fail, as they should.
- .NET 10.0.12 throws an `UnauthorizedAccessException` for a standard output or input opened in the wrong direction, and an `IOException` with the message of a sharing violation for an empty non-blocking input; these end with 134. With standard input closed it waits forever (ADR-0019).

#### ADR-0019 on Windows, checked on Linux (2026-12-22)
Cloud VM above, in clean checkouts, with the same command as for step 4 below.
- Commit 946f17e, after the review; it ran in 7 minutes 13 seconds. Unit: 582 passed, 0 failed, 0 skipped. Integration: 1,049 passed, 234 failed, 15 skipped of 1,298. Compared test by test with the run on c2e3122, the only changes are the 28 new `WindowsRuntimeOnLinuxTests`, which pass, and the new name of one `WindowsRuntimeTests` case, which is skipped here with a reason; the 234 failures are the same tests as on 90b1bcb.
- Commit c2e3122, before the review; 6 minutes 49 seconds. Unit: 582 passed, 0 failed, 0 skipped. Integration: 1,021 passed, 234 failed, 15 skipped of 1,270. The only changes from 90b1bcb were the 8 new `WindowsRuntimeTests`, skipped here.
- `WindowsRuntimeOnLinuxTests` failed only in the scenario of a short write before the change of 946f17e. Each of 20 mutations of the runtime made 1 to 22 of its 28 tests fail (list in ADR-0019).

Checks outside the suite, all on the cloud VM, on c2e3122 and again on 946f17e:
- The Linux modules of all 297 accepted sources in `examples` and `tests/fixtures` are identical to those of the commit before ADR-0019's part for Windows.
- Of the 297 Windows modules, the 109 of programs that write changed (4 of them also read), only in `write_bytes`, `read_input`, the new functions, their globals and the three declarations; the other 188 are identical. The 356 other sources are rejected, as before.
- All 297 Windows modules pass `opt -passes=verify`, `opt default<O3>` and `llc` at O0 and O3 into COFF objects. Nothing was linked: this needs MSVC's libraries, which are only on Windows.

#### Windows x64, ADR-0019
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

#### Linux x64, step 5 of ADR-0015 (2026-12-21)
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

#### Windows x64, step 5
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
- 186 need rustc, which the image does not have: the 182 of `RustOracleTests`, and the 4 of `RandomOwnershipTests`, which stop at the Rust oracle ("An error occurred trying to start process 'rustc'") before any program runs. So step 8's changes to `RandomOwnershipTests` have not run on Linux yet. (Added on 2026-12-22: all 4 passed on Linux in the trial merge f7e2a23, which has steps 5 and 6; see "The merge of steps 5 and 6 into main" above.) The same pieces do pass on Linux elsewhere: running a failing program in the managed host in `FailingFixtureTests`, and comparing a result that is written with `RandomProgramTests` and `NestingTests`. On a host with rustc, `RustOracleTests` would pass, as in the run of step 4, and `RandomOwnershipTests` would fail at the checked heap (step 6); predicted, not run.
- 224 for step 6: the 223 failures of `CheckedHeapTests` and `StackTests.Frees_every_object_of_deep_structures` fail when gcc links the checked heap. Its only undefined symbols are `_write`, `VirtualAlloc`, `VirtualFree`, `_ui64toa`, `ExitProcess` and `SetErrorMode` of Windows.
- 5 of `StackTests` for step 5: `Unlimited_recursion_ends_the_program` and `Unlimited_recursion_with_large_frames_ends_the_program`, at O0 and O3, end with 139 where they expect `0xC00000FD` of Windows; `Very_deep_recursion_works` at O0 ends with 139 where it expects 7.

None of the 6 failures that the run of step 4 gave to step 8 remains. The 7 skipped tests apply to Windows only, each with its reason: `negative_exit_code` in `DifferentialFixtureTests` ("negative_exit_code applies to windows only: …"), `Ignores_linker_options_injected_through_the_environment` in `CliTests`, and in `ReviewRegressionTests` the four cases of `Libraries_in_the_current_directory_are_not_linked` and `Source_cannot_be_overwritten_through_an_equivalent_path`. The run of step 4 also skipped 7, but its seventh was the timeout test, which runs on Linux since step 7.

What step 8 left to check on Linux (ADR-0015, "Implementation of step 8", now "Checked on Linux"):
- `negative_exit_code` is skipped with its reason, and does not run.
- The five changed fixtures pass in `DifferentialFixtureTests`, with `\n` as the line end of the output. Their Rust versions need rustc and did not run.
- `Optimization_level_3_runs_the_optimizer`, `RandomProgramTests`, all 54 `NestingTests` and all 5 `ExitStatusTests` pass.
- Not checked: `RandomOwnershipTests` and the cases of the five fixtures in `CheckedHeapTests`, which need rustc and step 6.

Predicted, not run: on a host with rustc 1.92.0, such as the cloud VM, 575 unit tests pass, and of the 1,277 integration tests 1,037 pass, 233 fail and 7 are skipped. That is 182 more passes in `RustOracleTests`; 228 of the failures belong to step 6 (223 in `CheckedHeapTests`, 4 in `RandomOwnershipTests` and 1 in `StackTests`) and 5 to step 5.

The 5 programs of `StackTests` that ended with SIGSEGV left 5 dumps of 8.2 to 12.3 MiB, 47 MiB in all, in `%LOCALAPPDATA%\Temp\wsl-crashes` on Windows, although the bootstrap sets `ulimit -c 0`. They were removed. Since the hardening (2026-12-21, merged into `main` on 2026-12-22) the bootstrap sets a limit of 1 byte instead; see "Hardening after the merge of steps 4, 7 and 8 of ADR-0015" above.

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

### Windows x64, M7 and M8 before the merge (2026-12-18 to 2026-12-21)
Command: `dotnet test SafeSharp.slnx`, Debug configuration, 2026-12-21, on commit 895f3f9 with M7 step 3a and the corrections of both of its reviews, about 7 minutes on 16 of the 32 logical processors. The commit after it, bcbc5ff, only records these results.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 987 | 0 | 0 |
| Integration | 1,465 | 0 | 0 |

Earlier full runs on Windows: 893 and 1,391 tests on 2026-12-18, on the copy with M7 and M8, and before the corrections of the third and of the second M8 review 891 and 1,391, and 883 and 1,380 tests, all passed. The run of 893 and 1,391 tests did not include arrays of objects: these are the counts of `m8` without step 3a (8ca5141, run again on 2026-12-21, see below), and b1301f3, with step 3a, has 935 and 1,439.

The ADRs of `claude/admiring-ardinghelli-73d404` got new numbers on 2026-12-21, which changed 56 lines of comments in `src` and `tests`, and the `expectedReason` of five fixtures, which no test compares. The same command passed before, on bcbc5ff, and after, on 3d86c4e, with the same counts: 987 unit and 1,465 integration tests, none failed or skipped, in about 7 and 6 minutes.

The local heads of the other branches got the new numbers the same day, and the same command passed on each before and after, with the same counts and none failed or skipped:
- `m7` (d66512a), which changed two comments in `src` and `tests`: on f501fdb and on d66512a, 732 unit and 1,291 integration tests, in about 5 minutes each.
- `m8` (4509a6d), which changed 35 lines of comments in `src` and `tests`: on 8ca5141 and on 4509a6d, 893 unit and 1,391 integration tests, in about 6 and 8 minutes.
- `m7s3` (a575f48), which changed 51 lines of comments in `src` and `tests`, and the `expectedReason` of five fixtures: on b1301f3 and on a575f48, 935 unit and 1,439 integration tests, in about 6 minutes each. b1301f3 is the head of `m7s3` that `main` merged in b9574d1.

The branch of ADR-0021, `claude/adr21-owners-as-type-arguments-31b3c2`, adds only documents to `m7s3`. On that branch the same command passed on 2026-12-21, after the renumbering, on 50c56d8, with 935 unit and 1,439 integration tests, none failed or skipped, in about 6 minutes. These are the counts of the run before it, on b1301f3, which outside `docs/` is the same tree as 20f4952, the first commit of ADR-0021. Outside `docs/`, 50c56d8 is the same tree as a575f48, the renumbering commit of `m7s3`. No project and no test of that branch reads `docs/`.

What the suites contain:
- **Gates:** the sixteen programs in `examples/`, unchanged, through `dotnet build` and natively at O0 and O3, with the same output and exit status. The executables have no CLR header, import only KERNEL32.dll and run with an empty environment.
- **Fixtures:** 269 programs compared across .NET, native O0 and native O3, and 409 programs that must be rejected with a given code and line. 109 programs must fail in the same way: the same output, then an exception on .NET, and the matching message and exit status 134 natively. The official compiler confirms which of them are valid C#.
- **Rust:** 241 of these fixtures have a hand-written Rust equivalent. rustc must accept it, or reject it for the matching reason. Three are marked as conservative: rustc accepts them, SafeSharp rejects them, and the ADRs explain why.
- **Memory:** every accepted fixture from M2 on runs on a checked heap that counts allocations and makes freed memory inaccessible.
- **Random tests:** each run generates 100 programs with every type, operator and statement, 360 programs about ownership in C# and Rust, 60 of them with lent objects and 60 with arrays of objects, 40 programs with collections, and 40,000 control flow graphs. Of the 12,000 graphs with owners that can be `null`, up to 40 of each 4,000 are too large for the exact model and not checked.
- **Stack:** deep recursion, programs that run out of stack, and freeing lists and trees with a million nodes and more.
- **Library:** the official compiler accepts the library with only two kinds of warnings, every public member has the signature of its .NET counterpart, and unsupported members are rejected for that reason.

Larger checks of M8, not part of the suite:
- **Random programs with lent objects:** 600 programs on the final version, seeds 2,000 to 2,599, and 400 on the version before the two reviews, judged by SafeSharp and rustc function by function. The accepted ones gave the same output on .NET and natively at O0 and O3, with no error on the checked heap. Of seeds 2,300 to 2,599, 103 were accepted, 4 failed in the same way as on .NET, and 193 were rejected in functions that rustc also rejects: 62 for a loan, 59 for a move and 72 for a rule about references. The suite runs 60 of them.
- **Injected faults:** 37 deliberate faults in the M8 code, one at a time: in the borrow analysis, the liveness of references, the MIR verifier, and the inference of lent objects, including one for each correction of the two reviews that changes which programs are accepted. The unit tests and the M8 fixtures noticed 35. The other two disable guards that no program reaches today: a `ref` variable can only move on to a part of what it refers to, which the validator checks first, and a part that is passed with `ref` already counts as a change of that part, while the lent object itself cannot be passed with `ref`.
- **Changed verdicts:** nine fixtures that were rejected because a loan lasted until the end of its block, or because a reference was returned, are now accepted. Six moved to the accepted M8 fixtures, and three generated ones were replaced there by smaller programs about the same rule. All of these have a Rust equivalent that rustc accepts.

Larger checks of M7, not part of the suite:
- **Random programs with collections:** 1,000 programs, seeds 1,000 to 1,999, on the final version. Each ran on .NET and natively at O0 and O3, on the checked heap and on the plain heap, with the same output, the same failure and no leak. All five outcomes occurred: a normal end and the four failures. The programs use every supported member, loops of all forms, keys of all supported kinds, and the failures of .NET, such as a missing key.
- **Injected faults:** 68 deliberate faults in the library and in how the compiler uses it, one at a time. The tests noticed 62. Four of the other six showed real gaps: no test assigned to a negative index of a list, none checked the threshold of `TrimExcess`, none searched a queue that continues at the start of its array, and none noticed a hash of structs that ignores all fields but the first. That hash shows in no output, because the order of a loop does not depend on hash values; it only puts more keys into one chain. Each of the four has a test now that notices it, a unit test that reads the MIR for the hash. The other two faults remove checks that cannot fail with the current library: that a property of the library has the same accessors as in .NET, and that a type comes from the assemblies that the library is compiled against.
- **Compile time:** the library is compiled and checked again in every compilation that uses it. On a quiet machine, `safesharp check` of a small program took 0.74 s without the library and 1.08 s with a `List<int>`, and `build` at O0 took 0.95 s and 1.31 s: the median wall time of five runs after one more, with the Release build. An earlier measurement on a busy machine gave 0.6 to 0.8 s more.
- **A correction:** step 1 was reported as passing all its tests. That run was made before the last change of step 1; at that change, the test that compiles the library with the official compiler failed because of warnings. The test was corrected in step 2.

### Windows x64, before ADR-0015 (2026-12-17 and 2026-12-18)
Command: `dotnet test SafeSharp.slnx`, Debug configuration, 2026-12-17, about 6 minutes on 16 of the 32 logical processors.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 547 | 0 | 0 |
| Integration | 1,200 | 0 | 0 |

The run directly before this one had one failure: the test of `--version` still expected `0.1.0-m5`. Only that test was changed in between.

On 2026-12-18 the same command ran on the merge of M6 into `main` (358b9c7), in 359 seconds on 16 of the 32 logical processors: 547 unit and 1,200 integration tests passed, none failed and none were skipped.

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
  - On Linux, as root, `-o` that names an existing special file replaces it. Found by reading, and confirmed by trying. It is older than the merge. (Added on 2026-12-22: corrected on Linux by the review of step 9, T1 in its record, and on both hosts on the branch `claude/linux-hardening-dd8794`, together with the dumps of crashing tests. Both are in `main` since the merges of 2026-12-22, the hardening in d88d12f, which kept the hardening's code; see the next entry and "Known limits".)
  - Not covered: a Linux host with rustc, so step 8's changes to `RandomOwnershipTests` have not run on Linux. (Added on 2026-12-22: with steps 5 and 6 merged, all 4 passed on Linux in the trial merge f7e2a23; see "The merge of steps 5 and 6 into main" in "Results".)
- The hardening after that merge (2026-12-21, on the branch `claude/linux-hardening-dd8794`, merged into `main` on 2026-12-22 in d88d12f): reviewed adversarially by a separate agent that had not written the change, read-only, on 20dc7c4..7f97032. On Linux it confirmed every claim, as root and as a user without root, in its own containers of the local image at `--cpus=1`: refusals with the exact message and nothing changed for FIFOs, devices, sockets, folders and links to them, the layout of `st_mode` on glibc 2.39, the failing tests without the check, the parsing of `prlimit` and the rules of the kernel for core dumps. On Windows, where a test host of another session ran the whole time, it used the compiler of 64d9d41. What it found, and what was done (details: ADR-0015, "Hardening after the merge of steps 4, 7 and 8", "Independent review"):
  - `\\localhost\IPC$\<name>` reaches a named pipe; the spelling did not know IPC$, and `Directory.Exists` connected to the pipe. IPC$ is now a share of pipes.
  - The files that WSL makes on a Windows folder for a FIFO and a character device, like the file of a Unix socket, were replaced with exit 0. All three, and the block device of WSL, are refused now, through the reparse tag of the folder entry. Its proposal to refuse every reparse point except links was not taken, because the files of OneDrive and of compression are reparse points too.
  - Through a junction to `\??\pipe\`, `Directory.Exists` connected to the pipe behind it. The check reads the entry from the folder with `FindFirstFileExW` instead, which connects to nothing.
  - Paths below `\\?\GLOBALROOT\Device\HarddiskVolume3\` and `\\.\HarddiskVolume3\` were refused as "a device". They are paths now.
  - A `core_pattern` that names a socket ignores the limit of 1 byte in the mainline kernel; the bootstrap warns.
  - The pipe test could miss a late connection, and the block device of the Linux tests had the numbers of `/dev/loop0`. Both corrected.
  - On Linux as root, `-o /dev/stdout` with the standard output redirected to a file replaces `/dev/stdout` and exits with 0. Older than the change and outside its rule; left for the owner, see "Decisions waiting for the owner".
  - Older than the change and recorded in ADR-0015: messages about the temporary file for `/proc/self/fd/1` and for a bind mount on Linux. An alternate data stream as output, which left an empty file behind on Windows, is refused now.
  - A second separate agent reviewed 7f97032..23c7a33 on Windows, in its own clone, because Docker's Linux engine had failed. It found no blocker, nothing that connected to a named pipe and no regular file that was refused, with about 60 spellings of the path, and the command run on special files, streams, short names, long paths, case-sensitive folders and compressed files. What it found, and what was done:
    - A folder where the user may add files but not list them is refused now, because `FindFirstFileExW` lists the folder; 7f97032 wrote the output there. It stays refused, since without the folder entry a socket there would be replaced, but the message names the right and the folder. Whether to allow it is the owner's decision.
    - The binding of kernel32 to the system folder changed nothing observable: a `kernel32.dll` planted next to the compiler was not used without it either, or the runtime loaded it before the compiler ran. ADR-0015 and the comments no longer claim more; a test now fails without the binding.
    - Recorded in ADR-0015: a special file under a second name, a hard link whose folder entry is not current, is replaced; a drive letter redefined to the namespace of pipes; and the message for the root of a volume spelled through `GLOBALROOT`. The prefix `\\?\` and the bootstrap's warning about `@` are now described precisely.
    - One of its probes read the administrative share C$ through `\\localhost\C$\`, which used the administrator membership of the account; nothing was written. Two stray files appeared in the working tree of this work while it ran, one of them holding the path of one of its scripts; both were moved to the Recycle Bin.
    - Not covered: Linux, network shares other than IPC$, files that WSL itself makes, file symbolic links and a standard account.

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
- ADR-0015, step 6 (2026-12-21): see "Independent review" under "Implementation of step 6" in ADR-0015.
- ADR-0015, step 9 (2026-12-22): reviewed in a cloud session on `claude/adoring-einstein-kr2mko`, on f7e2a23, a trial merge whose code is that of `main` after the merges of steps 5 and 6 (see "The merge of steps 5 and 6 into main" in "Results"). Four agents that had not written the code looked at the runtime on glibc, the checked heap on `mmap`, the toolchain and the command line on Linux, and planted bugs; four more reviewed the fixes (reviews 1 to 4 of its record). Record: `docs/reviews/adr-0015-step9-review.md`. The branch, with its fixes, was merged into `main` on 2026-12-22. What it found in the code of the merge of steps 5 and 6:
  - Two defects, both fixed on its branch. On Linux, `-o` replaced an existing output that is not a regular file (T1 in its record); since the merge of the hardening on 2026-12-22, `main` refuses such outputs with the hardening's code. And `tools/cloud/setup.sh` could report libicu as missing although it was installed, because under `pipefail` `ldconfig -p` could die of SIGPIPE when `grep -q` stopped at its first match; as root it then ran `apt-get` (T3).
  - Thirteen test gaps, all closed on its branch, among them: no test or fixture wrote a string of 256 characters or more in one call, on either host; the tests accepted SIGABRT where the runtime must end with 134 itself (ADR-0015, "The guard"); the path of a `mallopt` that refuses never ran; seven of the eight checks of the checked heap's `free` never ran. Comments of `CheckedHeap.cs` claimed more than the heap checks; they were corrected.
  - Mutations: of 56 mutants of the Linux runtime, the emitter and step 8's guard, the tests that the review ran killed 48. `abort()` and `exit()` in place of `_exit(134)` were caught only by the check of the declarations, and the second is equivalent; glibc's `free` aborting was caught, but not by the test of a closed standard error; a guard of size 0 was caught only by the fake thread functions. 4 survived: SIGPIPE ignored only by programs that write standard output, two mutants of the chunks of `safesharp_write_text`, and the result of `mallopt` ignored. The new tests of the branch kill all 4 (M-F2, M-F3 and M-F5 in its record). The record does not name the tests it ran. They cannot have included `main`'s unit tests of the emitter, which compare the text that five of these mutants change (found by reading, not run): both replacements of `_exit(134)`, the guard, the call that ignores SIGPIPE in programs that write nothing, and the check of `mallopt`'s result.
  - Notes, not changed: overlayfs (see "Known limits"); SIGTERM or SIGINT during `build` leave the temporary file and an orphaned gcc; an output name within 37 bytes of `NAME_MAX` fails with a message that names the temporary file; `tools/linux/bootstrap.sh` follows `CDPATH`, ignores an unknown argument, and two runs at once share its `.partial` download. The record has more.
  - The owner's answer to its first question (2026-12-22): on Linux, every native program of the tests runs through the launcher, with `--report` wherever a status above 128 is expected. Through `NativeProgram.Run`, a program that signal N ended gets the exit code -N, which no exit status can be, and SIGKILL fails the test. With `abort()` planted after the failure message, `TextTests`, `FailingFixtureTests`, `CheckedHeapTests` and `RandomOwnershipTests` failed no test before this change and 96 after it. Four more agents reviewed this change (reviews 5 to 8 of the record) and approved it with notes; four notes of review 8, on messages and comments, stay open. Its questions 2 to 7 to the owner are open; see "Decisions waiting for the owner".
  - Not covered by the review: runs without root, the front end, MIR and the ownership analysis. It did not run on Windows; the session that made the merges of steps 5 and 6 has run e61de84 and b02d2c8 there since (see "The two branches of step 9 of ADR-0015" in "Results").

- M7, steps 1 and 2: reviewed by a separate agent that had not written the code, with 100 hand-written programs, 384 random programs of its own generator and 80 mutants of the M7 examples and fixtures. Every accepted program did the same as on .NET at O0 and O3, on the checked heap without leaks, except one mutant of the Life example that was not compared: it ran for more than 60 seconds on .NET. It found no miscompilation, but two internal compiler errors (SS900), both corrected:
  - A nested deconstruction in a `foreach` loop, such as `foreach (var (k, (a, b)) in map)`. It is now rejected with SS100.
  - A program that declares a type or method with the full name of one in the library, such as `System.Math.Min(long, long)`, and uses both. MIR names are now unique, and a fixture compares such a program with .NET.
  - It also found keys that all fell into one chain of the hash table, three statements in the documents that were wrong or incomplete, three confusing messages and an incomplete one. All were corrected. Unchanged, because it rated them as minor or understandable: the message for `nameof(List<int>.Count)`, rejected as an unsupported invocation, the message for `foreach ((int k, int v) in map)`, and conservative rejections such as `d[d[1]] = d[2]++;`.
  - Not covered: programs that read input, running out of memory, the LLVM IR, performance, and most of M0 to M6.
  - The same agent checked the corrections in a second round and could not break them: 97 earlier hand-written programs (51 accepted, all like .NET, 46 rejected, none with an internal error, where 8 had one before), 5 minimal reproductions, 7 new programs, 372 random programs and 104 mutants. One new program and one mutant ran for more than 60 seconds on .NET and were not compared. It also printed the MIR of 582 programs: only the 9 that declare names of the library contain a renamed type or method.
  - It found one weakness of a test: the random test of collections required every outcome in any 40 programs, and seeds 1,960 to 1,999 never throw `ArgumentException`. The test now requires every outcome for its default seeds and for 400 programs or more.

- M8: reviewed by a separate agent that had not written the code, with 100 programs of its own. It found no access to freed memory, no wrongly accepted program and no miscompilation; every accepted program gave the same output at O0, at O3 and on .NET, and the checked heap balanced wherever it ran. All defects were in the inference of lent objects:
  - Four internal compiler errors: a `ref` variable bound to a part of a lent object, and `++` or `--` on an indexer or computed property of one.
  - Five wrong rejections, among them a `ref` variable that walks a list from an `in` parameter and a walker that changes the nodes it passes.
  - Three misleading messages, and a statement in ADR-0025 that the MIR verifier checks more than it does.
  - All were corrected, except `n = n.Following()` for a variable with a lent object: it stays rejected and is documented as a difference from Rust, with a conservative fixture. The ADR now says which part of the guarantee rests on the frontend.
  - A second agent checked the corrections with 154 new programs: 58 accepted, all like .NET at O0 and O3 and balanced on the checked heap, and 82 rejected for the intended reason, 25 of them attempts at unsafe code. It found no unsafe program and no miscompilation, but 7 internal compiler errors and 7 wrong rejections from two defects: an increment of a property ignored that the getter is called too, which a correction of the first round had introduced, and a walker that starts at a lent object was borrowed for reading in the version that lends for changes. It also found that `is not null` did not count as a comparison with `null` in a walker, a message about a moved part, and three sentences of ADR-0025 that said too much. All were corrected, and three more conservative rejections it named are now listed in ADR-0025.
  - The same agent checked these corrections in a third round: the 154 programs again (72 accepted, all like .NET, and 82 rejected as intended), the 19 earlier reproductions and 35 new programs aimed at the corrections. It found no unsafe program, no miscompilation and no internal error. A conditional in the object of which a variable with a lent object takes a part (`n = (b ? n : m)!.Next`) gave SS210 instead of SS100, and the new message named a call where the source has a property or an indexer. Both were corrected. Two Rust fixtures that did more than their C# programs were reduced to exact equivalents. Unchanged, because it is older than M8: `n = b ? null : null;` is rejected with a confusing message about a conversion from `Node?` to `Node?`.
  - Not covered: Linux, the LLVM IR, `switch` statements, `do` and `goto` together with lent objects, programs with several files, and most generic methods that lend.

- M7, step 3a: the first version (commits 9a12de1 and 0b1c273) was reviewed by a separate agent that had not written the code. It reported three problems on 2026-12-18, which were checked again with the compiler on 2026-12-21, confirmed, and corrected in ed19c97, each with a test that failed for the reported reason first. ed19c97 is on the branch `claude/admiring-ardinghelli-73d404`, which starts at `m7s3` (b1301f3) and was merged into `main` on 2026-12-22 (c8b3bf3). ADR-0026, section "Review of the first version", has the details.
  - A miscompilation: an operand that replaces an element after C# has loaded the object in it, such as `a[0]!.Value += Renew(ref a[0]);`. The rule that keeps such an object in its place compared elements by their index locals, and every index has a local of its own. Six programs of the review were accepted and gave other results than .NET at O0 and O3; none accessed freed memory. The rule now counts any two elements of an array as the same, in the borrow analysis and in the MIR verifier, so `a[0]!.Next = Take(ref a[1]);` is rejected too (see Known limits). With the old rule put back, 20 of 120 random programs fail; the random programs now plan this mistake.
  - An internal compiler error (SS900) for a change through the result of a method that returns `ref readonly`, such as `View(ref a)[0]!.Value++`, also in a `foreach` loop over it. It is older than step 3a: `View(ref b).Value++` failed in the same way. It is now SS209 and names the call.
  - Misleading messages. `_ = a[0];` was rejected as taking the element out; in fact every discard moved its owner, so `_ = x; x.Value = 1;` was rejected as a use after a move. A discard, and a call whose result is not used, now only load the value, as in C#. `ref Item r = ref a[0]!;` recommended the `!` that it already had; the message now explains that C# does not check for `null` when it takes a reference.
  - A second agent, which had not written the corrections, reviewed them with 50 programs of its own, at O0 and O3 and on .NET. Every accepted program did the same as on .NET; it found no miscompilation and no unsafe program. It confirmed the three corrections, and found five more defects, all confirmed and corrected with tests first, in 895f3f9 on the same branch (ADR-0026, section "Review of the corrections"):
    - Wrong rejections: the inference of exclusive loans still treated a discard as a move, so a method with `_ = Next;` counted as changing its object (SS209 through `in`, SS202 in `x.Next!.Value += x.Peek();`).
    - An internal compiler error (SS900) and wrong rejections, older than step 3a: `s.At(0)!.Prop += Renew(ref y);`, where the getter of `Prop` changes its object. The hold of the object conflicted with the getter, which cannot replace it.
    - Three misleading messages: SS202 named the indexes where they play no part, SS212 recommended a comparison for the result of a call, and a discarded conditional expression such as `_ = c ? a[0] : a[1];` still moved its values. The last one is now accepted and only loads, as a discard does. SS209 for a `ref readonly` result of a method with `in` now says to change both.
    - After the corrections, the seven programs that were wrongly rejected are accepted and give the same output as .NET at O0 and O3, and the other 43 programs kept their verdicts. Of the 33 accepted ones, 24 end normally with the same output, and 9 fail in the same way as on .NET.
  - Not covered by the second review: the unit tests, random programs and the checked heap, which it was not allowed to run; hand-written MIR for the verifier; Linux.

## Known limits
- On Windows, `StackTests.Unlimited_recursion_ends_the_program` fails now and then in CI, at levels 0 and 3 together: a program that recurses without end stops with `0xC0000005` (access violation) instead of `0xC00000FD` (stack overflow). Seen on 2026-12-23 in two of the twelve Windows jobs of CI that had finished by 07:40 UTC (51252086385 and 51258137430), on the same runner image, also with the code of `main` before the move of the pin; it passed in the other ten. The program ends in both cases and writes nothing after `start`, but the status is the evidence that the guard page of the stack was reached first, and the cause is not known. WP-16 of docs/DIRECTION.md; ADR-0029, section 1. It passed on runners with AVX-512 (51260190150, an Intel Xeon Platinum 8573C) and without (51271118698, an AMD EPYC 7763), so that processor feature does not decide it by itself (ADR-0020, "Step 3 as carried out"). Since 2026-12-23, every Windows program keeps 20 KB of its stack for handling the overflow, which removed this wrong status for programs with frames just under one page (130 of 360 runs before, 0 of 360 after, on the laptop). The two failures of CI were never reproduced, so WP-16 stays open until the test has passed 50 times in a row on the Windows runner.
- On Windows, a program that fails with a message in the last few KB of its stack can end with `0xC00000FD` or `0xC0000005` instead of 134, after the right message (ADR-0010, "Failing with almost no stack left").
- Two targets: Windows x64, and Linux x64 with all nine steps of ADR-0015 in `main` since 2026-12-22; the records of step 9 have open questions. M7 and M8 were built on Windows and first ran on Linux with their merge on 2026-12-22 (b9574d1). The merges of 2026-12-22 on the owner's Windows computer, with the hardening (d88d12f) and the corrections of both reviews of arrays of objects (ed19c97 and 895f3f9, merged in c8b3bf3), had not run on Linux when this record was written: the Linux run of b9574d1 had the code of b1301f3, without the corrections. The library and the examples are the same in b9574d1 and in b3b7de2. On Linux, stack exhaustion and invalid accesses both end with SIGSEGV, and exit statuses have 8 bits.
- An error of reading or writing, other than a closed pipe, ends a native program with a message and 134, where .NET throws an exception and also ends with 134 (ADR-0019). The bytes written before the error can differ from those of .NET, and on Windows a write of fewer bytes than asked ends the program, where .NET goes on; see ADR-0019. On Linux, a `write` of 0 bytes and a `poll` that fails other than with `EINTR` also end the program with a message and 134, where .NET writes again (ADR-0019).
- CI's Linux job runs as a normal user, so the 6 cases of `Linux_special_files_are_not_replaced` that make devices with `mknod` are skipped there; they need a run as root, on the cloud VM or in the local image. `Live_objects_give_their_mappings_back` is skipped there too, at O0 and O3. CI failed on Linux on 997c0d4 and b0590d4, where 36 crash tests of the checked heap did not finish within 60 seconds. It passes since 5d22681 (run 51232151251), the first run with the core file size limit of 1 byte that the hardening sets in `tools/linux/bootstrap.sh test`. That fits the supposed cause, a dump piped to `systemd-coredump`, but no run has isolated it.
- The checks of the output path, the identity on Linux (ADR-0015, step 7) and the type on both hosts, do not see a change of the path between their last check and the rename. On overlayfs, the identity check does not recognize a source in the upper layer and the same file seen through the merged view as one file; found by the independent review of step 9, not changed.
- `-o` must name a regular file or a path that does not exist. A device, a FIFO or named pipe, a socket or a folder is refused with SS300, on Linux also behind a symbolic link; writing into such a file in place, such as a FIFO that another program reads, is not supported. On Windows, a file link at the end of the path is not followed, and special files are known by four reparse tags, those of a Unix socket and of the FIFOs and devices of WSL; a special file with another tag, such as the special files of NFS, would be replaced. A folder link into the namespace of named pipes in the middle of the path is not refused, but nothing connects to the pipe. A special file under a second name, a hard link made before the file became special, is replaced, because NTFS updates the folder entry of that name only when the file is opened through it. And since the check reads the folder entry, a folder where the user may add files but not list them is refused; before the hardening was merged on 2026-12-22, `main` wrote the output there. Until 2026-12-22, `main` replaced such a path on Linux as root with a regular file that held the output. See ADR-0015, "Hardening after the merge of steps 4, 7 and 8".
- On Linux, `-o` with a symbolic link to a regular file that is not the source replaces the link with a regular file, and as root `-o /dev/stdout`, while the standard output is redirected to a regular file, replaces the link `/dev/stdout` with the output and exits with 0. Decided on 2026-12-23 (ADR-0029, 2.9): the rule stays, and `-o -` writes `emit-mir` and `emit-llvm` to the standard output, so that nobody needs `/dev/stdout`. On Windows, a standard output that is closed drops the text of `-o -`, and the command exits with 0. Work on the output path ends there (ADR-0029, direction 1).
- Since step 7 of ADR-0015, `emit-mir`, `emit-llvm` and `build` fail with SS300 on hosts other than Windows and Linux x64. On Linux they need glibc 2.33 or later; older glibc, such as Ubuntu 20.04, Debian 11 or RHEL 8, fails closed with SS300. Since step 5, `build` needs glibc 2.34 or later: every Linux program calls `pthread_create`, `pthread_join`, `pthread_attr_setstacksize` and `pthread_attr_setguardsize`, which glibc has in `libc.so.6` since 2.34 (ADR-0015, "Stack"), and the link adds no `-lpthread`. With glibc 2.33 the link is expected to fail; not tried.
- `negative_exit_code` runs on Windows only, because Linux cannot report the status -1 (ADR-0015, step 8). On Linux no test compares a result outside 0 to 255 through the exit status; random programs and `NestingTests` compare their results through the output.
- In the local image, `tools/linux/bootstrap.sh test` sets a core file size limit of 1 byte since the merge of the hardening on 2026-12-22 (d88d12f; written on its branch on 2026-12-21), which stops the pipe of `core_pattern` to `/wsl-capture-crash`; `ulimit -c 0` did not, and the run of the merge of steps 4, 7 and 8 left 5 dumps, 47 MiB in all. Checked on this machine with single programs that end with SIGSEGV, by the session of the hardening and by its reviewer: no dump. No full Linux run through the bootstrap with the limit of 1 byte, with the crashing programs of `StackTests` and of the checked heap, had been made when this record was written: Docker's engine failed on this machine, and CI had not run since the merge. GitHub's runner pipes its dumps to `systemd-coredump`; the limit of 1 byte should stop them by the same rule of the kernel, but this is not confirmed. On the cloud VM, whose `core_pattern` is `core`, the limit of 1 byte was not tried. A `core_pattern` that names a socket (`@…`, newer kernels) ignores the limit; the bootstrap warns. A test run without the bootstrap, or a native program started by hand, still leaves a dump in `%LOCALAPPDATA%\Temp\wsl-crashes` when it crashes.
- No sanitizer builds; the available LLVM tools do not include the runtimes. The checked heap covers heap memory only, not the stack.
- rustc checks translated programs. The upstream Rust test suite is not used, because it would have to be downloaded.
- Passing tests are evidence, not proof. There is no claim of soundness, safety or performance. The benchmarks are preliminary and were measured with M4.
- The Roslyn frontend, LLVM, the C runtime and the linker are trusted.
- Analysis time and code size can grow faster than the source, for example with many early returns while many owners are live (ADR-0005).
- A failing program (wrong index, division by zero, negative length, out of memory) ends with exit status 134 and a message natively, while .NET throws an exception. Nothing is freed after a failure.
- Reading or writing a character outside of ASCII fails natively, but not on .NET (ADR-0011).
- Output is not buffered, so programs that write a lot are slow.
- `build --opt 3` takes minutes for a method that creates more than about a thousand strings, and ends with SS300 (timeout) for several thousand. `--opt 0` works, and so does a method for each part.
- A call in an interpolated string ends the proofs about `null` for the parts after it (SS212); `!` helps.
- Input that is typed into a terminal and ended with Ctrl-D in the middle of a line can give other lines than on .NET (ADR-0033).
- A FIFO whose name ends in `.cs`, named on the command line or in a source folder, makes the compiler wait for a writer.
- `Last = Pop();` and `c.Last = c.Pop();` are rejected (SS202) if `Pop` can replace an object inside of its own object, for example the first node of a list. The compiler does not see that the object itself stays where it is. A variable helps: `int x = Pop(); Last = x;`.
- A moved variable that can be `null` stays moved, also if a comparison shows that the moved value was `null`. The same holds for the fields of an object in its constructor (ADR-0014).
- The checked heap of the tests is limited to 200,000 objects for each program. On Linux, each live object also needs two of the mappings that `vm.max_map_count` allows. At 65,530, as on the cloud VMs, at most 32,751 objects can be live at once; a program that keeps more live ends with 125 (ADR-0015, "Implementation of step 6", "`vm.max_map_count`").
- Proofs about `null` are local to a method and follow only direct comparisons. A comparison that is stored in a `bool` variable proves nothing.
- Loans end at the last use of their reference, but a loan of a part that was named through a reference stays until its own reference ends. Some programs that rustc accepts are rejected, see "Differences from Rust" in ADR-0025.
- A variable with a lent object can only move on to a part of that object through a field. `n = n.Following()`, `n = other.First()` and `n = null` are rejected, where Rust accepts them.
- A method that lends is compiled twice, once for reading and once for changes, so its code is larger.
- After C# has loaded the object in an element, nothing in the rest of the assignment, the arguments or the index may replace any element of that array, whatever its index (SS202, ADR-0026): `a[0]!.Next = Take(ref a[1]);` is rejected, although .NET runs it correctly. A variable helps: `var t = Take(ref a[1]); a[0]!.Next = t;`.
- A comparison with `null` proves nothing about an element, because every access evaluates the index again. An element is used with `a[i]!`, and `ref Node r = ref a[i]!;` is rejected; `ref Node? r = ref a[i];` works.
- Types that grow can still use up the memory of the compiler or take minutes where no limit counts them together, or where the official compiler itself needs that much, see ADR-0021, "The limits for growing types". That ends with SS900 or not at all, never with a wrong program.
- Collections hold values, strings, objects, arrays and other collections. Keys, and the elements of a `HashSet`, are integers, `bool`, `char`, strings, enums and structs of these. `Sort` needs numbers that are not floating-point, `bool`, `char` or enums. `Contains`, `IndexOf`, `LastIndexOf`, `Remove(item)`, `ToArray`, `TryPeek`, `TryGetValue` and a loop over pairs with one variable work only for elements that are values or strings, `ToArray` not for `string` without `?`.
- No member takes an object out of a `List<T>` at an index, because .NET has none. After `var p = list[i]; list.RemoveAt(i);`, `p` cannot be used (SS202). `Stack`, `Queue` and `Dictionary` give objects out.
- A call in an argument that frees an object counts as replacing everything that the type of the object can contain. With a class that contains a list of its own type, `list.Add(ClearAndNew(ref list))` is rejected (SS202), although .NET runs it correctly. A variable helps.
- Generic code without a constraint treats a value of `T` as an object: `T b = a;` moves `a`, also if the program only uses `int`. `where T : unmanaged` helps. An argument that replaces a `Node<int>` counts there as replacing a `Node<T>` too (SS202), whatever the program uses for `T`.
- A `ref` variable that walks through a list for a method that lends (`n = ref n.Next`) makes the method exclusive if it reads `n.Items.Length`, `n.Items[0]` or a count, or uses a computed property or a method of the node. The method then does not work through `in` (SS209, ADR-0025).
- A loop over a collection uses internal members of the library, not an enumerator. Changing a collection inside its own loop is rejected (SS202), where .NET throws only for some changes.
- A program that uses the library takes longer to compile, see the compile time above.

## Not supported, rejected with a diagnostic
`?.`, `??=`, `??` for anything but strings, nullable values such as `int?`, `out` parameters of owner types without `?`, and fields, elements and references as `out` arguments for objects, comparing two references, arrays of objects, arrays or collections whose element type lacks `?` (SS212), the methods of `Array` for such arrays, objects as keys, type parameters with a constraint other than `unmanaged` and those of a struct without it, moving an owner out of a field that cannot be `null`, writing floating-point numbers, inheritance, interfaces, static fields, nested types, delegates and lambdas, pattern matching, tuples, `checked`, exceptions, threads, moving a reference on to anything but a part of what it refers to, conditional expressions that lend an object, references stored in `ref struct` types such as `Span<T>`, `partial` types, `global using`, and the .NET library except for the members in ADR-0011, ADR-0023, ADR-0024 and ADR-0027.
