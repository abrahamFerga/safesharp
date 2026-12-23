# ADR-0026: Arrays of objects

Status: proposed on 2026-12-18, under the authority that the owner delegated on 2026-12-16, and accepted on 2026-12-23 by [ADR-0029](ADR-0029-decisions-and-direction.md): it is implemented, reviewed twice and in `main`, and CI passes on both hosts. First part of step 3 of M7. Extends [ADR-0007](ADR-0007-arrays.md), [ADR-0014](ADR-0014-nullable-owners.md) and [ADR-0025](ADR-0025-lifetimes.md).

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
- C# loads the object in an element, or an array in that object, before it evaluates the rest of an assignment, the arguments of a method called on the object, or an index into the array. Nothing evaluated there may replace that element or that array (SS202), whatever the index, because the compiler does not tell elements apart by their indexes, as for every loan of an element (ADR-0007). So `a[0]!.Value += Renew(ref a[0]);` and also `a[0]!.Next = Take(ref a[1]);` are rejected. A variable helps: `var t = Take(ref a[1]); a[0]!.Next = t;`. The error says that the compiler does not tell elements apart by their indexes only where the two indexes are not the same constant or variable.
- A getter that changes its object, in a compound assignment to a property, cannot replace that object or anything on the way to it, so it may be called while C# has loaded the object: `a[0]!.Prop += Renew(ref y);` is accepted. The operand after it still may not replace the object (SS202).
- A discard such as `_ = a[i];` or `_ = a[i]!.Next;`, and a call whose result is not used, such as `Front(ref a);`, only load the object, as in C#. It stays where it is. The index, and `null` on the way to a part, are checked as in C#. This holds for every owner in a place, not only for elements: `_ = x;` does not move `x`. It also holds for each value of a discarded conditional expression, such as `_ = c ? a[0] : a[1];`, and the inference of ADR-0009 and ADR-0025 agrees: a method with `_ = Next;` does not change its object, and `_ = s.At(0)!.Next;` borrows the lent object for reading.
- `ref Node r = ref a[i]!;` needs a proof that the element has an object, because C# does not check for `null` when it takes a reference, also not after `!` (ADR-0014). A comparison proves nothing about an element, because every access evaluates its index again, so this is rejected (SS212). `ref Node? r = ref a[i];` works, with `r!.Value` where the object is used.
- `foreach (var p in a)` lends each element to `p` for one round, in the way in which the loop uses it. The array is borrowed until the loop ends, exclusively if the loop changes an object through `p`.
- The methods of `Array`, such as `Array.Resize`, `Array.Fill`, `Array.Reverse` and `Array.Sort`, are not available for arrays of objects (SS206). They copy or move elements.

### Freeing
- Freeing an array of objects frees each element that is not `null`, in the order of the indices, and then the array.
- An element and everything that it owns are freed without recursion, as in ADR-0014. If the class of the elements can own an array of its own class, such as a tree whose nodes have an array of children, the elements of such an array join the list of objects that are still to be freed, through the hidden field of each object.

### Representation
- In MIR, the type is `Array(Nullable(Owner C))`. An element is a place with an `Index` projection, as before.
- The MIR verifier rejects a `Take` of a place whose path contains an `Index`: neither an element nor a part of the object in it can be moved out directly. A `Replace`, which moves a value in and frees the old one, leaves no gap. A `Take` leaves `null`, so a gap is safe for memory, but the program would differ from C#, where the element keeps its object. A `Take` through a reference to an element is still possible in MIR; that the reference gets an object again before it ends is checked by ownership analysis, as for every reference (ADR-0014), and not by the verifier.
- The native value is the pair of ADR-0007. An element is a pointer, and `null` is zero, so a new array is all zeros as before.
- A `Hold`, which keeps an owner in its place while C# has loaded it, forbids every change that can move or replace that owner or anything on the way to it. Two `Index` projections count as the same, whatever their index locals (`Place.MayBeWithin`). Both the borrow analysis and the MIR verifier use this rule. Before this ADR, no owner was below an element, so no hold contained an `Index`.
- A `NonNull` projection that a reference of a type without `?` needs is marked (`IsReferenced`). The mark is not a part of the identity of the place, and only the messages of the null analysis use it.

## Alternatives
- **Moving an element out, as ADR-0014 does for fields,** with a check that the same element is assigned again before any use. The compiler would have to prove that two indices are equal, which it cannot do in general. Programs that read an element would then also need to put it back.
- **Copying a reference, as C# does:** would need shared ownership, which docs/01 excludes for objects.
- **Taking an element out with a check at run time** that no one uses the gap: an object that is not there would show up as a failure in a correct C# program.
- **A method of the library to take an element:** .NET has none, so the program would not compile with `dotnet`. The method above is ordinary C#.

