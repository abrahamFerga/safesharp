# ADR-0050: Spans are borrowed slices

Status: accepted under the owner's delegated authority of 2026-12-28; the owner can reverse it.

## Context
A method that works on a part of an array needs the array and two numbers today, and every caller can get them wrong. Rust has slices for that: `&[T]`, `&mut [T]` and `&str`. C# has `ReadOnlySpan<T>` and `Span<T>`. C# already keeps them out of fields, collections, closures and threads, but it lets two spans overlap and lets an array be replaced while a span shows the old one.

## Decision
### 1. A span is a reference to a slice
MIR gets one kind of type, `Slice(T)`: elements that lie one after the other. It exists only behind a reference. `ReadOnlySpan<T>` is a shared reference to a slice, `Span<T>` an exclusive one. In the native program it is the address of the first element and their number.

So the rules for references hold without change: loans, the end of a reference after its last use, what a call passes on to its result (ADR-0025), `scoped`, and what a method can return. As in Rust, a second exclusive span to the same array, or a use of the array, is an error while the first one is still used. Passing or assigning a span borrows again from the first one.

### 2. New MIR
Nothing that exists makes a reference to several elements, and an unchecked one must not be expressible.
- `BorrowRange(place, start?, length?)` borrows elements of an array, string or slice. It always checks the bounds, with 64-bit arithmetic, and ends the program with `argument out of range`, where .NET throws `ArgumentOutOfRangeException`.
- `ConstSlice(elements)` refers to constant data of the program. It has no loan. An exclusive one has no elements.
- `Split(place, position)` binds two exclusive spans without a common element. The verifiers and the analysis trust it to do so. This is the only new rule about aliasing.

A local with a span can be bound by several statements, because `s = s.Slice(1)` in a loop is the usual way to go through one. It must have ended before each of them. After a join it has the loans of every way that leads there. A parameter that the method assigns is first copied into a local.

`LengthOf` of a slice reads the reference and not the elements, so `s.Length` is allowed while a part of `s` is lent.

### 3. Splitting
`SafeSharp.Spans.Split(span, position, out var first, out var second)` in SafeSharp.Core is `split_at_mut` of Rust. In .NET it calls `Slice` twice. It is the only way to have two exclusive parts of one array at the same time.

### 4. Elements
Values, structs of values and strings. Objects are not supported yet: whether an element is lent or taken is inferred from array types (ADR-0026), and spans would need the same rules again.

### 5. `stackalloc`
The size must be a constant of at most 16,384 elements. The memory comes from the heap and is freed at the end of the block. .NET ends the process if the stack is too small, which no program can handle, so the size must be known. The same holds for `new T[n]` and collection expressions with values that are not constant, if they are converted to a span at once: a temporary owns the array until the end of the block. If the span is used after that, it is an error (SS203). A conditional expression of which only one way creates an array creates an empty one on the other way, because no code decides at run time what to free.

### 6. Constants
`"text"u8`, a constant string, and `[1, 2, 3]` or `new int[] { 1, 2, 3 }` with only constants are data of the program if a `ReadOnlySpan` gets them. A method can return them. Static properties without a set accessor are supported if their type is a span, for `static ReadOnlySpan<int> Table => [1, 2, 3];`.

### 7. Differences from C#
- An array or string that can be null needs a test before it becomes a span (SS212). .NET gives an empty span. A constant null as one way of a conditional expression is known to be null, so it gives an empty span here as well.
- C# loads a string before it evaluates the bounds of a span of it. If nothing in them can change a string (`MethodEffects.ChangesNoText`), the span borrows the string where it is, and a loan from the start of the bounds on makes a wrong answer an error instead of a wrong program. Otherwise, a share of the old string lives until the end of the statement. For an array, a change is an error, because an array has no shares.
- Copying between overlapping parts of one array is an aliasing error. .NET copies as if through a buffer.
- The target of `span[i] = value` is checked before the value is evaluated, as in .NET. For arrays C# does it after.
- A method that gets a `string` or an array by value cannot return a span of it, because it owns its parameter. It needs `in`.
- A method of a struct cannot return a span of an array of the struct, because `this` is `scoped` there, as in C# for references. Rust accepts it. A static method with an `in` or `ref` parameter can do it.

`AsSpan` of an array and `Slice` of a `Span` have the type `Span`. If the result becomes a `ReadOnlySpan` at once, or only a member or a loop that reads gets it, the loan is shared, as with `&a[1..]` in Rust. So a property such as `ReadOnlySpan<int> Used => _items.AsSpan(0, _count);` only reads its object. A conditional expression lends the array of each way, also for a `Span`. `s = s` ends the old span before it binds the variable again.

Random functions with assignments, slices, splits, loops and inner blocks were compared with rustc 1.92 and its new borrow checker (`-Zpolonius=next`). In ten runs of 200, SafeSharp accepted every function that rustc accepted, and accepted more in two ways that are sound: the length of a lent span can be read, because it is in the span itself, and a call that passes a `Span` to a `ReadOnlySpan` parameter turns the exclusive loan that its result keeps into a shared one (ADR-0025). A `ReadOnlySpan` that a method returns for a `Span` parameter keeps the exclusive loan, as in Rust.

