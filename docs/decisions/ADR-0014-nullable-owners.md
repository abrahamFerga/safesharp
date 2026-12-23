# ADR-0014: Owners that can be null

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16. Implements M6. Extends [ADR-0009](ADR-0009-nested-and-borrowed-owners.md) and replaces its rules where they differ. [ADR-0021](ADR-0021-owners-as-type-arguments.md) adds type arguments with and without `?`, and `out` for objects. Under [ADR-0025](ADR-0025-lifetimes.md), an owner that was moved out behind a reference must be back before the last use of the reference, and a method that returns a field lends the object instead of moving it out.

## Context
Until M5, a field of a class type always had an object. A class could therefore not contain itself, and there were no lists and no trees. Four questions had to be answered:
- **Failure:** what happens if a program uses `null` like an object? .NET throws an exception at a precise moment.
- **Proof:** the official compiler only warns, and its analysis has gaps on purpose. `if (Next != null) { Clear(); return Next.Value; }` compiles without a warning, even if `Clear` sets `Next` to `null`.
- **Moves:** C# copies the reference in `var head = _head;`. A native program must move the object, because only one variable can own it.
- **Freeing:** a list of a million nodes must not need a million nested calls.

## Decision
### Types
- `C?` and `T[]?` are owners that can be `null`, for a class `C` of the program and an array. Fields, locals, parameters and return values can have these types. Parameters can be passed by value, with `ref` or with `in`. `out` still works only for values and strings. `string?` and nullable values such as `int?` are not supported.
- A field of such a type starts as `null`, as in C#. Constructors do not have to assign it.
- A variable declared with `var` can be `null` exactly if the declaration of its value says so. C# allows `null` in every such variable. SafeSharp requires an explicit type for that.
- `null`, `default`, `== null`, `!= null`, `is null` and `is not null` are supported. An operator `==` that the program defines is an ordinary call: it receives both owners, and its result proves nothing.

### Using an owner that can be null
- `x.Value`, `x.Run()`, `x[i]` and `foreach (… in x)` need an object in `x`. So does every place that expects a type without `?`: an argument, an assignment, a returned value, and `ref` or `in` to such a type.
- SafeSharp must be able to prove that the object is there. Otherwise the program is rejected (SS212). The proof comes from a comparison with `null` in a condition, from the assigned value, or from an earlier use of the same place.
- What is known about a place is lost when something can change it: an assignment, a move, or a `ref` to it or to something that contains it. A call of a method that changes its object is such a `ref`, but only for what is inside the object: `node` itself still has one after `node.Add(1)`.
- `x!.Value`, `x![i]`, `x!.Run()` and `foreach (… in x!)` need no proof. If `x` is `null`, the program fails with the message `null reference` and status 134. .NET throws a `NullReferenceException` at the same moment.
- The order of evaluation decides what is proven. In `b!.Left = b.Right`, C# reads `b.Right` before it looks into the object on the left, so `b.Right` needs a proof of its own.
- In all other positions `!` changes nothing. In `Take(x!)` .NET would pass `null` on without a failure, so the proof is still needed.
- A `Node` can be passed where `in Node?` is expected, but not where `ref Node?` is expected: the method could store `null`.

### Moving out of a place that can be null
- `var head = _head;` moves the object, also if `_head` is a field or behind a `ref`. ADR-0009 only allowed this for variables, and still does for places that cannot be `null` (SS210).
- The native program leaves `null` in the place. On .NET the place still has the old reference. To hide this difference, the place counts as moved: until it is assigned again, the program cannot read it, borrow it, or use as a whole something that contains it (SS200, SS204). An object that lacks a part can therefore not be moved, passed on or returned. Its other parts can be used.
- If a comparison shows that the value moved out of a field or a reference was `null`, the place is usable again, because it is `null` on both targets. This works as long as the value is still in a variable that nothing has changed since, also if it was moved on from one variable to another.
- This is not so for a moved variable or parameter: after `var b = a;`, `a` can only be used again once it is assigned. In a constructor, the fields of the new object are such variables. The program is rejected where it would be correct (SS200, SS204).
- Moving something out of an object changes the object. It needs a `ref`, not an `in`, and a method that does it borrows its object exclusively.
- If the place is behind a reference, it must be assigned before the reference ends or is bound again, on every path (SS210). Otherwise the caller could see the difference. `this` is such a reference in methods.
- An object that is freed may have moved parts. They are `null`, so freeing needs no special case.

These rules accept the usual C# code:

~~~csharp
public void Push(int value)
{
    var node = new Node(value);
    node.Next = _head; // Moves the list out of _head.
    _head = node;      // Must follow before the method returns.
}

public bool TryPop(out int value)
{
    value = 0;
    var node = _head;
    if (node == null) return false; // _head is null as well.
    _head = node.Next;
    value = node.Value;
    return true;       // Frees the node, which no longer has a successor.
}
~~~

