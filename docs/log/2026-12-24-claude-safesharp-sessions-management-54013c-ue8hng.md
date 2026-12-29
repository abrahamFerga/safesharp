# 2026-12-24, `claude/safesharp-sessions-management-54013c-ue8hng`: WP-12, strings created at run time

A Claude Code session on a cloud VM (Linux x64, 4 processors, SDK 11.0.101, rustc 1.92.0). Started from 138b448, the commit that `main` gets when its CI has passed.

## The request
The owner, on 2026-12-24: "Continue, everything is on main now I thinki. Continue with the next milestones".

## Packages
- WP-12, ADR-0027: this session. Started.
- WP-07 (printed contracts) and WP-17a (the flagship on .NET): one agent each, in its own copy of the repository, with logs of their own. Started.
- What a second group of agents had begun on the owner's computer on 2026-12-23 was not used. It is only on that computer.

## WP-12
### Step 1: strings are owners in MIR (32060d0)
Strings have a count in front of their characters, every C# copy is a share, and every scope releases what it holds. Programs mean what they meant.
- Linux: the integration tests, 2,167 passed, 0 failed, 68 skipped, in three processes. 1,045 fixtures and examples have the same verdict and message as with the compiler of 138b448. In the full run of the unit tests, 1,318 passed and 6 failed, all because they expected the old layout or an old message. After they were changed, only the test classes concerned ran again (148 passed), and all of them in step 2.
- `Join` for hand-built MIR moved from this step to step 2, where the lowering needs it.
- **Not measured:** the limit of 10 % for the slowdown at O3. The benchmark program runs on Windows only.
- **Hole, closed in step 2:** `s += box` with an operator of the program copied the old string without a share, which ended the compiler with an internal error.

### Step 2: strings are created
`+`, `+=`, interpolated strings, `Substring`, `string.Concat`, the constructors with a `char` and a count or a `char[]`, `ToString` of integers, `char`, `bool` and strings, `Equals`, `Environment.NewLine`.
- A text is checked for characters outside of ASCII before any of it is written, also if it has several parts.
- Two fixtures of rejected syntax, `m5/syntax_string_concatenation` and `m5/syntax_string_interpolation`, are gone: SafeSharp now accepts what they show. Fixtures of the forms that stay rejected replace them.
- `RandomLibraryTests.Texts_are_those_of_dotnet_and_freed_exactly_once` runs random programs with strings on .NET and, at O0 and O3, on the checked and on the normal heap. Its 40 seeds pass.
- Found by the new fixtures: `Console.Write(a + F())` added the write to the block in front of the call, so the verifier refused the program.
- Fixtures with `null` strings come with step 3.
- Integration tests on d796c3d, Linux: 2,234 passed, 1 failed, 68 skipped. The failure was a wrong expected message in the new fixture `string_plus_cast_to_object`, corrected with step 3.

### Step 3: `string?`
A string can be null where its type says so. The rules for owners that can be null apply, with one addition: a copy keeps the proof. New are `??` for strings, `string.IsNullOrEmpty`, `case null`, and `out string` with a variable of type `string?`.
- `ref string` accepts a `string?` after a proof, as `ref` does for objects. Without one it is SS212.
- `null ?? s`, with a literal without a type, stays SS100. `(string?)null ?? s` works.
- Removed fixtures, because SafeSharp now accepts what they show: `m5/syntax_null_coalescing`, `m5/syntax_string_null`, `m6/null_string`. New ones cover the forms that stay rejected, and each thing that ends a proof. These are fixtures and not the unit tests that ADR-0027 asks for in this step.
- Among the 1,045 earlier fixtures and examples, only these three have another verdict. Five have another message.
- Unit tests: 1,364 passed, 0 failed. The random programs now have strings that can be null; the 40 default seeds pass.

- Integration tests on 480c060, Linux: 2,287 passed, 0 failed, 68 skipped. CI run 51478833677 on it passed on both hosts.

### Independent review of steps 1 to 3
A separate agent reviewed 480c060 without knowing the author's conclusions: 368 hand-written cases, 2,100 programs of its own generator, 400 of ours and 2,468 mutants of MIR. It found no memory error, no wrong proof about `null` and no hole in the verifiers. It found six other faults:

| Finding | Result |
| --- | --- |
| SS900 for a `return` before the declaration of an `out string x` (new since step 1) | fixed; `string_out_after_return` |
| SS900 for a compound assignment to an indexer with a `string` parameter (new since step 1) | fixed; `string_indexer_key` |
| `Substring` and `Equals` reported the failure of an argument where .NET reports that of the string | fixed; `string_substring_order_*`, `string_equals_order_null` |
| `s!.Equals(a[5]!.N)` reported `null` before the index | fixed; `string_equals_order_argument` |
| `Console.Write(a + b)` writes a text that is too long for a string | kept, written down in ADR-0027 |
| `new string(null!, 0, 0)` says `null reference`, .NET `ArgumentNullException` | kept, written down in ADR-0027 |

One of our 400 programs failed because the generator let a string grow without a limit; corrected.

### Step 4, first half: arrays of strings
`string?[]` starts with `null`; `string[]` needs all its elements when it is created (`NewArray` in MIR), except with a constant length of 0. A copy of an element is a share.
- A comparison proves nothing about an element, as for objects (ADR-0026). The message says to use a variable.
- `List<string[]>` and `Box<string[]>` are now accepted: an array of strings is an owner like any other.
- Removed fixtures, because SafeSharp now accepts what they show: `m5/syntax_array_of_strings`, `m7/string_null_array`.
- The random programs have arrays of strings. Seeds 1 to 100 pass.

- Integration tests on 0ea67ef, Linux: 2,310 passed, 0 failed, 68 skipped. CI run 51486483820 on it passed on both hosts.

### Step 4, second half: structs with strings
A field of a struct can be `string?`; `string` is SS212. Every copy of such a struct is a share of each string in it, also the hidden copies of C#. As a type argument, at any depth, it is SS100.
- `SharedValues` computes from the fields which structs these are. The verifier, the ownership analysis and the emitter use it; the front end keeps the same knowledge per class. No mark in the type can be wrong.
- The emitter writes a function that shares and one that releases for each such struct.
- Removed fixtures: `m5/syntax_string_in_struct` (now SS212: `m7/string_struct_field`), `m7/string_null_in_struct` (now accepted).
- **Slow builds at O3, found by the random programs.** `opt` and `llc` needed 76 s for one program of about 200 lines, and `llc timed out` failed the test. On Linux `safesharp_fail` ends in a loop around `_exit`. LLVM inlined it into a method that always fails, which then had no way out, and the post-dominator tree needs time that grows with the square of the size there. `safesharp_fail` is now `noinline`: 8 s for the same program. The attribute promises nothing to the optimizer. Nothing else is `noinline`: for the functions that count strings it cost 55 to 60 % in a loop that only copies strings.
- The random programs have structs with strings. Seeds 1 to 100 pass at O0 and O3, on the checked and the normal heap.
- Old and new compiler on 1,043 sources: only the intended messages differ.
- This half and the correction above have had no independent review.

- Integration tests on 1c45df6, Linux: 2,319 passed, **2 failed**, 68 skipped. `GateTests` for `m7/Route.cs` and `self-hosting/ReferenceLiveness.cs`: the executables at O3 import `memset`, which was not on the gate's list. The cause is `noinline` on `safesharp_fail`; see ADR-0015, "Deviations". `memset` is on the list now, `memcpy` and `memmove` are not.

### Step 5: `StringBuilder`
A class of the library in SafeSharp, on one `char[]`. It has the members of ADR-0027, section 7.
- `Append` and `AppendLine` with an interpolated string append part by part, as the handler of .NET does. A hole sees what was appended before it. No part can replace the object (SS202).
- The library can have classes without type parameters and an `override` of `ToString()`; a program still cannot.
- ADR-0027 said that `sb.Append(sb.Append(1).Length)` is SS202. It is accepted and gives what .NET gives, so the ADR is corrected.
- `tests/contracts/library.txt` got the contracts of the new class; no other contract changed.
- The random programs use a `StringBuilder`. Seeds 1 to 60 pass at O0 and O3, on the checked and the normal heap.
- Integration tests on 2731cd3, Linux: 2,352 passed, **13 failed**, 68 skipped. All 13 were wrong expectations of new fixtures in `failing/m7`: a mistake in the script that wrote them named the wrong exception. Corrected in the next commit but one; all 176 tests of failing fixtures passed after that. The programs behaved as on .NET.
- CI on fde1e02 (run 51502451173): passed on Linux, **failed on Windows** in `string_builder` and `string_builder_interpolated` (4 tests). Both fixtures wrote a length that includes a line end, which has one more unit there. The native program and .NET agreed. The fixtures no longer write such a length; on .NET they were also run with `"\r\n"` in place of the line end, with the same result.

