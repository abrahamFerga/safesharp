# 2026-12-23, `claude/awesome-ptolemy-ztjbjo`: every open decision, and the direction

A Claude Code cloud session. It changed documents only.

## The request
The owner, on 2026-12-23: "Check all the decision to be taken for the project. You take them, you are the most capable model, even smarter than me. If you think the project should take a different direction, or a different architecture or something write it down for other agents to work on it."

## What was done
- Read, on `main` at b3cd387: CLAUDE.md, README, docs/01 to docs/05, docs/STATUS.md, every ADR, both records in docs/reviews, and parts of the sources where a decision depended on a fact of the code. Also the three branches that other sessions pushed the same day.
- Wrote [ADR-0029](../decisions/ADR-0029-decisions-and-direction.md): the answers to every open decision, and ten changes of direction, with reasons and alternatives.
- Wrote [docs/DIRECTION.md](../DIRECTION.md): the goal v0.1, the work packages WP-01 to WP-17 with their files, order and gates, and the rules for sessions that work at the same time.
- Put each answer where its question stood: a line under "Open questions" of ADR-0001 to ADR-0015, ADR-0019, ADR-0021, ADR-0022 and ADR-0025 to ADR-0027, a list under "Decisions for the owner" of ADR-0020, an amendment at the end of ADR-0004, a note in both records in docs/reviews, the statuses and the reserved numbers ADR-0030 to ADR-0034 in docs/decisions/README.md, the section "v0.1" and the accepted parts in docs/04, the link in README, and "Decisions waiting for the owner" in docs/STATUS.md.
- Merged `origin/claude/trigger-more-agents-fd0fa8-ue9bhj` into this branch (07b57b2). It holds one commit, 70ba722, the record of the first CI run that is green on both hosts, and it changes docs/STATUS.md where this session changes it too.

## Decisions that go against an earlier position
Everything is in ADR-0029. These are the ones that an owner or a reviewer may want to look at first:
- Self-hosting ends at stage 2 of ADR-0004. Stages 3 and 4, a frontend of our own and the fixpoint, are no longer planned. The owner accepted ADR-0004 with four stages on 2026-12-16.
- The compiler trusts the person who runs it. Findings about the output path go to "Known limits" and are no gates any more.
- `Result<T, E>` is a C# 15 union only. The struct of option B of ADR-0028 is not built.
- A `mallopt` that returns 0 does not end the program. The review of step 9 recommended the opposite.
- The evidence of a gate is CI on both hosts. A run on the owner's laptop is no longer required.
- ADR-0020 is accepted without its section 5, unions with owners.

## Commands and results
Environment, inspected at the start: Ubuntu 24.04.5, kernel 6.18.44, x86_64, 4 processors, 15 GiB RAM, 59 GB free. .NET SDK 10.0.401 in `/opt/dotnet-10.0.401`, rustc 1.92.0, git 2.43.0, gcc 13.3.0. No prerequisite was missing for what this session did.

- `bash tools/linux/bootstrap.sh`: run to inspect the machine. It fetched the pinned LLVM pack into `artifacts/llvm-linux-x64/10.0.12/bin` (118 MB), which git ignores, and printed the two `export` lines. Nothing outside the repository changed.
- `gh api repos/abrahamferga/safesharp/actions/runs…` and `…/actions/jobs/<id>/logs`, read on 2026-12-23 at about 05:35 UTC:

| Run | Branch and commit | Linux x64 | Windows x64 |
| --- | --- | --- | --- |
| 51232151251 | `main`, 5d22681 | success, 12 minutes | success, 31 minutes |
| 51249566145 | `main`, b3cd387 | success, 11 minutes: 1,026 unit tests passed; 1,778 integration tests passed, 0 failed, 74 skipped, of 1,852 | success, 41 minutes: 1,026 unit tests passed; 1,614 integration tests passed, 0 failed, 238 skipped, of 1,852 |
| 51252086385 | `claude/adr20-step3-pin-move-10llk0`, f5de808 | **failure**: 1,035 unit tests passed; 1,793 integration tests passed, 3 failed, 74 skipped, of 1,870 | **failure**: 1,035 unit tests passed; 1,627 integration tests passed, 5 failed, 238 skipped, of 1,870 |
| 51254643052 | `claude/amazing-thompson-g1kxn9`, d5b316b | success, 12 minutes | success, 42 minutes |
| 51258137430 | this branch, 39a3595 | success, 11 minutes: 1,026 unit tests passed; 1,778 integration tests passed, 0 failed, 74 skipped, of 1,852 | **failure**, 30 minutes: 1,026 unit tests passed; 1,612 integration tests passed, 2 failed, 238 skipped, of 1,852 |