### References that move on
- A reference can be bound again to a part of what it refers to: `node = ref node.Next;`. The expression must start at the same variable. This works for `ref` and `ref readonly` locals, also in the head of a `for` loop, and for `ref` and `in` parameters.
- The loan stays the same: everything that the reference can reach this way belongs to the place that it was bound to first.
- Any other rebinding is still rejected, also to a place that cannot be `null` if the reference was declared for one that can.
- A `foreach` loop finds its array once, as in C#. `foreach (int i in node.Items)` stays with this array, also if `node` moves on inside the loop.

### Objects that a statement has already loaded
- C# loads the object on the way to a place before it evaluates what follows, for example `node.Next` in `node.Next!.Value = Change(ref node)`. ADR-0009 rejects the program if the expression can replace this object. That rule now has a loan of its own kind: it keeps the object in its place until the statement has used it. What is inside the object can still change. Replacing, moving or exclusively borrowing the object, or anything that contains it, is an error (SS200, SS201, SS202, SS208).

### Freeing
- Objects of classes that can contain each other are freed in a loop. The objects that still have to be freed form a list, linked through one additional field that each of these objects has. Freeing needs no stack and no memory, whatever the shape of the data is.
- All other classes are freed as before, with one nested call per level.

| Code | Meaning |
| --- | --- |
| SS212 | `null`, or a value that can be `null`, is used where an object is needed. |

### Representation
- MIR has the type `Nullable(owner)`. It can be turned into an owner in two ways only: as a place, through the projection `NonNull`, and as a value, with `Unwrap`. Both check for `null` at run time, like an index is checked against the length. No MIR can express an unchecked use.
- `Take` moves an owner out of a place and leaves `null`. `Replace` works as before, and frees nothing if the place is `null`. `Rebind` lets a reference refer to a part of what it refers to. `Hold` is the loan that keeps a loaded object in its place.
- A hold stays with the owner that it found, like a loan. A `Rebind` of the reference at the start of the held place moves no owner, and the loan of that reference keeps protecting the held one. The analyses still compare the hold with its place as written, which forbids more than needed. C# produces this when a reference is declared with an index that calls a method, and another reference moves on in the same scope (fixture `m6/hold_while_reference_moves_on`).
- The proof for SS212 and the rules about moved places are separate analyses. If one of them had an error, a program could fail or behave differently from .NET, but it could not access freed memory. The MIR verifier therefore does not repeat them.
- In LLVM IR `null` is a null pointer, also as the address of the elements of an array. Pointers still have no `nonnull` attribute.

## Alternatives
- **Only a check at run time,** as in C#: simpler, but SafeSharp would accept programs that fail in the first call. It would also be wrong for values that are passed on, where .NET does not fail.
- **The analysis of the official compiler instead of a separate one:** its gaps would turn into failures at places where .NET does not fail.
- **`Interlocked.Exchange(ref _head, null)`** for moving out of a field, like `Option::take` in Rust: one explicit operation and no rule about moved places. It is correct C#, but nobody writes a list like that.
- **Tracking moved parts without leaving `null`,** as Rust does for local variables: it needs partial frees, and an error in the analysis would free something twice.
- **A stack on the heap for freeing:** it can fail when memory is short, and it can need as many entries as there are objects.
- **Reusing the fields of freed objects as links,** which saves the additional field: possible for classes that only contain themselves. Deferred until measurements show a need.

## Consequences
- Objects of recursive classes are 8 bytes larger.
- A method that takes an object out of a field changes its object, even if it puts the object back. Callers need an exclusive reference.
- A `null` check that is stored in a `bool` variable proves nothing. The official compiler behaves the same.
- Objects still form trees. Parent pointers, doubly linked lists and graphs need indexes into an array.

## Invariants
- Everything that ADR-0005, ADR-0006 and ADR-0009 guarantee.
- An accepted program without `!` never ends with the message `null reference`.
- If a program ends with that message, it ends on .NET with a `NullReferenceException`, after the same output.
- No accepted program can notice that a move left `null` behind.

## Test coverage
- Fixtures in `tests/fixtures/{differential,failing,negative}/m6`, with Rust equivalents that use `Option<Box<T>>`.
- `NullableOwnerTests`: small programs, each of which needs one rule.
- `MirVerifierExtensionTests` with hand-built MIR, and `RandomMirTests`, which compares the analyses with an exact model on random control flow graphs.
- `RandomOwnershipTests` with owners that can be `null`, compared with rustc, .NET and the checked heap.
- `StackTests`: freeing lists and trees of different shapes with a million nodes and more, at O0 and O3.
- `examples/m6`: a balanced search tree and a simulation that moves nodes between lists.

## Open questions
Looked at again on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), section 3): `string?` is ADR-0027; a pattern variable for an object lends it, and ADR-0030 writes the rule for unions with owners.

- Whether `string?` is worth its own rules.
- Whether patterns that declare a variable, such as `is { } node`, should move or borrow.
