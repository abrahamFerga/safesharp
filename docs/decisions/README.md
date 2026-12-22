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
| [ADR-0016](ADR-0016-dictionaries-and-sets.md) | `Dictionary<K, V>`, `HashSet<T>`, searching and sorting |
| [ADR-0017](ADR-0017-lifetimes.md) | Lifetimes: loans that end at their last use, returned references, lent objects |
| [ADR-0018](ADR-0018-arrays-of-owners.md) | Arrays of objects |
| [ADR-0019](ADR-0019-errors-of-reading-and-writing.md) | Errors of reading and writing are failures (implemented on Linux and Windows) |
| [ADR-0022](ADR-0022-continuous-integration.md) | Continuous integration on GitHub Actions |
| [ADR-0023](ADR-0023-library.md) | `List<T>`, `Stack<T>`, `Queue<T>` and more of `Math` |

Numbers: ADR-0016 to ADR-0018 and the library decision were written on the branches `m7`, `m8` and `m7s3`, in parallel with ADR-0015 for Linux x64 on `main`, and both lines used the number 0015. When `m7s3` was merged into `main` on 2026-12-22, the library decision became ADR-0023, after every number in use; ADR-0016 to ADR-0018 kept theirs. Texts written on those branches before the merge, such as commit messages, call it ADR-0015. ADR-0020 and ADR-0021 are not used in `main`. According to the Claude session on the owner's Windows computer, unpushed local heads of those branches number the four decisions ADR-0023 to ADR-0026, and unpushed proposals use ADR-0020 and ADR-0021; the numbers here may change when those are merged.