### Independent review of arrays, structs and `StringBuilder` (480c060 to 2731cd3)
A reviewer that did not write the code reported no memory error, no wrong result, no wrong acceptance, no wrong proof about `null` and no crash of the compiler. Its own runs: 1,200 random programs (949 accepted, all as .NET), 181,245 mutated sources (no SS900; 330 of the accepted ones were run, 327 as .NET, 1 stopped at a character outside ASCII, 2 not comparable), 14,102 mutated MIR programs on the checked heap (2,500 accepted by the verifiers, no crash or leak, 11 did not finish), and 213 programs written by hand. It ran nothing on Windows. Its findings:
- `opt` at O3 takes minutes for a method that creates thousands of strings: 16 to 28 s for 1,000, 86 s or more for 2,000, and a timeout (SS300) for 5,000 or for 2,000 separate locals. O0 works. Not corrected; in "Known limits".
- `log.M.Append($"{log.Next()}{log.M.Length}")` is SS212 if `M` is a `StringBuilder?` proven before, because the call in the first hole ends the proof. `!` helps. Not corrected; in "Known limits".
- A wrong comment and a comment in the wrong place. Corrected.

### Step 6: injected faults
15 faults, one at a time, each against the unit tests, the string fixtures and 15 random programs. 14 were found, 13 of them by the tests as they were:
- **A sum of lengths in 32 bits** was not found. New fixture `failing/m7/string_sum_of_lengths`, which finds it.
- **No release on the way for `null` of `IsNullOrEmpty`** has no effect: the MIR is the same without that code, because the ownership analysis frees what is live on only one side of a join. New fixture `string_null_or_empty_of_temporary` all the same, because nothing covered an object that holds the string.
- **Elements of a struct array not released** and **`share` counts nothing** are found by the random programs and the checked heap. The other faults are found by fixtures.
- "Replace releases before it shares" of the ADR was not injected: sharing is an instruction of its own before `Replace`, so this fault cannot be made in one place.

The first version of `string_sum_of_lengths` used an interpolated string. .NET builds that one piece by piece and needed 9.2 GB. On 71f250d (run 51514498218) it ran into the time limit on Windows, the only failure there (2,226 passed, 244 skipped), and the Linux runner was shut down during the tests, probably for the same reason. With `+`, .NET adds the lengths first and needs 95 MB.

The run of 1,000 random programs with strings (seeds 1001 to 2000, 71f250d, O0 and O3): all as on .NET, in 81 minutes.

### Step 7: measured
Numbers and caveats in docs/benchmarks.md. The gate of step 1 holds: five programs without strings created at run time are 1.0 % faster to 6.9 % slower than with the compiler before WP-12; the limit was 10 %.

## WP-08: programs of several files (ADR-0032)
Done while the independent review and the injected faults of WP-12 ran.
- Every command takes files and folders. A folder has the files that `dotnet build` compiles, compared with the list of MSBuild itself in a test.
- The files are sorted by path before anything else. The first draft of the ADR said that no order could matter; the test of the order showed that types and methods get their numbers in the order of the declarations.
- A fixture can be a folder. New: `differential/m7/several_files`, six `negative/m7/files_*`, `SeveralFilesTests`, and the example `examples/m7/Ledger/`, which the gate builds with `dotnet build` and natively.
- `safesharp check JsonFormat SafeSharp.Core` takes the flagship without the script that joins its files. Its first round has 14 errors instead of 32: 8 patterns, 2 `switch` expressions, 2 `Console.ReadLine`, 2 unions.
- On 3a402f9: 1,397 unit tests passed; integration tests on Linux: 2,395 passed, 0 failed, 68 skipped; **CI passed on both hosts** (run 51508069971).
- Independent review of 3a402f9: nothing serious, no wrongly accepted program, no source overwritten, no wrong file in a diagnostic. It split 715 fixtures into one file for each type and got the same verdicts and positions. Its findings:
  - Files such as `Model.g.cs` were rejected with a message that contradicts itself, because Roslyn does not track null in files that look generated. Every file now counts as written by hand.
  - `build Ledger -o ledger` was refused on Linux, because the names were compared without case. Corrected.
  - Errors about tokens in a file were not shown if an earlier file had an error. Corrected.
  - A FIFO named `*.cs` in a folder makes the compiler wait. In "Known limits", as direction 1 says for special files.
  - `./z.cs` and `z.cs` can sort differently next to a folder, so MIR can differ between these spellings. As the ADR says; not changed.

## WP-13, first part: `Console.ReadLine` (ADR-0033, section 1)
- The flagship needs only this member from WP-13, so it comes first. Strings as type arguments and keys are section 2 of the ADR, open, with nothing implemented.
- Measured on .NET 11.0.101 before the code: which characters end a line, `Read` and `ReadLine` mixed, and that .NET waits after `\r` for the next byte. The native program does the same.
- `ReadLine` is a library method in the subset. New trusted code: `peek_input`. Filling the buffer is now a function of its own for each host, `fill_input`, which `read_input` uses too.
- Independent review of 5fccbf1: nothing serious. 600 random mixtures of `Read` and `ReadLine` on Linux and 500 with the runtime of Windows on a fake C runtime were the same as on .NET, at O0 and O3. Findings: input typed into a terminal can differ after Ctrl-D in the middle of a line (now a known limit); the ADR listed tests that did not exist (added: the pause in a pipe, the runtime text, the runtime of Windows); `Console.Title` and other properties are now SS206 in place of SS100, still rejected.
- 1,398 of 1,399 unit tests passed; the other one wrote the new contracts of the library (two additions, no change). `TextTests` and the rules for fixtures: 47 passed.

## Results on f027d16
- Linux VM: 2,420 integration tests passed, 0 failed, 68 skipped.
- CI, run 51523650886: Linux passed. On Windows 1,399 unit tests and 2,235 integration tests passed, 0 failed, 253 skipped, **but the job was cancelled** at its limit of 60 minutes while it uploaded the results, so the run is not green. The limit is now 90 minutes (ADR-0022).

## Merged into this branch
- **WP-17a** (70dc7f9). Checked before the merge: `compare.sh` has 83 passed and 0 failed, `check-today.sh` prints 36 errors, and only new files changed. `DIAGNOSTICS.md` shows the compiler of 138b448, so its parts about WP-12 are out of date.
- **WP-07** (5018038). Its changes to the inference were read before the merge: they expose results and move one rule, and change no verdict.
- Neither had an independent review.

## A finding for WP-10, buffered output
A buffer that is only flushed when it is full, before reading, before a failure message and at the end loses output when the program ends in another way: by a stack overflow, which has no message (ADR-0010), or by a signal. .NET has written that output already, because `Console.Out` flushes after each call. WP-10 therefore needs a decision in an ADR first. An option without this problem: one system call for each `Console.Write` or `WriteLine`, where the native program makes one for each part of the text today. It gives less, but changes nothing that can be seen.

**Decided** later the same day as [ADR-0040](../decisions/ADR-0040-output-buffer.md), see WP-10 below.

## WP-14: unions of values, patterns and `switch` expressions (5e7acb3)
Phase 1 of ADR-0020 and [ADR-0039](../decisions/ADR-0039-patterns.md). Unions of values; `is`, `case` and `switch` expressions with constants, relations, `not`, `and`, `or` and case types. An independent review found one wrong acceptance: a string in an array or field was not read when no test needed it, so a failure of .NET was missing. Corrected in 65c2c29.
- Minor findings, not corrected: a `switch` over more than 200 case types compiles slowly (the official compiler does as well; SafeSharp 2.4 times as long); `s switch { not null => 1 }` for a `string s` is SS213; a union with 1,024 cases is reported with 1,025; messages about loans can show the internal name `o.V.tag`.

## WP-15: `Option<T>` and `Result<T, E>` (bacf731)
ADR-0028 as built: one source for both targets, `SafeSharp.Core.dll` for .NET. For values only.

## WP-09: UTF-8 (65c2c29)
[ADR-0031](../decisions/ADR-0031-environment-contract.md): input and output are UTF-8, and .NET in invariant mode is the reference. 300,000 random bytes, echoed, are the same as on .NET at O0 and O3. All 83 cases of the flagship now pass natively at O0 and O3 (`FlagshipTests`).

