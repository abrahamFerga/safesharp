# ADR-0048: Tuples, nullable values and record structs

Status: accepted under the owner's delegated authority of 2026-12-28.

Package L6 of [the plan for v0.2](../plan-v0.2.md). It builds on [ADR-0020](ADR-0020-csharp-15-unions.md) (unions), [ADR-0021](ADR-0021-owners-as-type-arguments.md) (type arguments), [ADR-0024](ADR-0024-dictionaries-and-sets.md) (keys), [ADR-0030](ADR-0030-kinds.md) (what moves) and [ADR-0033](ADR-0033-collections-of-strings.md) (structs of the library with a string).

## Context

Rust has tuples, `Option<i32>` in place and small types with derived equality and struct update. C# has tuples, `int?`, `record struct` and `with` for the same things.

## Decision

### 1. All of them are structs of MIR

A tuple is the struct `System.ValueTuple<T1, …>` of the library, with two to seven fields, and `T?` for a value is the struct `System.Nullable<T>` of the library. A record struct is a struct of the program. MIR, its analyses, its file format, the backend and the port of the middle end know nothing new. Tuple names are only names: `(int a, int b)` and `(int, int)` are one type.

More than seven elements are rejected (SS100); .NET nests such tuples.

### 2. What a tuple can contain

Each element is a value with a default, a string, an object, an array, a collection, a union, a struct with an object, or a tuple of these. Resources, locks, interfaces and type parameters without `unmanaged` are not elements.

| the elements | the tuple | where it can be |
|---|---|---|
| all have a default, or are `string?` | is copied and has a default | everywhere: field, array, type argument, key |
| also `string`, but no object | is copied and has no default | like the first row, but no field of a struct, and as a field of a class only with an initializer or a value in every constructor; no `default`; a new array needs all its elements; a type argument only of a collection, because other generic code can make a `T?` without a value; no member that would give null (`TryPop`, `TryDequeue`, `TryPeek`, `TryGetValue`, `Remove` with `out`, `GetValueOrDefault()`) |
| also a union, but no object | is copied and has no default | variable, parameter, result |
| an object, and every object has `?` | moves, starts as null | like a struct with an object: also a field |
| an object without `?`, or a union with an object | moves, has no default | variable, parameter, result, value of a `Result` or an `Option` |

This is what [ADR-0030](ADR-0030-kinds.md) says of structs and of the cases of a result. The stored fields can be null, as in a `KeyValuePair`; reading an element that is declared without `?` is a trusted conversion, which the native program still checks. An `out` argument cannot be such an element, because nothing may be there yet.

An object in an element can be taken out (`t.Item1`), which leaves the tuple without it. Deconstruction takes all parts.

### 3. Deconstruction

`(a, b) = value`, `var (a, b) = value`, `(int a, var b) = value`, discards and nested forms are statements. As a value they are rejected. The order is that of C#: first everything that the targets on the left need (objects, arrays, indexes) from left to right, then the value, then the assignments from left to right. The index of an array is checked with the target, or only when its element is assigned if the elements are arrays, collections or of a type parameter, whose type is not sealed for C#. A list checks its index when it is assigned.

- A value that is a tuple expression is not built: its elements go to the targets. So `(a, b) = (b, a)` swaps two variables, also with objects, because each one is moved out before the other is assigned. That is `mem::swap`. Fields and references of a type with `?` are swapped in the same way. Elements of an array of objects cannot be moved out, as everywhere (SS210), with one exception: `(a[i], a[j]) = (a[j], a[i])` for an array or a `List<T>` calls a method of the library that exchanges them, like `swap` of a slice in Rust. The array and the indexes must be expressions without an effect, because C# evaluates each of them twice. It is also right if both are the same element.
- An assignment can replace the object that a later target needs, as in `(n, n.Value) = (m, 1)`. C# still uses the old object then, which would be gone here. That is SS202 or SS208.
- An object that goes to a discard is freed.
- `foreach (var (a, b) in list)` works for collections and arrays of tuples and of record structs, and for dictionaries also with other types and nested parts.
- A type of the program is deconstructed by its instance method `Deconstruct`, if this is not generic and gives only values that are copied. A positional record struct gives its parts, also objects. A `KeyValuePair` gives its key and value.

### 4. Equality of tuples

`==` and `!=` evaluate all of the left side, then all of the right side, and then compare element by element with the `==` of the elements until one decides. So a tuple with NaN is not equal to itself, while `List<(double, int)>.Contains` finds it, as .NET does. Elements are numbers, bools, chars, enums, strings, nullable values and tuples of these. Everything else is rejected, with advice.

### 5. Nullable values

`T?` is supported for every `T` that is a value with a default, or a tuple that is copied. It has a default (null) and is copied. A nullable struct with an object is rejected: use a class with `?`, or `Option`.

- `Value`, and a cast to `T`, of null ends the program with `option has no value`, the message of `Option<T>.Unwrap()`. On .NET it is an `InvalidOperationException`. There is no new failure, because it is the same mistake.
- Lifted operators have the results of C#: arithmetic with null is null, and an integer division by zero only fails if both sides are there; `<`, `<=`, `>` and `>=` with null are false; `null == null` is true. `&` and `|` for `bool?` have three values. Compound assignment, `++` and `--` are lifted as well. A lifted operator of the program is rejected: take the values out first.
- `??`, `??=`, comparison with null, and `is` with a type, `{ }`, constants, relations, `not`, `and` and `or` work, also with a variable. `switch` on a nullable value is rejected; use `if`.
- `T?` itself is not a key of a dictionary or set, where .NET throws for null. It can be a part of a key.
- The text of a nullable value is rejected.

### 6. Record structs and `with`

`record struct` and `readonly record struct`, with positional members, other members or both. The analysis sees the fields behind the positional members.

- `==`, `!=` and `Equals` with the same type compare all fields as `EqualityComparer<T>.Default` does. So here NaN equals NaN, unlike in a tuple. A record struct with an object has none of them, because .NET would compare the identity of the object.
- `ToString` and `GetHashCode` are rejected. The text depends on names and on the culture, and the hash differs in each run of .NET. A record struct can still be a key.
- A member that replaces a generated one is rejected.
- `with` works for structs, record structs and tuples. It copies the value, or moves it if it has an object, and then assigns the members in order.

### 7. Record classes stay rejected

`==` of a record class compares values, but its variables hold objects, and `with` copies the references in it. The first would be the only comparison of objects by value in the language, and the second would give one object two owners. Use a `record struct`, or a `sealed class` with a method that compares.

## Consequences

- `T?` has two meanings, as in C#: for an object it is a null reference without extra space, for a value it is a struct with a flag.
- A tuple with a `string` cannot be a field of a struct. The message says to use `string?`.
- The optimizer sees plain structs, so tuples that are only used to return several values should cost nothing. This is not measured.
