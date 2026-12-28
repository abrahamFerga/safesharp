# The library

Every member of .NET and of `SafeSharp.Core` that a program can use. Anything else is rejected (SS206 or SS100). Results and failures are those of .NET; where .NET throws an exception, a native program ends with a [message](diagnostics.md).

`T` and `V` can be values, strings, objects, arrays and other collections, if a member says nothing else. They cannot be unions such as `Option<int>`, structs with objects, files or sockets. "Comparable" means integers, `float`, `double`, `bool`, `char`, enums, strings and structs of these.

## `System`
- **`Console`**: `Write(x)` and `WriteLine(x)` for strings, `char`, `bool` and integers; `WriteLine()`, `Read()`, `ReadLine()`. No `float` or `double`.
- **`string`**: `s[i]`, `Length`, `+`, `==`, `!=`, `Equals`, `Substring`, `ToString`; `string.Concat` with two to four strings, `string.IsNullOrEmpty`, `string.Empty`; `new string(c, count)`, `new string(array)`, `new string(array, start, length)`; `foreach`; interpolation without alignment or format.
- **`ToString()`** of integers, `char` and `bool`.
- **`Math`**: `Abs`, `Min`, `Max`, `Clamp`, `Sign` for numbers; `Sqrt`, `Truncate`, `Floor`, `Ceiling`, `Round` with one `double`.
- **`Environment.NewLine`**, and the constants of .NET, such as `int.MaxValue`, `double.NaN` and `Math.PI`.
- **Arrays**: `a[i]`, `Length`, `foreach`, initializers. No method of `System.Array`.

## `System.Collections.Generic`
All have a constructor without arguments and one with a capacity, `Count`, `Clear()` and `foreach`. `List`, `HashSet` and `Dictionary` can have an initializer, such as `new List<string> { "a" }` or `new Dictionary<int, int> { [1] = 2 }`.

- **`List<T>`**: `list[i]`, `Capacity`, `Add`, `Insert`, `RemoveAt`, `RemoveRange`, `Reverse()`, `EnsureCapacity`, `TrimExcess`. `Contains`, `IndexOf`, `LastIndexOf` and `Remove` for elements with equality. `Sort()` and `BinarySearch(item)` for elements with an order. `ToArray` for values and `string?`.
- **`Stack<T>`**: `Push`, `Pop`, `Peek`, `TryPop`. `TryPeek` and `ToArray` for values and strings (`ToArray` not for `string`, only for `string?`), `Contains` for elements with equality.
- **`Queue<T>`**: `Enqueue`, `Dequeue`, `Peek`, `TryDequeue`; `TryPeek`, `ToArray` and `Contains` as for `Stack<T>`.
- **`Dictionary<K, V>`**: `map[key]`, `Add`, `TryAdd`, `ContainsKey`, `Remove(key)`, `Remove(key, out value)`. `TryGetValue` for values and strings. In `foreach`: `var (key, value)`, `map.Keys`, `map.Values`, and a `KeyValuePair<K, V>` with `Key` and `Value` for values and strings. `new KeyValuePair<K, V>(key, value)` works too.
- **`HashSet<T>`**: `Add`, `Contains`, `Remove`.
- **`SortedDictionary<K, V>`**: `map[key]`, `Add`, `ContainsKey`, `Remove(key)`, `TryGetValue` for values and strings, and `foreach` as for `Dictionary<K, V>`. No capacity.
- **`SortedSet<T>`**: `Add`, `Contains`, `Remove`, `Min`, `Max`. No capacity.
- **`PriorityQueue<TElement, TPriority>`**: `Enqueue`, `Dequeue`, `Peek`, `TryDequeue`, `EnqueueDequeue`, `DequeueEnqueue`, `EnsureCapacity`; `TryPeek` for values and strings. No `foreach`. Elements with equal priorities come out in the order of .NET.

- **With equality:** numbers, `bool`, `char`, enums, strings, structs of these, and types of the program with `IEquatable<T>`.
- **Keys** of a `Dictionary` and elements of a `HashSet`: the same without `float` and `double`. A type with `IEquatable<T>` also needs `override int GetHashCode()`, and `HashCode.Combine` with up to six values helps to write it, or a `HashCode` with `Add` and `ToHashCode()`.
- **With an order:** numbers, `bool`, `char`, enums, strings and types of the program with `IComparable<T>`. Sorted keys and priorities are never `null`.
- Where .NET takes a comparer for strings as the last argument, `StringComparer.Ordinal` is possible. It is what SafeSharp does without it.

## `System.Text`
- **`StringBuilder`**: constructors without arguments, with a capacity and with a string; `Length` and `builder[i]`, both also to change them, `Append` for strings, `char`, `bool` and integers, `Append(c, count)`, `AppendLine()`, `AppendLine(string)`, `Insert` with a string or `char`, `Remove`, `Clear`, `ToString()`, `ToString(start, length)`.

## `SafeSharp`
From `SafeSharp.Core`; see the [README](../README.md#your-first-program) for how a project uses it.

- **`Result<T, E>`** with the cases `Ok<T>` (`Value`) and `Err<E>` (`Error`): `IsOk`, `IsErr`, `Unwrap()`, `UnwrapErr()`.
- **`Option<T>`** with the cases `Some<T>` (`Value`) and `None`: `IsSome`, `IsNone`, `Unwrap()`.
- **`FileReader`**: `Open(path, out error)`, `Read(ref buffer, start, count, out error)`. **`FileWriter`**: `Create(path, out error)`, `Write(in buffer, start, count, out error)`. `Read` returns the number of bytes, 0 at the end or after an error. `Write` returns whether all bytes were written. `Open`, `Create` and `Accept` return `null` after an error. Only `using` closes them.
- **`Listener`**: `Open(port, timeout, out error)`, `Port`, `Accept(out error)`. **`Connection`**: `Read` and `Write`, as for files. Only on 127.0.0.1.
- **`IoError`**: `None`, `NotFound`, `AccessDenied`, `AlreadyInUse`, `TimedOut`, `Disconnected`, `Other`.
- **`Threads`**: `Run(count, in work, in shared)`, where `work` is a class or struct with `IWork<TShared>`: `void Run(int thread, in TShared shared)`.
- **`Locked<T>`**: `new Locked<T>(value)`. `Change(ref change)` with an `IChange<T>`: `void Change(ref T value)`. `WaitFor(ref attempt)` with an `IAttempt<T>`: `bool CanChange(in T value)` and `void Change(ref T value)`.

The attribute `[Pure]` of `System.Diagnostics.Contracts` marks a method of an interface that changes nothing. It belongs only on the interface, not on the method that implements it.

The reasons and details are in the decisions: [text and console](decisions/ADR-0011-text-and-console.md), [library](decisions/ADR-0023-library.md), [dictionaries](decisions/ADR-0024-dictionaries-and-sets.md), [strings](decisions/ADR-0027-runtime-strings.md), [errors](decisions/ADR-0028-error-handling.md), [strings in collections](decisions/ADR-0033-collections-of-strings.md), [files](decisions/ADR-0036-resources-and-files.md), [sockets](decisions/ADR-0037-sockets.md), [threads](decisions/ADR-0038-threads.md).
