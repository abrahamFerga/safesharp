# The library

Every member of .NET and of `SafeSharp.Core` that a program can use. Anything else is rejected (SS206 or SS100). Results and failures are those of .NET; where .NET throws an exception, a native program ends with a [message](diagnostics.md).

A native program always has the invariant culture. Put `<InvariantGlobalization>true</InvariantGlobalization>` into the project file, so that .NET has it too: otherwise sorting and comparing strings, `ToUpper()`, `ToLower()` and the texts of `double` and `float` depend on the machine. The compiler warns if a program uses one of them and its project does not have the line (SS104). In a program without a project (`dotnet run file.cs`), .NET takes it from the line `#:property InvariantGlobalization=true`; SafeSharp rejects such lines and `#!` with the error of the C# compiler, so set it in a `Directory.Build.props` next to the file.

`T` and `V` can be values, strings, objects, arrays and other collections, if a member says nothing else. They cannot be unions such as `Option<int>`, structs with objects, files or sockets. "Comparable" means integers, `float`, `double`, `bool`, `char`, enums, strings and structs of these.

## `System`
- **`Console`**: `Write(x)` and `WriteLine(x)` for strings, `char`, `bool` and numbers; `WriteLine()`, `Read()`, `ReadLine()`. **`Console.Error`** has the same `Write` and `WriteLine`, and **`Console.In`** has `ReadToEnd()`; both only directly in front of such a call, not in a variable.
- **`string`**: `s[i]`, `Length`, `+`, `==`, `!=`, `foreach`, `ToString`, `string.Empty`; `new string(c, count)`, `new string(array)`, `new string(array, start, length)`, `new string(span)`; interpolation with alignment and format (see below).
  - Search: `StartsWith`, `EndsWith` and `Contains` for a `char` or a string; `IndexOf` with a start and a count, `LastIndexOf` with a start.
  - Compare: `Equals`, `CompareTo`, `GetHashCode()`, `string.Compare`, `string.CompareOrdinal`. A `StringComparison` can be the last argument of `Equals`, of `Compare` for two whole strings, and of `StartsWith`, `EndsWith`, `Contains`, `IndexOf` and `LastIndexOf` for a string, also with a start. It cannot be used to search for a `char`, with a count, or in `Replace`, `GetHashCode` and `Compare` with positions.
  - Parts: `Substring`, `Split` with one `char` or string, a maximal count and `StringSplitOptions`; `Trim`, `TrimStart` and `TrimEnd` of white space or one `char`; `Remove`, `ToCharArray`.
  - New strings: `Replace`, `Insert`, `PadLeft`, `PadRight`, `ToUpper`, `ToLower`, `ToUpperInvariant`, `ToLowerInvariant`; `string.Concat` with two to four strings; `string.Concat(all)` and `string.Join(separator, all)` for an array or `List` of strings, with or without `null`.
  - `string.IsNullOrEmpty` and `string.IsNullOrWhiteSpace`, which prove that the string is there if they are false.
