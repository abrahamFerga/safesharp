# ADR-0052: Order, equality and hash of own types

Status: accepted under the owner's delegated authority of 2026-12-28. Package L10 of [the plan for v0.2](../plan-v0.2.md). Extends [ADR-0023](ADR-0023-library.md), [ADR-0024](ADR-0024-dictionaries-and-sets.md) and [ADR-0033](ADR-0033-collections-of-strings.md). Replaces the part of [ADR-0034](ADR-0034-interfaces.md) that declines `IComparable<T>`.

## Context
In Rust, `#[derive(PartialEq, Eq, Hash, PartialOrd, Ord)]` or an own `impl` makes a type sortable, searchable and a key. C# has `IEquatable<T>`, `IComparable<T>` and `GetHashCode` for this. ADR-0034 declined them for one reason: `CompareTo(T? other)` and `Equals(T? other)` take their argument by value, and an object that is passed by value moves.

## Measured
.NET 11.0.1 on Linux x64 with `InvariantGlobalization`, by programs whose methods write every call:

- `List<T>.Sort()` is the introsort of `GenericArraySortHelper<T>`: up to 16 elements by insertion, larger parts around the median of three, heap sort when it gets too deep. It is not stable, but the same input always gives the same order. An element that is null is only compared as the argument.
- `Contains`, `IndexOf`, `LastIndexOf` and `Remove` of all collections call `element.Equals(argument)`, never the other way round, and nothing for an element that is null. `IndexOf` and `Contains` of a span call `argument.Equals(element)`, and `SequenceEqual` calls `left.Equals(right)`. `BinarySearch` calls `element.CompareTo(argument)`.
- `Dictionary` and `HashSet` call `GetHashCode` once for each operation, keep the 32 bits, and call `key.Equals(argument)` only for keys with the same 32 bits, the newest first. An empty table is not asked for a hash.
- A struct without `IEquatable<T>` that contains one with it is compared by `ValueType.Equals`. That calls `Equals(object)` of the inner struct, not `Equals(T)`.
- `string.CompareTo` is ordinal: no difference for 300,000 random pairs with surrogates and `'\0'`.
- `PriorityQueue` is a heap in which each node has four children. `SortedSet` is a red-black tree.

## Decision
### 1. The two interfaces
- A class or struct of the program can implement `IComparable<T>` and `IEquatable<T>` of .NET, where `T` is the type itself. A type parameter can have them as constraints, also for itself only. Numbers, `char`, `bool`, strings and types of the program that implement them satisfy them. Enums do not, as in C# (CS0315). The interfaces without a type parameter are not supported.
- **The argument is lent.** If `other` of `CompareTo` or `Equals` is an object, or a struct with one, the method gets a shared reference to it, as with `in`, and the caller keeps it. C# copies the reference, and nobody can tell the difference, because the method can neither change `other`, nor assign it, nor give it away (SS209, SS210). In MIR it is an ordinary shared reference; there is no new instruction. So the argument can also be an object with `IDisposable` ([ADR-0058](ADR-0058-own-disposables.md)), but only a variable: nothing would close a new one.
- **One method takes its argument in one way.** If an interface of the program also declares `int CompareTo(Card? other)`, its method takes the argument, because other classes can implement it and keep `other`. The `CompareTo` of `IComparable<Card>` borrows it. A class with both is an error (SS100), and the method of the program's interface needs another name.
- **Both methods count as `[Pure]`**, as well as `GetHashCode`: one that changes its object is SS209. So a comparison can never change the collection that asks for it.
- The members of collections that only look for something lend their argument in the same way: `Contains`, `IndexOf`, `LastIndexOf`, `BinarySearch`, `Remove`, `ContainsKey`, `TryGetValue` and reading `d[key]`. Without this, `list.Contains(p)` would take `p` away.

### 2. `Equals(object)` and `GetHashCode()`
- C# programmers write `override bool Equals(object? o)` next to `Equals(T)`, and the official compiler asks for it when there is an operator `==`. It is accepted in a type that implements `IEquatable<T>`, with any code. **Nothing calls it and it is not a part of the native program**: no value of the subset has the type `object`, .NET prefers `Equals(T)` everywhere, and the one place where it does not (the inner struct above) is an error. So it does not matter whether the two agree. Requiring that they do would need a proof, or a fixed form.
- `override int GetHashCode()` is an ordinary method that programs can call. A type that is a key needs it. `GetHashCode()` of integers, `char`, `bool` and strings, `HashCode.Combine` with up to eight values, and `HashCode` with `Add` and `ToHashCode` are supported, so that one can be written. As in .NET, the hash of a string and `Combine` differ between runs, and `Combine(a, b)` is the same as `Add(a)`, `Add(b)` and `ToHashCode()`. A string can be `null` there. `sealed override` is possible too.
- **`HashCode` only sees what `GetHashCode()` returns for each value**, and zero for `null`. So some results are related in every run: `Combine(-1)` differs from `Combine(-1L)`, whose own hash is 0, `Combine(true)` is `Combine(1)`, and `Combine((1, 2))` is `Combine(Combine(1, 2))`. The number for a record struct is the one that the official compiler generates. A struct without its own `GetHashCode()` is SS100 there: .NET computes one from its bytes, or from only some of its fields, depending on how they are stored. `float` and `double` are SS100 as well, also inside of a tuple.

