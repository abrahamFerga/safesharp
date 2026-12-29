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
It returns `IEnumerable<T>`, or `IEnumerator<T>` if it is the `GetEnumerator()` of its type. It is a method or a property with a body, static or not, generic or not. It can be an extension method or a local function ([ADR-0047](ADR-0047-everyday-forms.md)), but no member of an interface. C# itself forbids `ref`, `in` and `out` parameters.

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

The body of the loop is lowered once for each `yield return`. An iterator is also checked on its own, with a loop that is not known, so its errors do not depend on who uses it.

**Contract: what the body of a loop over a sequence may do does not depend on the code of the iterator.** Every loop is checked as if the sequence had any number of rounds, also none. For that, each method of the native program with a loop over an iterator is lowered a second time, only for the analyses: there, two calls without code say whether there is another element and give it, and the end of the body leads back to them. So:
- a loop can move an object of its surroundings only if every way after the move leaves the loop, or gives the variable a new object. Without that it is SS204, also over an iterator that yields once;
- a span of an element ([ADR-0050](ADR-0050-spans.md)) must end with the round (SS203), also if the elements live in a list. An iterator could make each of them new, so in the check an element belongs to the round;
- a loop over an iterator without a reachable `yield return` has the same errors as any other, although no code is made for its body;
- a change of the code of an iterator cannot make a loop elsewhere an error, as long as its [contract](../contracts.md) stays the same. There is one exception, which no contract shows yet: two loops inside each other over the same sequence are an error (SS202) if its iterator changes its object and uses it again after a `yield return` that the inner loop can follow. So with one `yield return` at the end of the iterator they are accepted, and a second one makes them an error. A method that does this with its parameter is accepted on its own, and the error at its loop then names the iterator that it got.

*This contract is a decision of the coordinator after an independent review, not of the owner, who can reverse it.* Before, the native version alone decided, and one round was enough for a move.

The same holds for a loop in a lambda. The lambda has one code, also if the method around it is lowered twice, for its use and on its own. It gets its second version as soon as one of these is code on its own.

**Limits.** All of them are SS103 at the method that has the copies, and stop the compiler at the first excess:
| Limit for one method | Why |
|---|---|
| 1,000 copies of the bodies of loops, and 1,000 of iterators | loops inside each other multiply, and `D(D(D(s)))` doubles each time if `D` has two loops |
| 15,000 instructions of MIR in all copies | the analyses and LLVM need more than linear time for a method. A body with twelve `if` and strings in 36 copies takes 7 s. A random program with 37,000 in one method did not get through `opt` in 2 minutes |
| 6,000 levels of statements inside each other, over all iterators. A loop that is one in MIR counts as 20, an iterator as 5 more | the lowerer calls itself for each level, and the compiler thread has a stack of 16 MB. About 280 iterators around each other fit |

The program has one more: 200,000 instructions of MIR in all copies of methods, one for each lambda or sequence that a method gets, without the first copy of each. The compiler keeps all methods in memory. For the 256 copies of one large method, `check` needed up to 27 s, or more than 4 GB. The number of copies ([ProgramSymbols](../../src/SafeSharp.Frontend.Roslyn/ProgramSymbols.cs)) is limited too.

These numbers are a decision of the coordinator, with some room to the measured problems. They can be raised later: that only accepts more programs. Lowering one would reject programs that compiled.

**Spans.** C# allows a span in an iterator only between two `yield return`, and neither as a parameter nor as an element. In the body of a loop there is no such rule: a span from outside can be bound again in each round, and every copy of the body is one more statement that binds it. The loans after the loop are those of all ways, and because of the contract also those of a body that never runs.

### 5. What does not work
- **Recursion through `yield`**, as in `foreach (int x in Left.Walk()) yield return x;`: the loop would contain itself. SS100. A recursive *method* works: it fills a `ref List<int>` with the values, and an iterator goes through that, or it calls a delegate for each. A `Stack<T>` of nodes does not help, because it would own them. Rust rejects the recursion for `impl Iterator` as well and asks for a `Box`.
- An iterator over a linked list. The variable that walks would have to refer to a node, and C# does not let a reference live across a `yield return`. A method without `yield` can walk with `ref readonly` and fill a list of values.
- Iterators that take turns with each other (`Zip`), because each needs a place of its own to continue at.
- An iterator in an interface of the program, with or without a default body. A static or an extension method with a parameter for the object works.
- `foreach` over an enumerator whose `Current` is a span (SS100). A `while` loop with `MoveNext()` can use it.
- A `GetEnumerator()` that lends an enumerator which its object keeps. The next loop would go on with it, and a loop owns its enumerator. SS100.
- An explicit `bool IEnumerator.MoveNext()`. C# calls it for a loop over an `IEnumerable<T>`, and the public one for a loop over the type. SS100. The explicit `Current` and `Reset` that C# demands are never called by a loop, so they are ignored.
- Returning an element of a sequence, as in `foreach (var b in All()) if (b.V == v) return b;`. The loop only has it for one round, and an iterator can make its elements new. A method that lends has to go through the collection itself.
- A loop over an iterator of `this` that assigns a field of `this`: the sequence borrows the whole object. A local variable takes the change until the loop is over.

The fixture `recursion_without_iterator` runs what the messages recommend for the first two and the last one.

### 6. LINQ stays out
`Where`, `Select` and `Take` over any `IEnumerable<T>` are three lines each with `yield`, and a program can write them, also for objects with a delegate that has an `in` parameter. The methods of `System.Linq` are something else:
- Programs call them as extension methods. A program can write such methods itself (`xs.Where(f).Select(g)`), but each element type and each delegate of .NET needs its own check.
- `Func<T, bool>` takes its argument, so none of them would work for objects.
- .NET takes short cuts that a program can see. Measured on .NET 11 with a function `F` that prints, over a `List<int>` with three numbers: `list.Select(F).Any()` never calls `F`; `list.Select(F).Skip(2)` calls it only for the third number, and `Take(3).Skip(1).First()` only for the second. A loop with `yield` calls it for each. These short cuts depend on the kinds of all sequences in the chain and on the version of .NET.

So it is a package of its own, not a few loops.

## Alternatives
- **An object with the state, as in .NET.** Every local variable that lives across a `yield` becomes a field. References cannot be fields here, so an iterator could not keep a lent object or the position in a list; `using` would need a second way to close; and the ownership analysis would have to follow what is in the object in which state. It allows recursion and taking turns. It stays possible for iterators that own everything, without a change of what is accepted now.
- **The body of the loop as a lambda that the iterator calls.** `return` and `break` out of it have no form, a body could not move a variable, and tests for null outside would be lost.
- **One copy of the body with a number for the way back.** Smaller code, but the analyses would join the states of all `yield` statements, and reject programs because of ways that do not exist.

## Differences from Rust
Rust's iterators are values that can be stored in a struct that borrows, boxed, and advanced by hand; adapters are generic over them. Here a sequence is only a borrow that a loop consumes. On the other hand the iterator is written with `yield`, which stable Rust does not have, and may borrow from itself.