## WP-10: one system call for each write (65c2c29)
[ADR-0040](../decisions/ADR-0040-output-buffer.md) departs from the text of the package, which asked for a buffer for the whole program: that would lose output when the program is killed or runs out of stack. Measured: 3.4 to 4.0 s before, 0.59 to 0.69 s now, .NET 0.97 to 1.12 s.

### Independent review of WP-15, WP-09 and WP-10
60,000 random items of input, output with halves of pairs at every border, orders of writes and failures: no difference from .NET and no memory error. It ran nothing on Windows. Findings:

| Finding | Result |
| --- | --- |
| **Wrong code:** `u is int and > 3` for a union compared the number of the case with 3; the check that a `switch` covers everything was wrong in the same way. From WP-14 | rejected (SS100) as `u is 5` already was; five negative fixtures |
| `WriteLine` of a string made at run time needed two system calls | fixed |
| Out of date: ADR-0028 (tests), ADR-0033 and the flagship's list (ASCII); wrong: ADR-0040 on long texts of .NET | corrected |

## WP-13, second part: strings in collections and as keys (ADR-0033, section 2)
`List<string>`, `Dictionary<string, V>`, `HashSet<string>`, `Box<string>`, and structs with strings in their place. A string is copied where an object would be moved, so generic code needs no new rule.
- Trusted code that is new: `random_seed`, with `getrandom` and `rand_s`. The hash itself, SipHash-1-3, is a library method in the subset. It gives the numbers of a second implementation, which agrees with CPython.
- Twelve fixtures of rejected programs are gone, because SafeSharp now accepts what they show. New ones cover the forms that stay rejected.
- The random programs with collections have strings and structs with strings, as elements and keys: seeds 1 to 400 pass at O0 and O3. Memory errors and leaks: none.

### Independent review of the second part of WP-13
No memory error, no leak and no hole in the patterns, in 246 random programs with strings in collections and 950 random methods with patterns. It ran nothing on Windows. Findings:

| Finding | Result |
| --- | --- |
| **Wrong acceptance:** a field or property `KeyValuePair<string, V>` in a class was accepted without a value. Reading the key ended the native program with 134 where .NET gives `null` | rejected (SS100), as ADR-0033 said |
| Assigning a pair to one with another `?` was an internal error (SS900). The MIR verifier stopped it | SS212, eight fixtures |
| ADR-0033 promised more for a pair with `string?` than exists | ADR amended |
| Outdated comments, and "pattern matching" as unsupported in the status | corrected |

## WP-02: one LLVM for every host
The compiler takes `SAFESHARP_LLVM_BIN`, or the tools that the bootstrap checked in this repository, and nothing else. A pack in `Program Files` is not looked for, so the laptop needs `tools/windows/bootstrap.ps1` once. `bootstrap.ps1 sdk` unpacks the pinned .NET SDK into `artifacts/`, after a check of its SHA-512; the Windows job of CI installs its SDK that way. The lock file has one set of hashes.

## WP-06: Native AOT as the third target
- The hosts lack nothing: the compiler is a NuGet package (11.0.1, lock file in `tools/native-aot`), and the linker is the one that SafeSharp uses.
- `NativeAotTests` builds more than the package asked for, because a build takes only a few seconds: every differential and failing fixture, the examples and the 83 cases of the flagship. It is skipped without `SAFESHARP_NATIVE_AOT=1`. The workflow "Native AOT" sets it, each night and by hand; both start only when the file is in `main`, so until then it also runs when its own files change.
- Result: all three tests passed on Linux in 17 minutes. No difference from .NET and no trimming or AOT warning. This is also the Native AOT run that the gate of WP-14 asks for. The workflow then passed on both hosts on af1884c.

## WP-16: the gate
The workflow "Stack on Windows" runs `Unlimited_recursion_ends_the_program` 50 times in a row on two runners. On af1884c (run 51558678024): **0 of 50 failed on each runner,** an AMD EPYC 9V45 and an EPYC 9V74. The gate is met.

## WP-04: records
docs/STATUS.md is the summary. Its "Results" and "Independent review" and the implementation sections of ADR-0015 are in three files of this folder, with no change but the targets of links. A script compared them: 1,560 lines moved, none missing.

## WP-18: benchmarks
- The benchmark program runs on Linux, has Native AOT as a fourth side, and measures four more programs and the JSON tool. For that tool there is a Rust version, `programs/Json.rs`, which gives the expected output in 62 of the 63 cases with files; it does not take a lone carriage return for a line end.
- Measured on af1884c on the cloud VM, see docs/benchmarks.md. In short: as fast as Rust and faster than .NET in calculations; about half as fast as .NET with collections and strings; on the JSON tool faster than CoreCLR, slower than Native AOT and Rust; the least memory and the smallest files. The laptop still has to measure for Windows.

## ADR-0034: interfaces as constraints
- `interface`, `where T : IShape` and `[Pure]`, for classes, structs and values, without boxing and without a table. The decision and the rules are in ADR-0034. `IComparable<T>` and keys of own classes, which docs/DIRECTION.md expected here, are left out for the reasons that it gives.
- MIR, the analyses, the verifiers and the emitter did not change. New are `InterfaceContracts`, the effects of a method without a body, and the choice of the implementation where a call is lowered.
- Found while testing: the effects of a generic class that is only used through an interface were missing (SS900). They are now inferred for all sets of type parameters.
- 48 negative and 2 differential fixtures `interface_*`; rustc rejects the seven that have a Rust version with traits.

## WP-19: the API on .NET
- `examples/v02` is the API of ADR-0035 as ordinary C#, with several threads. The types that it needs are drafts in `SafeSharp.Core`, for .NET only: `Listener`, `Connection`, `IoError`, `Threads`, `IWork<TShared>`, `Locked<T>`, `IChange<T>`. README.md there has the list of what SafeSharp rejects: resources, sockets and threads, and nothing else.
- `ApiTests` sends valid and broken requests, one byte at a time and many at once, with one thread and with four, and compares every byte. It found one mistake: the version `HTTP/1.1` with a space behind it got 505 instead of 400. The Rust version gave the same bytes for 31 requests that a script sent on Linux; no test compares them yet. Nothing ran on Windows yet.
- A lock lends its content through an interface with one method, `Change(ref T value)`. That answers an open question of ADR-0035: with `using`, the content would need a reference in a field.
- The JSON tool of v0.1 reads its lines from a class `Input`, so that the API can give it a text. DIRECTION.md puts this package after the release of v0.1; the goal of 2026-12-24 asks to go on.

## Independent review before v0.1
A separate agent tested the compiler of `af1884c` without seeing how it was made. It ran natively at -O0 and -O3 against .NET, on Linux only: about 16,000 combinations of a use and an effect (the ones that SafeSharp accepts were run), 33 random programs, 50 cases with pairs, and 15,000 inputs for JsonFormat. It found no wrong result, no memory error and no program that was accepted wrongly.

- **One defect, corrected:** SS900 for valid code. A `switch` expression without `_` has a way out that no value can take. If an object was lent while the expression ran, and the expression called something that replaces such objects, that way ended the reference before the hold that needs it. The verifier refused the program, as it should. Now the hold ends on that way too (`switch_expression_during_loan`).
- docs/contracts.md now says that the command takes several files, and in which order.
- Not covered by the review: Windows, interfaces (ADR-0034), random programs over several files, and 32 of its 125 effects.

## Results on af1884c
CI run 51558677723 passed on both hosts. Linux: 1,443 unit tests passed; 2,503 integration tests passed and 79 were skipped, of 2,582. Windows: 1,443 unit tests passed; 2,319 integration tests passed and 263 were skipped, of 2,582.

## WP-20: resources and files (ADR-0036)
- `FileReader` and `FileWriter`, with one implementation for each target. `using` closes them at the same point as on .NET. SS214 reports every place where the compiler would have to free one.
- MIR has a statement `close` and two operations for files. The verifier refuses to free a resource in any other way, and to put one into anything else. That needs no analysis, so an error in the ownership analysis cannot leave a file open unnoticed.
- What Linux does with a path differs from .NET, which removes `..` from the text first. The library does it as .NET does.
- Checks on Linux: 314 paths, 300 of them random, with the same output and the same files as on .NET at -O0 and -O3, and no error or open file under valgrind; `FileTests` with every way out of a block 6,000 times; 27 ways to misuse a resource; hand-written MIR for each rule. The tests ran as root, so a file without permission was not tested.
- Not yet: the independent review. Windows only runs in CI.

