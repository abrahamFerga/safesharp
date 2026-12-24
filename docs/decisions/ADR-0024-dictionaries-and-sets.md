# ADR-0024: Dictionaries, sets, searching and sorting

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16. Implements the second step of M7. Extends [ADR-0023](ADR-0023-library.md).

**Since 2026-12-24** strings, and structs with a `string?`, are keys as well, with a hash of their own, see [ADR-0033](ADR-0033-collections-of-strings.md), section 2.

## Context
`Dictionary<K, V>`, `HashSet<T>`, `List<T>.Contains` and `List<T>.Sort` need something that the first step did not: the library has to compare values of a type that it does not know. Three questions had to be answered:
- **Equality:** .NET uses `EqualityComparer<T>.Default`, which calls `Equals` and `GetHashCode` of the type. SafeSharp has no virtual methods, and `GetHashCode` of .NET differs between types and versions.
- **Order:** a loop over a dictionary shows its elements in some order. The documentation of .NET does not define it, but a program can observe it. SafeSharp must not accept a program and then give another result.
- **Pairs:** a loop over a dictionary gives a `KeyValuePair<K, V>`, a struct of .NET.

## Decision
### Comparing values
The library has an internal class `Values` with three methods. The compiler replaces each call by code for the type:

| Method | Code |
| --- | --- |
| `AreEqual` | Integers, `bool`, `char` and enums: the same number. `float` and `double`: the operator `==`, but NaN is equal to NaN. Structs: all fields are equal. |
| `Hash` | Mixes the bits of the number, or of all fields one after the other, with the finalizer of MurmurHash3, so that every bit affects the lowest ones. |
| `IsLess` | Integers, `char` and enums: the operator `<` of their number. `false` comes before `true`. |

- This is the equality of .NET, because structs in SafeSharp cannot implement an interface or override `Equals`. .NET then compares all fields, each with its own `Equals`. An operator `==` that a struct declares has no effect on collections, in .NET as in SafeSharp.
- The hash is not the one of .NET. A program cannot see the difference: `GetHashCode` is rejected, and the order of a loop does not depend on it.
- These three are the only new trusted code. `Values` cannot be called by a program. A program can declare a class `SafeSharp.Library.Values` of its own, which is another class.

### Keys
A key is an integer, a `bool`, a `char`, an enum, or a struct of these. Not supported are:
- `float` and `double`, also as a field of a key: as in Rust. Zero has two representations that are equal, so the hash would need an exception for each of these values.
- `string`, until collections can contain strings (step 3).
- A type parameter `T` of a generic method, because it can be a `double`. C# has no constraint that excludes it.

### Order of a loop
The order is the one of .NET 10. It was found by experiment and not taken from the documentation, which leaves it undefined:
- A new key gets the position that was freed last, or the next unused one if no position is free. `Clear` starts again.
- A loop goes through the positions from the first to the last.
- It does not depend on the keys, their hash or the capacity.

An experiment compared this rule with .NET 10.0.12 after each of 1,796,372 steps of random insertions, removals and `Clear`, for `int`, `long`, `char`, `bool`, `string` and keys whose hashes collide. There was no difference. Random tests repeat the comparison with the real library in every run of the test suite. If a later version of .NET changes the order, these tests fail.

### Members
| Type | Members |
| --- | --- |
| `Dictionary<K, V>` | `Dictionary()`, `Dictionary(int)`, `Count`, the indexer, `Add`, `TryAdd`, `ContainsKey`, `TryGetValue`, `Remove(key)`, `Remove(key, out value)`, `Clear`, collection initializers |
| `HashSet<T>` | `HashSet()`, `HashSet(int)`, `Count`, `Add`, `Contains`, `Remove`, `Clear`, `foreach`, collection initializers |
| `KeyValuePair<K, V>` | the constructor, `Key`, `Value` |
| `List<T>` | also `Contains`, `IndexOf(T)`, `LastIndexOf(T)`, `Remove(T)`, `Sort()` |
| `Stack<T>`, `Queue<T>` | also `Contains` |

- Values of a dictionary, and the elements that `Contains` and the others search, can also be or contain `float` and `double`.
- `Sort` needs integers, `bool`, `char` or enums. Equal values of these types are indistinguishable, so every correct algorithm gives the same result. .NET does not define how it orders equal elements, for example 0.0 and -0.0. For a list of two or more structs it throws an exception, because they have no order. SafeSharp rejects `Sort` for structs in every case.
- The capacity of a dictionary or set follows prime numbers in .NET. `Capacity`, `EnsureCapacity` and `TrimExcess` would show it and are rejected.

### Loops
- `foreach (var pair in map)`, `foreach (var (key, value) in map)`, `foreach (var key in map.Keys)` and `foreach (var value in map.Values)`. A discard `_` is possible in place of `key` or `value`.
- All of them borrow the dictionary until the loop ends. .NET allows `Remove`, and assigning to a key that exists, inside the loop. SafeSharp rejects both (SS202).
- `map.Keys` and `map.Values` exist only there. Elsewhere they would be objects that refer to the dictionary.
- `var (key, value)` works only for a dictionary, not for a list of pairs.

### Failures
`key not found` is the message for `KeyNotFoundException`. Adding a key twice is `invalid argument`, the `ArgumentException` of .NET.

## Alternatives
- **The hash function of .NET.** It is `GetHashCode`, different for each type. For some structs, such as one with two `double` fields, it only uses the first field. It would gain nothing that a program can observe.
- **An undefined order, as documented.** Then SafeSharp and .NET could give different output for an accepted program. Rejecting loops over dictionaries was the other choice, and the plan until the order was known.
- **Delegates or interfaces for comparing.** They are the way of .NET for other orders, such as `Sort(comparison)`. SafeSharp has neither yet.

## Consequences
- Accepted programs may depend on an order that .NET does not promise. SafeSharp keeps the order of .NET 10.
- The hash has no random seed. Somebody who chooses the keys can make a dictionary slow. SafeSharp does not protect against that.
- A hash table needs three arrays, or four with values. Nothing has been measured or optimized.
