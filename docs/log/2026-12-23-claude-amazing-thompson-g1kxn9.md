# 2026-12-23, `claude/amazing-thompson-g1kxn9`: a trial of self-hosting, and owners as type arguments (WP-11)

A Claude Code cloud session. Merged into `main` on 2026-12-23 at the owner's request, see "The merge into `main`".

**For the owner first:**
- ADR-0021 is implemented, all eight steps. docs/DIRECTION.md, which another session wrote while this one was at work, puts WP-05 before step 3: the MIR verifier shall prove that a lent object stays in its place. **WP-05 is not done, and step 3 is.** Until then the frontend alone ensures it, as it already does for `people[0]` in a program's own classes; with this branch it also does so for the elements of collections. Recommendation: do WP-05 next. The owner chose to merge first.
- Another session implemented step 1 of ADR-0021 at the same time, on `claude/adr21-step1-generic-code-985b01-e7aluf` (d710ae9). The two implementations change the same files in different ways, so only one can be merged. This one has all steps. Its tests helped here, see "The parallel implementation of step 1". That branch was not changed.

## The requests
The owner asked on 2026-12-22 when the compiler could be written in SafeSharp itself, accepted the offered trial with one analysis, and then: "implement ADR-0021".

## What was done
### The trial of ADR-0004 (d5b316b)
`ReferenceLiveness`, one analysis of the compiler, is written in SafeSharp in `examples/self-hosting/ReferenceLiveness.cs` and compared with the original by `ReferenceLivenessPortTests`. ADR-0004, "Trial", has what stood in the way: mostly missing sum types and collections of owners, not ownership rules. It is no step of ADR-0004.

- `SafeSharp.IntegrationTests -class SafeSharp.IntegrationTests.ReferenceLivenessPortTests`: 4 of 4 passed in 56 seconds. On .NET, at O0 and at O3 the port gave the same result as the original for the 4,372 methods of the 531 fixtures and examples, of 805, that reach the analysis (454 ends of references, 21 added blocks), and for 20,000 random graphs (38,642 ends, 8,665 added blocks). On the checked heap, with 50 random graphs, every object was freed once. 17 malformed tables end with status 2.
- Four copies of the port with one deliberate mistake each (a moved reference kept, the edge of the call not counted, holds of reference 0 ignored, predecessors not visited again) all failed the comparison of random graphs.
- Two failures on the way were in the test, not in the port: names that the frontend makes unique, and a guess of at least 1,000 ends in the fixtures, now 300.
- Nobody has reviewed the port independently.

### ADR-0021 (ab7fffd, ac477e6, 94e153f, 1b95072 and later)
`List<Person>`, `Stack<Job>`, `Queue<T>`, `Dictionary<int, Account>`, `List<Person?>`, collections of collections and of arrays, `Item?[]?[]`, generic classes and methods for any type, `T?`, and `out` for objects that can be `null`. docs/01 has the rules; ADR-0021, "Implementation", has what differs from its plan. An example, `examples/m7/Workshop.cs`, keeps customers, jobs and parts in such collections.

### The merge of `main` (c42613b)
`main` moved to WP-01 (bd7979d) in the meantime: SDK 11.0.101, `net11.0`, Roslyn 5.12.0 and C# 15. It is merged into this branch, as docs/DIRECTION.md asks. There were four conflicts:
- `CSharpProgram.cs`: the shared compilation takes the reference assemblies of .NET 11, and still creates the symbols of .NET before other threads can.
- `SubsetOperationValidatorTests.cs`: the tests use that compilation and no longer one of their own.
- docs/STATUS.md and docs/decisions/README.md: the lines of both sides stay.

C# 13 has a constraint that did not exist in C# 12, `where T : allows ref struct`. Type parameters with it are still rejected (SS100): the fixture `csharp13_allows_ref_struct` of WP-01 covers it for a method, and I checked a class and the combination with `unmanaged` by hand.

