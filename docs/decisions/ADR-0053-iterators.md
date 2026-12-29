# ADR-0053: Iterators, and `foreach` over types of the program

Status: accepted on 2026-12-29 under the owner's delegated authority of 2026-12-28; the owner can reverse it. Package L11 of [the plan for v0.2](../plan-v0.2.md). It extends [ADR-0021](ADR-0021-owners-as-type-arguments.md), [ADR-0025](ADR-0025-lifetimes.md), [ADR-0034](ADR-0034-interfaces.md), [ADR-0049](ADR-0049-closures.md) and [ADR-0058](ADR-0058-own-disposables.md).

## Context
`foreach` only knew arrays, strings and the collections of the library. Rust loops over every type with an `Iterator`, and passes `impl Iterator` to functions. C# has the pattern `GetEnumerator`/`MoveNext`/`Current`, the interfaces `IEnumerable<T>` and `IEnumerator<T>`, and `yield`.

In .NET, `yield` makes an object on the heap that keeps the parameters, `this` and the local variables, and anyone can keep it for any time. That is aliasing without an owner. Rust allows it only as a borrow.

## Decision
### 1. A type of the program with an enumerator
`foreach` accepts a class or struct with a public `GetEnumerator()` without parameters that returns a class or struct of the program with a public `bool MoveNext()` and a readable `Current`. The loop does what C# says: it calls `GetEnumerator` once, owns the enumerator, and calls the two others in each round. If the class of the enumerator has `IDisposable`, the loop closes it on every way out, like `using` ([ADR-0058](ADR-0058-own-disposables.md)). `Current` can return a value, lend an object, or return with `ref` or `ref readonly`; then `foreach (ref int x in ...)` works too.

Nothing can keep a reference in a field, so such an enumerator owns its data: a range, a countdown, an array that it took. One that looks into the collection is written with `yield`.

### 2. An iterator is a method with `yield`
It returns `IEnumerable<T>`, or `IEnumerator<T>` if it is the `GetEnumerator()` of its type. It is a method or a property with a body, static or not, generic or not. C# itself forbids `ref`, `in` and `out` parameters.

`IEnumerable<T>` is a *sequence*. As a delegate ([ADR-0049](ADR-0049-closures.md)), the compiler always knows what it stands for, because a sequence can only be what a `foreach` goes through, the argument for a parameter of type `IEnumerable<T>`, or the first and only value of a local variable. A sequence is the call of an iterator, or an array, string, collection or object of a type with a `GetEnumerator()` of section 1 or 2. Everything else is SS100: a sequence in a field, as the result of a method without `yield`, null, chosen by `?:`, or used by hand with `GetEnumerator()` and `MoveNext()`.

So no sequence outlives what it borrows. A method with a parameter of type `IEnumerable<T>` is compiled once for each kind of sequence that it gets, and checked once with one that is not known. No collection is boxed or copied for it.

### 3. Who owns what
An iterator runs later than its call. Between the two, and until the last use of the sequence:
- values and strings that it got are kept by the caller, and **each loop starts with a new copy** of them, as in .NET;
- **objects are only lent to it, shared**, although the parameter does not say so. C# has no way to write it: `in` is not allowed there. The caller stays the owner;
- `this` of a class is borrowed, exclusively if the iterator changes the object. `this` of a struct is copied at the call, as in C#. A struct with an object cannot be copied; it is lent, and an iterator that changes it is rejected.

So changing a list while a loop goes through an iterator over it is SS201 or SS202 where .NET would throw `InvalidOperationException` or go on with the new content.

**Elements that are objects are lent**, shared, for one round of the loop, whether they live in a collection or were made for the round. In the second case the object is freed at the end of the round. The loop can neither change nor keep them.

### 4. Representation: the iterator becomes a part of the loop, and no new MIR
The code of the iterator is lowered into the method with the `foreach`. `yield return x` becomes: give `x` to the variable of the loop, run its body, go on behind the `yield`. This gives the order of effects that C# requires: nothing of the iterator runs before the first round, and the two take turns. `break` and `return` out of the loop leave the scopes of the body and then those of the iterator, innermost first. That closes its `using` variables exactly where C# runs the `finally` of an iterator. The end of the iterator and `yield break` go to the end of the loop.

**Nothing new is trusted, and nothing is allocated.** For the analyses, the variables of the iterator are variables of the loop. So everything that works across a statement works across a `yield`: a lent object, an open file, a walk along a list with `n = n.Next`, a test for null. The MIR verifier, the emitter, the MIR file ([ADR-0041](ADR-0041-middle-end.md)) and its port are unchanged.

The compiler joins nothing, so what a loop may do depends on the code of the iterator: a loop over an iterator that yields once can move an object of its surroundings, and one over an iterator that yields twice cannot. A change of an iterator can thus make a loop an error, as a change of any body can ([contracts.md](../contracts.md)).

The body of the loop is lowered once for each `yield return`. If an iterator has none, nothing reaches the body, so the compiler looks for unsupported code in it, but not for ownership errors. A method with more than 1,000 such copies is SS103. An iterator is also checked on its own, with a loop that is not known, so its errors do not depend on who uses it.

### 5. What does not work
- **Recursion through `yield`**, as in `foreach (int x in Left.Walk()) yield return x;`: the loop would contain itself. SS100; use a `Stack<T>`, or a method that fills a list. Rust rejects this for `impl Iterator` as well and asks for a `Box`. A recursive *method* that uses an iterator works.
- Iterators that take turns with each other (`Zip`), because each needs a place of its own to continue at.
- An iterator behind an interface of the program.

### 6. LINQ stays out
`Where`, `Select` and `Take` over any `IEnumerable<T>` are three lines each with `yield`, and a program can write them, also for objects with a delegate that has an `in` parameter. The methods of `System.Linq` are something else:
- Programs call them as extension methods, which are not in the subset.
- `Func<T, bool>` takes its argument, so none of them would work for objects.
- .NET takes short cuts that a program can see. Measured on .NET 11 with a function `F` that prints, over a `List<int>` with three numbers: `list.Select(F).Any()` never calls `F`; `list.Select(F).Skip(2)` calls it only for the third number, and `Take(3).Skip(1).First()` only for the second. A loop with `yield` calls it for each. These short cuts depend on the kinds of all sequences in the chain and on the version of .NET.

So it is a package of its own, not a few loops.

## Alternatives
- **An object with the state, as in .NET.** Every local variable that lives across a `yield` becomes a field. References cannot be fields here, so an iterator could not keep a lent object or the position in a list; `using` would need a second way to close; and the ownership analysis would have to follow what is in the object in which state. It allows recursion and taking turns. It stays possible for iterators that own everything, without a change of what is accepted now.
- **The body of the loop as a lambda that the iterator calls.** `return` and `break` out of it have no form, a body could not move a variable, and tests for null outside would be lost.
- **One copy of the body with a number for the way back.** Smaller code, but the analyses would join the states of all `yield` statements, and reject programs because of ways that do not exist.

## Differences from Rust
Rust's iterators are values that can be stored in a struct that borrows, boxed, and advanced by hand; adapters are generic over them. Here a sequence is only a borrow that a loop consumes. On the other hand the iterator is written with `yield`, which stable Rust does not have, and may borrow from itself.