## Consequences
- `(a[i], a[j]) = (a[j], a[i])` is not supported, and `Swap(ref a[i], ref a[j])` is rejected, as for every array (ADR-0007). Two elements can be exchanged with `Take` and an assignment: `var t = Take(ref a[i]); a[i] = Take(ref a[j]); a[j] = t;`.
- `a[i] = a[j]` is rejected. In C#, it would leave the same object in two elements.
- A loop that keeps a variable with an element lent cannot change the array at the same time (SS202, SS208), as with a lent object of a method.
- `a[0]!.Next = Take(ref a[1]);` is rejected, although .NET would run it correctly. rustc accepts `a[0].as_mut().unwrap().next = take(&mut a[1]);`, because Rust evaluates the right side of an assignment first. Written in the order of C#, which loads the object first, Rust rejects it as well (E0499): `let n = a[0].as_mut().unwrap(); n.next = take(&mut a[1]);`.

## Invariants
- No accepted program reads an element of an array after the array was freed, frees an element twice, or leaves an element that refers to a freed object.
- Every element is `null` or owned by exactly this array.

## Test coverage
- Fixtures in `tests/fixtures/{differential,negative,failing}/m7` with the prefix `object_array_`, with Rust equivalents that use `Box<[Option<Box<T>>]>`.
- Unit tests for the frontend and for the MIR verifier, programs that free deep trees with arrays of children, and the checked heap.
- Random programs about ownership with arrays of objects (`ObjectArrayGenerator` in `RandomOwnershipTests`), judged by rustc, run on .NET and natively at O0 and O3, and on the checked heap. One of their planned mistakes is an operand that takes out an element, the same one or another one, after C# has loaded the object in an element of that array; the Rust line has the order of C#.
- For the corrections of the review below: unit tests in `ObjectArrayTests`, `ReturnedReferenceTests` and `MirVerifierExtensionTests`; the rejected fixtures `object_array_element_replaced_by_later_operand`, `object_array_other_element_replaced_by_later_operand`, `object_array_receiver_replaced_by_argument`, `object_array_indexed_array_replaced_by_index`, `object_array_changed_through_ref_readonly_result`, `object_array_element_referenced_without_question_mark` and `m8/ref_readonly_result_changed`; the accepted fixture `object_array_elements_discarded`; and the failing fixtures `object_array_discarded_element_out_of_range` and `object_array_discarded_part_of_null_element`.
- For the corrections of the second review: unit tests in `ObjectArrayTests`; the accepted fixtures `discards_in_methods_and_conditionals` and `getter_that_changes_its_object_in_compound_assignment`; and the rejected fixture `getter_object_replaced_by_later_operand`.

## Review of the first version
An independent review of the first version (commits 9a12de1 and 0b1c273) reported three problems on 2026-12-18. Its notes were kept outside the repository. Each claim was checked again on 2026-12-21 with the compiler of commit b1301f3, and each was confirmed. Tests that fail for the reported reason were written first; the corrections follow.