Six fixtures of the parallel implementation were the same as fixtures of this branch, `owner_type_argument_constraint_base_type`, `_class`, `_interface`, `_new`, `_notnull` and `_struct`. They are removed; `owner_type_argument_base_class_constraint` and the like stay.

Everything below that is not marked otherwise ran before this merge, with SDK 10.0.401.

## Commands and results
Environment: Ubuntu 24.04, x86_64, 4 processors, .NET SDK 10.0.401 in `/opt/dotnet-10.0.401`, rustc 1.92.0, LLVM 19.1.0 from `tools/linux/bootstrap.sh`. `$U` and `$I` are the test executables of `SafeSharp.UnitTests` and `SafeSharp.IntegrationTests`.

`tools/linux/bootstrap.sh test`, on the tree of the last corrections and before the merge of WP-01: 1,244 of 1,244 unit tests passed in 2:38; of 2,178 integration tests, 2,112 passed, 0 failed and 66 were skipped, in 18:28. On the merged tree (c42613b), with SDK 11.0.101: 1,259 of 1,259 unit tests passed; of 2,202 integration tests, 2,136 passed, 0 failed and 66 were skipped, in 18:09. The skipped ones are for Windows or need an exit status that Linux cuts to 8 bits.

CI, `gh api repos/abrahamferga/safesharp/actions/runs/<run>/jobs`:

| Run | Commit | Linux x64 | Windows x64 |
| --- | --- | --- | --- |
| 51254643052 | d5b316b, the trial | success, 12 minutes: 1,026 unit tests passed; 1,783 integration tests passed, 0 failed, 74 skipped | success, 42 minutes: 1,026 unit tests passed; 1,619 passed, 0 failed, 238 skipped |
| 51270385043 | ac477e6, steps 1 to 7 | **failure**: 135 unit tests | **failure**: 4 integration tests |
| 51279698278 | 94e153f | success, 16 minutes: 1,215 unit tests passed; 2,035 integration tests passed, 0 failed, 74 skipped, of 2,109 | success, 51 minutes: 1,215 unit tests passed; 1,871 passed, 0 failed, 238 skipped, of 2,109 |
| 51316628915 | c42613b, with WP-01 merged | success, 16 minutes: 1,259 unit tests passed; 2,128 integration tests passed, 0 failed, 74 skipped, of 2,202 | cancelled after 26 minutes by the next push |
| 51321690699 | 903a6e2 | success, 15 minutes: 1,259 unit tests passed; 2,122 passed, 0 failed, 74 skipped, of 2,196 | **failure**, 36 minutes: 1,259 unit tests passed; 1,957 passed, 1 failed, 238 skipped, of 2,196 |
| 51329432453 | d348582, the last commit with code | success, 16 minutes: 1,259 unit tests passed; 2,122 passed, 0 failed, 74 skipped, of 2,196 | success, 41 minutes: 1,259 unit tests passed; 1,958 passed, 0 failed, 238 skipped, of 2,196 |

The failure of run 51321690699 is one of the new example `examples/m7/Workshop.cs`, not of the compiler: it wrote `"\nfinished:"`, and .NET on Windows prints that `\n` as it is, where the expected output has `\r\n`. The example now uses `Console.WriteLine()`. It ran on Windows for the first time there.

The failures of run 51270385043:
- Linux: compilations that start at the same time could each create symbols for the types of .NET. If the library and the programs then had different ones, every program with a collection was rejected (SS206) for the rest of the process. It happened in 14 of 25 processes that started eight compilations at once, and in none of 60 after the correction. Only processes that compile on several threads are affected, which the command line does not do, and it could only reject valid programs.
- Windows: two fixtures with an exit status above 255, which Linux cuts to 8 bits. They now return 64 and 91.

