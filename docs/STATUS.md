# SafeSharp status

Last updated: 2026-12-18, and on 2026-12-21 only for the new numbers of the ADRs.

- Milestone: M0 to M6 and M8 complete, and the first two of the three steps of M7. M8 adds loans that end at their last use, methods that return references, and methods, properties and indexers that lend an object without giving it away, such as `people[0]`. M7 adds `List<T>`, `Stack<T>`, `Queue<T>`, `Dictionary<K, V>`, `HashSet<T>` and more of `Math`, for numbers and structs. The programs in `examples/m5` to `examples/m7` show what the language can do: an expression calculator, a word counter, a particle simulation, a balanced search tree, a simulation that moves nodes between lists, a search for the shortest way across a map, a sorted list of measurements with undo, and the Game of Life. `examples/m8` keeps items on shelves and changes them where they are.
- M6, M7 and M8 are not committed or merged yet. M7 and M8 exist in separate copies on this machine, each with a local repository of its own; the branch `m8` contains M7.
- Next: the last step of M7: collections of objects and strings, `StringBuilder`, arrays of owners and strings created at run time.
- Blockers: none.

## Decisions waiting for the owner
- Choose a license.
- Whether to publish the repository. It only exists on this machine and has no remote.
- Whether to commit M6, M7 and M8 and merge them into `main`.
- Whether to keep or remove seven packages of the .NET SDK in the NuGet cache of this user, version 10.0.12, among them the Native AOT compiler. They were downloaded by accident on 2026-12-17, when a test program was started with `dotnet run file.cs`. Nothing uses them.
- Whether to allow the Native AOT compiler package of .NET for the comparison that docs/04 plans.

The owner delegated all decisions about the language on 2026-12-16. ADR-0001 to ADR-0003, ADR-0005 to ADR-0014 and ADR-0023 to ADR-0025 were accepted under that authority and can be changed at any time. These are the ones that shape the language most:
- `in` protects everything behind a reference, not only the variable as in C# (ADR-0009).
- A possible `null` needs a proof or a `!`, where C# only warns. An object that leaves a field must be replaced before anything can see the gap (ADR-0014).
- Strings are only literals, and only ASCII can be read or written (ADR-0011).
- Type parameters need the constraint `unmanaged` (ADR-0013).
- A method that returns an object from a field lends it instead of giving it away, and the compiler infers whether the loan is exclusive from what the caller does. A method with `in` can only lend for reading (ADR-0025).
- The library of .NET is replaced member by member, with the same results and failures. A loop over a dictionary has the order of .NET 10, which .NET does not document (ADR-0023, ADR-0024).

## Environment
Windows 11 Pro x64, 32 logical processors, 31 GB RAM. .NET SDK 10.0.401. rustc 1.92.0, used only as a judge in tests. Visual Studio 2026 with MSVC 14.51. LLVM 19.1.0 `opt` and `llc` come from a .NET SDK workload pack; there is no other LLVM or Clang installation. No global software was installed. Exact versions and hashes: `toolchain-lock.json`.

## Completed
- M1: official C# compilation, allowlists, typed MIR with verifier, LLVM IR, native executables at O0 and O3, commands `check`, `emit-mir`, `emit-llvm` and `build`.
- M2: sealed classes with `int` and `bool` fields, moves, move checking on the control flow graph, insertion of every free, ownership rules in the MIR verifier.
- M3: `ref`, `ref readonly` and `in` references to `int` and `bool` variables and fields, loans that last until the end of a block or call, loan rules in the MIR verifier.
- M4: `int[]` with one owner, zero initialization, `Length`, checked indexing, references to elements, a defined end for programs that fail, and preliminary [benchmarks](benchmarks.md).
- M5: all numeric types, operators, conversions and loops, `switch`, structs, enums, members of classes and structs, generics, strings, console input and output, recursion, owners inside of owners, replacing and borrowing owners, references through references, and separate loans for different fields.
- M6: owners that can be `null`, proofs that there is an object before each use, moves out of fields and references, references that move on along lists and trees, and freeing structures of any size without recursion.
- M8: loans that end at their last use, methods and indexers that return references (`ref int First(ref int a, scoped ref int b)`), and lent objects: methods, properties and indexers that return an object that stays with its owner. Each method that lends is compiled in a version that lends for reading and one that lends for changes.
- M7, steps 1 and 2: a library written in the subset, compiled with the program and checked like it. `List<T>`, `Stack<T>`, `Queue<T>`, `Dictionary<K, V>`, `HashSet<T>` and `KeyValuePair<K, V>` for numbers, enums and structs, `foreach` over them, searching, sorting, and more of `Math`.
- ADR-0001 to ADR-0014 and ADR-0023 to ADR-0025. ADR-0004 (self-hosting direction) was accepted by the owner; nothing of it is implemented. ADR-0023 to ADR-0026 were ADR-0015 to ADR-0018 until 2026-12-21: `main` has its own ADR-0015 (Linux x64 target), and ADR-0019 to ADR-0022 were taken: ADR-0021 by this branch, the others by other branches. Commit messages from before keep the old numbers.

