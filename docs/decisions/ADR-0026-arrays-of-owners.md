# ADR-0026: Arrays of objects

Status: proposed on 2026-12-18, under the authority that the owner delegated on 2026-12-16. First part of step 3 of M7. Extends [ADR-0007](ADR-0007-arrays.md), [ADR-0014](ADR-0014-nullable-owners.md) and [ADR-0025](ADR-0025-lifetimes.md).

## Context
Until now, the elements of an array can only be values that can be copied. A program that keeps objects in an array, and every `List<T>` of objects, needs arrays whose elements are owners.

In C#, `var p = people[i];` copies a reference: the array and `p` refer to the same object afterwards. In SafeSharp, an object has one owner. ADR-0014 lets a variable take an object out of a field, and requires the field to be assigned again before anything can see the gap. For an element, the index is usually only known at run time, so the compiler cannot follow which elements have a gap.

## Decision
### Types
- The elements of an array can be objects of a class: `Node?[]`. The element type must have `?`, because a new array has `null` in every element. `Node[]` is rejected (SS212).
- Such an array is an owner like every array. Its elements are owners, and the array owns them.
- The elements cannot be arrays themselves, and not objects of the library, such as `List<int>`. Both are open questions.

### Creating
- `new Node?[n]` creates `n` elements with `null`.
- An initializer, `new Node?[] { a, null, new Node(1) }`, moves its values into the new elements, from left to right.

### Using an element
An element stays in its array. Everything that would take it out is rejected, the rest borrows it:
- `a[i]!.Value = 1`, `a[i]!.Grow()`, `a[i] == null`, `a[i] is null`: use the element in place.
- `var p = a[i];` declares a variable with a lent object, as for `var p = list.First();` in ADR-0025. The variable borrows the element, and with it the array. The borrow is exclusive if something changes the object through the variable, which is inferred as in ADR-0025. The variable can only move on to a part of its object.
- The same holds for a part of the object in an element: `var n = a[i]!.Next;` borrows it, and passing `a[i]!.Next` by value is rejected. Otherwise a gap could be filled again at another index, after `i` changed.
- A method that lends can return an element of an array that it can reach, as a field of `this` or behind a reference: `return _items[i];`. This follows ADR-0025 without a change.
- `ref a[i]` and `in a[i]` borrow the element, as for every array (ADR-0007).
- `a[i] = x` moves `x` into the element and frees the object that was there. `a[i] = null` only frees it.
- Taking an element out, by passing it by value, returning it, storing it in a field, assigning it to an owner or to another element, is rejected (SS210). The message names the way that works: a method with a `ref` parameter that takes the object and puts `null` in its place.

  ```csharp
  static Node? Take(ref Node? slot) { var taken = slot; slot = null; return taken; }
  var p = Take(ref a[i]);
  ```

  ADR-0014 already allows this method, because `slot` is assigned again before the method returns. Rust has the same method as `Option::take`.
- `ref Node? r = ref a[i];` can move the object out of `r` only if it assigns `r` again while `r` refers to the element, on every path, as ADR-0014 requires of every reference (SS210).
- A conditional expression does not lend (ADR-0025), so `var p = b ? a[0] : a[1];` would move an element, and is rejected (SS210).
- `foreach (var p in a)` lends each element to `p` for one round, in the way in which the loop uses it. The array is borrowed until the loop ends, exclusively if the loop changes an object through `p`.
- The methods of `Array`, such as `Array.Resize`, `Array.Fill`, `Array.Reverse` and `Array.Sort`, are not available for arrays of objects (SS206). They copy or move elements.

### Freeing
- Freeing an array of objects frees each element that is not `null`, in the order of the indices, and then the array.
- An element and everything that it owns are freed without recursion, as in ADR-0014. If the class of the elements can own an array of its own class, such as a tree whose nodes have an array of children, the elements of such an array join the list of objects that are still to be freed, through the hidden field of each object.

### Representation
- In MIR, the type is `Array(Nullable(Owner C))`. An element is a place with an `Index` projection, as before.
- The MIR verifier rejects a `Take` of a place whose path contains an `Index`: neither an element nor a part of the object in it can be moved out directly. A `Replace`, which moves a value in and frees the old one, leaves no gap. A `Take` leaves `null`, so a gap is safe for memory, but the program would differ from C#, where the element keeps its object. A `Take` through a reference to an element is still possible in MIR; that the reference gets an object again before it ends is checked by ownership analysis, as for every reference (ADR-0014), and not by the verifier.
- The native value is the pair of ADR-0007. An element is a pointer, and `null` is zero, so a new array is all zeros as before.

## Alternatives
- **Moving an element out, as ADR-0014 does for fields,** with a check that the same element is assigned again before any use. The compiler would have to prove that two indices are equal, which it cannot do in general. Programs that read an element would then also need to put it back.
- **Copying a reference, as C# does:** would need shared ownership, which docs/01 excludes for objects.
- **Taking an element out with a check at run time** that no one uses the gap: an object that is not there would show up as a failure in a correct C# program.
- **A method of the library to take an element:** .NET has none, so the program would not compile with `dotnet`. The method above is ordinary C#.

## Consequences
- `(a[i], a[j]) = (a[j], a[i])` is not supported, and `Swap(ref a[i], ref a[j])` is rejected, as for every array (ADR-0007). Two elements can be exchanged with `Take` and an assignment: `var t = Take(ref a[i]); a[i] = Take(ref a[j]); a[j] = t;`.
- `a[i] = a[j]` is rejected. In C#, it would leave the same object in two elements.
- A loop that keeps a variable with an element lent cannot change the array at the same time (SS202, SS208), as with a lent object of a method.

## Invariants
- No accepted program reads an element of an array after the array was freed, frees an element twice, or leaves an element that refers to a freed object.
- Every element is `null` or owned by exactly this array.

## Test coverage
- Fixtures in `tests/fixtures/{differential,negative,failing}/m7` with the prefix `object_array_`, with Rust equivalents that use `Box<[Option<Box<T>>]>`.
- Unit tests for the frontend and for the MIR verifier, programs that free deep trees with arrays of children, and the checked heap.
- Random programs about ownership with arrays of objects (`ObjectArrayGenerator` in `RandomOwnershipTests`), judged by rustc, run on .NET and natively at O0 and O3, and on the checked heap.

## Open questions
- Arrays of arrays, and arrays of collections of the library.
- Arrays whose element type is a type parameter that can be an owner. They come with owners as type arguments, the next part of step 3.
- Whether `Array.Fill`, `Array.Copy` or `Array.Sort` are worth supporting for objects.