1. **Miscompilation: an operand replaced an element in which C# had already loaded an object.** In `a[0]!.Value += Renew(ref a[0]);`, C# loads the object in `a[0]`, then `Renew` puts a new object there, and the sum goes into the old object. MIR keeps such an object in its place with a hold, but the hold compared elements by their index locals, and every index gets a local of its own. So the hold never saw the later loan of the same element, and the native code looked up the element again after the call. Six programs of the review were accepted and behaved differently from .NET at O0 and O3: the example printed 10 and 9 instead of 5 and 5; `a[0]!.Value = Use(Take(ref a[0]));` failed with `null reference`, where .NET printed `null`; `a[0]!.Add(Renew(ref a[0]));` called `Add` on the new object; `a[0]!.Kids[Shrink(ref a[0]!.Kids)]` read the new array; `a[0]!.Kids[2] = Shrink(ref a[0]!.Kids);` failed with `index out of range`; and `a[0]!.Kids[0] = Reset(ref a[0]!.Kids);` wrote into the new array. All four places that create a hold were affected: assignments, compound assignments and increments, the object of a method call, and an index. No access to freed memory was found, because the native code never kept the old address. The MIR verifier had the same gap, because it uses the same rule. Corrected as described under Representation; the error now says that C# has already loaded the object, and, where the indexes can differ, that the compiler does not tell elements apart by their indexes. With the old rule put back, 20 of 120 random programs fail.
2. **SS900 for a change through a `ref readonly` result.** `View(ref a)[0]!.Value++` and `foreach (var w in View(ref a)) { w!.Value++; }`, with `static ref readonly Item?[] View(ref Item?[] a) => ref a;`, ended with an internal compiler error instead of SS209. The cause is older than this ADR: `View(ref b).Value++` with `static ref readonly Item View(ref Item b)` failed in the same way, because SS209 was only reported for a shared reference with a name, and the result of a call has none. The loop also silenced the errors of its variable after a check that had reported nothing. Corrected: SS209 names the call and says to use `ref` instead of `ref readonly`, and the loop only silences its variable after an error was reported, there or where the array was lent. As in ADR-0009, SafeSharp protects everything behind a `ref readonly` result, where C# only protects the variable.
3. **Misleading messages.**
   - `_ = a[0];` was rejected with SS210, with the advice to take the element out, which would change the program. The cause was more general: a discard moved every owner, so `_ = x; x.Value = 1;` was rejected as a use after a move (SS200), and so was every use of `x.Next` after `_ = x.Next;`. Corrected as described under Using an element: such programs are accepted now and behave as on .NET.
   - `Front(ref a);` and `s.At(0);` as statements, for methods that lend, were rejected with "cannot be given away". This is older than this ADR (`s.First();`). Corrected by the same change: they are accepted, and the loan ends with the statement.
   - `ref Item r = ref a[0]!;` was rejected with SS212 and the advice to write `a[...]!`, which the program already did. The new message says that C# does not check for `null` when it takes a reference, also not with `!`, and to give the reference a type with `?`; for an element it no longer recommends a comparison. Neither does the message for `a[0].Value`, which recommends `a[0]!`.

## Review of the corrections
A second agent, which had not written the corrections, reviewed them on 2026-12-21 (commit ed19c97) with 50 programs of its own, built at O0 and O3 and run on .NET. Every accepted program did the same as on .NET. It confirmed that holds now ignore indexes, in the borrow analysis and in the MIR verifier, that changes through `ref readonly` results give SS209, and that discards only load. Each of its five findings was checked again and confirmed, and each has a test that failed for the reported reason before the correction:

1. **Wrong rejection: the inference still treated a discard as a move.** The lowering was corrected, but not the inference of ADR-0009 and ADR-0025. A method with `_ = Next;` counted as changing its object and replacing an owner, so `G(in Item x) => x.Peek()` gave SS209 and `x.Next!.Value += x.Peek();` gave SS202; `_ = s.At(0)!.Next;` borrowed the lent object exclusively, so it gave SS209 with `in Shelf s`. Corrected: the inference treats a discarded value as the lowering does.
2. **SS900 and wrong rejections: a compound assignment to a property whose getter changes its object, with an operand that replaces another owner,** such as `s.At(0)!.Prop += Renew(ref y);` (SS900) and `x.Prop += Renew(ref y);` (SS202). The hold of the object was active when the getter borrowed the object exclusively. This is older than this ADR. The getter cannot replace its object or anything on the way to it, so the hold now ends for the call of the getter and starts again for the operand, which still may not replace the object.
3. **Misleading message:** the SS202 of a hold said that the compiler does not tell elements apart by their indexes also where the indexes play no part: for the whole array, the same constant index, or the same variable. It now says so only where the indexes differ, or are not the same constant or variable.
4. **Misleading messages:** SS212 recommended a comparison with `null` for the result of a call, which is new at each call, as for `ref Item r = ref Slot(ref y)!;`. It no longer does. SS209 for a `ref readonly` result of a method with an `in` parameter now also says to use `ref` instead of `in`, without which the C# would not compile.
5. **Misleading message:** a discarded conditional expression still moved its values: `_ = c ? a[0] : a[1];` gave SS210 with the advice to take the element out, and `_ = c ? x : x;` moved `x`. Each value of a discarded conditional expression now only loads, as a discard does.

After the corrections, its seven wrongly rejected programs were accepted and gave the same output as .NET at O0 and O3, and the other programs kept their verdicts.

## Open questions
Answered on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md)): arrays of arrays and of collections come with step 7 of ADR-0021, and arrays over a type parameter with its step 1. `Array.Fill`, `Array.Copy` and `Array.Sort` for objects are not planned.

- Arrays of arrays, and arrays of collections of the library.
- Arrays whose element type is a type parameter that can be an owner. They come with owners as type arguments, the next part of step 3.
- Whether `Array.Fill`, `Array.Copy` or `Array.Sort` are worth supporting for objects.