## Results
Command: `dotnet test SafeSharp.slnx`, Debug configuration, 2026-12-18, on the copy with M7 and M8, about 6 minutes on 16 of the 32 logical processors.

| Suite | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| Unit | 893 | 0 | 0 |
| Integration | 1,391 | 0 | 0 |

Runs before the corrections of the third and of the second M8 review also passed, with 891 and 1,391, and with 883 and 1,380 tests.

The ADRs of this branch got new numbers on 2026-12-21, which changed 51 lines of comments in `src` and `tests`, and the `expectedReason` of five fixtures, which no test compares. This branch adds only documents to `m7s3`. The same command passed after, on 50c56d8, with 935 unit and 1,439 integration tests, none failed or skipped, in about 6 minutes: the same counts as before, on b1301f3, which outside `docs/` is the same tree as 20f4952. No project and no test reads `docs/`.

What the suites contain:
- **Gates:** the sixteen programs in `examples/`, unchanged, through `dotnet build` and natively at O0 and O3, with the same output and exit status. The executables have no CLR header, import only KERNEL32.dll and run with an empty environment.
- **Fixtures:** 255 programs compared across .NET, native O0 and native O3, and 395 programs that must be rejected with a given code and line. 105 programs must fail in the same way: the same output, then an exception on .NET, and the matching message and exit status 134 natively. The official compiler confirms which of them are valid C#.
- **Rust:** 214 of these fixtures have a hand-written Rust equivalent. rustc must accept it, or reject it for the matching reason. Three are marked as conservative: rustc accepts them, SafeSharp rejects them, and the ADRs explain why.
- **Memory:** every accepted fixture from M2 on runs on a checked heap that counts allocations and makes freed memory inaccessible.
- **Random tests:** each run generates 100 programs with every type, operator and statement, 300 programs about ownership in C# and Rust, 60 of them with lent objects, 40 programs with collections, and 40,000 control flow graphs. Of the 12,000 graphs with owners that can be `null`, up to 40 of each 4,000 are too large for the exact model and not checked.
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

## Known limits
- One platform: Windows x64.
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
- The checked heap of the tests is limited to 200,000 objects for each program.
- Proofs about `null` are local to a method and follow only direct comparisons. A comparison that is stored in a `bool` variable proves nothing.
- Loans end at the last use of their reference, but a loan of a part that was named through a reference stays until its own reference ends. Some programs that rustc accepts are rejected, see "Differences from Rust" in ADR-0025.
- A variable with a lent object can only move on to a part of that object through a field. `n = n.Following()`, `n = other.First()` and `n = null` are rejected, where Rust accepts them.
- A method that lends is compiled twice, once for reading and once for changes, so its code is larger.
- Collections hold numbers, `bool`, `char`, enums, `KeyValuePair` and structs of these, not objects or strings. Keys cannot be or contain `float` or `double`, and `Sort` needs numbers that are not floating-point, `bool`, `char` or enums.
- A loop over a collection uses internal members of the library, not an enumerator. Changing a collection inside its own loop is rejected (SS202), where .NET throws only for some changes.
- A program that uses the library takes longer to compile, see the compile time above.

## Not supported, rejected with a diagnostic
`?.`, `??` and `??=`, `string?` and nullable values such as `int?`, `out` parameters of owner types, comparing two references, arrays of owners or strings, owners as type arguments, moving an owner out of a field that cannot be `null`, strings that are created at run time, writing floating-point numbers, inheritance, interfaces, static fields, nested types, delegates and lambdas, pattern matching, tuples, `checked`, exceptions, threads, moving a reference on to anything but a part of what it refers to, conditional expressions that lend an object, references stored in `ref struct` types such as `Span<T>`, more than one source file, and the .NET library except for the members in ADR-0011, ADR-0023 and ADR-0024.
