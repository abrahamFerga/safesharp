# ADR-0015 step 9: random programs and the Rust oracle at scale on Linux

Date: 2026-12-22, 03:16 to 08:47 UTC. Record of one overnight session; it changes no decision. STATUS.md and ADR-0015 are left for the owner to update.

## What was tested
- The trial merge f2a544b: `main` at 30f9b74, merged with step 6 (1fba8c9) and with 5b92f13 of `claude/beautiful-clarke-cxjkqk`. It exists only locally. Its tree equals the one of the Windows trial, whose five tree hashes were compared.
- The compiler was not changed in this session. The commits below change tests, the test generator, one fixture and two documents; `git diff --stat f2a544b HEAD -- src` is empty.
- Machine: Ubuntu 24.04.5 LTS on x86-64, 4 cores, 15 GB. .NET SDK 10.0.401, LLVM 19.1.0 (`opt` and `llc` from the pack 10.0.12), gcc 13.3.0, glibc 2.39, rustc 1.92.0.

## The random tests and their settings
| Test | Settings | Default in the suite | What each program must do |
| --- | --- | --- | --- |
| `RandomOwnershipTests` | `SAFESHARP_FUZZ_SEED`, `SAFESHARP_FUZZ_COUNT` | seeds 1 to 60 for each of four kinds | Same verdict as rustc (edition 2024, `--emit=metadata`), per line and per function. If accepted: the same result on .NET and native O0 and O3, and the checked heap frees what it allocates. For "arrays" and "owners that can be null": the same failure on both targets. |
| `RandomProgramTests` | the same two | seeds 1 to 100 | .NET and native O0 and O3 agree, the exit status is portable, and the results vary. |
| `RandomMirTests` (unit) | `SAFESHARP_MIR_SEED`, `SAFESHARP_MIR_COUNT`, new in this session | seeds 0 to 3,999 for each of ten rows | The analyses agree with an exhaustive model, the verifier agrees, and accepted programs run on a model heap without a wrong access. |

`RustOracleTests` compares fixed fixtures with rustc; it has no seeds, and the rustc comparison at scale is `RandomOwnershipTests`. No other test is random: `Particles` and `Scheduler` use `Random` inside the example programs.

