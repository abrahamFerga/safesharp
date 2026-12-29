# ADR-0043: Members of strings, characters, integers and arrays

Status: accepted under the owner's delegated authority of 2026-12-28. Package L1 of [the plan for v0.2](../plan-v0.2.md). Extends [ADR-0023](ADR-0023-library.md), [ADR-0027](ADR-0027-runtime-strings.md) and point 5 of [ADR-0031](ADR-0031-environment-contract.md).

## Context
Rust programmers use `str::split`, `trim`, `find`, `parse`, `char::is_alphabetic`, `count_ones`, `cmp` and `sort` everywhere. SafeSharp had none of their C# forms. Most can be written in the subset. Four questions had to be answered: which members that use the culture have one meaning, how the library can implement members of `string` and `int`, how a method can get an array without taking it, and how it can return a `string[]`.

## Measured
.NET 11.0.1 on Linux x64, 2026-12-28, with `InvariantGlobalization`, on 3 million random pairs of strings with `'\0'`, U+00AD, U+200D, combining characters, characters whose case is special and halves of surrogate pairs:

- **`StartsWith`, `EndsWith`, `IndexOf`, `LastIndexOf` with a `string` and no `StringComparison` are ordinal.** No difference, also for empty strings, `'\0'` and characters that a culture ignores. The three comparisons without `IgnoreCase` are the same, and so are the three with it.
- **`CompareTo` and `Compare` compare the UTF-16 units** and give the difference of the first two that differ, or else of the lengths. **`CompareOrdinal` gives other numbers** with the same sign: it treats the first two units of a string that is too short as `'\0'`, so `CompareOrdinal("a", "")` is 97 and `"a".CompareTo("")` is 1.
- **Case:** `ToUpper` and `ToUpperInvariant` give the simple mapping of Unicode for every character, also for surrogate pairs, and never change the length. `İ`, `ı` and `ß` stay as they are.
- **`IgnoreCase`** compares the upper case of characters, where a surrogate pair is one character. The result of `Compare` is the difference of the code points. The end of a compared part can separate a pair, so `"\ud801\udc28".EndsWith("\udc28", …IgnoreCase)` is true.
- **`Parse`** allows white space (9 to 13 and 32) around the number, a sign directly before the digits, and any number of `'\0'` after everything. A number that is too large is an `OverflowException` only if the text is well-formed. `-0` is valid for unsigned types.
- **`CompareTo` of numbers** gives the difference for `sbyte`, `byte`, `short`, `ushort` and `char`, and -1, 0 or 1 for all others. NaN is the smallest number and equal to itself.

## Decision
### 1. Members of values are static methods of the library
A type such as `string` cannot be declared again. So the library has a static class with the name of the type, `System.String`, whose methods have the parameter `self` first if .NET has an instance method. A member is found by its exact signature, as before. The call evaluates the object, then the arguments, as C# does. A number is read after the arguments, because C# loads its address; a string is loaded before them and checked for `null` after them.

### 2. Members that use the culture are supported where they are ordinal
By the measurement, that is `StartsWith`, `EndsWith`, `IndexOf`, `LastIndexOf`, `Contains`, `CompareTo`, `Compare`, `ToUpper` and `ToLower`, for strings and `char`. The contract is that of ADR-0031: a managed build that does not set `InvariantGlobalization` can give other results. All values of `StringComparison` are supported, also as a variable. Members with a `CultureInfo` or `IFormatProvider` are not.

**Amendment of 2026-12-28, after a review.** `dotnet new console` does not set `InvariantGlobalization`. With such a project, `Array.Sort`, `CompareTo`, `StartsWith(string)`, `ToUpper()` and, where the culture writes a comma, `double.Parse` gave other results than the native program, and nothing said so. The members stay supported, because .NET in invariant mode is the reference, but the difference is no longer silent:

- The README, [library.md](../library.md) and [known-limits.md](../known-limits.md) tell the user to set the property.
- The warning SS104 names the first use that depends on the culture and the line to add. It is given at most once, only for an accepted program, and the exit code stays 0. Uses are: those members, `ToUpper()` and `ToLower()` of `char`, sorting strings, the culture values of `StringComparison`, and the text of `double` and `float` with their `Parse` and `TryParse`. The text of an integer is not one: it only differs in cultures with another minus sign, and almost every program has it.
- The compiler finds the nearest `.csproj` at or above the file with `Main`. If that has no such property, it takes the nearest `Directory.Build.props`, and the next one above only if that one has an `Import`, as MSBuild needs one to go on. It reads the XML and does not evaluate it: conditions are ignored, and a value with `$` counts as set. With several project files in one folder, one with the property is enough. No project, or a file that cannot be read, gives no warning.

This is a decision for the first version and can be reversed. The alternatives were to reject the members, although invariant mode gives them one meaning, and an error instead of the warning, which would reject programs whose reference is right.

### 3. Case and categories are tables
`char.IsLetter` and its neighbours and the case mapping are generated from the pinned .NET into `CharTables.cs`. A test compares all 65,536 characters with .NET, and another one all code points for the case of strings. When the pinned .NET gets a newer Unicode version, these tests fail and the tables are generated again.

