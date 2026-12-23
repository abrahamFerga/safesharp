# ADR-0009: Nested, replaced and borrowed owners

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16. Implements M5. Extends [ADR-0005](ADR-0005-ownership.md) and [ADR-0006](ADR-0006-borrowing.md) and replaces their rules where they differ. [ADR-0025](ADR-0025-lifetimes.md) ends loans at their last use and infers lent objects in the way that this record infers methods that change their object.

## Context
Until M4, an object could not contain another object, a function that only read an object had to take it and give it back, and a variable could not get a new object while it still had one. No realistic program can be written like that. ADR-0006 left reborrowing and loans of single fields open.

## Decision
### Owners in owners
- A field of a class can be an owner: an object or an array. Freeing an object also frees everything that it owns.
- Such a field always has an object. The initializer of the field or every constructor must give it one, and the constructor cannot use the field before (SS211). There is no `null`.
- An owner cannot leave a field: `Take(node.Leaf)`, `var x = node.Leaf` and `return list.Items` are rejected (SS210). Rust allows this for objects in local variables and tracks what is missing. SafeSharp does not track that.
- Structs, arrays and type arguments cannot contain owners.
- A class cannot contain itself, directly or through other classes: without `null`, no object could ever be created. The official compiler accepts such a class, and so does SafeSharp, but a program cannot reach the end of its constructor.

### Replacing
- An owner can be assigned while it has an object, in a variable, a field or through a `ref`. The new object is evaluated first. Then the old one is freed and the new one stored.
- This removes SS207. `a = a` moves the object out and back in.

### References to owners
- `ref Box`, `ref readonly Box` and `in Box` borrow a variable or field that owns an object or array.
- Through `ref`, everything about the object can change, and it can be replaced.
- Through `in` and `ref readonly`, nothing can change, not even the fields (SS209). In C#, `in` only protects the variable. SafeSharp restricts this, because the caller may hold other shared references to the same fields.
- An object cannot be moved out of a reference (SS210).

### References through references
- `ref r.X`, `ref r` and `in r` are allowed if `r` is itself a reference. The result is a loan of a part of `r`, so `r` cannot use that part until the loan ends. C# does not allow a shared reference to become exclusive; SafeSharp also checks this for fields (SS209).

### Loans of parts
- A loan covers a place: a variable, or a field or element of one. Two loans conflict if one place contains the other. Different fields of the same object or struct do not conflict.
- All elements of an array count as the same place, because indexes are not compared.

### Objects of method calls
- A method borrows its object while it runs. C# has no syntax that says whether it changes the object, so this is inferred: a method borrows exclusively if it assigns a field, passes one by `ref` or `out`, moves an owner out of one, also if it puts the owner back ([ADR-0014](ADR-0014-nullable-owners.md)), or calls such a method on `this` or one of its fields. A move that is rejected with SS210 still counts, so that the effect of a method depends on its body alone ([ADR-0029](ADR-0029-decisions-and-direction.md), 2.11 and 2.12). Otherwise it shares the object.
- The loan starts when the call starts, after the arguments, so `list.Add(list.Count)` works. Rust does the same.
- If an argument, or the right side of an assignment, can replace an object on the way to the place that the statement uses, the program is rejected (SS202). `node.Leaf.Value = node.Replace()` is an example: C# would write to the old `Leaf`, which a native program would have freed.

| Code | Meaning |
| --- | --- |
| SS209 | Something is changed through a shared reference. |
| SS210 | An owner is moved out of a field or reference. |
| SS211 | A constructor does not give a value to a field that has no default value, or uses it before. |

### Representation
- In MIR, a place is a local with a path of fields, elements and dereferences. `Replace` stores a new owner in a place that has one, and frees the old one.
- A method gets its object as a first parameter of reference type.
- `drop` of a class with owners calls a generated function that frees the parts first. Classes cannot be recursive in practice, so these functions do not recurse deeply.

## Alternatives
- Nullable owners (`Node?`), as needed for lists and trees: the most important next step. They need checks for `null`, and freeing a long list must not recurse.
- Declaring in an attribute that a method changes its object: explicit, but the source would need a library for the managed target. The inferred result never accepts a program that a correct declaration would not.
- Tracking parts that moved out of an object, as Rust does: deferred.

## Consequences
- A change inside a method can make callers invalid: if it starts to change its object, calls through `in` are rejected. The diagnostic is at the call.
- Loans still last until the end of the block. Rust ends them at the last use, so it accepts more programs.
- Objects can refer to each other only through indexes into arrays, as in `examples/m5/WordCount.cs`.

## Invariants
- Everything that ADR-0005 and ADR-0006 guarantee for variables also holds for every place.
- Every owner in a live object is itself live, except inside its constructor.
- If every reference is used once more at the end of its block, no object in a variable loses a part, and no expression changes an object that another part of the same expression refers to, then SafeSharp and rustc give the same verdict about every function.

## Test coverage
- Fixtures in `tests/fixtures/{differential,negative}/m5` with Rust equivalents.
- `RandomOwnershipTests` with nested owners: random programs in C# and Rust that move, replace, borrow and reborrow objects three levels deep and call methods. rustc must agree on every function. Accepted programs run on .NET, natively and on the checked heap.
- `EvaluationOrderTests`: expressions that can replace an object which the same statement uses.
- Hand-built MIR and random control flow graphs in the unit tests.

## Open questions
- Nullable owners and arrays of owners.
- Non-lexical loans.
- Whether methods should be able to declare that they do not change their object. Decided on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), direction 4): not where the compiler sees the body. The inferred contract becomes visible and tested first (WP-07 in docs/DIRECTION.md); declared contracts come where a body is hidden, starting with interfaces (ADR-0034).

## Changes since M5
[ADR-0014](ADR-0014-nullable-owners.md) extends this decision:
- Fields can have types such as `Node?` and `int[]?`, which start as `null`. Classes can contain themselves that way.
- An owner can leave a place of such a type. SafeSharp tracks what is missing. For all other fields and references, SS210 still applies.
- Objects of classes that can contain each other are freed in a loop.
- A reference can be bound again to a part of what it refers to.
- The rule about objects that a statement has already loaded now uses a loan of its own kind.