## WP-21: sockets (ADR-0037)
- `Listener` and `Connection` are resources like files, so MIR needed only one more operation, for calls of the system that take and give numbers.
- Everything has a time limit, and a listener only listens on 127.0.0.1.
- .NET's `Listener` of WP-19 could block without a limit if another thread took the connection between `Poll` and `Accept`. It does not block any more.
- `SocketTests`: one client against .NET and native programs at -O0 and -O3, with connections that end at once, stay silent, send one byte at a time, are reset, or do not read, and 5 MB in both directions. valgrind reports nothing for a program with most of these connections.
- LLVM now verifies and compiles the whole runtime of both targets on each host. Sockets on Windows only run in CI.

## Independent review of ADR-0034 and ADR-0036
A separate agent tested interfaces and files on Linux: 230 generated programs with resources, 4,138 with interfaces, and 9,400 changed MIR programs for the verifier. It found no memory error, no file left open and no program that was accepted wrongly. It did find, all corrected:

- SS900 instead of an error with a place: `null` stored through a reference to a resource, a resource in `c ? a : b` or `default`, and an interface whose method `object` already has. Now SS214 and SS100 (`resource_cleared_through_ref`, `resource_of_conditional_expression`, `resource_default_compared`, `interface_implemented_by_object_*`).
- **A native program whose standard output was closed by its caller could write its output into a file that it had opened.** The file got the free number. New files and sockets now get numbers from 3 on (ADR-0036).
- ADR-0036 said too much about its invariant, and not enough about relative paths.

From memory of the reviewer, for Windows: pipes, and the root of a drive. Both are as on .NET now, as far as CI shows. Not done: the flags with which .NET opens files that are really named pipes of other programs.

## CI on a869ba3
Run 51574197546 failed on both hosts, for reasons in the tests and one in the code:

- 31 new negative fixtures had no expected message, and one had an old one. They were not run locally before the push. All messages are the intended ones.
- Windows: the API formats JSON with the line ends of the system, as the tool of v0.1 does; the test expected `\n`. A test kept a file open while it deleted the folder.
- Windows: one path of the file test gave another result than .NET. xUnit cut the text off. By the source of .NET, it was the root folder without a drive; the test now shows the line.

## WP-23: threads (ADR-0038)
- `Threads.Run`, `Locked<T>` with `Change` and `WaitFor`, and atomic counts for strings, only in programs that start threads. MIR has three trusted bodies; the verifier compares their signatures, and refuses every other way to the content of a lock.
- The review of the design came first. The most important change: the attempt of `WaitFor` has a test and a change instead of one method, which could lose a wake-up.
- **`examples/v02` compiles natively without a change** and passes every request of `ApiTests` at -O0 and -O3, with one thread and with four.
- valgrind (DRD and Helgrind) reports nothing for two programs with many locks and waits, and reports 26 to 84 places as soon as the atomics or the locks are taken out of the same programs.
- Windows only runs in CI. The review of the code: below.

## Independent review of WP-21 and WP-23
A separate agent tested the threads and sockets of 7370dcd on Linux: 120 generated and about 70 written programs against .NET at -O0 and -O3, 50,300 changed programs through the compiler, valgrind (DRD, Helgrind, memcheck) on about 110 programs, and changed MIR. It found no accepted program with a data race, a use after free, a leak, or a deadlock that .NET does not have. It found, all corrected:

- **Console output could still get into a file that another thread was opening** when the program had been started without a standard output (4 of 100 runs). The runtime moved each new file to a number from 3 on, after the system had already given it the free one. Now `main` occupies the free numbers before anything else. With the reviewer's program, text got into a file in 12 of 1,000 runs before, and in none of 1,000 now.
- **`Connection.Write` waited up to three times its limit** if the other side read nothing. Now a write that the system cut short is `TimedOut`, as on .NET, and the difference in ADR-0037 is gone.
- **The verifier accepted MIR that lends the content of a lock** and then changes it through the lock, a use after free. No source program can do that, because only the constructor of `Locked<T>` names its field. Now nothing but the runtime reaches the content.
- The verifier did not see that the work of `Threads.Run` was a resource, that the shared object was a resource that can be null, or that a change got a lent object as one that it may replace. None can come from a source program either.
- `[Pure]` on a method with code has a message of its own. Two sentences about unions in the documents were wrong.

The same corrections are in the port of the verifier. **They have not been reviewed yet.** Not tested by the reviewer: Windows, the checked heap with these programs, signals.

Results with the corrections, on Linux: 1,480 of 1,480 unit tests; 521 of 521 integration tests for sockets, threads, files, the Linux runtime and the checked heap. In the run before, the echo of 5 MB in `SocketTests` failed once with the native server. The server then returned all of 220 such echoes, 120 of them on an overloaded computer. The test sent from the thread pool, which other tests can block for longer than the server waits, and a client that starts to send too late gives the same failure; so that is the likely cause, not a proven one. The test now sends from a thread of its own and says how much came back.

## CI on 7370dcd
Run 51590033510: on Linux, 1 of the integration tests failed and the job then reached its limit of 30 minutes. The server of `SocketTests` waited 0.3 seconds for a client that had to share the processors with other tests. It now waits 1.5 seconds, and the job has 60 minutes.

## Stage 2 of ADR-0004: the middle end in SafeSharp (ADR-0041)
Steps 1 to 5 are written: `examples/self-hosting/MiddleEnd` reads the lowered program, verifies and analyzes it, and writes the LLVM IR for Windows and Linux. Results on Linux, compared with the compiler on .NET and natively at O0 and O3:
- The same LLVM IR, byte for byte, for every fixture and example that goes to the backend, for both targets, and for 1,000 damaged programs that the verifiers accept.
- The same result of the whole middle end for 2,400 random programs of twelve generators: 1,407 were accepted, and 184 more were rejected before the middle end.
- The native port compiles itself. The program that LLVM makes of its output does the same again.
- On the checked heap, it frees every object once.

The runtime in the port is a table that `SAFESHARP_UPDATE_RUNTIME=1` writes from the one of the compiler; a test compares them. Not reviewed. The tests passed again on both hosts in CI on 45a5993.

## Windows on 7370dcd
Run 51590033510: 1,479 unit tests passed; of 2,736 integration tests, 2,470 passed, 1 failed and 265 were skipped. `Files_behave_as_on_dotnet` failed: for `folder/`, .NET says `NotFound` and the native program said `AccessDenied`. .NET corrects "path not found" only for the root of a drive, the native program did for every folder that exists. ddb4354 compared the full path instead. **That was wrong too:** the error of Windows depends on how the path is written. The session on the owner's computer corrected it, see its [log](2026-12-24-claude-windows-check-2026-12-24.md); this branch contains its commits up to 45a5993, and CI on that commit passed on both hosts.

## `POST /format` and lent strings (ADR-0042, 2026-12-26)
The API was the slowest of seven servers at `POST /format`. The profile (callgrind) showed no waste in input and output, but every call with a string counted it with two atomic operations, once for each character of the answer. Now a method that only reads a string gets it lent. One connection, 10 KB, three runs of 3,000 requests with a client in Python on this shared VM: 1,108 to 1,112 microseconds before, 372 to 377 after. That compares two versions of SafeSharp, and nothing with other servers; docs/benchmarks.md still has the measurements from before.

Tests on Linux: 1,480 unit tests passed and 19 new ones. Of 2,751 integration tests, 2,668 passed, 71 were skipped, and 12 failed, all because the change to the port did not compile. After its correction, all 13 tests of `MiddleEndTests` passed; the other tests were not run again.

**Independent review of c459b2f.** A separate agent compared the compiler before and after with .NET: 788 random programs run natively, 2,429 more only compiled, every fixture and example, and larger programs with threads and locks, also under valgrind. It found no wrong result, no memory error and no leak, and one defect: valid programs such as `var p = d[k]; d.Remove(p.Name);` ended with SS900, because the pass lent a string behind a local reference while the call changed its owner. 129 of 723 random programs with objects were affected; no test in the repository had seen it. Such strings are counted again (`string_lent_reference`). After that: 2,400 new random programs of its generators without an internal error or a difference, 1,500 unit tests, and the 670 integration tests about strings, threads, texts and the checked heap. The reviewer also notes that no source program reaches the emitter's code for a lent `null` string or for binding a reference to a string again.

