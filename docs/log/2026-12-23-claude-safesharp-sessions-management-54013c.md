# 2026-12-23, `claude/safesharp-sessions-management-54013c`: the other sessions closed, `main` reviewed, and what the review found corrected

A Claude Code session on the owner's Windows computer.

## The request
The owner, on 2026-12-23: "I want you to manage all others safesharp sessions. For now, make sure all of them have merged their code if it's complete, review it for them. Don't start any new work until you manage to end all the other sessions. Archive the sessions once reviewed." Later: "fix what the review confirms, then archive the last two. You review the sessions yourself".

## Sessions and branches
- The ten other local sessions of the project are archived. Cloud sessions can only be archived by the owner.
- The complete work of every session that could be read is in `main` at 7dc6761. CI passed on both hosts for that commit (run 51355160049). One cloud session could not be read from here, and one was not found; no branch on GitHub has work of theirs that is missing in `main`.
- `claude/adr21-step1-generic-code-985b01-e7aluf` is the only branch with commits that `main` lacks. It is the other implementation of step 1 of ADR-0021, which WP-11 replaced. It has no behaviour that `main` lacks. Its tests for four things that `main` did not test are taken over here in another form, so nothing in it is needed any more. Whether it is deleted is for the owner to decide.

## The review
At 7dc6761. Nobody found an accepted program that is unsafe, leaks or behaves differently from .NET. ADR-0021, "Third round", has the findings and what changed. Each was reproduced on the unchanged compiler first.

## What changed
- `MethodLowerer.Calls.cs`: a value declared by `out var` gets the default of its type at the start of the method. SS212 for `out` names the two types in the right order.
- `SubsetOperationValidator.cs`: `switch` on an owner is SS100; the default of a parameter can be `default`; a message for conditional expressions without a type of their own.
- `ProgramSymbols.cs`, `RoslynFrontend.cs`, `SubsetTypes.cs`: a limit of SS103 stops the lowering at once; the combinations are counted for each generic method that is checked on its own, and the error is at that method; a second limit of 10,000 types inside the type arguments of one type or method.
- `ReplacedOwners.cs`: a replaced type of more than 1,000 types is "anything".
- `AnyValue.cs`, `StandardLibrary.cs`: a type of its own stands for a type parameter with `unmanaged`, no longer `int`.
- `MethodEffects.cs`: the variables of a loop over the pairs of a dictionary borrow, and do not move.
- docs/01, docs/diagnostics.md, ADR-0013, ADR-0014 and ADR-0021 say the same.

## Commands and results
Environment: Windows 11 Pro 10.0.26300, 32 logical processors, of which every run here used 16. SDK 11.0.101 in `~/.local/share/safesharp`.

- The new tests were run on the unchanged compiler first. 18 of the 134 tests of `OwnerTypeArgumentTests` failed there for the intended reasons. Three of the seven new fixtures passed there: `owner_type_argument_returned_reference`, `owner_type_argument_shared_walk` and `object_dictionary_pair_loop_changes_shared` keep what already works.
- `dotnet build SafeSharp.slnx -c Release`: 0 warnings, 0 errors.
- The first full run, before the last corrections of this session: 1,279 of 1,279 unit tests passed; 1,967 integration tests passed, 2 failed and 238 were skipped ("Linux only"), of 2,207. The two failures were the new fixtures about `switch`, whose metadata did not have the whole message.
- The final code, in four processes at the same time, 10 minutes 7 seconds: 1,285 of 1,285 unit tests passed; 1,969 integration tests passed, 0 failed and 238 were skipped ("Linux only"), of 2,207.

Checks outside the test suite, with programs of the reviewers and of this session. They are not in the repository:
- **The old and the new compiler on 18,837 programs:** the same verdict and the same codes for all but 133 of them, each of which one of the corrections explains. 58 internal compiler errors before, none now. 77 programs are accepted that were not. 11 are not accepted any more, all of them a `switch` on an owner.
- **The 77:** 75 of them, the others are copies, ran on .NET, natively at O0 and O3, and on the checked heap: the same output and exit code everywhere, and every object freed once.
- **The placeholder:** 53 types that generic code has loaded, with 59 types that an argument replaces, in generic code, in its instances and written without type parameters. The compiler and a model of the rule, written apart from it, agree in all of them.
- **The loop over pairs:** 30 loop bodies in 6 places, each over a `List<Item>` and over a `Dictionary<int, Item>`. The verdict and the codes are the same for both in all 180 pairs. The 82 accepted dictionary programs ran as above, with the same result.

## Not verified
- Done later, see the second part below: no independent review of these corrections. The session that wrote them also reviewed them, and nobody else has looked at them. Rule 7 of docs/DIRECTION.md asks for one. The loop over pairs and the placeholder make a check less careful, so it should start there.
- CI has not run on these changes, because nothing is pushed. Linux has not run them.
- Programs with thousands of generic methods that each use hundreds of types take time and memory in proportion: 300 methods with 900 types each took 5 seconds and less than 512 MB.

## Known, not changed
- Corrected later, see the second part below: a method that calls itself with ever deeper arrays, `Grow<T?[]>`, gets its SS103 only after about 40 seconds. It was as slow before.