Random programs, with `SAFESHARP_FUZZ_COUNT=1000`:
- `$I -method "*Collections_of_objects_behave*"`, .NET against O0, O3 and the checked heap, first version of the generator: passed in 2,147 seconds. 326 programs end normally, and 674 fail in the same way as on .NET.
- The same with the wider generator (objects through `TryPop(out var x) ? x : …`, `Stack<Item?>`, `Dictionary<int, Item?>`), on the code before the second review: passed in 2,818 seconds, partly next to other tests. 325 programs end normally, 675 fail in the same way as on .NET: 65 `ArgumentException`, 182 `ArgumentOutOfRangeException`, 71 `KeyNotFoundException`, 28 `IndexOutOfRangeException`, 166 `InvalidOperationException` and 163 `NullReferenceException`.
- "collections of objects" of `Verdicts_match_rust`: passed in 968 seconds. SafeSharp and rustc 1.92.0 agree on all 1,000: 394 accepted, 242 with a conflict of loans, 128 used after a move, 236 with a reference that outlives its object.

Speed of collections of values, against b3cd387, the median of 9 runs each at O3 (the gate of step 2 is 10 %):

| Program | b3cd387 | New | Ratio | Ratio, earlier run |
|---|---|---|---|---|
| list | 146 ms | 151 ms | 1.038 | 0.956 |
| shift | 1,346 ms | 1,349 ms | 1.003 | 1.001 |
| queue | 197 ms | 201 ms | 1.022 | 0.997 |
| map | 708 ms | 798 ms | 1.127 | 1.087 |
| sort | 384 ms | 385 ms | 1.001 | 0.980 |

The ratios are noise, also the 1.127 of `map`, which is over the gate. At O3, the machine code of each of the five programs is the same as before, compared with `llvm-objdump -d`. For `map`, callgrind counts 2,322,287,989 instructions before and 2,322,287,975 after, and the same number of cache misses. The unoptimized LLVM IR does differ (133 lines for `map`, 334 for `list`), so the comparison was not of the same thing twice. Collections of values are therefore not slower at O3. This was not measured for O0. The machine has 4 virtual processors, and its timings vary by more than the gate, so compare the machine code or the number of instructions first.

The first version of step 2 wrote the default into every free slot, also for values, and was 35 % slower for `list` and 51 % for `shift` (inserting and removing at the front). `Values.IsOwner<T>()` now skips it, as the ADR planned for this case.

### Injected faults
One deliberate fault at a time, in a copy of the repository. "Unit" are the unit tests without `RandomMirTests`, "lifetime" `ObjectLifetimeTests` and `StackTests`, "owners" 60 random programs against rustc. The random programs of the library and all fixtures only ran if these noticed nothing. The number is that of failed tests.

| Fault | Unit, of 1,195 | Lifetime, of 15 | Owners, of 1 | Others |
| --- | --- | --- | --- | --- |
| `list[i] = x` keeps the old object in a free slot | 0 | 2 | 0 |  |
| `List.RemoveAt` leaves the last object in its slot | 135 | 2 | 0 |  |
| `List.Clear` only sets the count | 2 | 2 | 0 |  |
| `Queue.Clear` ignores where the queue starts | 0 | 2 | 0 |  |
| `Dictionary.TryAdd` keeps an object that it does not add | 0 | 2 | 0 |  |
| `Slot.Take` does not clear the slot | 83 | 5 | 1 |  |
| `list[i]` takes the object out | 14 | 2 | 1 |  |
| A method that returns a value of `T` lends it | 370 | 2 | 1 |  |
| Values have the effects of objects | 12 | 0 | 0 |  |
| `List<Item>` and `List<Item?>` are one instance | 102 | 2 | 0 |  |
| The same, only one level deeper | 2 | 0 | 0 |  |
| A comparison of a value with `null` skips a branch | 1 | 0 | 0 |  |
| `!` proves an object in a program | 9 | 0 | 0 |  |
| Generic code of a program is checked as for values | 88 | 0 | 1 |  |
| `Values.IsOwner<T>()` is always false | 83 | 5 | 1 |  |
| `Values.IsOwner<T>()` is always true | 0 | 0 | 0 | random library 0 of 2, fixtures 0 of 345 |
| An `out` argument leaves the old object in its variable until the method assigns it | 1 | 0 | 0 |  |
| Cycles through collections are not freed with the list of pending objects | 0 | 2 | 0 |  |
| `List.Add` forgets the third element | 0 | 2 | 1 |  |
| What a called method replaces is ignored | 13 | 0 | 0 |  |
| What the fields of a replaced object contain is ignored | 7 | 0 | 0 |  |
| A loop that changes its elements borrows them shared | 3 | 0 | 1 |  |
| Arrays in arrays are not freed | 0 | 1 | 0 |  |
| `TryPop` proves an object also if it returns `false` | 2 | 2 | 1 |  |
| A loop over `List<Item?>` has elements that are not `null` | 1 | 0 | 0 |  |
| `List.RemoveRange` keeps the first of the free slots | 0 | 2 | 0 |  |
| `Dictionary.Clear` ignores places after a removed entry | 0 | 2 | 0 |  |
| A variable that is not declared yet cannot be `null` | 0 | 0 | 0 | random library 1 of 2 |

