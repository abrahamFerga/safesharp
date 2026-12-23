# ADR-0005: Ownership, moves and drops

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16. Implements M2.

## Context
Native programs have no garbage collector, so every allocated object must be freed exactly once, and no program may use an object after that. C# copies references freely. docs/01 requires that the accepted programs behave the same on both targets.

## Decision
### Language
- An owner type is a top-level `sealed class` whose members are instance fields of type `int` or `bool`. No base type, interface, type parameter, constructor, method, property, attribute, field initializer, or `static`, `readonly`, `const`, `volatile` or `required` field.
- Owner values may be held by locals, by-value parameters and return values. `new T()` without arguments or initializer creates one. Fields are read and written through a local or parameter only.
- Initialization, assignment, passing as an argument and returning move an owner. The source cannot be used again until it is assigned another object.
- Everything else that C# allows with a class reference is rejected: `null`, nullable annotations, comparison, conversion, use of an owner assignment as a value, and field access on a call result or a new object.
- Assigning to a variable that still owns an object is rejected (SS207), including `a = a`. docs/01 requires this for M2. Rust accepts it.
- Ownership is checked only on paths that C# considers reachable. Everything else, including the allowlists, also applies to unreachable code.
- A class has at most 1,024 fields and a method at most 1,024 parameters (SS103). The runtime refuses to load or run much larger ones, which the official compiler does not report.
- An owner that was moved on some paths cannot be used after the paths join (SS204), but it can be assigned a new object.

### Analysis
- Lowering makes each move explicit: an owner that is read moves to a temporary at the point where C# evaluates it. Scope exits are marked with `storage_dead`.
- A forward fixed-point analysis over the control flow graph computes which locals own an object. At a join, a local is live only if it is live on every incoming edge.
- Drop elaboration replaces `storage_dead` with `drop` where the local is live and removes it elsewhere. If a local is live on one edge into a join and not on another, it is dropped on the edge where it is live.
- There are no drop flags. This departs from docs/02, which asks for them when conditional ownership is implemented, as in Rust. Rust needs them because running a destructor is observable, so it must happen at scope exit. Here a drop only frees memory, which accepted programs cannot observe, so it can happen as soon as the object is unreachable.

### Verification
- The MIR verifier checks the elaborated program without using results of the analysis. Every block has one exact set of live owners, and every incoming edge must agree on it. A move, field access or drop requires a live owner; an assignment requires a local that is not live; a return requires that nothing is live except the returned owner.
- Copying an owner is not a valid MIR operation.

### Native representation
- An owner is a pointer to a structure with the fields in declaration order: `i32` for `int`, `i8` for `bool`. There is no object header.
- Objects come from `calloc`, which provides the zero initialization of C#, and are released with `free`, both from the statically linked C runtime. If allocation fails, the program ends as described in [ADR-0007](ADR-0007-arrays.md).

## Alternatives
- Drop flags: not needed while destruction is unobservable. They cost a store per move and make "exactly once" a property of runtime values instead of control flow.
- Rejecting all conditional moves: allowed by docs/04 as a first step, but it would reject common code such as `if (c) Consume(a);`.
- Dropping the old object when a live owner is overwritten: possible later. It needs an evaluation order rule.
- Reference counting: rejected; docs/01 requires deterministic ownership.

## Consequences
- A function that only reads an object must consume it or return it, until borrowing exists (M3).
- An object may be freed earlier than the end of its scope. If destruction ever becomes observable, this decision must change.
- An early return frees every live owner, so code size grows with the number of returns times the number of live owners. Analysis time grows in the same way.
- A program that does not terminate does not free the objects that are still live.
- Memory exhaustion is outside the equivalence contract: .NET throws, the native program ends with exit status 134, see ADR-0007.

## Invariants
- For every accepted program that returns, the number of allocations equals the number of frees.
- No accepted program accesses an object after it is freed or reaches one object through two usable variables.
- Every program that SafeSharp accepts is also accepted by rustc when translated with a move-only struct in place of each owner type, with one exception: code that C# considers unreachable because of a constant condition. In `if (false) { Take(a); }` C# has no path that moves `a`, so SafeSharp accepts a later use. rustc rejects it.

## Test coverage
- `tests/fixtures/differential/m2` and `tests/fixtures/negative/m2`. Ownership fixtures have a hand-written Rust equivalent that rustc must accept or reject as recorded.
- `OwnershipAnalysisTests` and `MirVerifierTests`, including hand-built MIR with leaks, double drops and inconsistent joins.
- `RandomMirTests`: random control flow graphs. The diagnostics must be exactly those found by visiting every combination of block and live owners, and accepted graphs run on a model heap.
- `CheckedHeapTests`: emitted modules run with an allocator that counts, and that makes freed memory inaccessible so that a later access or second free crashes.
- `RandomOwnershipTests`: random programs rendered in C# and Rust. SafeSharp and rustc must agree on every function, except for SS207.

## Open questions
Looked at again on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), section 3): both were answered by ADR-0009.

- Whether overwriting a live owner should be accepted, and with what evaluation order.
- Owner fields inside owner types, which need partial moves and recursive drops.

## Changes since M2
[ADR-0009](ADR-0009-nested-and-borrowed-owners.md) and [ADR-0012](ADR-0012-structs-and-classes.md) extend this decision:
- Classes can have constructors, methods, properties and fields of any supported type, including owners.
- Assigning to a variable that has an object frees the old one. SS207 no longer exists. MIR has a `Replace` statement for this, because an ordinary assignment still requires a variable without an object.
- Freeing an object frees what it owns. The decision against drop flags stands.
- Objects can be used directly as results of calls and creations, for example `new Box(3).Get()`. They are freed at the end of the statement or earlier.
