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
- An array or string that can be null needs a test before it becomes a span (SS212). .NET gives an empty span.
- Copying between overlapping parts of one array is an aliasing error. .NET copies as if through a buffer.
- The target of `span[i] = value` is checked before the value is evaluated, as in .NET. For arrays C# does it after.
- A method that gets a `string` or an array by value cannot return a span of it, because it owns its parameter. It needs `in`.

`AsSpan` of an array and `Slice` of a `Span` have the type `Span`. If the result becomes a `ReadOnlySpan` at once, or only a member or a loop that reads gets it, the loan is shared, as with `&a[1..]` in Rust. So a property such as `ReadOnlySpan<int> Used => _items.AsSpan(0, _count);` only reads its object. A conditional expression lends the array of each way, also for a `Span`. `s = s` ends the old span before it binds the variable again.

Random functions with assignments, slices, splits, loops and inner blocks were compared with rustc 1.92 and its new borrow checker (`-Zpolonius=next`). In ten runs of 200, SafeSharp accepted every function that rustc accepted, and accepted more in two ways that are sound: the length of a lent span can be read, because it is in the span itself, and a call that passes a `Span` to a `ReadOnlySpan` parameter turns the exclusive loan that its result keeps into a shared one (ADR-0025). A `ReadOnlySpan` that a method returns for a `Span` parameter keeps the exclusive loan, as in Rust. In a few functions, rustc also mixes the loans of different paths.

A loan is kept for every statement that binds a span, with its place, because the statements can lead to different fields of one object.

## Alternatives
- **A struct with an array and two numbers:** the array would have a second owner, and a constant or a string has no array.
- **Passing the place of the array and the bounds:** a span of a span and one of a string would be other types.
- **Accepting two `Slice` calls with constant bounds that do not overlap:** works only for constants, and Rust does not do it either.
- **Real stack memory:** faster, but the emitter and the verifier would need the lifetime of each allocation. It can come later without a change for programs.

## Consequences
- MIR files have version 2. The port of the middle end (ADR-0041) knows the new parts.
- `CopyTo`, `TryCopyTo`, `Fill`, `Clear`, `ToArray`, `SequenceEqual`, `IndexOf` and `Contains` are C# in SafeSharp.Library. The last three compare as .NET does without a comparer: values, enums and strings by value, structs of these field by field, and a type with `IEquatable<T>` with its own `Equals` ([ADR-0052](ADR-0052-own-comparisons.md)). Other structs and an own comparer are rejected.
- Still rejected: `ref` and `out` spans except for `Split`, `params` spans, ranges such as `s[1..]`, `==` for spans, `MemoryMarshal`, `CollectionsMarshal`, and generic code with a span as type argument.
