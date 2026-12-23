# ADR-0006: Lexical borrowing

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16. Implements M3. [ADR-0025](ADR-0025-lifetimes.md) replaces its rules about when a loan ends and allows references as results.

## Context
C# lets any number of references and direct accesses to the same variable coexist. docs/01 asks for exclusive mutable loans and shared read-only loans that last until the end of a lexical scope or call, and leaves the exact rules to this decision.

## Decision
### Language
- A reference refers to an `int` or `bool`: a local, a by-value parameter, or a field of an object that a local or parameter owns.
- `ref T` is an exclusive reference: a `ref` local, or a `ref` or `scoped ref` parameter. `ref readonly T` locals and `in` or `scoped in` parameters are shared references.
- `scoped` is accepted and changes nothing: no reference can be returned or stored, so no reference can escape.
- A reference local is bound once, by its declaration: `ref int r = ref x;`.
- The argument for a `ref` or `in` parameter must repeat the keyword. C# would also accept `F(x)` or `F(1)` for an `in` parameter, with a hidden temporary in the second case.
- Rejected as unsupported (SS100): references to references (`ref int q = ref r`, `F(ref r)`), rebinding (`r = ref y`), reference returns, `out` and `ref readonly` parameters, and references to class variables.

### Loans
- Binding a reference creates a loan of the whole root variable. `ref a.X` and `ref a.Y` overlap.
- The loan of a reference local ends at the end of the block that declares it, even if the reference is not used again.
- The loan of an argument starts where C# evaluates that argument, so it covers the arguments after it, and ends when the call returns.
- While a root is loaned exclusively, it cannot be read, assigned, moved or loaned again except through the reference. While it has shared loans, it can be read and loaned as shared, and nothing else.
- Inside the callee, a reference parameter has no known root. Its caller guarantees that no other parameter overlaps an exclusive one.
- Like ownership, loans are checked only on paths that C# considers reachable.

| Code | Meaning |
| --- | --- |
| SS201 | An owner is moved while it is borrowed. |
| SS202 | A new loan conflicts with an existing one. |
| SS208 | A variable is read or assigned while a loan forbids it. |

SS203 (LoanEscapes) stays reserved. Nothing can trigger it while references cannot be returned, stored or rebound.

### Representation
- MIR has exclusive and shared reference types, a `Borrow` rvalue, and places that dereference a reference. The reference local identifies its loan. `storage_dead` ends it and stays in the MIR after elaboration.
- A forward analysis computes the active loans at every point. Joins take the union.
- The MIR verifier tracks the exact loans separately. Every incoming edge of a block must agree on them, and a reference may only be created by a borrow and consumed by a call.
- A reference is a plain pointer in LLVM IR, without `noalias`, `readonly`, `nonnull` or `dereferenceable`. The rules above would justify some of them, but nothing needs them yet.
- Every `bool` in memory is an `i8` that is 0 or 1, because a `ref bool` can refer to a local or to a field.
- Locals and parameters have storage for the whole call, so a reference to one cannot dangle inside the method that declares it.

## Alternatives
- Non-lexical lifetimes: more programs would pass, but docs/02 requires a separate design with liveness and region constraints.
- Treating fields of one object as disjoint: sound, and Rust does it. Deferred because docs/01 asks for whole roots first.
- Reborrowing for calls (`F(ref r)`): useful and probably the next step. It needs a loan of the reference itself.
- Copying `in` arguments: the results would be the same, but a later `ref readonly` type with larger contents would need real references anyway.

## Consequences
- SafeSharp rejects some programs that rustc accepts: uses after the last use of a reference, and loans of different fields of one object.
- A function cannot pass a reference parameter on to another function.

## Invariants
- While an exclusive reference is usable, no other usable name reaches the same storage.
- No reference is usable after its referent is freed, moved or goes out of scope.
- Every accepted program is also accepted by rustc when `ref` becomes `&mut` and `in` becomes `&`, except where C# draws conclusions from constants and rustc does not. Examples are code after a constant condition (ADR-0005), `if (r > 5 && false)`, and an assignment inside `(b && (x = 1) == 1) == true`.
- If every reference in the Rust program is used once more at the end of its scope, both compilers give the same verdict for programs that use one field per object, have no constant conditions, reach the end of every scope, and do not replace live owners (SS207).

## Test coverage
- `tests/fixtures/differential/m3` and `tests/fixtures/negative/m3`, with Rust equivalents for the programs about ownership and loans.
- `BorrowAnalysisTests`, `MirVerifierTests` with hand-built MIR, and `RandomMirTests` with loans.
- `RandomOwnershipTests`: random programs with references, compared with rustc for every function, with .NET, and on the checked heap.

## Open questions
Looked at again on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), section 3): both were answered by ADR-0009 and ADR-0025.

- Whether reborrowing for calls should come before arrays.
- Whether field-level loans should come before non-lexical lifetimes.

## Changes since M3
[ADR-0009](ADR-0009-nested-and-borrowed-owners.md) extends this decision:
- References can refer to every type, including owners, and to places behind other references.
- A loan covers one place instead of the whole root variable. Different fields do not overlap.
- `out` parameters exist, see [ADR-0012](ADR-0012-structs-and-classes.md).
- Loans still last until the end of the block or call. Rebinding and returning references are still rejected.
