# The library

Every member of .NET and of `SafeSharp.Core` that a program can use. Anything else is rejected (SS206 or SS100). Results and failures are those of .NET; where .NET throws an exception, a native program ends with a [message](diagnostics.md).

`T` and `V` can be values, strings, objects, arrays and other collections, if a member says nothing else. "Comparable" means integers, `float`, `double`, `bool`, `char`, enums, strings and structs of these.

## `System`
- **`Console`**: `Write(x)` and `WriteLine(x)` for strings, `char`, `bool` and integers; `WriteLine()`, `Read()`, `ReadLine()`. No `float` or `double`.
- **`string`**: `s[i]`, `Length`, `+`, `==`, `!=`, `Equals`, `Substring`, `ToString`; `string.Concat` with two to four strings, `string.IsNullOrEmpty`, `string.Empty`; `new string(c, count)`, `new string(array)`, `new string(array, start, length)`; `foreach`; interpolation without alignment or format.
- **`ToString()`** of integers, `char` and `bool`.
- **`Math`**: `Abs`, `Min`, `Max`, `Clamp`, `Sign` for numbers; `Sqrt`, `Truncate`, `Floor`, `Ceiling`, `Round` with one `double`.
- **`Environment.NewLine`**.
- **Arrays**: `a[i]`, `Length`, `foreach`, initializers. No method of `System.Array`.

## `System.Collections.Generic`
All have a constructor without arguments and one with a capacity, `Count`, `Clear()`, and `foreach` except where noted.

- **`List<T>`**: `list[i]`, `Capacity`, `Add`, `Insert`, `RemoveAt`, `RemoveRange`, `Reverse()`, `EnsureCapacity`, `TrimExcess`. `Contains`, `IndexOf`, `LastIndexOf` and `Remove` for comparable elements. `Sort()` for integers, `bool`, `char` and enums. `ToArray` for values and `string?`.
- **`Stack<T>`**: `Push`, `Pop`, `Peek`, `TryPop`. `TryPeek` and `ToArray` for values and strings (`ToArray` not for `string`, only for `string?`), `Contains` for comparable elements.
- **`Queue<T>`**: `Enqueue`, `Dequeue`, `Peek`, `TryDequeue`; `TryPeek`, `ToArray` and `Contains` as for `Stack<T>`.
- **`Dictionary<K, V>`**: `map[key]`, `Add`, `TryAdd`, `ContainsKey`, `Remove(key)`, `Remove(key, out value)`. `TryGetValue` for values and strings. In `foreach`: `var (key, value)`, `map.Keys`, `map.Values`, and a `KeyValuePair<K, V>` with `Key` and `Value` for values and strings.
- **`HashSet<T>`**: `Add`, `Contains`, `Remove`.

Keys and elements of a set are integers, `bool`, `char`, enums, strings and structs of these, not `float` or `double`.

## `System.Text`
- **`StringBuilder`**: constructors without arguments, with a capacity and with a string; `Length` (also to shorten it), `builder[i]`, `Append` for strings, `char`, `bool` and integers, `Append(c, count)`, `AppendLine()`, `AppendLine(string)`, `Insert` with a string or `char`, `Remove`, `Clear`, `ToString()`, `ToString(start, length)`.

## `SafeSharp`
From `SafeSharp.Core`; see the [README](../README.md#your-first-program) for how a project uses it.

- **`Result<T, E>`** with the cases `Ok<T>` (`Value`) and `Err<E>` (`Error`): `IsOk`, `IsErr`, `Unwrap()`, `UnwrapErr()`.
- **`Option<T>`** with the cases `Some<T>` (`Value`) and `None`: `IsSome`, `IsNone`, `Unwrap()`.
- **`FileReader`**: `Open(path, out error)`, `Read(ref buffer, start, count, out error)`. **`FileWriter`**: `Create(path, out error)`, `Write(in buffer, start, count, out error)`. Only `using` closes them.
- **`Listener`**: `Open(port, timeout, out error)`, `Port`, `Accept(out error)`. **`Connection`**: `Read` and `Write`, as for files. Only on 127.0.0.1.
- **`IoError`**: `None`, `NotFound`, `AccessDenied`, `AlreadyInUse`, `TimedOut`, `Disconnected`, `Other`.
- **`Threads`**: `Run(count, in work, in shared)` with an `IWork<TShared>`. **`Locked<T>`**: `new Locked<T>(value)`, `Change(ref change)` with an `IChange<T>`, `WaitFor(ref attempt)` with an `IAttempt<T>`.

The attribute `[Pure]` of `System.Diagnostics.Contracts` marks a method of an interface that changes nothing.

The reasons and details are in the decisions: [text and console](decisions/ADR-0011-text-and-console.md), [library](decisions/ADR-0023-library.md), [dictionaries](decisions/ADR-0024-dictionaries-and-sets.md), [strings](decisions/ADR-0027-runtime-strings.md), [errors](decisions/ADR-0028-error-handling.md), [strings in collections](decisions/ADR-0033-collections-of-strings.md), [files](decisions/ADR-0036-resources-and-files.md), [sockets](decisions/ADR-0037-sockets.md), [threads](decisions/ADR-0038-threads.md).