### 4. Arrays and lists are lent
`Array.Sort(a)`, `string.Join(",", a)` and similar calls do not keep the array, so the compiler lends it, exclusively if the method changes it. An ordinary parameter by value would take it. This is a closed table of members, and extends the exception for `new string(array)` of ADR-0027. The loan starts at the call, after all arguments, so `Array.Fill(a, a[0])` works.

- `Array`: `Sort`, `Reverse`, `Fill`, `IndexOf`, `LastIndexOf`, `Copy`, `Clear`, only for values and strings; an object would have to be copied. (`Sort` moves its elements since [ADR-0052](ADR-0052-own-comparisons.md), so it also takes objects with an order.) `Copy` within one array works if both arguments name the same variable or field. If it is the same array by another way, that is an error of borrowing.
- `string.Join` with a `string` or `char` between and `string.Concat`, for `string[]`, `string?[]`, `List<string>` and `List<string?>`. Other sequences are not supported.
- Strings can be sorted now, also with `List<string>.Sort()`, and `ToArray()` gives a `string[]`: equal ones cannot be told apart. `float` and `double` cannot, because `-0.0` and `0.0` are equal and .NET does not say in which order they end up.

### 5. An array of empty strings
`Split` returns a `string[]` whose length is only known at run time, and `string[]` never has `null`. The MIR instruction `AllocateArray` now accepts the element type `String`; every element is then the empty string. No new instruction is needed and no analysis changes. The runtime function `allocate_texts`, which allocates the array and stores the empty string in each element, is trusted code, like the other functions of the runtime: the verifier does not look into it, and an error in its loop would write outside of the array or leave an element without a value. Only the library can create such an array. In the source, `new string[n]` stays SS212, because C# puts `null` there.

### 6. Formats
`ToString(format)` of integers and the format in a hole take the constants `D`, `X`, `x`, `B` and `G`, the first four also with a number of digits (`D3`, `x8`). A format that is not a constant, or another one, is SS100: custom formats are a language of their own. The alignment `{x,-5}` works for everything that a hole can contain. .NET ignores a format for a `string`, `char` or `bool`; here it is SS100, since it is a mistake.

### 7. Searching
The first version compared the value at each position, so a search took up to n times m steps: 4 seconds for a text of 200,000 characters. .NET has fast code for such texts. `TwoWay` implements the two-way algorithm of Crochemore and Perrin (1991) from its published description. Its time grows with n + m and it needs no array. It serves `IndexOf`, `LastIndexOf`, `Contains`, `Replace` and `Split`, with and without case; `LastIndexOf` is the same search from the end. A value of up to 8 characters is still compared at each position, which takes at most 8 steps for each and has no preparation.

Without case, the two halves of a surrogate pair change together, and only the second half changes. So the search compares units, where the second half is mapped with the first one before it. A value that starts with a second half has no first one there, so this unit is left out of the search and checked for each match. That check can fail for every match of the others, but each takes one step.

### 8. Failures
A new failure, `invalid format`, stands for `FormatException`. `OverflowException` of `Parse` is `arithmetic overflow`, `ArgumentException` is `invalid argument`.

### 9. Not supported
- **`Math.Pow`, `Sin`, `Cos`, `Tan`, `Exp`, `Log`, `Log2`, `Log10`, `Atan2`.** .NET calls the C runtime of the host, which gives other bits on Windows than on Linux, and can change with an update. Calling the same runtime would probably give the same bits, but that has to be shown on both hosts, and this package could only run Linux.
- **`Split` and `Trim` with several characters,** as they need `params`.
- `NumberStyles`, spans, `string.Format`, `Normalize`, `GetHashCode`.

## Alternatives
- **Extension methods in the library:** says better that a method belongs to a string, but the subset has none yet.
- **A runtime function for each member:** faster to write for `IndexOf`, but trusted, and needed for each target.
- **`string?[]` as the result of `Split`:** another type than in .NET, and a proof for each piece.
- **A checked conversion from `string?[]` to `string[]`:** a new instruction for the verifier, all analyses and the port.
- **Rejecting `IgnoreCase`:** it is what C# programmers use for commands and headers, and it needs only the tables.

## Consequences
- Every program that uses such a member loads the library, and the tables make it larger. They are only in a native program that uses them.
- Upgrading .NET can change the tables.

## Invariants
- For every input, the result is that of the reference, or the program ends where .NET throws an exception.
- A `string[]` never has `null`.
- No array that is lent to such a call is moved, and none that is changed is shared.

## Test coverage
- `LibraryTextTests`: the C# code of the library, compiled as it is, against .NET: all characters, all code points, random strings, all start positions, options and comparisons, integers at their limits.
- Differential fixtures `text_*`, `integer_*`, `bits`, `array_*` compare native programs without and with optimization with .NET. Failing and negative fixtures for each kind of error.
- `LibraryTextTests` also compares searches for long values over two to six different characters with .NET, where nearly every position almost matches, and has searches of 200,000 characters that only end in time if they are linear.
- `CultureUseTests` for what depends on the culture and for the advice of SS206, `CliTests` for the project files of SS104.
- `MiddleEndTests` compares the port with the compiler for all of them.

## Open questions
- `params`, which would add `Split(' ', '\t')` and `Join(",", a, b)`.
- The functions of `Math` in section 9.
