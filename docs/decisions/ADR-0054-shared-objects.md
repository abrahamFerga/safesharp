# ADR-0054: Objects with more than one owner

Status: accepted on 2026-12-28 under the owner's delegated authority of 2026-12-28; the owner can reverse it. Extends [ADR-0030](ADR-0030-kinds.md), and corrects one statement of [ADR-0038](ADR-0038-threads.md).

## Context
Every object has one owner (ADR-0005). That fits a tree, and not a graph, a tree with common subtrees, a configuration that many objects use, a table of symbols, or an observer that several objects know. Rust has `Rc<T>` and `Arc<T>` for these. In SafeSharp, a program had to keep the objects in a list and pass indexes around.

In C#, every assignment of an object already shares it. SafeSharp gives it another meaning: afterwards the old variable cannot be used. So a program has to say where it wants sharing, and it has to be valid C# that does the same on .NET.

## Decision
### 1. `Shared<T>` in `SafeSharp.Core`
```csharp
var settings = new Shared<Settings>(new Settings("en"));
var first = new Page(settings);   // Both pages and the variable have the same object.
var second = new Page(settings);
Console.WriteLine(first.Settings.Value.Language);
```
- An object moves into its first `Shared<T>`. From then on, **each copy of the `Shared<T>` is another owner**: assigning, passing on, returning, storing in a field, an element, a struct or a collection. Nothing is written as `clone()`, because C# has no such call here either. `in Shared<T>` lends without a new owner.
- **`Value` lends the content for reading.** Nothing can change it, move it out, or keep it (SS209, SS210, SS203). The loan ends with the variable or field that has the share; replacing that while the content is in use is an error (SS202, SS208).
- **What changes is behind a lock:** `Shared<Locked<T>>`, as `Arc<Mutex<T>>` in Rust. There is nothing like `RefCell<T>`: `Locked<T>` does the same in a program with one thread.
- `T` can be everything that can be a type argument, also an interface of the program ([ADR-0051](ADR-0051-objects-behind-interfaces.md)), whose methods need `[Pure]` to be called through `Value`. It cannot be a resource: `using` closes a resource once, at the end of one block.
- `Shared<T>?` can be null, with the same proofs as for strings and objects (SS212).
- **Patterns, `?.`, `??` and `??=`** ([ADR-0047](ADR-0047-everyday-forms.md)) treat a share as a string: it is tested in its place, and a variable for it is another owner. `{ Value.Port: 80 }` reads the content without another owner. A variable for an object behind `Value` only reads (SS209).
- **`==` and `!=` say whether two shares have the same object**, as for every class in C#. `ReferenceEquals` stays rejected. A `Shared<T>` cannot be a key, and `Contains`, `IndexOf` and `Remove` of a list do not take one: these compare content everywhere else in SafeSharp. Nor does it have an order, even if its content has one. Compare `Value`, or put the share into a struct or class of the program with `IEquatable<T>` or `IComparable<T>` ([ADR-0052](ADR-0052-own-comparisons.md)): that can be a key, an element of a sorted set, and a priority.
- A `Shared<T>` cannot be a case of a union by itself. A struct or class with one can.
- **In a tuple, a `Shared<T>` is like a `string`** ([ADR-0048](ADR-0048-tuples-and-small-data-types.md)): the tuple is copied with a new share, and with `Shared<T>?` it can be used everywhere. It cannot be compared or be a key, and neither can a record struct with a share, because C# would compare which object it is.
- **A struct can have a share of something with the same struct**: `struct Node { public Shared<Node>? Next; }`, also through a list, an array, a lock, a channel or another struct, as `Option<Rc<Node>>` in Rust. A share has the size of an address, so the struct does not contain itself.

A plain `var b = a;` for an object of a program stays a move.

### 2. A second kind of share in the MIR
`MirTypeKind.Shared` is one share of an object of a class with the mark `IsShared`. It behaves as `String` does since ADR-0027: `Share` makes another share, `Drop` gives one up, `Copy` reads without a share, only inside one operation. **There is no new statement or rvalue.** The verifier knows this about the kind:
- The class has exactly one field, its content. A value has the kind `Shared` exactly when its class has the mark, so no object has an owner that does not count.
- A field of it can be read and lent for reading. Every write, exclusive loan, or `Take` behind it is an error, at any depth. This rule is what makes sharing sound, and it does not depend on the front end.
- `Equal` and `NotEqual` compare two shares of the same class.