## CI on 1740a15
Run 51999045654: Linux passed. On Windows, 1,500 of 1,500 unit tests passed; of 2,753 integration tests, 2,487 passed, 265 were skipped and 1 failed: `The_verifiers_report_the_same_errors_about_damaged_programs`. The two new fixtures changed the random choices, and in one damaged program the name of a method got a letter outside ASCII. The test ran the managed side with the code page of the console, which the harness allows only for ASCII, so the harness could not read its answer. The compilers did not differ. The test now uses the host with a UTF-8 console, like the other tests. On Linux, all 13 tests of `MiddleEndTests` pass; Windows runs in CI.

## Benchmarks on Linux (2026-12-26)
Measured with the compiler of 1740a15 on this shared VM, with nothing else running: the main benchmark (80 minutes, now with files and threads in Rust), the API with 1 to 1,024 connections, and ten minutes of load for the memory. The results are in docs/benchmarks.md and docs/benchmarks-api-linux.md. A first main run was lost when the container restarted.

- `GET` is as fast as Rust and 1.5 to 3 times as fast as the same source on .NET. After 80,822,388 requests in ten minutes the server had 3,108 KB.
- `POST /format` is still less than half as fast as Rust, and `PUT` half as fast with many connections.
- **Tried and not adopted,** each through a library loaded before glibc, without a change to the compiler. A lock that spins before it sleeps: `PUT` with 16 connections 134,830 to 136,943 per second instead of 133,415 to 138,693. Waking the waiting threads after the lock is free: 30% faster when 16 threads take turns, 10% slower with 4, and 3 to 12% slower for most cases of one lock and the queue.
- With this, WP-22 and WP-24 have their measurements, on Linux but not on the quiet computer that ADR-0035 asks for. On Windows, only one connection has been measured, before ADR-0042.
- The NuGet cache of this VM holds `microsoft.aspnetcore.app.runtime` for both systems, which ADR-0035 does not approve. An earlier Native AOT build must have fetched it; the runs of today set the variable that prevents it.

## CI on 6390d89
Run 52014284723 passed on Windows and Linux.

## Documents for v0.1 (WP-17)
docs/known-limits.md is the list of known limits for users. The old list from docs/STATUS.md is in docs/log/2026-12-26-known-limits-until-v0.1.md, unchanged. The README says what Linux needs in four lines and links the list. Question 3 below described the message wrongly: `var x = o.P;` with a property `{ get; }` is an error (SS210), as with a `readonly` field.

## Review of the parts that had none (2026-12-26)
An independent review covered WP-07, WP-08, the changes of ADR-0041 under `src/`, the corrections of WP-21 and WP-23, and 1740a15. It ran 1,150 new random programs and found no memory error, race or leak, and no valid program with SS900. It did not cover Windows or the port in `examples/self-hosting`. Two findings, both reproduced there:

1. On Linux, `Connection.Write` of more than 2,147,479,552 bytes gave `TimedOut` and left the rest unsent, because one `write` takes no more and the runtime took the short count for an expired limit. Corrected; `More_than_one_write_of_linux_takes_is_sent` failed before.
2. The verifier accepts MIR in which threads read the input without its lock. No source leads to it. Not changed: ADR-0038 now names these instructions as trusted.

Not decided: with the standard input closed, `/dev/stdin` opened as a file may give `AccessDenied` instead of `NotFound`. .NET does not start then, so nothing says which is right.

## Strings in unions (ADR-0030, step 1)
Case structs can have strings, and `Result<int, string>`, `Result<string, E>` and `Option<string>` work. A copy of a union counts its strings, as a copy of a struct does; only the variable of a pattern needed new code for that. Two differential fixtures, four negative ones, and the random patterns now have strings in unions and results (60 programs on the checked heap). `union_case_struct_with_string` was rejected before and is gone, because it is valid now. `generic_union_of_string` is still rejected, now for its declaration: a type parameter of a union of the program needs `unmanaged`.

An independent review found no leak, double free or null in a `string`, but:

1. SS900 for `Option<string?> o = new Some<string>("a");` and `r is Ok<string> x` on a `Result<string?, int>`. The verifier had stopped a null there. Corrected: SS212, as for any other type argument whose `?` changes.
2. Since WP-15, a variable of type `Option<T>` or `Result<T, E>` could be read before it had a value. C# only warns, from warning level 5, and in a loop .NET keeps the value of the last round while the native program had none, so the results differed. Corrected: CS8880 to CS8887 are errors, also under `#pragma warning disable`. Other warnings of level 5 are now shown as well.
3. The message for `union U(Ok<string>, int);` now says what is missing. The one for `IWork<Ok<string>>` still names the interface instead of its type argument.

The reviewer checked the corrections and found nothing new: every program that had crashed is SS212, and no way was found to read an option or a result without a value. For 1,060 of 1,392 fixtures, warning level 5 adds nothing but the intended errors; the time limit ended that comparison.

Results on Linux with these corrections: 1,500 of 1,500 unit tests; 2,694 integration tests passed, none failed, 71 skipped, most of them for Windows only.

## The candidate for v0.1, and step 2 of ADR-0030
CI passed on b158ce7 on both hosts. **30c6950 is the candidate for v0.1** once CI has passed on it: what follows changes the rules of ownership, and the release does not need it. The owner releases, from that commit or an older one.

ADR-0029 puts structs and unions with objects after v0.1. They start now, under the goal of 2026-12-24 to finish all milestones, as the API, files, sockets and threads did before. The owner can reverse this by not merging what comes after the candidate.

## Structs with objects (ADR-0030, step 2)
CI passed on 30c6950 on both hosts (run 52035257222), so it is the candidate for v0.1. It has no structs with objects.

The step was built in parallel by one agent each for the verifier, the analyses, the emitter, the frontend, the tests and the port, against section 7 of ADR-0030. A review of the rules before that found four programs that would have differed from .NET without a message, and a struct whose kind depended on the order of the declarations. Rules 9 to 12 come from it.

Two independent reviews of the result, one for differences from .NET and one for memory safety, found no accepted program that is wrong. They ran about 4,000 and 2,600 random programs and methods, and about 40,000 damaged versions of one program in MIR. Corrected after them:

1. Messages that named a way out that C# does not allow, or gave no reason.
2. A property that returns `ref readonly` counted as one that changes its object, so it could not be used behind `in`.
3. A class that contains itself through 508 nested structs gave invalid LLVM IR (SS300), and groups of such classes gave far too much of it: 21.7 MB for 2.9 KB of source, now 91 KB. A third review of this correction found no error. It measured that `--opt 3` takes about 35% longer than before for 400 classes that contain each other. The size still grows with the square of the number of such classes, as before; not changed, because no example comes near it.

Results on Linux: 1,787 of 1,787 unit tests. Integration tests before the corrections: 2,894 passed, 71 skipped, 1 failed, all without the 19 of the port, which passed. The one failure was in the test itself: `ContractMirTests` did not know structs that move. After it was corrected, it passed with all fixtures.

CI on fe739dc, with the verifier, the analyses and the emitter only, passed on Linux and failed on Windows. The build of the port in a test did not finish in two minutes while the unit tests ran at the same time. Builds in tests now have six minutes.

## Unions with objects (ADR-0030, step 3)
CI passed on both hosts for ca887a0, the finished step 2 (run 52059835779; Windows: 1,799 unit tests and 2,724 integration tests, 266 skipped; Linux: 1,799 and 2,911, 79 skipped).

Step 3 was built by one agent each for the types, the patterns, the tests of the middle end, and the fixtures and random programs, against section 8 of ADR-0030. The middle end and the self-hosted port needed no new rules, only another text of SS200.

Two independent reviews found no accepted program that is wrong. The first ran about 800 accepted random programs with 6,300 patterns against .NET; with two lines of a rule switched off, its generator found 3 wrong programs in 112. The second ran about 7,000 accepted random methods and chains of 1,000,000 links under valgrind, and about 240,000 damaged programs in MIR went through the verifier (those that it accepted were run for the first 20,000). Corrected after them and after the random tests:

1. Patterns in the initial value of a field always took the union, so valid programs were rejected.
2. In a `switch`, a section that assigns a new union counted as an assignment for the patterns of all later sections.
3. `readonly` methods and fields of a struct counted as places that change, although C# changes a copy there.
4. Messages that gave a wrong reason, or a way out that C# does not allow.

The corrections accept more programs, so the first reviewer attacked them again, together with the corrections of step 2 that had no second review: about 1,050 more accepted programs, no difference. Three messages came from that; their corrections had no review of their own.

Results on Linux at 604f403: 2,184 of 2,184 unit tests; 3,216 integration tests passed, 71 skipped, 0 failed.