### 3. What uses them
| Members | What the type needs |
| --- | --- |
| `Contains`, `IndexOf`, `LastIndexOf`, `Remove` | `IEquatable<T>`, or a struct of values and strings that has no own `Equals` anywhere inside |
| keys of `Dictionary`, elements of `HashSet` | the same, and with `IEquatable<T>` also an own `GetHashCode` |
| `Sort`, `BinarySearch`, keys of `SortedDictionary`, elements of `SortedSet`, priorities | `IComparable<T>`; every integer, `char`, `bool`, enum, floating-point number and string |

- What `dictionary[key]` lends comes from the dictionary and never from the key: in MIR the lent key is `scoped`. So a program can give the key away while it uses the value.
- Objects can be sorted, and can be keys. Sorting moves them and never copies one.
- **Sorting uses the algorithm of .NET with the same comparisons in the same order.** So equal elements that can be told apart end up where .NET puts them. This replaces the merge sort of ADR-0024. `Array.Sort` of [ADR-0043](ADR-0043-text-numbers-and-bits.md) uses it too.
- For nullable values, .NET uses another version, because `T?` has no `IComparable<T?>`: it divides a part with other comparisons and stops at equal elements, also at `null`. SafeSharp does the same there. If the comparison contradicts itself, .NET can notice it and throw an `ArgumentException`, and so the native program ends with "invalid argument".
- A table keeps the hash of a key with an own one and compares it first. So a type whose equal values have different hashes behaves as in .NET.
- **One difference stays:** .NET grows its tables to prime numbers and SafeSharp to powers of two, so not at the same time. If keys were removed, their positions used again, and different keys have the same hash, then `Equals` can be called for these keys in another order. Results are the same unless `Equals` lies, and the order of loops is always the same.
- A failure inside a comparison ends the program with its own reason. In `Sort` and `BinarySearch`, .NET puts it into an `InvalidOperationException`.
- **`StringComparer.Ordinal`** is accepted as the last argument wherever .NET takes a comparer of strings, such as `names.Sort(StringComparer.Ordinal)`, `Array.Sort(names, StringComparer.Ordinal)` and `new SortedDictionary<string, int>(StringComparer.Ordinal)`. It is what SafeSharp does anyway, so the compiler leaves it out. No other comparer is accepted.

### 4. A comparison that lies
Nothing relies on a comparison for safety. Every index is checked, no element is ever in two places, and the tables only follow their own links. A wrong comparison gives a wrong order or misses a key. As the algorithms are those of .NET, it is even the same wrong order.

If a part is sorted as a heap, .NET calls `CompareTo` of elements that are `null`, and ends with a `NullReferenceException` inside of an `InvalidOperationException`. That also happens if the comparison is right; 41 elements are enough. An object of the program does the same natively ("null reference"). A string that is `null` comes first there instead, as with `StringComparer.Ordinal` on .NET, so `names.Sort()` finishes where .NET fails.

### 5. New collections
`PriorityQueue<TElement, TPriority>`, `SortedDictionary<TKey, TValue>` and `SortedSet<T>` are written in the subset. The queue is the heap of .NET, so elements with equal priorities leave it in the same order. The two others are the red-black tree of .NET in arrays, with a list through the nodes for loops. Elements, keys and values can be objects.

### 6. Not supported
- **`INumber<T>` and generic arithmetic:** operators of a type parameter are static members of interfaces, which need another kind of call in every phase. Rust programs do this with a crate. Later, with an example.
- The methods of `Array` that look for something still need values or strings. `Array.Sort` also takes objects: an array of them is always a `T?[]`, so a place can be empty while its element moves.
- `Sort(Comparison<T>)` belongs to closures ([ADR-0049](README.md)). `IComparer<T>`, `IEqualityComparer<T>`, `LinkedList<T>`.
- Records, whose `Equals` C# writes (L6).

## Alternatives
- **Take the argument by value:** what ADR-0034 feared. Every comparison would destroy an object.
- **Require `in`:** then it is not the interface of .NET.
- **Reject `Equals(object)`:** every C# style guide asks for it, and `GetHashCode` without it is a warning.
- **A stable sort:** nicer, but another order than .NET.
- **A sorted array for `SortedDictionary`:** shorter, but adding would take linear time.

## Consequences
- `Values` has `AreEqual`, `Compare` and `Hash`, which the lowerer turns into calls of the program's methods. The library calls the program only there, and those methods change nothing, so the effects of the library stay the same for every program.
- The library is checked with its own type parameters as before; nothing new is trusted.
- A comparison that writes something shows that the calls are those of .NET. The tests use this.

## Test coverage
`compare_*`, `sort_*`, `sorted_*`, `priority_queue_*` in the fixtures; `ComparisonTests` runs programs with random input, whose comparisons write every call and lie in five ways, on .NET and natively with a checked heap, and compares the whole output.

## Together with tuples and records (2026-12-28)
- Tuples, nullable values and record structs have the two interfaces on .NET, but not as methods of the program. They are compared field by field, as `EqualityComparer<T>.Default` does. So they can be looked for, and tuples and record structs can be keys. A nullable value alone is no key.
- Generic code with `where T : IEquatable<T>` can compare them. Tuples have an order, element by element with null first, if all their elements have one; so has a nullable value in a list or array that is sorted. A record struct can have its own `CompareTo`, but not its own `Equals` ([ADR-0048](ADR-0048-tuples-and-small-data-types.md)).
- A field with an own `Equals` inside a tuple or record makes that one incomparable, as in every struct.
