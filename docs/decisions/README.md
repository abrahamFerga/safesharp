# ADRs
Use ADR-XXXX-name.md. Include Status, Context, Decision, Alternatives, Consequences, Invariants, Test coverage, Open questions. Owner approves material language-semantic changes. Record tool versions and exact upstream commits in a lock manifest during M0. Do not manufacture decisions or evidence.


| ADR | Subject |
| --- | --- |
| [ADR-0001](ADR-0001-scope.md) | Scope and compilation contract |
| [ADR-0002](ADR-0002-toolchain.md) | Target, toolchain and backend |
| [ADR-0003](ADR-0003-observable-semantics.md) | Observable semantics and their limits in M1 |
| [ADR-0004](ADR-0004-self-hosting.md) | Self-hosting direction (post-M5) |
| [ADR-0005](ADR-0005-ownership.md) | Ownership, moves and drops |
| [ADR-0006](ADR-0006-borrowing.md) | Lexical borrowing |
| [ADR-0007](ADR-0007-arrays.md) | Arrays and failing operations |
| [ADR-0008](ADR-0008-values-and-control-flow.md) | Numbers, operators and control flow |
| [ADR-0009](ADR-0009-nested-and-borrowed-owners.md) | Nested, replaced and borrowed owners |
| [ADR-0010](ADR-0010-recursion.md) | Recursion and running out of stack |
| [ADR-0011](ADR-0011-text-and-console.md) | Strings, the console and other methods of .NET |
| [ADR-0012](ADR-0012-structs-and-classes.md) | Structs, classes and their members |
| [ADR-0013](ADR-0013-generics.md) | Generics |
| [ADR-0014](ADR-0014-nullable-owners.md) | Owners that can be null, lists and trees |
| [ADR-0015](ADR-0015-linux-x64-target.md) | A second native target, Linux x64 |
| [ADR-0019](ADR-0019-errors-of-reading-and-writing.md) | Errors of reading and writing are failures (implemented on Linux and Windows) |
| [ADR-0020](ADR-0020-csharp-15-unions.md) | C# 15 unions and the move to .NET 11 (accepted by ADR-0029, except its section 5; implemented) |
| [ADR-0021](ADR-0021-owners-as-type-arguments.md) | Owners as type arguments: generic code for objects, and `List<T>`, `Stack<T>`, `Queue<T>` and `Dictionary<K, V>` of objects |
| [ADR-0022](ADR-0022-continuous-integration.md) | Continuous integration on GitHub Actions |
| [ADR-0023](ADR-0023-library.md) | `List<T>`, `Stack<T>`, `Queue<T>` and more of `Math` |
| [ADR-0024](ADR-0024-dictionaries-and-sets.md) | `Dictionary<K, V>`, `HashSet<T>`, searching and sorting |
| [ADR-0025](ADR-0025-lifetimes.md) | Lifetimes: loans that end at their last use, returned references, lent objects |
| [ADR-0026](ADR-0026-arrays-of-owners.md) | Arrays of objects |
| [ADR-0027](ADR-0027-runtime-strings.md) | Strings that are created at run time, `string?` and `StringBuilder` |
| [ADR-0028](ADR-0028-error-handling.md) | Errors that a caller can handle: `Result<T, E>` as a C# 15 union (accepted with option A by ADR-0029; implemented) |
| [ADR-0029](ADR-0029-decisions-and-direction.md) | The decisions of 2026-12-23, and the direction after M8 |
| [ADR-0030](ADR-0030-kinds.md) | Kinds of types: Copy, Share and Move; structs and unions with strings and objects (proposed under the delegated authority; implemented) |
| [ADR-0032](ADR-0032-several-files.md) | Programs of more than one file: which files a folder stands for, diagnostics, outputs |
| [ADR-0031](ADR-0031-environment-contract.md) | The environment contract: invariant globalization and UTF-8 |
| [ADR-0033](ADR-0033-collections-of-strings.md) | `Console.ReadLine`; strings as type arguments, in collections and as keys |
| [ADR-0034](ADR-0034-interfaces.md) | Interfaces as constraints, with declared contracts |
| [ADR-0035](ADR-0035-apis-and-benchmarks.md) | Programs that serve requests (files, sockets, threads, HTTP), and benchmarks against .NET, Native AOT and Rust; the order of the work after v0.1 (accepted; WP-18 to WP-24 are implemented, the measurements on a quiet computer are open) |
| [ADR-0036](ADR-0036-resources-and-files.md) | Resources that `using` closes, and files |
| [ADR-0037](ADR-0037-sockets.md) | Sockets |
| [ADR-0038](ADR-0038-threads.md) | Threads, locks, and what threads can share |
| [ADR-0039](ADR-0039-patterns.md) | Patterns, `switch` expressions, and unions as implemented |
| [ADR-0040](ADR-0040-output-buffer.md) | One system call for each `Console.Write` |
| [ADR-0041](ADR-0041-middle-end.md) | The middle end in SafeSharp: stage 2 of ADR-0004, and the format of the MIR file |
| [ADR-0042](ADR-0042-lent-strings.md) | Strings that a method only reads are lent, so that calls do not count them |
| [ADR-0043](ADR-0043-text-numbers-and-bits.md) | Members of strings, characters, integers and arrays: searching, splitting, parsing, formats, bits, sorting |
| [ADR-0044](ADR-0044-floating-point-text.md) | Floating-point numbers as text: shortest, with a number of digits, and `Parse` |
| [ADR-0045](ADR-0045-program-and-surroundings.md) | Arguments, exit, environment variables, clocks and standard error |
| [ADR-0046](ADR-0046-failures.md) | `checked`, `throw` of new exceptions, and the file and line of a failure |
| [ADR-0047](ADR-0047-everyday-forms.md) | Everyday forms of C# that need nothing new natively: local functions, extension methods, patterns that look inside, `^1`, collection expressions, `static readonly`, `?.` and others |
| [ADR-0048](ADR-0048-tuples-and-small-data-types.md) | Tuples, nullable values, record structs and `with` are structs of MIR |
| [ADR-0049](ADR-0049-closures.md) | Delegates and lambdas that do not escape: captured variables are borrowed, one copy for each lambda |
| [ADR-0050](ADR-0050-spans.md) | `Span<T>` and `ReadOnlySpan<T>` are borrowed slices; `Spans.Split` makes two that do not overlap |
| [ADR-0051](ADR-0051-objects-behind-interfaces.md) | Objects behind an interface: a number in the object, direct calls |
| [ADR-0052](ADR-0052-own-comparisons.md) | Order, equality and hash of own types; sorted collections and a priority queue |
| [ADR-0053](ADR-0053-iterators.md) | Iterators with `yield`, and `foreach` over types of the program: the iterator becomes a part of the loop |
| [ADR-0054](ADR-0054-shared-objects.md) | `Shared<T>`: objects with more than one owner |
| [ADR-0056](ADR-0056-started-threads.md) | `Threads.Start`, `Channel<T>` and `AtomicLong` |
| [ADR-0057](ADR-0057-connections.md) | Connections to other programs, and listening on any address |
| [ADR-0058](ADR-0058-own-disposables.md) | `IDisposable` of the program |

## Reserved numbers
Planned ADRs have their numbers, so that sessions that work at the same time do not take the same one ([ADR-0029](ADR-0029-decisions-and-direction.md), direction 9). An ADR that is not planned here takes the next free number after the reserved ones and adds its row to the table above in the same commit. If two branches took one number, the second to be merged takes a new one.

ADR-0043 to ADR-0058 are reserved for the packages L1 to L16 of [the plan for v0.2](../plan-v0.2.md).

Numbers: the decisions on the library, on dictionaries and sets, on lifetimes and on arrays of objects were written on the branches `m7`, `m8` and `m7s3`, in parallel with ADR-0015 for Linux x64 on `main`, and both lines used the number 0015; the branches numbered the other three ADR-0016 to ADR-0018. On 2026-12-21 the local heads of those branches, on the owner's Windows computer, renumbered the four ADR-0023 to ADR-0026, after every number in use or proposed then. The older heads pushed to GitHub were merged into `main` first, on 2026-12-22, with the library decision as ADR-0023 and the other three still ADR-0016 to ADR-0018; the merge of the local heads the same day gave those ADR-0024 to ADR-0026. ADR-0016 to ADR-0018 are no longer used. Texts written before, such as commit messages and the records in `docs/reviews`, keep the old numbers.