## Results and options with objects (ADR-0030, step 4)
CI passed on both hosts for f46e32d, the finished step 3 (run 52077880973; Windows: 2,184 unit tests and 3,021 integration tests, 266 skipped; Linux: 2,184 and 3,208, 79 skipped).

Step 4 is the last step of the ADR: `Result<Node, E>`, `Option<Node>` and `Unwrap()` for them. One agent built the frontend, one the fixtures, the random programs and the example `examples/m8/Settings.cs`, against section 9 of ADR-0030.

Two independent reviews found no accepted program that is wrong. The first compared about 575 random programs and 550 written by hand with .NET. The second ran 6,219 random methods and chains of about 1,000,000 links under valgrind, and the at least 825 damaged programs in MIR that the verifier accepted; it found no memory error. Corrected after them and after the fixtures:

1. An `out` argument whose type differs from the parameter only in the `?` of a type argument ended with an internal error (SS900). For options of strings that was so before step 4. It is SS212 now.
2. A property without a setter counted as a place that changes, although C# changes a copy there, so valid programs were rejected.
3. A pattern was SS100 where C# infers a type argument without saying whether it can be null. It is accepted now; where null could be inside, SS212 still rejects it.
4. Messages that gave a wrong reason or no way out.

The first reviewer attacked corrections 1 and 2 again: about 560 programs by hand and 670 random ones, no difference. Two kinds of valid programs that are still rejected are limits in ADR-0030. Correction 3 and the last text of SS212 were reviewed after they were pushed: 1,453 programs from two tables of sources and uses and 2,013 random ones, no difference. The review found one more valid program that is rejected, also before the correction; it is a limit in ADR-0030.

Decisions of this step that the owner can reverse: `UnwrapErr()` only reads if the error does not move; no `Result<T, E>` with an unconstrained `T` of the program's own generic code; results with objects in arrays, collections and structs stay SS100; `memcpy` is on the list of what a Linux executable may import, because LLVM uses it at O3 in the new example.

Results on Linux at e2d0298: 2,399 of 2,399 unit tests; 3,450 integration tests passed, 71 skipped, 0 failed. CI passed on both hosts for 40c17ee (run 52092076718; Windows: 2,399 unit tests and 3,255 integration tests, 266 skipped; Linux: 2,399 and 3,442, 79 skipped).

## The merge into `main` (2026-12-27)
The owner asked for it ("merge to main"). `main` moved from 138b448 to 40c17ee, a fast-forward to the last commit on which CI had passed on both hosts. The commits after it change documents, and the time limit of the Windows job from 90 to 150 minutes: that job took 84 minutes on 40c17ee and was cancelled at 90 on e7891c9 (run 52105405629), where only documents had changed.

## Preparing v0.1 (2026-12-27)
The owner asked for the release text and for the open gaps of the milestone. After 40c17ee, `main` moved to 3a423d0, a fast-forward to a commit on which CI had passed on both hosts (run 52139653791; the Windows job took 107 minutes). The workflow "Native AOT" passed on both hosts for 40c17ee (run 52139593412).

What the language accepts did not change. Agents that had not written the parts checked them:
1. **Two trials by newcomers** who knew only the README. The first found that the documents did not say how to write a program outside of this repository or what the library has. After the corrections, the second wrote ten programs: three worked at once, five after one correction, two after two. All are the same on .NET and at O0 and O3.
2. **A check of the facts** in the release text. Several claims were wrong or too kind: what the tests compare, how much was reviewed, the speed of the server, the size, and data races. Documents that were behind the code were corrected too.
3. **An audit** of licenses, secrets and downloads. No secret in the files or the history; a fresh clone builds without warnings. The notices were behind the pins, and the README unpacked the SDK without checking its hash. `SECURITY.md` and `CONTRIBUTING.md` are new.
4. **A review of the self-hosted port**, which had none: [ADR-0041](../decisions/ADR-0041-middle-end.md), "Review". The two corrections in the compiler, one condition each in the MIR verifier and the reader of MIR files, have tests but no review of their own.
5. **Better messages** for what stopped the newcomers, and an independent review of them. One part is more than text: a type or method with an unsupported constraint is not checked further after that error. Over 1,781 fixtures and examples, 7,752 generated programs and 9,000 changed fixtures, the version before and the one after accept the same programs with the same LLVM IR. The review found four texts whose advice C# or SafeSharp refuses, and a search that took quadratic time; they are corrected, with tests but without another review.
6. **The time of the Windows job.** The tests held back half of the processors, which is right on the laptop and wrong on a runner. With `SAFESHARP_TEST_PROCESSORS=all` they use all of them; the expected time and the risk are in [ADR-0022](../decisions/ADR-0022-continuous-integration.md).

The first candidate, 555d0b9, had one failed test on Linux: `Diagnostics_show_the_place_of_a_move_only_in_the_message` still expected the text of a message without its new advice.

**The candidate is c70c50b.** CI passed on both hosts (run 52170177083; Windows: 2,472 unit tests and 3,263 integration tests, 266 skipped, job 57 minutes; Linux: 2,472 and 3,450, 79 skipped, 45 minutes), and so did "Native AOT" on both (run 52170175575). On the Linux VM: 2,472 and 3,458, 71 skipped. The commit after it only records this.

**`main` moved to c70c50b,** a fast-forward, at the owner's request ("Move main to c70c50b").

CI failed on Windows for c3ea715, whose code is that of c70c50b: one test of 3,263, `Every_request_gets_the_expected_answer_natively` with one thread at O0. The log shows only that `api.exe` could not be deleted. The 71 seconds of the test fit a server that did not write its first line within 60 seconds: the test then gave up without stopping it, and the running program kept its file. That is a conclusion from the times, not something that the log says. 10,000 starts of the server on Linux, 32 at a time, took at most 0.03 seconds each. The likely cause is in the test, which read the line through the thread pool, while other tests keep more of its threads waiting since they use every processor. The test now reads on threads of its own, stops the server, and says what it did. If the failure comes back, its message shows whether the server or the test is the reason.

Decisions that the owner can reverse: the candidate is the state of this branch with version 0.1.0, not 30c6950, whose version is 0.1.0-m7 and which lacks what was finished since; the Windows job may take 150 minutes.

What only the owner can do: publish (the tag `v0.1.0` and the release), check that the name is free, turn on private vulnerability reporting, which `SECURITY.md` refers to, protect `main`, and measure on a quiet computer.

## The check of the name (2026-12-28)
The owner asked for it. CI for c70c50b on `main` (run 52187741532) and for edf9e47 (run 52188038605) passed on both hosts.

Found under "SafeSharp":
- `github.com/wieslawsoltes/SafeSharp`: a Roslyn analyzer for ownership, borrowing, disposal and service lifetimes in C#. MIT, version 0.4.0-preview.1, 97 commits, last push on 2026-11-16. Its README prepares the NuGet packages `SafeSharp.Analyzers`, `SafeSharp.Contracts` and `SafeSharp.CodeFixes`; none is published yet.
- Three small repositories on GitHub, one of them empty of code, none about memory safety as far as they say.
- No package `SafeSharp` on NuGet, npm, PyPI, crates.io or RubyGems.
- A web search found no company or product. It found "SAFE-SHARP" of Ruko, LLC in the register of trademarks of the United States; the goods were not shown.

Not checked: whether the domains are registered (the network of the session refuses the registry lookup), and trademarks beyond that web search. This is not legal advice.

Conclusion: the name is free as a package, but it is in use for the same language and the same subject. Recommendation: choose another name before v0.1 is published. ADR-0029 calls a rename before a release a mechanical change; after it, the namespace `SafeSharp` is in the programs of users.

The owner decided the same day: "Keep SafeSharp". The release text now says that the two projects are not related, instead of that the name may change. The text at c70c50b still has the old sentence.

## v0.2: the distance to Rust (from 2026-12-28)
v0.1.0 is published: the tag is on c70c50b, and the files that the release text links exist there. The text of the release page itself is empty, and private vulnerability reporting is still off; both need the owner.

The plan is [plan-v0.2.md](../plan-v0.2.md): 16 packages, each built on a branch of its own and merged here. v0.1.0 accepts 12 of the 110 probes.

**L2, floating-point numbers as text (ADR-0044),** merged as 74e7e54. `float` and `double` can be printed, added to strings, formatted with `F`, `G` and `R`, and parsed. The conversion is C# in the library; the runtime has only a new failure message. Its author reports, on Linux: 40 million random `double` and 40 million `float` bit patterns to text and back without a difference to .NET, further runs with short decimals, exact middles and random texts, 2,482 unit tests passed, and the integration classes that it affects. After the merge the three probes pass. Not done yet: the independent review, the complete suite, and Windows.