## Commands
Each chunk ran as one process of the xunit v3 executable, two at a time, from a queue (scripts in the session's scratch directory, not committed):

```bash
export PATH=/opt/dotnet-10.0.401:/root/.cargo/bin:$PATH DOTNET_ROOT=/opt/dotnet-10.0.401
export SAFESHARP_LLVM_BIN=$PWD/artifacts/llvm-linux-x64/10.0.12/bin
SAFESHARP_FUZZ_SEED=101 SAFESHARP_FUZZ_COUNT=500 tests/SafeSharp.IntegrationTests/bin/Debug/net10.0/SafeSharp.IntegrationTests \
  -class SafeSharp.IntegrationTests.RandomOwnershipTests -diagnostics -noLogo -noColor
SAFESHARP_FUZZ_SEED=201 SAFESHARP_FUZZ_COUNT=1000 tests/SafeSharp.IntegrationTests/bin/Debug/net10.0/SafeSharp.IntegrationTests \
  -class SafeSharp.IntegrationTests.RandomProgramTests -diagnostics -noLogo -noColor
SAFESHARP_MIR_SEED=4000 SAFESHARP_MIR_COUNT=50000 nice -n 10 tests/SafeSharp.UnitTests/bin/Debug/net10.0/SafeSharp.UnitTests \
  -class SafeSharp.UnitTests.RandomMirTests -noLogo -noColor
```

`-diagnostics` shows the verdicts of each kind. Within a process, `Load.ForEach` runs two programs at a time.

## Results
The chunks ran from 03:16 to 08:18 UTC, two at a time, with `RandomMirTests` beside them at lower priority, and two more ownership chunks from 08:28 to 08:47, after the full suite. The times are those of the processes, added up; a chunk of 500 ownership seeds took 1,145 to 1,684 s, one of 1,000 program seeds 693 to 1,070 s, one of 50,000 MIR seeds 398 to 443 s.

| Test | Seeds run | Programs | Failures | Chunks, time |
| --- | --- | --- | --- | --- |
| `RandomOwnershipTests` | 101 to 11,100 for each of the four kinds | 44,000 | 2, both nested owners: seeds 4,182 and 4,680 | 22 of 500 seeds, 29,689 s |
| `RandomProgramTests` | 201 to 10,200 | 10,000 | 0 | 10 of 1,000 seeds, 8,426 s |
| `RandomMirTests` | 4,000 to 403,999 for each of the ten rows | 4,000,000 | 0 with the fixed model; 2 with the old one (seeds 74,352 and 57,554) | 8 of 50,000 seeds, 3,272 s |

Before that, two calibration chunks: program seeds 101 to 200 passed (84 s); ownership seeds 61 to 100 failed only the guard on the share of verdicts (see the notes). The default seeds ran in the full suite.

The verdicts of `RandomOwnershipTests`, seeds 101 to 11,100. "accept": accepted and run on .NET and natively at O0 and O3 with the same result, the checked heap freeing all it allocated. "fails": accepted, and .NET and both native levels fail with the same message. "borrowed": rejected with SS201, SS202 or SS208; "reference": with SS209 or SS210; "moved": with other errors. rustc's verdict agreed in every program but the two failures.

| Kind | accept | fails | borrowed | reference | moved |
| --- | --- | --- | --- | --- | --- |
| objects | 5,266 | – | 3,985 | – | 1,749 |
| arrays | 3,399 | 692 | 4,437 | – | 2,472 |
| nested owners, 10,000 seeds | 5,743 | – | 1,513 | 365 | 2,379 |
| owners that can be null | 4,996 | 1,152 | 1,417 | 873 | 2,562 |

The row of nested owners leaves out seeds 4,101 to 5,100: the test prints the verdicts of a kind only when the kind passes. 998 of those passed and 2 failed.

## Failures and their causes
Four programs failed. None was a fault of SafeSharp: two were faults of the model heap in `RandomMirTests`, two of the generator of nested owners. Each was kept by its seed and traced to its cause, which was then shown by changing that one cause in the program or the test. The programs were not reduced further, because the cause was in the test code. Each fix came with a test that failed before it, and was reviewed by a separate agent.

### 1. `RandomMirTests`, Nullable rows with 2 and 3 references, seeds 74,352 and 57,554
- Symptom: `Assert.Same` failed in the model heap at the end of a hold. In both programs a reference `r` was rebound (`rebind r = *r!.2`) while a hold of `*r` was live.
- Cause: the model checked the hold by evaluating `*r` again at its end, which after the rebind names another place. A rebind moves no owner. The owner that the hold keeps is still protected by the loan of `r`, and `r` cannot end during the hold. The analyses accept the program correctly; the model was wrong. Holds emit no code that reads them (`LlvmEmitter` stores the address, nothing loads it).
- C# does produce this: a reference declared with an index that calls a method keeps its hold until the end of its scope, and another reference can move on in that scope. The review found this; my first commit message had claimed the opposite and was corrected before anything was shared.
- Fix: the model evaluates the held place through the reference as it was when the hold began, as it already does for reborrows. New: the fixture `m6/hold_while_reference_moves_on` (.NET, O0 and O3 print the same), a sentence in ADR-0014, and a correction in docs/02-architecture.md about how long a hold in a declaration lasts.
- The review also found that the model said nothing when the way to a held place had become null, because it took that for a failure of the program. That is now a test failure, checked by a hand-built program. The guards on the generator are skipped below 4,000 programs, where the scaled bounds rounded to 0.

### 2. `RandomOwnershipTests`, nested owners, seed 4,182: rustc accepts, SafeSharp reports SS208
- The program reads `p0.Data[1]` while `ref Tree r7 = ref p0` is in scope. SafeSharp's loans are lexical (ADR-0006), so SS208 is right.
- Cause: a generator fault. An assignment built its value first, which recorded a move of a part out of `r7`, then found no place to assign it to and wrote nothing. `r7` stayed in the set of moved variables, so the end of its scope wrote no use of it, and rustc ended the loan early. With the use added, rustc reports E0503, the equivalent of SS208.
- Fix: the moved set is restored when the statement is not written. The review found the same fault where a call is not written; that is fixed too.
- The generator now checks itself: a statement that writes nothing must leave its moves, loans and variables as they were. A test generates seeds 1 to 5,000 without compiling them.

### 3. `RandomOwnershipTests`, nested owners, seed 4,680: SafeSharp reports an error in a function that rustc accepts
- rustc: E0507 at line 76, E0382 at 130. SafeSharp: SS210 at 76, SS209 at 113.
- Line 76 moves `this.L.A` out of the object of a method that only reads. Both reject it. SafeSharp then also infers that the method changes its object (`MethodEffects`; ADR-0014 says a move out of a part of `this` counts), so the call of the method through `in` at line 113 is a second error. Rust keeps the signature `&self`, so the error stays in the method. Without the move, SafeSharp reports SS200 at 130, like rustc.
- This only rejects more, and the program is wrong anyway. It is a follow-on error: correcting line 76 removes it.
- Cause in the generator: such a move was chosen as the program's single mistake, while a write through `this` already was not. It no longer is.

## Changes, all on the local branch `claude/adr15-step9-random-tests`
| Commit | Change |
| --- | --- |
| cb4be3b | `RandomMirTests`: seed settings; the model checks a hold through the reference as it was; the per-seed checks in a method; a theory for seeds 74,352 and 57,554. |
| a002ae4 | Fixture `m6/hold_while_reference_moves_on`; ADR-0014 and docs/02-architecture.md on holds; the model reports a hold whose way became null; guards from 4,000 programs. |
| d115ce1 | `NestedOwnerGenerator`: restore the moved set when an assignment is not written; no move out of `this` in a read-only method as a single mistake; a theory for seeds 4,182 and 4,680. |
| a8a8637 | `NestedOwnerGenerator`: the same restore for calls that are not written; the generator checks itself; a test over seeds 1 to 5,000. |
| the commit that adds this file | This record. |

Each fix was reviewed by a separate agent that had not written it. The first review approved cb4be3b and found the false claim, the C# program and the silent model; the second approved d115ce1's diagnoses and found the second place of the fault.

## Notes on the method
- The guard of `RandomOwnershipTests` wants each of the verdicts accept, moved and borrowed in more than a tenth of the programs of a kind. On 40 seeds it failed by one program for two kinds (objects: 4 moved; nested owners: 4 borrowed), without a failing program. No chunk of 500 seeds failed the guard. The smallest shares in a chunk were 28.8% accept (arrays), 12.4% moved (objects) and 10.2% borrowed (owners that can be null, seeds 9,101 to 9,600): the margin for borrowed programs of that kind is thin.
- `RandomOwnershipTests` and `RandomProgramTests` report the number of failures and the first three; no chunk had more than one. `RandomMirTests` stops a row at its first failure: in the chunk of seeds 54,000 to 103,999, the two Nullable rows stopped there with the old model, and the later runs with the fixed model covered those seeds again.
- The ownership chunks ran on three versions of the generator, as the fixes came: seeds 101 to 5,600 on the trial merge itself, 5,601 to 6,100 on d115ce1, the rest on a8a8637. The compiler is the same in all of them. The programs of nested owners differ between the versions only from the point where a fixed fault would have acted.
- The runs took about 5½ of the 6 hours asked for. The planned ranges were done at 08:18; after the full suite, two more ownership chunks used most of the rest, and no chunk started after the cut-off of 08:43.
- `RandomMirTests` ran over seeds 4,000 to 353,999 with the model of cb4be3b, and over 4,000 to 403,999 with the stricter model of a002ae4. Only the second is counted. Of its programs, the verifier checks all; in the Nullable rows the model leaves those it has no expectation for, which the guard allows up to 1% of, and every chunk passed the guards.
- The faults of the generator could only make rustc accept more: a missing use ends a Rust loan earlier. A program SafeSharp accepted still ran on both targets with the checked heap. So the seeds before the fixes still count as compared, except the two that failed.
- The final generator raised no fault of its own check over seeds 1 to 200,000 (a scratch program generating them without compiling, 96 s).
- Some programs were compiled again for the review and for the tests of the fixes; they are not counted.

## The full suite on the branch tip
`tools/linux/bootstrap.sh test --logger trx --results-directory <dir>` on a8a8637 (the record itself changes no code), 08:18 to 08:26 UTC, 489 s:
- `SafeSharp.UnitTests`: 586 passed, 0 failed, 0 skipped of 586. On f2a544b: 582. New: the two rows of the regression theory and the two of the theory on a null way.
- `SafeSharp.IntegrationTests`: 1,377 passed, 0 failed, 15 skipped of 1,392. On f2a544b: 1,372, 0 and 15 of 1,387. New: the fixture in the differential and the checked-heap tests, the two regression rows, and the generator's self-check. The 15 skipped tests are Windows-only and say so ("Windows only: ..."); they are not counted as passed.

## The full suite on Windows, reported by another session
The session "Cloud VM test capacity" ran this on the owner's Windows machine and reported it; it was not run or checked here.
- `dotnet test SafeSharp.slnx --disable-build-servers --logger trx` in a clean detached checkout of 590361f, 2026-12-22 12:52 to 13:01 UTC, on at most 16 of 32 logical processors. Windows 11 x64, .NET SDK 10.0.401, LLVM 19.1.0, MSVC link.exe, rustc as pinned.
- `SafeSharp.UnitTests`: 586 passed, 0 failed, 0 skipped of 586.
- `SafeSharp.IntegrationTests`: 1,231 passed, 0 failed, 161 skipped of 1,392. All 161 skipped tests are "Linux only:", the same as in a Windows run of the trial merge 44552f0, whose src, tests, tools, examples and SafeSharp.slnx trees equal f2a544b's (582 unit tests; 1,226 passed, 0 failed, 161 skipped of 1,387).
- Compared test by test with that run: 4 unit tests and 5 integration tests were added, all passed; none was removed, and no outcome changed.
- The command sets no seeds, so the random tests ran only their default seeds there. The scaled runs above were on Linux only.

## Open questions for the owner
All answered on 2026-12-23 in [ADR-0029](../decisions/ADR-0029-decisions-and-direction.md), 2.11 to 2.14: ADR-0009 now lists moves; a rejected move still counts as a change; the generator stays as it is; a short write on Windows stays a failure.

- Push: answered. The commits were first kept local, because this session could push only to `claude/beautiful-clarke-cxjkqk` and a request from another session cannot extend that, and a patch was handed over with the report. The owner then approved pushing this branch, which was pushed at 590361f. The trial merges under it, c7ed99d and f2a544b, went with it; their messages still say "not pushed".
- ADR-0009 does not list moves among the things that make a method change its object; ADR-0014 does. The code follows ADR-0014. Should ADR-0009 say so too?
- The follow-on SS209 of seed 4,680 is correct but may confuse: should a move that is already rejected (SS210) still make a method count as changing its object?
- `NullableOwnerGenerator` keeps moves of values that it does not write, on purpose ("only counts as moved"). The review saw that this can mark a reference as moved in about one seed in 30,000. It did not cause a failure here. `OwnershipProgramGenerator` drops values in three places, which is harmless there because its Rust programs use every reference anyway.
- Unchanged from before: should the Windows runtime treat a short write as an error (ADR-0019)?
