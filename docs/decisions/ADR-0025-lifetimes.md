# ADR-0025: Lifetimes

Status: proposed on 2026-12-17 and accepted on 2026-12-18, after three rounds of independent review, under the authority that the owner delegated on 2026-12-16. Implements M8. Extends [ADR-0006](ADR-0006-borrowing.md), [ADR-0009](ADR-0009-nested-and-borrowed-owners.md) and [ADR-0014](ADR-0014-nullable-owners.md) and replaces their rules where they differ. Amended on 2026-12-23 by [References to objects](#references-to-objects) (WP-05).

## Context
Until M7, a loan lasts until the end of the block that declares its reference, even if the reference is never used again. A method cannot return a reference, and it cannot give access to an object without giving it away. So a collection cannot offer `grid.At(x, y) = 5` or `people[0].Age++`.

C# has no syntax for lifetimes except `scoped`, and the official compiler only protects variables: a reference into an object is always allowed, because the garbage collector keeps the object. Every program must stay valid C#, so SafeSharp cannot add a syntax either.

## Decision
### 1. When a loan ends
A reference is *live* at a point if the program can still use it on some path from there, before it is bound again. A loan is active exactly while a reference that holds it is live. The end of a block no longer matters.

- A use is every read, write, borrow, check or call that names the reference, and moving it on (`node = ref node.Next`).
- A reference holds the loan of the place that it was bound to. If that place is reached through another reference, it also holds all loans of that one. So `ref int v = ref node.Value` keeps the list borrowed after the last use of `node`.
- A reference parameter is live in the whole method. Its loan belongs to the caller.
- The loan of an argument still ends when the call returns, unless the method returns a reference, see below.
- The loan that keeps an object in its place during one statement (ADR-0014) still ends with that part of the statement.
- The reference of a `foreach` loop is used by every further iteration. After `break` or `return`, nothing uses it any more.

This is computed on the control flow graph, not from the last use in the source: in a loop, a use above the current line can still come.

If an owner was moved out of a place behind a reference, it must be assigned again before the reference ends (SS210). That point is now the last use as well.

### 2. Returned references
- A method, property or indexer can return `ref T` or `ref readonly T`, with `return ref` or `=> ref`. The result is a place: it can be read, assigned, borrowed and passed on.
- The caller does not look into the method. The signature decides what the result can refer to: the object of the method, if it is a class, and every `ref` and `in` parameter that is not `scoped`. The result holds the loans of all these arguments, each as exclusive or shared as it was passed.
- Inside the method, every loan of the returned reference must start at one of these parameters. Everything else ends with the method or is declared as `scoped`, so it is rejected (SS203): a part of an object in a variable, of a parameter passed by value, of a temporary object, of an `out` parameter, or of a `scoped` parameter. C# accepts many of these programs, because the garbage collector keeps the object.
- For classes, `scoped` is therefore stricter than in C#. There it only protects the variable, here also the object in it.
- A method that returns `ref` into its own object borrows it exclusively, like a method that changes it. With `ref readonly` it can be shared.
- A `ref readonly` result protects everything behind it, as `in` does (ADR-0009): `View(ref b).Value++` is rejected (SS209), where C# only protects the variable that the result refers to.
- Not supported: references as type arguments, in fields or in `ref struct` types, and conditional references (`ref (c ? ref a : ref b)`).

### 3. Lent objects
A method, property without `set` or indexer whose result is an object or array either *gives* it away or *lends* it. C# writes both in the same way, so the returned expressions decide:

- An expression gives an object away if it is a new object, a variable or parameter that owns one, a part of such a variable, or the result of a method that gives.
- It lends an object if it is a place behind `this` or behind a reference, `this` itself, a variable with a lent object, or the result of a method that lends.
- `null` fits both. All returned expressions of a method must agree, otherwise it is rejected (SS210). This is a fixed point over the call graph, so recursive methods work.
- A conditional expression that lends (`c ? a : b`, `a ?? b`) is not supported yet (SS100), whether it is returned, stored in a new variable, assigned to a variable with a lent object or used in another way.
- A method that lends and whose result type has no `?` cannot return `null` (SS212), as for a method that gives.

Until now, every method that lends was rejected, because returning a field moved the object out of it. So no accepted program changes its meaning.

For the caller, a lent object is like a returned reference to the place of its owner, but that place cannot change while the object is lent:
- It holds loans like a returned reference, from the object of the method and from all `ref` and `in` parameters that are not `scoped`.
- It can be used for members, compared with `null`, passed with `in`, stored in a new local variable, and returned as lent. It cannot be given away: passing it by value, storing it in a field, or assigning it to a variable that owns an object is an error (SS210).
- A local variable that is declared with `this`, with a variable with a lent object, or with the result of a method that lends borrows the object: `var p = people[0];`. A variable that is declared with a field still takes the object out of it, as in ADR-0014.
- Such a variable can only be assigned again to move on to a part of its object, as in `node = node.Next`. This is the rule for `ref` locals from ADR-0014. It cannot be passed by `ref` or `out`, and no `ref` local can refer to it: C# would replace the variable, and not the object at its owner.

A `ref` variable in a method that lends, which the method returns or a part of which it returns, and through which it otherwise only compares with `null` (`==`, `!=`, `is null`, `is not null`), reads values and moves on to a part (`n = ref n.Next`), borrows in the way in which the method lends. This holds wherever it starts: at a part of `this`, of a `ref` or `in` parameter, of a variable with a lent object, or of what a call lends. What it starts at is then borrowed in the same way. So the usual indexer of a linked list, which walks with `ref Node? n = ref Head`, can lend for reading through `in`. Without this rule, the `ref` would make the method change its object (ADR-0009). Moving on and returning a part both work through fields and through properties with a field. Any other use of the variable keeps the old rule. That includes reading the length, the count or an element of an array or collection in it, using a computed property or a method of its object, setting a part of it, also with `++` or a setter, passing a part with `ref`, binding a `ref` variable to a part, and calling a method of a struct in it that changes the struct.

Whether the loan is exclusive depends on what the caller does. `people[0].Age++` needs an exclusive one, `int a = people[0].Age` does not. As in ADR-0009, this is inferred: a lent object is borrowed exclusively if the caller changes a part of it, calls a method on it that does, borrows a part with `ref`, moves something out of it, or lends it on to someone who does. The method borrows its own object in the same way as its result. So `get` in Rust terms is `get` and `get_mut` at once. A method that only has shared access to what it lends, because of `in` or `ref readonly`, cannot lend exclusively (SS209 at the use). This also holds for a `ref` variable that starts at such a parameter, because it can only move on to parts of it. A method can change its own object and still lend shared from such a parameter.

A lent object needs exclusive access also if the caller binds a `ref` variable to a part of it, or sets a computed property or an indexer of it whose setter changes the object. An increment or a compound assignment (`++`, `--`, `+=`) also calls the getter, so it needs exclusive access if either accessor changes the object. A setter that changes nothing does not need it.

### Diagnostics
| Code | Meaning |
| --- | --- |
| SS203 | A returned reference or lent object can refer to something that ends with the method or is `scoped`. |
| SS210 | Now also: a lent object is given away, or a method gives on one path and lends on another. |

Messages about loans name the later use instead of the end of the block.

### Representation
- Lowering marks no end for local references. A pass between lowering and the analyses computes which references are live, by a backward fixed point over the control flow graph, and inserts `storage_dead` directly after the last use. If a reference is live on only one side of a branch, it ends on the edge of the other one.
- The borrow analysis is a forward analysis as before. A bound reference gets the loan of its place and a copy of every loan that the reference on the way to it holds. A call passes the loans of its arguments on to a result that can refer to them.
- A parameter in MIR says whether it is `scoped`. The result type of a method can be a reference.
- A lent object is a reference to an object, see below. In native code it is the address of the place of its owner, so it reuses everything that returned references have.
- A method that lends `null` returns a reference to a constant place that holds `null` (`lend shared null`, `@lent.null` in LLVM). Nothing can write to it, by the rule above.
- `this` of a class is a reference to an object as well. Returning it lends it.
- A method that lends is lowered once for each way in which the program uses it: `C.M() lending exclusively` borrows its object and lends the result exclusively, `C.M() lending shared` shares both, unless the method changes its object anyway. A method that has only shared access to what it lends has only the shared version.
- The MIR verifier does not compute liveness. It tracks the exact live references and loans as before, so a reference that ends too early is an error there: either a later use finds it dead, or a later access is checked against loans that have to be exact at every join. For a returned reference, it checks where each loan starts.

### References to objects
Until 2026-12-23, only a lent object had a type of its own in MIR. `this` of a class was an ordinary exclusive reference to the place of the object. So the verifier had to allow an ordinary exclusive borrow of a lent object for each call of a method that changes it, and nothing in it proved that the method leaves the object there. Only the frontend ensured that.

MIR now has two kinds of references to an owner:

| Type | Stands for | Used for | What an exclusive one allows |
| --- | --- | --- | --- |
| `ref T`, `in T`, from `borrow` | A place: a variable, field or element | `ref`, `out` and `in` parameters, `ref` variables and results | Everything, also replacing or taking the owner in the place |
| `lent ref T`, `lent in T`, from `lend` | The object or array in a place | `this` of a class, lent objects and the variables with them, the array or collection of a `foreach` loop | Changing the parts of the object |

`this` of a struct stays a reference to a place: C# can assign it (`this = new Point();`, also in the subset), and a struct is copied, so it has no owner that could get lost.

For a reference `r` to an object, the MIR verifier enforces, before and after ownership analysis:

- `*r` and `*r!` cannot be written, replaced or taken.
- They can only be borrowed exclusively with `lend`, which gives a reference to an object again. A shared `borrow` is allowed, because nothing can be changed through a shared reference or anything reached through it.
- `lend` can widen an object to `T?`, because nothing can store `null` through the result. An exclusive `borrow` cannot.
- `rebind r = P` moves `r` on to a part of its object. It stays a reference to an object, now to that part.
- The two kinds are different types, and an argument, a result and a binding need exactly the type that is declared. So a reference to an object is never passed or returned as one to a place. The other direction, `lend exclusive *p`, is always allowed, because it only gives up rights.

What this proves: while `r = lend P` is live, the object stays in `P`. In the method with `r`, the loan of `P` forbids moving, replacing, taking or freeing the owner in `P` or anything that contains it, as before. Through `r` and everything derived from it, the rules above only reach the parts of the object. A method that gets `r` has a parameter of the same type, so the same holds in it. The verifier checks each method against the declared types of the others, so this needs no order of the calls and holds for recursion.

What it does not prove: MIR does not know which parameter is `this` in C#. If lowering gave `this` an ordinary reference, the verifier would reject every call that needs a lent object exclusively, but not one on a variable that owns its object. That would be safe for memory. A test of the frontend covers the type of `this`.

## Rules
For a local reference `r` that is bound at a point, `Loans(r)` is:

| Binding | `Loans(r)` |
| --- | --- |
| `r = borrow P`, where P starts at a variable or a reference parameter | `{P}` |
| `r = borrow P`, where P starts at a local reference `q` | `{P} ∪ Loans(q)` |
| `r = call F(a1 … an)` | the union of `Loans(ai)` for all parameters `i` that are references and not `scoped` |
| `rebind r = P`, where P starts at `r` | unchanged |

- `live(r, p)` is the smallest solution of the usual backward equations, with the uses above.
- A loan is active at `p` if a reference `r` with the loan is bound on a path to `p` and `live(r, p)`.
- An access to a place Q at `p` is allowed if no active loan there forbids it: exclusive loans forbid every access to overlapping places, shared loans forbid writes, moves and exclusive borrows. Places overlap as in ADR-0009.
- `return` of a reference is allowed if every place in its loans starts at a local reference, whose own loans are in the set too, or behind a parameter that is a reference and not `scoped`. A loan of a place behind a `scoped` parameter therefore stays when the parameter ends: the parameter has no loans itself, so nothing else would tell where the reference leads.

Why this is enough: an access to the memory behind `r` without using `r` must start at a variable or parameter, or at a reference that `r` was derived from. `Loans(r)` has a place for each of these, and the places overlap, because `r` refers to a part of each. Moving a reference on only narrows what it refers to, so old loans still cover it.

## Differences from Rust
- A variable with a lent object cannot move on to the object of another owner (`n = other.First()`); in Rust, a reference can. The fixture `lent_variable_moves_to_another_list` is marked as conservative.
- A variable with a lent object can move on to a part only through a field or a property with a field, not through what a method or another property lends (`n = n.Following()`). Rust accepts this. The fixture `lent_variable_moves_on_through_a_method` is marked as conservative. Supporting it needs a new way to bind a lent reference in MIR.
- A variable with a lent object cannot be set to `null` or `default` (SS210). Rust accepts `n = None` for an `Option<&Node>`.
- A `ref` variable that the method does not return, also one that only leads to the one it returns (`ref Node? a = ref c.Head; ref Node? b = ref a!.Next; return b;`), is no walker. Binding it counts as a change (ADR-0009), so it is an error from an `in` parameter (SS209). Rust accepts this with shared references.
- A walker that reads the length, the count or an element of an array or collection in its object, or that uses a computed property or a method of its object (`n.Items.Length`, `n.IsLast`), is no walker, although this changes nothing. So the method does not work through an `in` parameter (SS209). Rust accepts this.
- A variable with a lent object cannot be replaced by a new object (`n = new Node(...)`). Rust can replace the object behind `&mut` (`*n = Node::new(...)`), but in C# this assignment only changes the variable, so there is no equivalent program.
- References that were bound in only one branch, or that are returned in one branch and not used in the other, only count on the paths where they are live. Rust accepts some of these programs only with its future checker (Polonius), for example `if (found != null) return found; list.Add(...)`.
- If a reference moves on, loans of parts that were named through it stay until their own references end. Rust drops them. `ref int v = ref node.Value; node = ref node.Next; node.Value = 1; v = 2;` is rejected here.
- A temporary object that a reference refers to lives until the end of the block. Rust rejects some of these programs.
- Rust requires a name for a lifetime if several parameters can be meant. Here, all of them are meant, unless `scoped` says otherwise. The object of the method is always meant, because C# cannot mark `this` of a class as `scoped`: a method that lends from an `in` parameter keeps its own object borrowed too. In Rust, a named lifetime can leave it out.

## Alternatives
- Infer from the body what a returned reference can refer to: more precise, but a change inside a method could make a caller invalid that has nothing to do with the changed line. ADR-0009 accepts this for `this`, because C# has no syntax there. Here it has `scoped`.
- Infer from the types that a `ref int` cannot refer to a `bool`: sound, but `scoped` says the same thing in a way that the reader can see.
- End a loan at the last use in the source: wrong for loops.
- Decide with `ref` in the signature whether an object is lent: then `people[0]` would need another signature than in .NET.
- Lend every object that is read from a field, also without a method: then `var n = list.Head` would no longer move the object, which ADR-0014 relies on.
- Two versions of a lending method in the source, as in Rust (`get` and `get_mut`): C# programs do not have them, so the compiler makes them.
- Represent a lent object by the address of the object, as C# does: it saves one load for each use, but every operation of MIR, the analyses and the emitter would need a second form, and a lent `T?` a null address. The mark in the type gives the same guarantee. Since the types are separate now, the backend could still do this later.
- Mark only the parameter `this` as one that the method leaves in its place, and let the verifier require the mark at each call: this would be a second mechanism with the same rules as the type.
- Make an `in` parameter for an object a reference to an object as well: in C# it refers to a variable, and through a shared reference nothing can be replaced anyway.

## Consequences
- Programs that were rejected only because a block had not ended are accepted. No accepted program is rejected.
- A method that lends on some paths and gives on others has to be split.
- The last step of M7 can implement `List<Person>` with an indexer that lends and `RemoveAt` and `Pop` style methods that give, once arrays of owners exist.

## Invariants
- While an exclusive reference or lent object is live, nothing else that the program can still use reaches the same memory, except what was derived from it.
- No reference or lent object is live after its memory is freed, moved or goes out of scope.
- A method never returns a reference or lent object that the signature does not allow.
- The object behind a lent object is freed by its owner only.
- An object stays in its place while it is lent, also during every call that gets it as `this`. The MIR verifier proves this.

## Test coverage
- Fixtures in `tests/fixtures/{differential,negative}/m8` with Rust equivalents, where there is one. Fixtures that were rejected before M8 moved to `differential/m8`.
- `RandomMirTests`: random control flow graphs, whose liveness is checked against a model that follows paths.
- `ReturnedReferenceTests`, `LentObjectTests`: what the frontend accepts and rejects, with locations and messages.
- `BorrowAnalysisTests`, `MirVerifierTests`, `MirVerifierExtensionTests` with hand-built MIR, including references that end too early, escape or lose a loan, and lent objects that would be replaced, also by a method that gets one as `this`.
- `RandomOwnershipTests`: rustc must agree with every verdict, now without an additional use at the end of each scope.
- `examples/m8`.

## Open questions
Decided on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), direction 10) and done as WP-05: the MIR verifier proves that a lent object stays in its place, see [References to objects](#references-to-objects). Arrays and lists of objects are answered by ADR-0026 and ADR-0021. `Span<T>` waits until after v0.1. The other two questions stay open.

- References in `ref struct` types, such as `Span<T>`.
- Arrays and lists of objects, whose indexers would lend the elements.
- Conditional expressions that lend an object.
- Whether an owner that was moved out behind a reference can be assigned again through the original variable, once the reference has ended.