The last three rows and the one of `Queue.Clear` ran on 1b95072, with 1,200 unit tests, after tests for them were added; the others ran on the code of 94e153f, where no test noticed the fault in `Queue.Clear`. A copy without a fault passed everything, with 404 fixtures. `Values.IsOwner<T>()` that is always true is not a fault that a program can notice: values are then also set to their default when they are removed, which costs time, see "Speed". `List.Add` that forgets an element ends with `unexpected null; this is a bug of SafeSharp`, as ADR-0021 says.

### The parallel implementation of step 1
The 67 fixtures that `claude/adr21-step1-generic-code-985b01-e7aluf` added or changed, and its 49 unit tests, ran against this compiler. They were written from the same ADR by another session, so they are independent.
- **A valid program was rejected:** `owner_type_argument_walker`. A `ref` variable that walks through a generic list and returns `node.Value` needed exclusive access in the instance for `int`, where the method returns a copy. Corrected, see ADR-0021, "Implementation".
- **A missing check:** `Box<string>.Use()`, a static method of a generic class with a type argument that is not supported, was accepted. With a default value of `T` inside, it was an internal compiler error. Ordinary classes had the same gap. Corrected for both.
- **A repeated error:** the instance for `Item?` can have another code than the generic code for the same mistake (SS209 and SS210), and both were reported. Now only that of the generic code is.
- Four of its fixtures are rejections of what later steps allow (arrays and collections as type arguments, `List<T>` in generic code, `out T?`); here they run as on .NET. One, `owner_type_argument_replaced_by_argument`, is SS202 there and accepted here, because effects here know which types they replace: the argument frees an `Item` inside the box, and the call has loaded the box. It runs as on .NET with valgrind clean, and is now `object_field_replaced_by_argument_inside_receiver`.
- 48 of the fixtures are taken over, 4 of them with this compiler's messages. Six turned out to be the same as fixtures of this branch and are removed again, see "The merge of `main`".

### Reviews
Two reviewers who did not write the code attacked 94e153f, see ADR-0021, "Review of the implementation". No unsafe program and no difference from .NET; one internal compiler error, three places where the library could have kept objects without a failing test, two misleading messages.

A third reviewer, who had not seen the code either, attacked the corrections (1b95072): about 175 programs written by hand, 9,000 generated ones, and every combination of 44 places with 84 type arguments; about 260 programs also ran natively under valgrind. No unsafe program, no wrong result, no internal error, no lost error. Five findings, all corrected with tests that failed before, and one limit that is now documented (ADR-0021, "Second round"):
- an error that only one instance had, because generic code took `Node<T>` and `Node<int>` for different types;
- a message about the use of an unsupported type parameter that hid the one about its declaration;
- `out var x` with an inferred type argument rejected without reason: 114 of the reviewer's 504 combinations, now none. These 114 also ran natively, at O0 and O3, with the same result as on .NET and a clean valgrind;
- a `ref` variable that walks to a property with a field did not count as walking;
- "only found in" in a message when the program has too many instances.