In 6 of 14,000 functions, SafeSharp accepted what both borrow checkers of Rust reject. All six have the same form, of which `span_rebound_in_loop` is the smallest: `x = y; while (c) { y = x.Slice(1); } y[0] = 7;`.
- **Without a round**, `x` holds a loan of `y`. Nothing uses `x` afterwards, so the loan is over when `y` is used.
- **After a round**, `y` was bound again. That ended the old `y`, and with it every loan of what was behind it. `y` holds a loan of `x`, which nothing uses any more.
- **Rust** keeps two facts at each point: which loans a reference has, and which reference comes from which. It joins them separately at the start of the loop, and then combines them: `x` has a loan of `y` (from the first way), `y` comes from `x` (from the second), so `y` has a loan of itself. No path makes that.
- **SafeSharp** has only the first fact, as pairs of a loan and its holder. A binding copies the loans that its source has at that point, and nothing is derived after a join. That is enough because a span never changes behind another reference: there are no references to spans, no fields with spans, and no spans in type arguments. Rust needs the second fact for `&mut &mut [T]`. If one of these is ever supported, this rule has to change.
- Each statement works on every pair alone, so the result at a point is exactly the union over all paths that lead there. A method without an error therefore has no path with one.

This was also checked without our analysis. A tool wrote every path of a function, with up to two rounds of each loop, as a Rust function without branches in which each assignment has a variable of its own, and rustc judged them. All paths of the 349 functions that SafeSharp accepted and rustc rejected were accepted (for the six, up to three rounds). For 100 functions that SafeSharp rejects, at least one path was rejected each time. `span_loans_of_other_paths` runs the six methods with numbers that lead into every block and to no, one and more rounds.

A review ran random methods on a model that shares nothing with the analysis: a tree of borrows for each array, as in the aliasing models of Rust. Of 3,200 methods, none that SafeSharp accepted had a path with a violation. `RandomSpanTests` is a smaller one of the same kind.

A loan is kept for every statement that binds a span, with its place, because the statements can lead to different fields of one object.

### 8. With lambdas, tuples, shared objects and sorting
- C# lets no lambda capture a span. It can capture the array and make a span in its own code, which borrows the array for as long as the delegate is used, exclusively if that span changes elements ([ADR-0049](ADR-0049-closures.md)).
- A delegate cannot take or give a span (SS100), although C# allows it: nothing in the type of a delegate says what its result borrows.
- A span of an array in a `Shared<T>` borrows the variable or field with the share, and can only read (SS209). In `Change` of a lock, a span can change the content, and has to end before the content is replaced (SS208). An array with a span that is still used cannot be sent through a channel or go to a thread (SS201). C# itself keeps spans out of objects, so none can reach another thread ([ADR-0054](ADR-0054-shared-objects.md)).
- A method of an interface can take and return spans. The generated method that finds the class borrows them again ([ADR-0051](ADR-0051-objects-behind-interfaces.md)).
- Tuples, record structs and nullable values are elements like other structs if they have a default. So `(int, string)` is none, and `(int, string?)` is ([ADR-0048](ADR-0048-tuples-and-small-data-types.md)).
- `foreach (var (a, b) in span)` copies the parts of each element. A type with a `Deconstruct` of its own is rejected there, as for arrays.
- `(s[i], s[j]) = (s[j], s[i])` checks both targets from left to right before it evaluates the values, because the indexer of a span is a method that gives an address. Both can be the same element.
- `Sort()` and `Sort(comparison)` take the steps of .NET ([ADR-0052](ADR-0052-own-comparisons.md)), which shows in the order of equal elements. The library has these steps for lists, whose elements can also be objects. So a span is sorted in a list and copied back, which needs memory for the elements once more. No program can see it, because the comparison cannot reach the array while the span has it.

### 9. With the everyday forms
These rules follow from the ones above and those of [ADR-0047](ADR-0047-everyday-forms.md).
- An element of a span can be tested by a pattern, and `span.Length` too. A span itself cannot (SS100): a pattern would read it several times, and its variable would be a second span. `span[^1]` and `span[1..]` are rejected as well; use `Length` and `Slice`.
- A span of the variable of a pattern borrows what was tested: `if (c.A is { } o) { Span<int> s = o; c.A = null; s[0] = 2; }` is SS208. The variable for a string is an owner of its own that ends with the method, so a method cannot return a span of it (SS203).
- `text ?? "none"` and `c?.Text` can become a span of characters. The string lives until the end of the block. `??` and `?.` for an array are rejected.
- Local functions take and return spans like methods. An extension method for an array or object borrows it, so a span that it returns keeps that loan. One for a `ReadOnlySpan<T>` can be called on an array.
- A parameter of a primary constructor can be a span if only initializers use it, as in C#. A span of a kept array borrows the object.

## Alternatives
- **A struct with an array and two numbers:** the array would have a second owner, and a constant or a string has no array.
- **Passing the place of the array and the bounds:** a span of a span and one of a string would be other types.
- **Accepting two `Slice` calls with constant bounds that do not overlap:** works only for constants, and Rust does not do it either.
- **Real stack memory:** faster, but the emitter and the verifier would need the lifetime of each allocation. It can come later without a change for programs.

## Consequences
- MIR files have version 2. The port of the middle end (ADR-0041) knows the new parts.
- `CopyTo`, `TryCopyTo`, `Fill`, `Clear`, `ToArray`, `SequenceEqual`, `IndexOf`, `Contains` and `Sort` are C# in SafeSharp.Library. `SequenceEqual`, `IndexOf` and `Contains` compare as .NET does without a comparer: values, enums and strings by value, structs of these field by field, and a type with `IEquatable<T>` with its own `Equals` ([ADR-0052](ADR-0052-own-comparisons.md)). Other structs and an own comparer are rejected.
- Still rejected: `ref` and `out` spans except for `Split`, `params` spans, ranges such as `s[1..]`, `==` for spans, `MemoryMarshal`, `CollectionsMarshal`, and generic code with a span as type argument.