## Left out
- More than 1,000 combinations in one generic method stay SS103.
- docs/DIRECTION.md still says that the branch above has commits that are not in `main`, which stays true until it is deleted.

# Second part: the next fixes, done by several agents at the same time

## The request
The owner, the same day: "SWARM with agents whatever is next to fix! Locally", "commit the swarm fixes once the full suite passes", "Accept this order" (about ADR-0035) and "Continue SWARM harder".

Each fix was made by one agent in its own copy of the repository, reviewed by another one that had not written it, and corrected where the review found something. This session read every result and every change to the compiler and the runtimes, put them together, made the smaller corrections itself, and ran the full suite on the result.

## What changed
- **WP-05, references to objects in MIR** (ADR-0025, "References to objects"). `this` of a class and what a `foreach` loop goes through are references to an object, not to its place, and the verifier rejects every way to replace or take the object through them. LLVM IR is the same for all 463 accepted programs of the repository. The reviewer ran 80,000 random MIR programs on a model of the heap: the verifier of a2aa6ca accepted 70 in which a lent object did not stay in its place, the new one none.
- **WP-03, small decided changes:** `-o -` for `emit-mir` and `emit-llvm`; a `mallopt` that returns 0 is ignored; `-Wl,--fatal-warnings`; `tar --no-same-owner`.
- **WP-16, a full stack on Windows** (ADR-0010, "The end of the stack on Windows"). Windows handles an overflow on what is left of the same stack. With frames just under one page that is too little, and an access violation replaced the overflow: 130 of 360 runs of six such programs in the default error mode, 0 of 360 now. `main` of a Windows program first calls `SetThreadStackGuarantee` with 20 KB.
- **Types that grow** (ADR-0021, "The limits for growing types"). The error for ever deeper arrays came after 47 seconds and now comes after about 3. Programs with growing types that used up the memory or the stack, or did not end, are SS103. A type consists of at most 1,000 types (before: 10,000), and a type that the source writes has at most 5 arrays inside each other.
- **Two independent reviews of a2aa6ca,** the first part of this log, which had none. They found no memory error, no wrong result and no wrongly accepted program. What they noted is corrected: `switch` on a floating-point number has a message of its own, an enum of the program can no longer be called `unmanaged` in a message, and three tests were missing.
- **ADR-0035,** accepted by the owner: after v0.1, interfaces and a small API come before self-hosting, and unions with owners go to the other lane.

## The reviews
| Change | Review by an agent that had not written it | Then |
| --- | --- | --- |
| WP-05 | approved, with notes | corrected: a sentence in docs/02, a heading in ADR-0025 |
| WP-03 | approved, with notes | corrected: a time limit in a test, a sentence in docs/diagnostics.md |
| Deep array types | approved, with notes | nothing to correct |
| WP-16 | the first version: changes requested. The second: approved, with notes | corrected: ADR-0010 and docs/diagnostics.md now say that a program that fails with almost no stack left can end with another status; one more assertion |
| Types that grow | measured by an agent that was stopped before it wrote its report | this session, which had not written the change, read its measurements and finished the review |
| a2aa6ca, twice | approved, with notes | corrected in a commit of its own |

**What the last review found.** Whether a type can be a key was "yes" when there was too much to look at, because SS103 would follow. It does not in generic code that nothing calls: a `HashSet` of a struct with a `double` was accepted there. Nothing of such a program is compiled, so it could not run wrongly, but it was rejected before. It is now SS103 at the type. On 21,450 programs, 4 verdicts or messages differ between the compiler before and after the change, all of them intended. The correction can only reject more; its author is this session, and nobody else reviewed it.

## Commands and results
Windows 11 Pro 10.0.26300, SDK 11.0.101, at most 16 of the 32 logical processors.
- `dotnet build SafeSharp.slnx -c Release`: 0 warnings, 0 errors.
- The full suite on the final code, in four processes at the same time: 11 minutes 28 seconds; 1,324 of 1,324 unit tests passed; 1,993 integration tests passed, 0 failed and 242 were skipped ("Linux only"), of 2,235.
- The new test for the keys failed 3 of 3 times without the correction.
- The verdicts of the 1,063 programs of the repository are the ones of the compiler before the limits changed.
- The first version of the combination, before the last corrections, passed the full suite as well.

## Not verified
- **Linux:** nothing of this ran on Linux before the push. CI is the first run. For WP-03, any warning of the linker now fails a build on Linux.
- **WP-16:** the two failures of CI were never reproduced, so nobody knows whether this was their cause. The gate, 50 passes in a row on the Windows runner, is open.
- Reviews and measurements are from one computer.

## Left out
- A second group of agents started WP-07 to WP-10, WP-12 and WP-17a and was stopped at the owner's request ("Stop for now until I tell you to start again") before any of them was finished. Nothing of it is in this merge.
- WP-02 and WP-06 need downloads. For WP-06, ADR-0029 approves the Native AOT compiler package, but not what else such a build may fetch (ADR-0035).

## The merge
The owner: "Merge any changes to main". The branch is pushed, CI runs on both hosts, and `main` moves to the same commit as a fast-forward if both pass.

## Next
The packages that were stopped, when the owner says so. WP-12 (strings created at run time) is the next one of the language; WP-17a decides what else it needs.