The ownership and borrow analyses need no change: a share is a value that must be released, and a loan of its content is a loan of a part of it. The file format of the MIR has the mark, so its version is 2, and the port of ADR-0041 knows the same.

### 3. Memory
- The object is one allocation: the content, a link if its class can contain itself (ADR-0014), and the number of shares as an `i64`. A `Shared<T>` is its address.
- **The count is atomic only in programs with threads**, as for strings (ADR-0038). There is no second type as `Rc` and `Arc`: a program does not have to know, and nothing has to check which one crosses to a thread.
- The count cannot overflow: each share takes at least 8 bytes of memory.
- **Long chains are freed without recursion.** The function that frees a group of recursive classes keeps a list of what is still to be freed (ADR-0014). A share adds its object to that list only if it was the last. This also holds when the share is in a struct and the struct is an element of an array or a collection, as the edges of a graph are: `List<Edge>` with `struct Edge { public Shared<Node>? To; public int Weight; }`, and when a chain has only structs and shares. Rust's `Rc` overflows its stack for such chains unless the program writes its own `Drop`.
- The runtime has two new functions, `share_object` and `release_object`, the same on both systems. Freeing is emitted code, as for all classes.

### 4. Circles are never freed
Nothing can change a content, so a new object can only lead to older ones, and a circle is impossible without a lock. With `Locked<T>` it is possible: put a share into an object that already leads to it. **A native program does not free such a circle**, as in Rust; .NET does. It is not a memory error, but memory that stays until the program ends. `CheckedHeapTests` shows such a program and expects the leak. The program ends a circle by taking one share out of its lock.

### 5. No weak references
`WeakReference<T>` stays rejected. On .NET, whether its object still exists depends on when the collector ran; natively it would end with the last share. The same program could give two results. Ways out: keep the objects in a list and refer to them by index, or take the share out of its lock.

### 6. A thread can now meet its own lock
ADR-0038 said that no thread takes a lock twice, because nothing inside `Change` can lead to the lock. With `Shared<Locked<T>>` it can. .NET fails there with `InvalidOperationException`. A native lock would wait for ever, so **the native lock now knows its thread**, and the program ends with "this thread has already locked the object". That costs a word for each lock and one call to the system library, which does not enter the system. Two threads that take two locks in different orders can wait for each other for ever. The compiler does not report it.

## Alternatives
- **A mark on a class whose objects never change**, so that plain references share them. Shorter to use. But one word in the declaration would change what every assignment means, and generic code would need to know it.
- **Finding out by itself which objects need a count.** Then a small change makes a program slower, or lets it leak, without a word.
- **`Clone()` for another owner.** Clearer to see. .NET would then need a wrapper for each owner, and `==` would no longer say that they have the same object.
- **`ref readonly T Value`.** Then a program would write `shared.Value` the same way, but .NET would allow `ref readonly` variables to it, and values would need a rule of their own.
- **Collecting circles.** A tracing collector is excluded by the mission.
- **A counter of 32 bits with a check.** Saves nothing, because the object is aligned to 8 bytes.

## Tests
- `shared_*` in `tests/fixtures`: the positive programs with .NET as the judge, and the negative ones with the code for each rule. Eight of them exist in Rust with `Arc`, and rustc rejects them all. `StackTests` and `SharedObjectTests` free chains of 1,000,000 objects.
- `SharedObjectTests`: MIR by hand for each rule of the verifier.
- The checked heap finds no leak and no use after the end in the positive programs, except in the circle that is made for it.
- `examples/m9/Symbols.cs`: names that exist once, a tree with common subtrees, a configuration, a graph and observers.

## Consequences
- The counts and the two functions of the runtime are trusted, as those of strings are.
- LLVM removes no atomic count. A loop that copies shares in a program with threads pays for it; `in` avoids it. The pass of ADR-0042 is only for strings.