**L9, objects behind an interface (ADR-0051),** merged as f6e366a and pushed as 3df942f. With L2 together: 2,524 unit tests passed, and 247 of 248 integration tests of the affected classes. The one failure was the coverage check of `MiddleEndInterfaceTests`, which depended on the seed: a wrong interface is now put in on purpose, and programs that the analysis refuses because no source has such an error are left out. It passes with 1,500 and 4,000 programs. The independent review is open.

**The owner measured v0.1.0 on Windows** with other programs closed. The results and what follows from them are in [benchmarks.md](../benchmarks.md#results-on-windows-2026-12-28). My instructions left out 64 and 1,024 connections, so WP-24 still lacks these.

**L1, members of text, numbers and arrays (ADR-0043),** merged as 657f196. With L2 and L9 together: 2,730 unit tests passed, and 1,899 of 1,902 integration tests of the classes for fixtures, the middle end, contracts and gates; 2 were skipped, and the one failure was the test that the corrections above had already changed. It passes since. 35 of the 110 probes are accepted. The independent review is open.

**CI for L2, L9 and L1** (7912f18, run 52341310963) passed on both hosts. The run before it (3df942f) had failed on Windows: six new fixtures expected `\n` where the tests need `\r\n`. The programs were right; `FixtureRuleTests` checks this now for all fixtures.

**Reviews of L1 and L2:** no memory error, and no difference to .NET in invariant mode. The most important finding of both: the README lets users create a project without `InvariantGlobalization`, and there sorting, comparing and searching text, and numbers with a point, follow the culture of the computer. Decision, which the owner can reverse: the members stay accepted, the README and the known limits say what to set, and the compiler warns once if a program needs the setting and its project file does not have it. The search for a part of a text took quadratic time and gets another algorithm. The corrections are in progress.

**L3 with L4 (ADR-0045, ADR-0046)** is merged (28c12e5): `string[] args`, the environment, standard error, `checked`, `throw`, and the file and line of each failure. With it, 44 of the 110 probes are accepted.
CI (run 52352041346) passed 2,783 unit tests on both hosts, and failed 2 of 3,785 integration tests on Linux, 1 of them also on Windows. Both were expectations of tests. `Diagnostics_are_in_the_order_of_the_paths` used `throw null!` as rejected syntax, but `throw` is now checked in a later stage, which does not run if declarations have errors; the test uses `try` with `catch` now. `Damaged_files_are_malformed_for_both` wants 10 files that are still well formed; with format 2 there are 9, and it wants 5 now.

**The corrections of L1 and L2** are merged after it: warning SS104 for programs that need `InvariantGlobalization`, a linear search for text, better hints, and the licence of the Unicode data. On this state: `dotnet test tests/SafeSharp.UnitTests -c Release --no-build`: 2,829 passed. The integration tests with `SeveralFilesTests|Damaged_files|CliTests`: 113 passed, 1 skipped. The other classes run in CI. The corrections have not had their second look yet.

**Review of L9:** no memory error and no difference to .NET. Two statements in the documents were too broad and are corrected.
**Review of L15:** no blocker. .NET crashed where the native program returned an error, without free descriptors and with long timeouts of `Accept`. In correction.
**Review of L12 with L14:** no race and no memory error. Freeing a long chain of `Shared` objects through a list of structs overflowed the stack, and the compiler crashed on two kinds of valid programs. In correction. Decision, which the owner can reverse: a failure in `Main` ends a native program at once, also if a thread is open. .NET waits for that thread.
**L5, L7, L8 and L15** are implemented on their own branches. Reviews of L3 with L4, L5, L6, L7 and L8 are in progress.

**L10 with L16 (ADR-0052, ADR-0058)** is merged (20b8495): types of the program with `IComparable<T>` and `IEquatable<T>`, sorted collections, `PriorityQueue`, one sort for lists and arrays, and `Dispose` of own classes. The warning SS104 now also finds the sorted collections, `BinarySearch` and generic code that compares strings.
Tests: on the branch before the merge, the unit tests and the affected integration classes passed, all fixtures among them, after corrections of tests. On the merged state: 2,897 unit tests passed, and 81 integration tests with `MiddleEnd|ContractMir|FixtureRule|SeveralFiles|TextTests|ComparisonTests`. The fixtures did not run again on the merged state; CI does that. Its independent review has started.
`Damaged_files_are_malformed_for_both` gave another number in another folder: the programs that it changes at random had the full paths of their sources in them. `LoweredPrograms` now uses relative paths, so all tests with random changes are the same everywhere.

**Reviews, all by agents that did not write the code:**
- L3 with L4: no blocker. `unchecked(...)` inside `checked` can end the compiler with SS900.
- L5: two blockers. A `static readonly` struct is calculated at each use, and the check for what can be observed there did not look at field initializers and constructors. Decision, which the owner can reverse: only structs whose creation stores and calculates without a possible failure are accepted.
- L6: five blockers with wrong results, in nested deconstruction, `Deconstruct` of structs, `T == null` for `int?`, `with` on tuple literals, and targets that `Deconstruct` changes. L6 was joined with L10 already and is not merged until they are corrected.
- L7: one blocker. An object initializer in a lambda wrote to the captured object instead of the new one.
None of the code with blockers is in this branch. All corrections are in progress.
Tuples cannot be sorted yet; Rust and .NET can do that.

**CI of b879534** (comparison) passed on both hosts.

**L15 (ADR-0057)** is merged (efd5798): `Connection.Open`, `FinishWriting`, and a `Listener` on any IPv4 address. Its review had no blocker, and its six findings are corrected.
Tests on the merged state on Linux: 2,900 unit tests passed; 2,177 integration tests passed and 1 was skipped (all fixtures, the runtimes, sockets, threads, files, `MiddleEnd`, locations). The new code for Windows has run against a replacement of Winsock on Linux only; CI runs it on Windows for the first time.

**The corrections of L3 and L4** are merged (5abb3d3). `unchecked` inside `checked` is right in all nested forms (about 570 new cases against .NET), and all 21 exceptions have the texts of .NET, also for null and empty messages.
Tests on the merged state on Linux: 2,902 unit tests passed. Of 2,248 integration tests, 2,239 passed, 8 were skipped, and 1 failed: `Only_the_llvm_of_the_bootstrap_is_found` needs LLVM in the folder of the repository, which the separate work tree did not have. With a link to it, the test passed.

**CI of 1bf6152 (connections) and fa5607f (corrections of L3 and L4)** passed on both hosts. The code for connections on Windows ran on Windows for the first time in it and needed no change.

**L7 without owning closures (ADR-0049)** is merged: delegates and lambdas that borrow what they use, also for the library (`List.Sort` and others). The blocker of its review is corrected: an object initializer in a lambda writes to the new object. The same search found that a lambda in a constructor changed a `readonly` struct in a field; corrected too. The corrections were read once more by the session that merged them.
Tests on the merged state on Linux: 2,950 unit tests passed; 2,701 integration tests passed and 1 was skipped. Random programs: 1,824 of 2,000 the same as .NET, 176 rejected, and not every rejection was examined. 1,000 different lambdas for one sort need 28 to 70 seconds to compile, because each needs its own copy.
54 of the 110 probes are accepted.

**CI of 764f550 (lambdas)** passed on both hosts.

**A bug in the closing of resources** (e711b66), found by the author of L12 and, independently, by a reviewer. For a type with `?`, the emitter and its port asked the first class of the program whether it has its own `Dispose`. So with an own disposable class first, a `Connection?` or `FileReader?` stayed open; with another class first, a number in the first field of an own disposable object was closed as if it were a file, which could be the output of the program. It was on this branch since b879534 (ADR-0058) and is not in v0.1.0. Two fixtures.

**L6 (ADR-0048)** is merged, together with the corrections of L10 and L16: tuples, deconstruction, nullable values, `record struct`, `with`, and the order of tuples. The five blockers of the first review are corrected. Joining it with L7 needed two more corrections: two methods `List.Swap`, which a build cannot show because the library is compiled only for a program; and deconstruction in a lambda, which was not seen as a change of the captured variables.
Tests on the merged state on Linux: 3,085 integration tests passed and 53 were skipped; then, with e711b66, 3,050 unit tests and 201 integration tests passed. The fixture `dispose_nullable_with_number` was added after that and tried by hand at both levels.
The second review found no wrong result in tuples or lambdas in about 640 random and 300 written programs, except for the bug above. Open, with the author: the order of equal elements when a list of nullable values is sorted; `HashCode.Combine` of a value is not that of its own hash code; six kinds of valid programs that are rejected or get a wrong reason.
61 of the 110 probes are accepted.
L11 (iterators), L13 (unions in structs and collections) and stage 2 of L7 (delegates that own) have started.

**CI of cb0bdd7 (tuples)** passed on both hosts.

**L12 and L14 (ADR-0054)** are merged: `Shared<T>`, channels, and threads that are started and joined by a `using`. The first review's findings were corrected; the second found no memory fault and one crash of the compiler, for a struct with a `Shared` of itself, which is now accepted. Chains of 1,000,000 are freed without recursion, also by two threads. Not checked: Windows before this push, and processors with a weaker memory order than x64.

**The findings of the second review of L6** are corrected: `List<T?>` is sorted with the steps of .NET, `HashCode` starts from the hash code of each value, and six kinds of valid programs are accepted. One more silent wrong result was found while doing that: a change of the variable of a union pattern through a deconstruction, or through a method, also changed the union. The variable now takes the value. A review of these corrections found no blocker, and two crashes of the compiler, both corrected here: a generic type of the program named `HashCode`, and a deconstruction through an interface, which is rejected with a way out.
Tests of the joined state on Linux, before those last two corrections: 3,086 unit tests passed; 4,228 integration tests passed, 77 were skipped and 23 failed. Of these, 17 had incomplete expected messages and pass now, and six need `/dev/null` to be a device.
After those two corrections, 3,086 unit tests passed, and of the integration tests all fixtures, gates, the middle end, comparisons, stacks and contracts: 2,253 passed, 3 skipped.
61 of the 110 probes are accepted, as before; no probe uses `Shared<T>`.

**`/dev/null` of the cloud machine** is an ordinary file since 02:13 UTC on 2026-12-29: an agent gave it to `rustc` as output file. Six tests fail there because of it, and CI covers them. The repair waits for the owner.

**Reviews of the other branches.** L5: one silent wrong result (`a?.P ?? b`, when P itself is null) and three crashes. L8: no blocker, and an older gap in the MIR verifier that no known source reaches. Stage 2 of L7: three ways to see that a stored lambda has a copy of a variable, and a crash. All three are being corrected and joined with this state. L11: no memory fault; one silent wrong result (an explicit `IEnumerator.MoveNext` was ignored), and a compiler that hangs, crashes or needs minutes when iterators are nested deeply. L13 is being written.

**A decision of mine that the owner can reverse, for L11:** what a loop over a sequence may move does not depend on the body of the iterator. Each loop is checked as if the sequence had any number of rounds. Without this, a second `yield return` in an iterator could make its callers invalid; to loosen the rule later is compatible, and to tighten it is not.

**CI of 53b11bd (shared objects)**: Windows passed. The Linux job was cancelled at its limit of 60 minutes while tests ran; its runner needed 1.7 times as long for the unit tests as the one before, and no test had failed. The limit is 120 minutes now.

**L8 (ADR-0050)** is merged: `Span<T>` and `ReadOnlySpan<T>`, with slices of arrays and strings, `Sort`, and interface methods that take or give a span. Three reviews: the first found faults, which are corrected; the second and the third found no accepted program with a memory error or a result different from .NET. The borrow rule accepts programs that rustc rejects; an oracle that does not use the analysis found no violation in 535 accepted random functions, and in 218 more later.
The MIR verifier, the borrow analysis and the port forgot the loans behind a scoped parameter when it ended. That gap is older than spans, no known source reaches it, and it is closed. The third review found a crash of the compiler for an error at the hidden reference of a `foreach`; it is a diagnostic now.
Tests before the merge on Linux: 3,192 unit tests and 4,447 integration tests passed, 77 were skipped, and six failed because of `/dev/null`. 65 of the 110 probes are accepted.

**CI of c74b566 (spans)** passed on both hosts (run 52524761762).

**Second reviews.** L11: no blocker, three findings to correct. L5: `n is var m` and `case var m` for an object that is null end the program, where .NET goes on; being corrected. L13, first review: comparing and hashing a union, or a struct in it, can call `Equals` or `GetHashCode` of the program for parts that C# does not look at, with a wrong result or a failure; being corrected. Neither is in the pushed state: it rejects `var` patterns, and it rejected four comparisons like those of L13 that I tried.

**A test that was too slow**: `Frees_shared_objects_in_structs_of_any_depth` reached its time limit in three runs on the busy cloud machine, in three work trees. Its time grows linearly (1.5, 4.7 and 18.0 seconds for 100,000, 300,000 and 1,000,000 levels), so the program is right, and only long. It uses 300,000 levels now.

**L11 (ADR-0053)** is merged: methods with `yield return`, sequences as `IEnumerable<T>` parameters, and `foreach` over types of the program. The code of the iterator becomes part of the loop, so nothing is allocated and MIR has nothing new. Two independent reviews: the first found one silent wrong result and a compiler that hangs; the second no blocker. The coordinator read the corrections of the second; they had no review of their own. Joining it with spans showed one error that is corrected: a span of a lent element could outlive its round.
Tests of the branch on Linux: 3,287 unit tests and 4,518 integration tests passed, 77 were skipped and 8 failed, six of them because of `/dev/null` and two at the time limit of the test that is shorter now. The merge has the same sources; there, 3,287 unit tests and 53 selected integration tests passed, and 2 were skipped. Of 270 random programs 268 behaved as on .NET, and two were rejected because of their size. 67 of the 110 probes are accepted.
The limits of ADR-0053 (copies, instructions, levels) are decisions of the coordinator; raising them later is compatible.

**Stage 2 of L7**: the three blockers and the crash of the first review are corrected on its branch, and a second review of the corrections is running.

**CI of 33865fd and of a7d164d (iterators)** passed on both hosts (runs 52564921549 and 52578369770).

**L5 (ADR-0047, ADR-0039)** is merged: local functions, extension methods, `?.`, `??=`, `params`, collection expressions, list and property patterns, primary constructors, raw strings, nested `goto`, static readonly fields, default interface methods, and more. Three independent reviews. The third found that `n is var m` for an object that is null ended the program, which is corrected. The joins with spans and iterators, and these corrections, have had no independent review yet; one is running.
Iterators can be local functions and extension methods now, so a program can write `xs.Where(f).Sum()` itself. While joining, one error of iterators was found: copies of the code of an iterator shared their `goto` labels. An iterator nested in itself could have jumped into the wrong copy. That is in a7d164d and is corrected here.
Tests of the branch on Linux, with the same sources as the merge: 3,279 unit tests and 4,871 integration tests passed, 77 were skipped, and six failed because of `/dev/null`. 85 of the 110 probes are accepted.

**L7, stage 2, second review**: two more ways to see that a stored lambda has a copy: a parameter that is changed in the first statement of a method, and `init` accessors. **A decision of mine that the owner can reverse:** the check of the flow is no longer the only argument. A stored lambda can copy a variable only if nothing changes it after its declaration, or if only this lambda uses it. This is stricter, and can be loosened later.

**L13, second review**: the first blocker is fixed; a crash of the compiler for empty record structs in keys, and three smaller errors, are being corrected. One of them is older and is in the pushed state: `("b", 1).CompareTo(y)`, with a null string in `y`, ends the program with "unexpected null".

## Questions for the owner
The goal that the owner set on 2026-12-24 is to finish all milestones without stopping to ask. So each question got the recommended answer; the owner can reverse any of them. 1 and 2: in WP-14. 3: the flagship uses fields. 4: not added, because the flagship does not need them. 5: still open.

From WP-17a, details in `examples/v01/DIAGNOSTICS.md`:
1. Constant and relational patterns (`c is 'e' or 'E'`) have no package. Recommendation: WP-14.
2. The same for `switch` expressions over a `char` or an enum.
3. `var x = o.P;` moves the object if `P` is `{ get; }`, although docs/01 says that such a property lends. Either ADR-0025 is amended, or the flagship uses fields.
4. Whether `Console.Error` and the arguments of `Main` belong to v0.1.

From WP-07:

5. A method that fills a collection of its own counts as one that replaces such objects of its caller, so some valid programs are SS202. It is safe, but too strict. A correction needs an amendment of ADR-0014 and a review.

## Next
- `main` moves only when the owner asks.
- ADR-0030 is finished. What is left of the work packages needs the owner: the release of v0.1 and the measurements on a quiet computer.
- The evidence and the documents for v0.1 (WP-17).