- **`char`**: `IsLetter`, `IsDigit`, `IsLetterOrDigit`, `IsWhiteSpace`, `IsUpper`, `IsLower`, `IsNumber`, `IsPunctuation`, `IsSymbol`, `IsControl`, `IsSurrogate`, `IsHighSurrogate`, `IsLowSurrogate`, `IsBetween`, `IsAscii`, `IsAsciiDigit`, `IsAsciiLetter`, `IsAsciiLetterLower`, `IsAsciiLetterUpper`, `IsAsciiLetterOrDigit`, `IsAsciiHexDigit`, `IsAsciiHexDigitLower`, `IsAsciiHexDigitUpper`, `ToUpper`, `ToLower`, `ToUpperInvariant`, `ToLowerInvariant`; all with one `char`, not with a string and a position.
- **Integers and `bool`**: `Parse(s)` and `TryParse(s, out value)`. **All numbers, `char` and `bool`**: `CompareTo` and `Equals` with a value of the same type, and except for `float` and `double` `GetHashCode()`.
- **`ToString()`** of numbers, `char` and `bool`; `ToString(format)` of numbers.
- **`double` and `float`**: `Parse(string)` and `TryParse(string, out value)`; `ToString(format)` and `{x:format}` with a constant from `F0` to `F1074`, or `F`, `G` or `R`. The texts are those of the invariant culture, see [ADR-0044](decisions/ADR-0044-floating-point-text.md).
- **Formats** of integers, in `ToString` and in a hole such as `{n,8:X4}`: `D`, `X`, `x`, `B` and `G`, all but `G` also with the least number of digits. The format must be a constant. The alignment is for everything that a hole can contain, up to 32,767 characters.
- **`Math`**: `Abs`, `Min`, `Max`, `Clamp`, `Sign` for numbers; `Sqrt`, `Truncate`, `Floor`, `Ceiling`, `Round` with one `double`.
- **`Environment`**: `NewLine`, `Exit(status)`, `GetEnvironmentVariable(name)`, `TickCount64`, `ProcessorCount`. `Exit` closes and frees nothing; the system does that. The compiler does not know that it ends the program, so code after it needs its `return`, as in C#.
- **Exceptions**, only in `throw new X()`, `throw new X("message")` and, where .NET has it, with the name of a parameter: `Exception`, `ArgumentException`, `ArgumentNullException`, `ArgumentOutOfRangeException`, `ArithmeticException`, `DivideByZeroException`, `FormatException`, `IndexOutOfRangeException`, `InvalidCastException`, `InvalidOperationException`, `NotImplementedException`, `NotSupportedException`, `NullReferenceException`, `OverflowException`, `TimeoutException`, `UnauthorizedAccessException`; `KeyNotFoundException` of `System.Collections.Generic`, `UnreachableException` of `System.Diagnostics`, and `IOException`, `EndOfStreamException` and `InvalidDataException` of `System.IO`. Such a `throw` ends the program, and no `Dispose` of an open `using` block runs.
- The constants of .NET, such as `int.MaxValue`, `double.NaN` and `Math.PI`.
- **`Nullable<T>`**, written `T?`, for values: `HasValue`, `Value`, `GetValueOrDefault()`, `GetValueOrDefault(other)`.
- **`ValueTuple`**, written `(T1, T2)`, with two to seven elements: `Item1` to `Item7` and names. `CompareTo` and `Equals` with a tuple of the same type. Tuples can be keys, be looked for and be sorted, if their elements can.
- **Arrays**: `a[i]`, `Length`, `foreach`, initializers. `Array.Sort(a)` for elements with an order, also objects. For values and strings: `Array.Reverse(a)`, `Array.Fill(a, value)`, `Array.IndexOf(a, value)` and `Array.LastIndexOf(a, value)` (elements with equality), `Array.Clear(a)` (not for `string[]`), `Array.Copy(from, to, length)` and `Array.Copy(from, start, to, start, length)`. They use the whole array, and only during the call.
- **`Span<T>` and `ReadOnlySpan<T>`** of values and strings: from an array, a string or a `Span` by assigning or passing it, with `AsSpan()`, `AsSpan(start)`, `AsSpan(start, length)`, or with `new` and the same arguments; `s[i]`, `Length`, `IsEmpty`, `Empty`, `Slice(start)`, `Slice(start, length)`, `foreach`, `CopyTo`, `TryCopyTo`, `SequenceEqual`, `IndexOf(value)`, `Contains(value)` (elements with equality, without a comparer); `ToArray()` and, for `Span`, `Clear()` for values and `string?`; `Fill(value)` and, for elements with an order, `Sort()` for `Span`; `Sort(comparison)`; `ToString()` for spans of `char`. `stackalloc`, `[1, 2]` and `"text"u8` make spans, see [the specification](01-language-spec.md#spans).

## `System.Numerics`
- **`BitOperations`**: `PopCount`, `LeadingZeroCount`, `TrailingZeroCount`, `Log2`, `IsPow2`, `RotateLeft`, `RotateRight`, `RoundUpToPowerOf2` for the 32 and 64-bit integers of .NET's overloads.

## `System.Collections.Generic`
All have a constructor without arguments and one with a capacity, `Count`, `Clear()` and `foreach`. Each except `PriorityQueue` can be the argument for a parameter of type `IEnumerable<T>` of the program, without a copy; so can an array, a `string`, `map.Keys` and `map.Values` ([ADR-0053](decisions/ADR-0053-iterators.md)). `List`, `HashSet` and `Dictionary` can have an initializer, such as `new List<string> { "a" }` or `new Dictionary<int, int> { [1] = 2 }`.

- **`List<T>`**: `list[i]`, `Capacity`, `Add`, `Insert`, `RemoveAt`, `RemoveRange`, `Reverse()`, `EnsureCapacity`, `TrimExcess`. `Contains`, `IndexOf`, `LastIndexOf` and `Remove` for elements with equality. `Sort()` and `BinarySearch(item)` for elements with an order. With a lambda, for all elements: `Sort(comparison)`, `Exists`, `TrueForAll`, `Find`, `FindIndex`, `FindLastIndex` and `RemoveAll`; `ForEach` for values and strings. `Sort(comparison)` leaves equal elements in the order that .NET gives them, and `Find` lends an object. `ToArray` for values and strings.
- **`Stack<T>`**: `Push`, `Pop`, `Peek`, `TryPop`. `TryPeek` and `ToArray` for values and strings, `Contains` for elements with equality.
- **`Queue<T>`**: `Enqueue`, `Dequeue`, `Peek`, `TryDequeue`; `TryPeek`, `ToArray` and `Contains` as for `Stack<T>`.
- **`Dictionary<K, V>`**: `map[key]`, `Add`, `TryAdd`, `ContainsKey`, `Remove(key)`, `Remove(key, out value)`. `TryGetValue` for values and strings. In `foreach`: `var (key, value)`, `map.Keys`, `map.Values`, and a `KeyValuePair<K, V>` with `Key` and `Value` for values and strings. `new KeyValuePair<K, V>(key, value)` and `var (key, value) = pair` work too.
- **`HashSet<T>`**: `Add`, `Contains`, `Remove`.
- **`SortedDictionary<K, V>`**: `map[key]`, `Add`, `ContainsKey`, `Remove(key)`, `TryGetValue` for values and strings, and `foreach` as for `Dictionary<K, V>`. No capacity.
- **`SortedSet<T>`**: `Add`, `Contains`, `Remove`, `Min`, `Max`. No capacity.
- **`PriorityQueue<TElement, TPriority>`**: `Enqueue`, `Dequeue`, `Peek`, `TryDequeue`, `EnqueueDequeue`, `DequeueEnqueue`, `EnsureCapacity`; `TryPeek` for values and strings. No `foreach`. Elements with equal priorities come out in the order of .NET.

- **With equality:** numbers, `bool`, `char`, enums, strings, structs of these, and types of the program with `IEquatable<T>`.
- **Keys** of a `Dictionary` and elements of a `HashSet`: the same without `float` and `double`. A type with `IEquatable<T>` also needs `override int GetHashCode()`, and `HashCode.Combine` with up to eight values helps to write it, or, for any number of them, a `HashCode` with `Add` and `ToHashCode()`.
- **With an order**, for sorting and as sorted keys: numbers, `bool`, `char`, enums, strings, types of the program with `IComparable<T>`, and tuples of these. A list or array of nullable ones can be sorted, with `null` first. Sorted keys and priorities are never `null`.
- Where .NET takes a comparer for strings as the last argument, `StringComparer.Ordinal` is possible, also in `Array.Sort(names, StringComparer.Ordinal)`. It is what SafeSharp does without it.

## `System.Text`
- **`StringBuilder`**: constructors without arguments, with a capacity and with a string; `Length` and `builder[i]`, both also to change them, `Append` for strings, `char`, `bool` and numbers, `Append(c, count)`, `AppendLine()`, `AppendLine(string)`, `Insert` with a string or `char`, `Remove`, `Clear`, `ToString()`, `ToString(start, length)`.

## `System.Diagnostics`
- **`Stopwatch`**: `StartNew()`, `new Stopwatch()`, `Start`, `Stop`, `Reset`, `Restart`, `IsRunning`, `ElapsedMilliseconds`, `ElapsedTicks`, `GetTimestamp()`, `Frequency`. Not `Elapsed` and `GetElapsedTime`, which give a `TimeSpan`.
- **`Debug.Assert`**, all forms that take a `string` or an interpolated string as message. It is left out of the program with its arguments, as C# does without the symbol `DEBUG`. For a check that stays, write `if (!condition) { throw new InvalidOperationException("..."); }`.

## `SafeSharp`
From `SafeSharp.Core`; see the [README](../README.md#your-first-program) for how a project uses it.

- **`Result<T, E>`** with the cases `Ok<T>` (`Value`) and `Err<E>` (`Error`): `IsOk`, `IsErr`, `Unwrap()`, `UnwrapErr()`.
- **`Option<T>`** with the cases `Some<T>` (`Value`) and `None`: `IsSome`, `IsNone`, `Unwrap()`.
- **`FileReader`**: `Open(path, out error)`, `Read(ref buffer, start, count, out error)`. **`FileWriter`**: `Create(path, out error)`, `Write(in buffer, start, count, out error)`. `Read` returns the number of bytes, 0 at the end or after an error. `Write` returns whether all bytes were written. `Open`, `Create` and `Accept` return `null` after an error. Only `using` closes them.
- **`Listener`**: `Open(port, timeout, out error)` for programs on the same computer, `Open(address, port, timeout, out error)`, `Port`, `Accept(out error)`. **`Connection`**: `Open(address, port, timeout, out error)` connects to a program that listens; `Read` and `Write`, as for files; `FinishWriting(out error)` tells the other side that nothing more comes. An address is IPv4, such as `"127.0.0.1"`; a listener on `"0.0.0.0"` takes connections from every computer. There are no names such as `localhost`, no IPv6 and no TLS.
- **`IoError`**: `None`, `NotFound`, `AccessDenied`, `AlreadyInUse`, `TimedOut`, `Disconnected`, `Other`, `Refused`, `Unreachable`, `InvalidAddress`, `AddressNotAvailable`.
- **`Spans`**: `Split(span, position, out var first, out var second)` gives two spans that can be changed at the same time.
- **`Threads`**: `Run(count, in work, in shared)`, where `work` is a class or struct with `IWork<TShared>`: `void Run(int thread, in TShared shared)`.
- **`Threads.Start`**: `using var worker = Threads.Start(job);`, where `job` is an object or struct with `IJob`: `void Run()`. The `Worker` waits for the thread at the end of its block.
- **`Channel<T>`**: `new Channel<T>(capacity)`, `bool Send(T item)`, `bool Receive(out T item)`, `Complete()`.
- **`AtomicLong`**: `new AtomicLong(value)`, `Read()`, `Add(amount)`, `Exchange(value)`, `CompareExchange(value, expected)`.
- **`Shared<T>`**: `new Shared<T>(value)`. `Value` lends the object for reading. `==` and `!=` say whether two have the same object.
- **`Locked<T>`**: `new Locked<T>(value)`. `Change(ref change)` with an `IChange<T>`: `void Change(ref T value)`. `WaitFor(ref attempt)` with an `IAttempt<T>`: `bool CanChange(in T value)` and `void Change(ref T value)`.

The attribute `[Pure]` of `System.Diagnostics.Contracts` marks a method of an interface that changes nothing. It belongs only on the interface, not on the method that implements it.

The reasons and details are in the decisions: [text and console](decisions/ADR-0011-text-and-console.md), [library](decisions/ADR-0023-library.md), [dictionaries](decisions/ADR-0024-dictionaries-and-sets.md), [strings](decisions/ADR-0027-runtime-strings.md), [errors](decisions/ADR-0028-error-handling.md), [strings in collections](decisions/ADR-0033-collections-of-strings.md), [files](decisions/ADR-0036-resources-and-files.md), [sockets](decisions/ADR-0037-sockets.md) and [connections](decisions/ADR-0057-connections.md), [threads](decisions/ADR-0038-threads.md), [spans](decisions/ADR-0050-spans.md), [members of strings, characters, integers and arrays](decisions/ADR-0043-text-numbers-and-bits.md), [the program and its surroundings](decisions/ADR-0045-program-and-surroundings.md), [failures](decisions/ADR-0046-failures.md).
