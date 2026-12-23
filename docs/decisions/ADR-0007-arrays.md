# ADR-0007: Arrays and failing operations

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16. Implements M4.

## Context
Arrays bring the first operations that can fail at run time: an index out of range, a negative length, and an allocation that is too large. .NET throws an exception for each. SafeSharp has no exceptions, and docs/01 allows a native program to end with a documented status instead.

## Decision
### Language
- `int[]` is an owner type. It follows every rule of ADR-0005: assigning, passing and returning move it, and it is freed exactly once.
- `new int[n]` creates an array of zeros. `n` is an `int`.
- `a[i]` reads or writes an element, and `a.Length` reads the length. `a` must be a local or by-value parameter, and `i` an `int`.
- `ref a[i]` and `in a[i]` borrow an element. As in ADR-0006, the loan covers the whole array, whatever the index is. During an exclusive loan, `a.Length` cannot be read either.
- Rejected (SS100): other element types, arrays of arrays or with several dimensions, initializers and collection expressions, `^` and ranges, `foreach`, array fields, comparison, and conversion to or from any other type. Every other member of `System.Array` is rejected too: properties with SS100, methods with SS206.

### Failures
| Operation | .NET | Native message |
| --- | --- | --- |
| Index below 0 or not below the length | `IndexOutOfRangeException` | `array index out of range` |
| Negative length | `OverflowException` | `negative array length` |
| Length above 2,147,483,591, or no memory left | `OutOfMemoryException` | `out of memory` |

- The native program writes `safesharp: ` and the message to standard error, and ends at once with exit status 134. It does not free its objects. No code of the program runs after the failure.
- This also replaces the call to `abort` when an object of a class cannot be allocated.
- Checks happen at the same point as in .NET. A store evaluates the array, the index and the value, then checks. `ref a[i]` checks when it is evaluated, before any later argument.

### Representation
- An element is a MIR place whose index is a local. There is no separate bounds check in MIR: the backend checks every time it computes the address of an element. An unchecked access cannot be expressed, so the verifier has nothing to prove.
- The native value of an array is a pair of a pointer to the elements and the length. The length is not in memory next to the elements, so LLVM can see that storing an element does not change it, without alias metadata.
- An array of length zero has an allocation of its own, so that every owner has exactly one object to free.

## Alternatives
- Explicit checks in MIR, as in rustc: allow removing redundant checks before LLVM, but the verifier would have to prove that each access follows its check. LLVM removes many of them already.
- A header with the length in front of the elements: one pointer per array, but the length would have to be loaded again after every store.
- Ending with the exit status of an unhandled .NET exception (0xE0434352): the status would agree, but it would claim an exception from a runtime that is not there.
- `abort`: on Windows it starts error reporting, which can take more than a minute.

## Consequences
- A failing program behaves differently on the two targets: exit status and message differ. Only programs that do not fail are covered by the equivalence contract.
- Exit status 134 is ambiguous, because `Main` can also return 134. The message on standard error tells them apart.
- A function that only reads an array must take ownership of it and return it, for example `a = Fill(a)`. It can return only one array.
- `Swap(ref a[i], ref a[j])` is always rejected, even if `i` and `j` differ.

## Invariants
- No accepted program reads or writes outside the elements of a live array.
- Every element is zero before the first write.
- For programs that do not fail, all invariants of ADR-0005 and ADR-0006 hold for arrays as well.

## Test coverage
- `tests/fixtures/{differential,negative}/m4`, with Rust equivalents for the programs about ownership and loans, and `tests/fixtures/failing/m4` for programs that .NET ends with an exception.
- Hand-built MIR in `MirVerifierTests`, random graphs in `RandomMirTests`, and the checked heap, which detects accesses outside an allocation.
- Random programs with arrays, including failing ones.

## Open questions
Looked at again on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), section 3): whole arrays as parameters and other element types were answered by ADR-0009, ADR-0008 and ADR-0026; the source location in a failure message is decided, yes, and not scheduled before v0.1.

- Borrowing a whole array as a parameter. Without it, most array functions must return their argument.
- Whether the failure message should contain the source location.
- Other element types.

## Changes since M4
- Elements can have every type that can be copied and has a default value: numbers, `bool`, `char`, enums, structs and type parameters. Initializers and `foreach` are supported, and arrays can be fields of classes.
- `ref int[]` and `in int[]` borrow a whole array, see [ADR-0009](ADR-0009-nested-and-borrowed-owners.md).
- The message for a wrong index is now `index out of range`, because it is also used for strings.
- `a[i] += v` and calls on `a[i]` check the index before they evaluate what follows. MIR has a `Check` statement for this. It only fixes the order; every access is still checked by itself.
- Divisions and characters outside of ASCII can also fail, see [ADR-0008](ADR-0008-values-and-control-flow.md) and [ADR-0011](ADR-0011-text-and-console.md). So can errors of reading and writing, see [ADR-0019](ADR-0019-errors-of-reading-and-writing.md), and the start of a Linux program, see [ADR-0015](ADR-0015-linux-x64-target.md).