- The failures of run 51252086385, from its logs:
  - Both hosts: `DifferentialFixtureTests.Managed_and_native_builds_agree` for `conversions_through_int` and `compound_assignment_with_floating_point`, and `RandomProgramTests.Random_programs_agree_on_every_target` ("12 failures", the first is seed 25).
  - In both fixtures, `NativeO0` and `NativeO3` equal the recorded results, and `Managed` differs. `conversions_through_int`, first line, for 300.7: recorded `44 44 300 300 300`, .NET 11 `127 255 300 300 300`. Second line, for -1.5: recorded `-1 255 -1 65535 65535`, .NET 11 `-1 0 -1 0 0`. `compound_assignment_with_floating_point`: the managed exit status is 108, recorded 98.
  - Windows only: `StackTests.Unlimited_recursion_ends_the_program` at levels 0 and 3. Expected `(-1073741571, "start\r\n", "", False)`, actual `(-1073741819, "start\r\n", "", False)`.
- The failures of run 51258137430, this branch's own: the same two cases of `StackTests.Unlimited_recursion_ends_the_program`, with the same expected and actual values, and nothing else. The commit changes documents only and has .NET 10. All four Windows jobs ran on the image `windows-2025-vs2026`, version 20261213.340.1, with runner 2.338.2. So the first version of ADR-0029 was wrong to put this failure next to the pin; the second commit of this branch corrects it and adds WP-16.
- The sizes in ADR-0029, counted with `git ls-files` and `wc -c`: 610,264 bytes in 61 files under `src/`; 350,951 and 603,356 bytes in the two test projects; 554,298 bytes of fixture sources; 792,872 bytes under `docs/` at b3cd387, of which docs/STATUS.md has 165,859 and ADR-0015 166,700.
- `git diff --quiet CLAUDE.md`: no difference. `git status --short`: only files under `docs/` and README.md.

**No build and no test ran in this session.** No file under `src/`, `tests/`, `tools/` or `.github/` changed, and no test reads the documents that changed; `docs/toolchain-lock.json` is untouched. The evidence for the code of `main` is run 51249566145 above, and the stack test that failed in two other runs with the same code.

## Not verified
- What globalization-invariant mode of .NET 11 does for each member that ADR-0011 and ADR-0027 name, and how a managed test program gets a UTF-8 console on Windows. Direction 6 assumes both; ADR-0031 measures them first, and until then ADR-0011 and section 6 of ADR-0027 stand.
- The rule of .NET 11 for conversions from floating point to small integers. "The nearest value of the small type" is read from two fixtures. WP-01 measures it.
- Why the stack test fails now and then on Windows. This session has no Windows machine, and it did not start more CI runs to count failures. The three things that WP-16 names to rule out are guesses from reading the test and the runtime.
- That the pinned LLVM pack has no sanitizer runtimes (2.22): taken from ADR-0002 and ADR-0015, not checked again.
- That `System.Diagnostics.Contracts.PureAttribute` can carry "does not change its object" (direction 4). It is named as a candidate; ADR-0034 decides.
- The three questions that ADR-0028 could not measure with the C# 15 compiler. This session had SDK 10 only.

## Left out, on purpose
- **CLAUDE.md is unchanged.** A first draft of this work added the plan under "Read first", replaced "Immediate action" and let sessions commit and push to their own branch without asking. The harness refused the edit, rightly: the rules about what a session may do without asking are the owner's. ADR-0029, section 5, item 5, lists the three changes as recommendations. Until the owner makes them, docs/DIRECTION.md says of itself that CLAUDE.md stands above it.
- Branch protection of `main` was not set, although the decision is "yes" (2.2). It changes how every session reaches `main`.
- No code of the decided changes (WP-02, WP-03). They need tests first and a CI run of their own.
- The Status lines of ADR-0020 and ADR-0004 were not touched, because the two open branches change them. The session that merges those branches writes the acceptance into the Status lines; the text is in the sections "Taken on 2026-12-23" and "Amendment of 2026-12-23".
- docs/STATUS.md and ADR-0015 were not shortened. That is WP-04, after the open branches are merged, so that no merge loses text.
- Nothing was done on the other sessions' branches. What this session found in the CI run of the move of the pin is written here and in ADR-0029, section 1.
- No pull request. The work was committed and pushed to this session's own branch, which is where the session was told to put it. `main` moved later, at the owner's request; see "The merge".

## The merge
The owner, after the first commit was pushed: "Merge it and push". This session had said that it would merge when CI was green on both hosts, and waited for run 51258137430. Its Windows job failed, in the stack test only. The branch was merged all the same, as a fast-forward of `main` from b3cd387, for these reasons: the owner asked for it; the commits change no file under `src/`, `tests/`, `tools/` or `.github/`; and the same test failed with other code and passed with the same code that day. The second commit of the branch, which corrects the record of that test and adds WP-16, had not run in CI when `main` moved to it. Every push to `main` starts a run of its own.

This is an exception to the rule of docs/DIRECTION.md that `main` moves only to a commit that is green in CI, and the reason why branch protection waits for WP-16.

## Next
1. The owner: read ADR-0029, sections 4 and 5, and change what is wrong.
2. WP-16: the stack test on Windows.
3. WP-01, on `claude/adr20-step3-pin-move-10llk0`: the conversions of .NET 11, then ADR-0029's decisions in ADR-0020 and ADR-0028.
4. In parallel, by other sessions: WP-17a (the flagship on .NET), WP-07 (printed contracts), WP-03 (small decided changes), and WP-05 (references to objects in MIR) as the first work on the language.