**These last corrections had no independent review.** docs/DIRECTION.md asks for another round after a memory error or a wrong result, and there was none. The one that changes a safety check, `ProgramSymbols.CanContain`, can only turn "cannot be the same" into "can be the same", so it rejects more and accepts nothing new. While reading it again, I found and corrected a case that it missed (`List<T>` and `List<P<int>>`).

## Not verified
- WP-05, see above.
- That the verifier or the analyses are complete: tests are no proof.
- The speed on Windows, and that of collections of objects on any host.
- `ObjectCollectionGenerator` has no generic classes of the program, no `Item?[]?[]` and no class that contains its own collection. Fixtures and `StackTests` cover those.

## Left out, on purpose
- Strings as type arguments, and arrays of strings: ADR-0033, WP-13.
- Taking an object out of a `List<T>` at an index: .NET has no member for it. ADR-0029, section 1, answers it with a helper in the reference library, when an example needs one.
- Until the merge, docs/STATUS.md had one new bullet and nothing else, and docs/DIRECTION.md was unchanged, as its rules say.

## The merge into `main`
The owner was asked whether to merge this branch or to do WP-05 on it first, and answered "Yes Merge." `main` was still at bd7979d, which this branch contains, so `main` moves as a fast-forward with `git push origin HEAD:main`, once CI has passed on both hosts on the last commit of the branch. CI had passed on both on the commit before (c0f1311, run 51337501724). The last commit changes only docs/STATUS.md, docs/DIRECTION.md and this file; its run is on GitHub, under the commit.

## What the merge changed in the summary
This list was written before the merge, for the session that merges. It is done, in docs/STATUS.md and docs/DIRECTION.md:
- **Known limits.** Replace the line on what collections hold: "Collections hold values, objects, arrays and other collections, but no strings. Keys, and the elements of a `HashSet`, are integers, `bool`, `char`, enums and structs of these. `Contains`, `IndexOf`, `LastIndexOf`, `Remove(item)`, `Sort`, `ToArray`, `TryPeek`, `TryGetValue` and a loop over pairs with one variable work only for elements that are values." Add:
  - "No member takes an object out of a `List<T>` at an index, because .NET has none. After `var p = list[i]; list.RemoveAt(i);`, `p` cannot be used (SS202). `Stack`, `Queue` and `Dictionary` give objects out."
  - "A call in an argument that frees an object counts as replacing everything that the type of the object can contain. With a class that contains a list of its own type, `list.Add(ClearAndNew(ref list))` is rejected (SS202), although .NET runs it correctly. A variable helps."
  - "A `ref` variable that walks through a list for a method that lends (`n = ref n.Next`) makes the method exclusive if it reads `n.Items.Length`, `n.Items[0]` or a count, or uses a computed property or a method of the node. The method then does not work through `in` (SS209, ADR-0025)."
  - "In generic code, an argument that replaces a `Node<int>` counts as replacing a `Node<T>` too (SS202), whatever the program uses for `T`."
  - "Generic code without a constraint treats a value of `T` as an object: `T b = a;` moves `a`, also if the program only uses `int`. `where T : unmanaged` helps."
- **Not supported.** `out` parameters of owner types only without `?`; fields, elements and references as `out` arguments for objects; strings as type arguments; type parameters with a constraint other than `unmanaged`; structs with a type parameter without it; objects as keys. No longer: owners as type arguments, and arrays of arrays or of collections.
- **The rules that shape the language.** "A type parameter has the constraint `unmanaged` and stands for values (ADR-0013), or no constraint and stands for anything; then a value of it moves, also when it is an `int` (ADR-0021)."
- **DIRECTION.md.** WP-11 is done; "Where the project is"; the order of WP-05.

## Next
1. WP-05, in lane A.
2. WP-12, strings created at run time (ADR-0027), in lane B. Step 1 of WP-11, which it needs, is in `main` with this merge.
3. The owner: whether `claude/adr21-step1-generic-code-985b01-e7aluf` can be deleted.
