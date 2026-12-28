# ADR-0027: Strings that are created at run time

Status: proposed on 2026-12-22, under the authority that the owner delegated on 2026-12-16, and accepted as written on 2026-12-23 by [ADR-0029](ADR-0029-decisions-and-direction.md). It is WP-12 in docs/DIRECTION.md. Its section 6, on the culture, the minus sign and ASCII, was replaced by [ADR-0031](ADR-0031-environment-contract.md) (the environment contract); steps 1 to 5 do not depend on that. Third part of step 3 of M7. Extends [ADR-0011](ADR-0011-text-and-console.md), [ADR-0012](ADR-0012-structs-and-classes.md), [ADR-0014](ADR-0014-nullable-owners.md), [ADR-0023](ADR-0023-library.md) and [ADR-0026](ADR-0026-arrays-of-owners.md), and replaces their rules about strings where they differ. All eight steps are done since 2026-12-24, on the branch `claude/safesharp-sessions-management-54013c-ue8hng`; the log of that day has the runs and the two reviews of the code. An independent adversarial review of the first draft, on the same day, reported fourteen findings; this version corrects all of them, see Review.

**Since 2026-12-24** part 4 is done: collections of strings and strings as keys, see [ADR-0033](ADR-0033-collections-of-strings.md), section 2. Structs with strings are type arguments too.

## Context
ADR-0011 made `string` a value that is copied freely, because every string is a literal and nothing has to be freed. A program cannot join two strings, turn a number into text or keep a line that it read. Programs build text in a `char[]` or in a class of their own, such as `TextBuffer` in `examples/m5/Calculator.cs`.

C# programmers copy strings without a thought: `var name = person.Name;` leaves the name where it was. A string that is created at run time needs memory, and something must free it exactly once, after the last copy is gone. Five questions had to be answered:
- **Memory:** who frees a string that several variables, fields and elements hold?
- **`null`:** elements of a new array and fields of a default struct are `null`. Where can strings be stored?
- **Members:** which operations have the same result on every machine, in every culture?
- **Verification:** how does the MIR verifier prove that no string is freed too early, twice or never?
- **`StringBuilder`:** how much of it fits an owner that is moved?

Probes with `safesharp check` and `build` on `main` (5d22681) on 2026-12-22:
- Accepted: copying, `==`, `switch`, `?:`, `ref`, `in` and `out` for strings, constants such as `"a" + "b"` and `$"{K}y"` with a constant `K`, and `(char)233` as a value.
- SS100: `s + "b"`, `"a" + i`, `s += "b"`, `$"a{i}"` outside `Console.Write`, `new string('a', 3)`, `string?`, `s != null`, `??`, `string.Empty`, `null!` and `default!` for a string, `string[]`, a `string` field in a struct, `StringBuilder`, `List<string>`, `Dictionary<string, int>`, and a literal with `é`.
- SS206: `Substring`, `Equals`, `ToString`, `GetHashCode`, `CompareTo`, `IsNullOrEmpty`, `ReferenceEquals`, `Console.ReadLine`.
- `s[Replace(ref s)]` and `foreach (char c in s) { s = "no"; }` are accepted and use the old string, as in C#.
- A by-value parameter `char[]` takes the array: using it after the call is SS200.
- A class of the program whose `Append` returns `this` can be used like a `StringBuilder`: `b.Append("a").Append(1);`, `b.Append("x");` and `var c = new Sb().Append("new");` pass. `b.Append(1).Append(b.Length);` is SS202, `b = b.Append(1);` is SS210, and `return new Sb().Append(1);` is SS203.

## Decision
### 1. Strings are shared and counted
- **A string stays a value of the language.** Assigning, passing, returning and storing it copies it, and the source stays usable. No string causes SS200, SS201 or SS204. Every program that is accepted today keeps its verdict and its output.
- **The characters exist once.** A string that is created at run time has one block of memory with its characters and a count of the places that hold it: variables, fields, elements and temporary values. A copy adds one, and the end of a place subtracts one. The place that brings the count to zero frees the block.
- **Literals are not counted.** They are constant memory, marked by a count of zero, and are never freed or written. A program that only uses literals allocates nothing for strings, as today.
- **This is complete.** Nothing can change a string, and a string refers to nothing else. So counted strings cannot form a cycle, and counting frees every one of them. This is why strings can be shared and objects cannot: ADR-0005 rejects counting for objects, because they can change, and sharing would undo what the borrow checker proves. That stays so.
- **It is deterministic.** A string is freed at a point that the compiler chose, in the program itself. There is no collector. A program cannot observe the moment.
- In Rust, this is `Rc<[u16]>`, with `clone()` wherever C# copies.

### 2. Identity
Two strings with the same characters can be one block or two. No accepted program can tell:

| Way to observe identity in C# | SafeSharp |
| --- | --- |
| `ReferenceEquals(a, b)` | SS206, as today |
| `(object)a == b`, `is`, `as`, boxing, `lock` | SS100, as today: `object` is not supported |
| `string.Intern`, `IsInterned`, `RuntimeHelpers.GetHashCode`, `Unsafe`, `fixed`, weak references | SS206 or SS100, as today |
| `a == b`, `Equals` | compare characters |
| `ref` to a string | refers to the variable, not to the characters |

So an implementation may share more than .NET does, or less. .NET shares in some cases: `s.Substring(0)` and `s + ""` return `s` itself. SafeSharp does the same where it is cheap, but no document or test relies on it.

### 3. `string?`
- `string` never holds `null`, as today. `string?` can. Locals, fields of classes and structs, parameters (also `ref`, `in`, `out` and with the default value `null`), results and elements can have this type. A field of type `string?` starts as `null`.
- `null` and `default` are values of it. `== null`, `!= null`, `is null` and `is not null` test it. On a `string`, these tests are allowed as well, as in C#.
- **A use needs a proof,** as ADR-0014 requires for objects (SS212): `Length`, an index, `foreach`, a method on it, and every place that expects `string`. The proof is a comparison with `null`, an assigned value or an earlier use. `s!.Length` needs none, and ends the program with `null reference` where .NET throws. In other positions `!` changes nothing, so `string t = s!;` still needs a proof: .NET would pass `null` on.
- **Copying keeps the proof.** `string? w = words[i]; if (w != null) Use(w);` works, because `w` is a copy that nothing else can change. A comparison proves nothing about `words[i]` itself (ADR-0026).
- **`a ?? b`** is supported if `a` is a `string?`. It is the usual way out: `string name = words[i] ?? "";`. The right side is evaluated only if `a` is `null`. `??` for objects, `??=` and `?.` stay SS100.
- **The check happens where C# makes it.** C# loads the string first, then evaluates the index or the arguments, and only then checks for `null`. So `s![F()]` and `s!.Substring(F())` write what `F` writes before they fail. See Representation.
- **`switch`** over a `string?` needs no proof and proves nothing. `case null` is allowed. Since [ADR-0039](ADR-0039-patterns.md), a `switch` with `case null` proves in all other sections that the string is there, like `== null`.
- **`out string` accepts a variable of type `string?`,** because nobody reads its old value. After the call, the variable is proven to have a string. `ref string` does not accept one (SS212), because the method could read `null`.
- **`string.IsNullOrEmpty(s)`** proves that `s` is a string where its result is `false`. .NET declares this with `[NotNullWhen(false)]`. The rule covers a variable, parameter or field without an index as the argument, and a call in a condition, as in section 7 of [ADR-0021](ADR-0021-owners-as-type-arguments.md).
- `null` counts as an empty text in `+`, in an interpolated string, in `Console.Write` and in `Append`, as in .NET, so these need no proof. `==` compares: `null` equals `null`, but not `""`.

### 4. Where strings can be stored

| Place | `string` | `string?` |
| --- | --- | --- |
| Local, parameter, result, property | yes | yes |
| Field of a class | yes; every constructor must assign it (SS211), as today | yes; starts as `null` |
| Field of a struct | SS212 | yes |
| Element of an array | only if the array is created with all its elements | yes |
| Constant | yes | no |
| Type argument, element of a collection | part 4 (SS100) | part 4 (SS100) |

- **Arrays.** `new string?[n]` has `null` in every element. `new string[n]` is SS212, for the reason in ADR-0026, except for a constant `n` of zero. `string[] days = { "Mon", "Tue" };` and `new string[] { a, b }` are allowed: every element has a value from the start, and only a string can replace it. This is how C# programs write tables of text.
- Changing the `?` of the element type is SS212, where C# only warns: `string?[] x = days;` would let `null` into `days`.
- **An element can be read by copying,** unlike an object in an array: `string d = days[i];` lends nothing and borrows nothing afterwards. `a[i] = a[j]` works. The methods of `Array` stay SS206.
- **Structs.** `default(S)`, `new S()` and the elements of `new S[n]` have `null` in every string field, so the field must say so. A struct with a string is still copied by assignment. It cannot be a type argument before part 4. C# only prevents this for a type parameter with `unmanaged` (CS8377). `List<S>` and `Dictionary<int, S>` are valid C#, and today's check of type arguments accepts every struct of the program. So SafeSharp must reject each type argument that contains a string, at any depth (SS100).
- Every rule of ADR-0012 for structs stays: C# makes hidden copies of structs, and each copy now copies the strings in it. `p.Name = Change(ref p)` stays allowed, because C# assigns to the variable `p`, whatever `Change` stored there.

### 5. Creating strings
**`+` and `+=`.** One operand is a `string` or `string?`; the other is one too, or a `char`, `bool` or integer. C# converts these to `object`; SafeSharp accepts this conversion only as an operand of a string `+`. An enum (SS100) would need its name, and floating-point numbers (SS100) see below. `null` as an operand is allowed. `1 + 2 + "a"` is `3a`, as C# binds it. All operands of a chain are evaluated from left to right, then the result is created once. This holds where the result is a `string`; an argument of `Append` can be something else, see 7. `s += F(ref s)` starts with the old `s`, as in C#.

**Interpolated strings** are allowed wherever a `string` is expected. A hole can contain a `string?`, `char`, `bool` or integer. An alignment or format, such as `{x,5}` or `{x:X4}`, stays SS100, and so do the conversions to `FormattableString` and `IFormattable`. As the argument of `Console.Write`, an interpolated string is still written without creating it.

**Members of .NET,** by exact signature:

| Type | Members |
| --- | --- |
| `string` | `public int Length { get; }`, `public char this[int index] { get; }`, `public static readonly string Empty` |
| | `public static bool operator ==(string? a, string? b)`, `!=`, `public bool Equals(string? value)`, `public static bool Equals(string? a, string? b)` |
| | `public string Substring(int startIndex)`, `public string Substring(int startIndex, int length)` |
| | `public string(char c, int count)`, `public string(char[]? value)`, `public string(char[] value, int startIndex, int length)` |
| | `public static string Concat(string? str0, string? str1)`, and with three and four strings |
| | `public static bool IsNullOrEmpty(string? value)`, `public override string ToString()` |
| `sbyte` to `ulong`, `char`, `bool` | `public override string ToString()` |
| `Environment` | `public static string NewLine { get; }` |
| `StringBuilder` | see 7 |

Everything else is rejected: SS206 for a member, SS100 for a type or an operator.

- **The constructors with a `char[]` only read the array.** An ordinary parameter by value would take it (ADR-0005), and a buffer could be used once. .NET copies the characters and keeps no reference, so the compiler lends the array for the call. It is the only such exception, for these two constructors, and it is a rule of the compiler, not of the library. A later argument that replaces the array is SS202, as for every loaded object.
- `new string(null)` with a `char[]?` gives `""`, as in .NET.

**Failures:**

| Operation | .NET | Native message |
| --- | --- | --- |
| `s[i]` outside the string | `IndexOutOfRangeException` | `index out of range` |
| `Substring`, `new string` with a wrong start, length or count | `ArgumentOutOfRangeException` | `argument out of range` |
| `s!.Length` and similar for `null` | `NullReferenceException` | `null reference` |
| more than 1,073,741,791 characters | `OutOfMemoryException` | `out of memory` |
| `new string(a!, start, length)` with `null` as the array | `ArgumentNullException` | `null reference` |

`Console.Write(a + b)` writes the parts and builds no string, so it can write a text that is longer than the largest string, where .NET fails with `OutOfMemoryException` before it writes anything. Like every use of less memory, this is no difference that a program can rely on (review of steps 1 to 3).

A sum of lengths is computed in 64 bits, so it cannot wrap. `Substring(s.Length)` is `""`.

### 6. Culture, encoding and characters outside ASCII
**Replaced on 2026-12-24 by [ADR-0031](ADR-0031-environment-contract.md):** text is UTF-8, literals can have every character, nothing about text fails, and the culture is invariant. The following is what held until then.

- **Only members that ignore the culture are supported.** `CompareTo`, `string.Compare`, `StartsWith(string)`, `EndsWith(string)`, `IndexOf(string)`, `ToUpper()` and `ToLower()` use it. On .NET 10 with the culture en-US, `"abc".StartsWith("\u00AD")` is `true` and the ordinal comparison is `false`; `"a".CompareTo("B")` is negative and the ordinal one is positive. They stay rejected.
- **The one exception is the minus sign,** as for `Console.Write` (ADR-0011). `ToString()`, `+`, interpolation and `Append` of a negative number take the sign from the culture. SafeSharp always uses `-`. .NET 10.0.12 on Windows lists 95 cultures with another sign, for example et (U+2212) and ar (U+061C before `-`). Until now such a difference was only visible in the output. Now a program can also see it in a `Length`. The equivalence holds in cultures that use `-`.
- **Floating-point numbers** cannot become text (until [ADR-0044](ADR-0044-floating-point-text.md)), for the reasons in ADR-0011: the shortest text needs a long algorithm, and the separator depends on the culture.
- **A string is a sequence of UTF-16 units,** as in .NET. A `char` can have any value, so a string that is created at run time can contain characters outside ASCII and half of a surrogate pair. Length, index, comparison, `+`, `Substring` and `StringBuilder` work on units and give the same result as .NET.
- **Writing such a string fails** with `character outside of ASCII`, where .NET writes bytes that depend on the console (ADR-0011). Until now, only a `char` could cause this. The whole string is checked before any of it is written, so the output before the failure does not depend on a buffer size. An interpolated string in `Console.Write` is written in pieces, so all of its pieces are checked before the first is written. This changes a program that fails today: `Console.Write($"abc{(char)233}def")` writes `abc` before it fails, and will write nothing.
- **Literals stay ASCII** (SS100). Allowing others would now be correct for everything except output; see the open questions.
- `Environment.NewLine` and `AppendLine` use the line end of the target, so their length differs between Windows and Linux, as in .NET.

### 7. `StringBuilder`
`System.Text.StringBuilder` is a class of the library, written in SafeSharp on top of a `char[]`. It is an owner like every collection (ADR-0023): assigning it moves it, and it can be `null` only as `StringBuilder?`.

| Members | Notes |
| --- | --- |
| `StringBuilder()`, `StringBuilder(int capacity)`, `StringBuilder(string? value)` | a negative capacity fails with `argument out of range` |
| `public int Length { get; set; }` | a larger value adds `'\0'`, also where longer text was before; a negative one fails with `argument out of range` |
| `public char this[int index] { get; set; }` | reading outside fails with `index out of range`, writing with `argument out of range`, because .NET throws two different exceptions |
| `Append(string?)`, `Append(char)`, `Append(bool)`, `Append` of each integer type, `Append(char value, int repeatCount)` | return the object |
| `Append(ref AppendInterpolatedStringHandler)`, `AppendLine(ref AppendInterpolatedStringHandler)` | only where the official compiler chooses them, see below |
| `AppendLine()`, `AppendLine(string?)`, `Insert(int, string?)`, `Insert(int, char)`, `Remove(int, int)`, `Clear()` | return the object |
| `public override string ToString()`, `public string ToString(int startIndex, int length)` | copy the characters |

- `Capacity`, `MaxCapacity` and `EnsureCapacity` are SS206. .NET keeps the text in pieces, and its capacity follows rules that are not documented: 8,192, 16,192, 24,192 in one test, and 24,000 after `Clear`.
- `Append(object)`, `Append(char[])`, `Append(StringBuilder)`, `Append(double)`, `AppendFormat`, `AppendJoin`, `Replace`, `Equals` and `CopyTo` are SS206.
- **Methods that return the object lend it** (ADR-0025), because their body says `return this;`. So `sb.Append("a").Append(i);` and a statement `sb.Append("a");` work without a new rule. Some forms that C# accepts are rejected, as for a class of the program. The most common ones:
  - `sb.Append(1).Append(sb.Length);` is SS202: the first call has lent `sb` exclusively. `sb.Append(1); sb.Append(sb.Length);` works.
  - `sb.Append(sb.Append(1).Length);` works, and gives what .NET gives. Until 2026-12-24 this ADR said that it is SS202. The object is only lent exclusively at the call, after its argument is evaluated, and until then it is held in its place (ADR-0014). An argument that replaces `sb` is SS202.
  - `sb = sb.Append(1);` is SS210. `sb.Append(1);` does the same.
  - `return new StringBuilder().Append(1);` is SS203. `new StringBuilder().Append(1).ToString()` works.
  - `static StringBuilder F(StringBuilder b) => b.Append(1);`, a common helper, is SS203 too, because `b` belongs to the method. With `ref StringBuilder b` it is accepted, and the method lends.
- **An interpolated string as the argument of `Append` is not a string.** The official compiler chooses the overload with a handler, which appends each part before it evaluates the next hole. With `sb` holding `xy`, `sb.Append($"a{sb.Length}b{sb.Length}")` gives `xya3b5` on .NET, not `xya2b2`. SafeSharp lowers it to one `Append` for each part, in this order, so the result is the same.
  - **The chosen overload decides, not the syntax.** A sum in which every operand is an interpolated string also becomes a handler: `sb.Append($"a{sb.Length}" + $"b{sb.Length}")` gives `xya3b5`. With an ordinary operand, `sb.Append($"a{sb.Length}" + "b" + sb.Length)`, it is a string and gives `xya2b2`. A constant interpolated string binds to `Append(string?)`.
  - An interpolated string inside a hole is an ordinary string. It is created before it is appended: `sb.Append($"a{$"b{sb.Length}c{sb.Length}"}d{sb.Length}")` gives `xyab3c3d8`.
  - The object is loaded once, before the first hole, and a hole cannot replace it (SS202). The hold that ensures this ends before each `Append` and starts again before the next hole, as ADR-0026 does for getters in compound assignments. Otherwise a hole that replaces an unrelated object would be rejected.
  - `sb!.Append($"…")` checks for `null` at the first `Append`: before the first hole if text comes first, and after it otherwise, as .NET does.
- The handler types are allowed nowhere else.

### Diagnostics
No new code.

| Code | New cases |
| --- | --- |
| SS100 | `+` or a hole with an enum, a floating-point number, an object or a struct; alignment and formats; `FormattableString`; `??` for anything but `string?`, `??=`, `?.`; strings, and structs that contain them, as type arguments, until part 4; literals outside ASCII, as today |
| SS202 | a `StringBuilder` used in an argument while a chain has lent it; a hole or later argument that replaces the `StringBuilder` or `char[]` that C# has loaded |
| SS203, SS210 | a `StringBuilder` that a call lends is returned from its temporary object, or given away |
| SS206 | every member that is not listed. For members that use the culture, the message says so |
| SS211 | a field of type `string` without a value, as today |
| SS212 | a `string?` used without a proof; `string` as the type of a struct field; `new string[n]`; an element type whose `?` changes. The message recommends a comparison, `?? ""` or a variable, as the case allows |

### Representation
**Values.** A string stays the pair of an address and a length. The address leads to the characters. In front of them, 8 bytes hold the count, as an `i64`:

~~~text
{ ptr, i32 } --> | count: i64 | characters: length x i16 |
~~~

- The count is 0 for a literal and at least 1 otherwise. A literal becomes a constant `{ i64 0, [n x i16] … }`, so LLVM can see its count.
- `null` is the pair of zeros, as for arrays. `""` has an address. So zeroed memory from `calloc` is a valid `string?`.
- The count cannot overflow: each holder needs 16 bytes of memory.
- The count is read and written with an alignment of 2. The checked heap puts the end of an object at the end of a page, so a block with an odd number of characters is not aligned to 8 bytes there. Rounding the size up would hide accesses behind the last character.

**MIR.** Strings become owners in MIR, although they are values in C#. An owner in MIR is something that must be released exactly once, and each copy of a string is that.

| MIR | Meaning |
| --- | --- |
| `String`, `Nullable(String)` | an owner of one share of the characters |
| `Share(place)` | a new rvalue: another share of the string in a place. It is how every copy of C# is lowered. A share of a `Nullable(String)` has the same type. Allowed for strings and structs that contain them, and for nothing else |
| `Copy(place)` of a string | only as an operand of an operation that reads the characters and is then done: a comparison, `Write`, `Join`. The verifier rejects it elsewhere |
| `Move`, `Replace`, `Drop` | as for every owner. `Drop` subtracts one |
| `ConstString` | an owner whose release does nothing |
| `Join(pieces)` | a new rvalue: a new string from pieces. A piece is a string, `char`, `bool` or integer, or a slice: a place with a string or `char[]`, a start and a length, which are checked at run time |
| `Repeat(char, count)` | a new rvalue for `new string(c, n)`; the count is checked |
| `NewArray(type, elements)` | a new rvalue: an array with this element type and these elements, possibly none, so that no `string[]` exists without them |
| `LineEnd` | a new operand: the line end of the target. MIR stays the same for every target (ADR-0015) |

- **Reuse of ownership analysis.** Lowering marks the end of each string variable with `storage_dead`, and drop elaboration turns this into `drop`, as for objects. A temporary share that is not moved is dropped at the end of its statement. Lowering never emits a `Move` from a string variable that the program can name, except at the end of a constructor, where the fields move into the new object and nothing can use them any more. So no use after a move can be reported. The special cases for strings in `OwnershipAnalysis.IsTracked` and in the initialization check of the MIR verifier go away.
- **Assignments.** A new string is always created in a temporary and then moved into its place. Otherwise `s = s + "b"` would release the old `s` before reading it. The value of an assignment is a second share: `a = b = "x"`, `F(b = "z")` and `switch (a = "t")` are accepted today and must stay so, but today's lowering gives no value for the assignment of an owner. `switch` keeps its string in a temporary and compares it with `Copy`.
- **The type of the temporary** for `s!` with an index or arguments is `Nullable(String)`. `NonNull` is applied at the access, after they are evaluated. Objects on the way to the string are checked where C# loads it, with `Check`, as today. The use proves something about the temporary, and about `s` only if the string is read in place.
- **The MIR verifier proves the counts.** It already checks, without the results of the analysis, that each owner is released or passed on exactly once on every path and is never used after that. With one share for each owner, this is exactly the statement that the count is right. A missing `Share` is a move that is used twice; a missing `drop` is a live owner at a return. Both are errors there.
- **Structs that contain strings** are owners in MIR too. This is computed from their fields, at any depth, by one function that the verifier, the analyses and the emitter use, and is not stored in the type: a wrong mark on a struct would let the verifier accept a `Copy` that counts nothing. `MirType.IsOwner` and `IsCopy` do not know the fields today, so every place that asks them must be reviewed in step 4. The most delicate ones are the hidden copy in `LowerReceiver` and the choice between `Assign` and `Replace`. `Share` shares every string in a struct, `Drop` releases every one. Structs without strings are copied as today.
- **Borrow analysis** needs no new rule. `Share` and `Copy` read a place, so an exclusive loan of the place forbids them, as today for a copy. The characters need no loan, because nothing changes them. A string needs no `Hold`: where C# has loaded a string before it evaluates more, lowering has already shared it into a temporary, so `s[Replace(ref s)]` reads the old string, as today. A struct needs none either, because C# uses the variable in place. `Guard`, which looks for the nearest owner in MIR, must skip both, and the verifier rejects a `Hold` of them.
- **`NullAnalysis`** treats `Nullable(String)` like other owners that can be `null`. `Share` copies what is known about a place, where a move takes it away.
- **Effects.** The inference of ADR-0009 and ADR-0025 works on C# types and still sees strings as values. Reading `this.Name` does not change the object and lends nothing. One change is needed: `MethodEffects.IsMoved` treats every array that is passed by value as moved out. It must except the array of the two constructors in 5. Otherwise `StringBuilder.ToString()`, and every method with `return new string(_buffer, 0, _length);`, would count as changing its object and could not be called through `in`.
- **Freeing.** A class with a string field needs a drop function. `ClassGroups` is unaffected, because a string owns nothing. Freeing a list of a million nodes with names still needs no stack.

**When a share is not needed.** `s.Length`, `s[i]` with an index that is evaluated without a call or assignment, and comparisons with a literal or variable read the place directly. Everything else is shared first. An optional last step turns the share for the last use of a variable into a move; the verifier checks its result like everything else.

**Trusted code** that is added:
- In the runtime: `share_text` (adds one, unless the address is `null` or the count is 0), `release_text` (subtracts one or frees), `create_text` (checks the total length and allocates), the functions that measure and append each kind of piece, and the check of a slice.
- `are_equal` changes. Today it compares lengths first, so it would call `null` and `""` equal.
- `write_text` checks all characters before it writes.
- In the emitter: the layout of literals, `Share` and `Drop` for strings, for structs and for the elements of arrays.
- `Failure.IndexOutOfRange` for the library, for the indexer of `StringBuilder`.

`StringBuilder` is not trusted: it passes the analyses of every program, and its indexes are checked. The subset has no `override` (SS100), but .NET declares `ToString()` with it. The library, and only the library, may write `public override string ToString()`. It is called directly like every other method, never through `object`. Calls of `ToString()` on `string`, numbers, `char` and `bool` are allowed by their exact signature.

**If a proof about `null` were wrong,** nothing unsafe follows. The runtime treats the pair of zeros as a text of length zero: every index fails, nothing is read, and `share_text` and `release_text` ignore it. `Unwrap` still checks, and ends the program with `unexpected null`.

**Threads.** SafeSharp has none. The count is not atomic, so strings that were created at run time could not be given to another thread as they are. Rust has the same distinction, `Rc` and `Arc`. The decision belongs to the ADR on threads: atomic counts, or a copy at the border. Only `share_text` and `release_text` would change. Literals are safe already, because nobody writes to them.

## What part 4 needs
Collections of strings and strings as keys get an ADR of their own. This is what they need from here and from ADR-0021:
- **A third kind of type argument.** ADR-0021 knows values, which are copied and need no freeing, and owners, which are moved and lent. A string is copied and needs freeing. In generic code, `T = string` moves like an owner, and `T?` is `string?`. A free slot must be cleared, so `Values.IsOwner<string>()` is `true`. But for effects and lending it counts as a value: `string s = list[0];` is a copy that borrows nothing, and assigning a slot replaces no loaded object.
- **Members.** `Contains`, `IndexOf`, `Remove(T)`, `TryPeek`, `TryGetValue` and loops over pairs can work for strings, because an element can be copied. `Sort()` cannot: `Comparer<string>.Default` uses the culture. `ToArray()` returns a `string[]`, which only `NewArray` can create here; the library needs a way to build one from a known number of elements.
- **`KeyValuePair<string, V>`** is a struct with a `string` that is not nullable. Section 4 forbids this for structs of the program. Part 4 must allow it where the pair comes from a dictionary or its constructor, and still reject `default` and arrays of such pairs.
- **Keys** compare characters, as `EqualityComparer<string>.Default` does. `string?` as a key should stay rejected: `Dictionary` throws for `null`, `HashSet` accepts it.
- **Hashing.** `GetHashCode` stays rejected: `"abc".GetHashCode()` differed between two runs of the same program on .NET 10.0.12, because its seed is random. A program can only see a hash through the order of a loop, and the order does not depend on it. An experiment confirmed this for the case that ADR-0024 had not covered. `Dictionary<string, V>` of .NET starts with a hash without a seed and changes to one with a random seed after more than 100 collisions in one place. With 400 keys that have the same hash, .NET changed at 102 entries. The order followed the rule of ADR-0024 after each of 20,000 random steps, before and after the change.
- **Chosen keys.** Text often comes from outside, so somebody can choose keys with the same hash and make a dictionary slow. ADR-0024 accepted this for numbers. For strings, this ADR recommends a hash with a random seed, such as SipHash-1-3. It is not observable. It needs one new trusted function that asks the system for random bytes, only in programs with such keys. Part 4 decides.

## Equivalent Rust programs
rustc judges verdicts, as in ADR-0021 and ADR-0026, with the order of evaluation of C# written with temporaries.

| C# | Rust |
| --- | --- |
| `string`, `string?` | `Rc<[u16]>`, `Option<Rc<[u16]>>` |
| a copy of a string: `t = s`, `F(s)`, `return _name;` | `s.clone()` |
| `a + b`, `$"{a}{i}"`, `s.Substring(i, n)` | a function that returns a new `Rc<[u16]>` |
| `s == t`, `s.Length`, `s[i]` | `s == t`, `s.len()`, `s[i]` |
| `s ?? t` | `match s { Some(x) => x, None => t }` |
| `string[]`, `string?[]` | `Box<[Rc<[u16]>]>`, `Box<[Option<Rc<[u16]>>]>` |
| a struct with a `string?` | a struct with `#[derive(Clone)]`, and `clone()` for each copy |
| `StringBuilder` | `Box<Sb>`, where `fn append(&mut self, …) -> &mut Sb` |
| `sb.Append($"a{x}b")` | three calls of `append`, with `x` evaluated between them |

Strings add almost nothing to compare: with `clone()` for each copy, no move can fail. What remains are loans of places that contain strings, and `StringBuilder`. rustc 1.92.0 agreed on four small programs written for this ADR: chains are accepted, `sb.Append(1).Append(sb.Length)` is E0502, returning the object that `Append` lends from a local one is E0515, and using a `StringBuilder` after a move is E0382.

Differences: Rust needs `clone()` in the source, C# does not. SafeSharp requires a comparison or `??` where Rust would use `match`; `unwrap()` corresponds to `!`, but only before a member.

## Alternatives
- **A copy of the characters for each assignment.** Every string would have one owner, and no count would be needed. But C# programs pass strings everywhere, and `F(name)` would allocate. A measurement in Rust 1.92.0 at `-O3` on this machine (one run, seven repetitions, the best of them): a clone of `Rc<[u16]>`, with releasing the old value, took 1 to 2 ns for every length. A clone of `Box<[u16]>` took 28 to 43 ns for 4 to 256 characters and 251 ns for 4,096. This shows the order of magnitude, not the speed of SafeSharp.
- **Strings as owners that move.** No cost at run time. But `string t = s;` would make `s` unusable, which no C# programmer expects, and programs that are accepted today would be rejected. ADR-0011 rejected it for this reason.
- **Moves, with a borrowed type for reading,** as `String` and `&str` in Rust. C# has only one type `string`. `ReadOnlySpan<char>` would be the other one, and needs references in structs (ADR-0025 leaves them for later).
- **Strings that are never freed,** or only at the end of the program. The memory of a program that reads input for a long time would grow without a limit.
- **Inferring for each string whether it is shared.** The compiler would count only where it must. This is an optimization of the decision above; without counting as the general case, some programs would have to be rejected.
- **A flag for literals in the value** instead of the count. It would save reading the count when a literal is copied, but every string would carry the flag, and structs and arrays with it. For a literal that LLVM can see, the reading disappears anyway.
- **`Substring` that shares the characters** of the longer string. It would need a third word in every string, and a short piece would keep a long text in memory. .NET copies.
- **A drop for each string in the emitter, without MIR.** Fewer changes, but nobody would verify the counts. A mistake would be a use of freed memory.
- **`string` as "possibly null" everywhere,** as .NET has it at run time. Then `new string[n]` would work as C# programmers write it, and every use would check. But accepted programs could fail with `null reference` without a `!`, which ADR-0014 excludes.
- **Structs without a default value,** so that `string` fields would be possible: `default`, `new S()` and `new S[n]` would be rejected for such a struct, and constructors checked. More convenient for structs with constructors, worse for `new S { Name = "a" }`. See the open questions.
- **`Join` in the library** instead of the runtime. The library would need a way to write into a string that is not finished. A slice of a `char[]` is enough for `StringBuilder`, but every `a + b` would then copy twice.
- **Creating the string first in `sb.Append($"…")`.** Simpler, but `sb.Length` in a hole would have another value than on .NET.

## Consequences
- Programs can build, keep and return text. `TextBuffer` in the examples is no longer needed.
- Each copy of a string that was created at run time reads and writes its count, and each variable needs a release on every path. Code with many strings gets larger. The measurements of step 7 are in [docs/benchmarks.md](../benchmarks.md).
- `s += x` in a loop takes quadratic time, as in .NET. `StringBuilder` is the remedy, as in .NET.
- A small piece of shared ownership enters the language, for a type that cannot change. docs/01 and ADR-0005 speak of owners; both need a sentence about it when this is implemented.
- Valid C# that is rejected, beyond ADR-0011: `string` in a struct; `new string[n]`; a `string?` that is used without a proof, where C# only warns; several forms of chains with `StringBuilder`, see 7; and every member that is not listed.
- Programs with negative numbers in a culture with another minus sign can differ from .NET in more ways than before, see 6.
- Classes with string fields need a drop function; until now `free` was enough.

## Invariants
- Everything that ADR-0005, ADR-0014 and ADR-0026 guarantee.
- For every string that was created at run time, the count is the number of live places that hold it. It is freed when the last of them ends, and not before.
- For every accepted program that returns, the number of allocations equals the number of frees, with strings included.
- Nothing writes to the characters of a string after it was created, or to a literal at any time.
- A program that only uses literals and constants allocates no memory for strings.
- An accepted program without `!` never ends with `null reference`.
- No accepted program can observe whether two equal strings share their characters.
- In a culture that uses `-`, every supported operation on strings gives the characters of .NET. Writing gives the same bytes or fails.

## Test coverage
To be written with the implementation. Every accepted fixture runs on .NET, natively at O0 and O3, and on the checked heap with as many frees as allocations.

**Differential fixtures,** in `tests/fixtures/differential/m7`:
- `string_concat` (every operand type and its limits, `null`, chains, `+=` on variables, fields and elements, `1 + 2 + "a"`), `string_concat_order` (operands that write output and that replace a string which was already read), `string_assignment_as_value`, `string_interpolation`, `string_substring`, `string_constructors` (the array is used and changed afterwards), `string_number_to_string`, `string_equality` (`null`, `""`, equal strings that were created separately).
- `string_shared` (copies in variables, fields, arrays, structs, parameters and results, whose sources are then replaced), `string_replaced_while_used` (`s[Replace(ref s)]`, `foreach` over a string that is replaced), `string_self_assignment`, `string_out_parameter`, `string_in_every_exit` (`return`, `break` and `continue` with live strings).
- `string_nullable` (every test, `??`, `IsNullOrEmpty`, default values of parameters), `string_array`, `string_nullable_array`, `string_switch_null`, `string_out_nullable_variable`, `string_struct` (hidden copies, `p.Name = Change(ref p)`, arrays of structs, a struct in a class, `ref` to a struct field).
- `string_non_ascii` (units above 127, half of a surrogate pair: length, comparison and `(int)s[i]`), `string_new_line`.
- `string_builder_members`, `string_builder_chain`, `string_builder_interpolation` (`sb.Length` in holes; sums of interpolated strings, with and without an ordinary operand, in parentheses and in `?:`; nested ones; a hole that replaces another object), `string_builder_read_through_in` (`ToString()` through `in`, and a class of the program that returns `new string(_buffer, 0, n)`), `string_builder_in_class`, `string_builder_length` (longer, shorter, zero, and shorter and then longer).
- `examples/m5/Calculator.cs` stays. A second version of it with strings becomes an example in `examples/m7`.

**Failing fixtures,** with output before the failure: an index and each wrong argument of `Substring`, `new string`, `Remove`, `Insert`, `ToString(int, int)`, `Length` and both accessors of `StringBuilder`; `s!.Length`; `s![F()]`, `s!.Substring(F())` and `sb!.Append($"…")` where `F` writes output; and writing a string of 300 characters whose last one is outside ASCII, alone and in an interpolated string.

**Negative fixtures,** with code and line: one for each row of the diagnostics table and for each rejected form in 3, 4, 5 and 7; one for each member with a culture that 6 names; `ReferenceEquals` and a cast to `object`; `List<S>`, `Dictionary<int, S>` and `KeyValuePair<int, S>` for a struct `S` that contains a string, also inside another struct. A Rust equivalent for those about loans of a `StringBuilder`.

**Unit tests:**
- The MIR verifier with hand-built MIR: a `Copy` of a string as an argument, a share that is not released, one released twice, a `Share` of an object, a `Share` during an exclusive loan, a struct with a string copied without `Share`, also inside another struct, a `Hold` of a string or struct, an array of `string` without elements.
- The emitted layout of literals; `share_text` and `release_text` on a literal, on `null` and on a count of 1 and 2; `create_text` with a length above the limit, without allocating it.
- The signatures of `StringBuilder`, as for every type of the library.
- `RandomMirTests` with strings, compared with a model that counts holders.
- `StackTests`: a list of a million nodes with names.

**Random tests:** `TextProgramGenerator` writes programs with strings in variables, fields, arrays and structs, which are joined, cut, compared, replaced and passed on, also by `ref` in an argument of the same expression, and with a `StringBuilder`. Each step writes lengths and texts. .NET, O0, O3 and the checked heap must agree. 40 programs in each run of the suite, 1,000 outside it. `RandomOwnershipTests` get string fields in their classes, so that rustc judges programs in which owners contain strings.

**Injected faults,** one at a time: a copy without `share_text`; a `Replace` that releases the old string before it shares the new one (`s = s`); no release on the edge of a branch; a literal with count 1; `are_equal` without the test for `null`; a sum of lengths in 32 bits; a slice without its check; a `StringBuilder` that evaluates all holes first; an element of a struct array that is not released; a struct whose hidden copy shares nothing; `IsNullOrEmpty` that proves the wrong side; a culture member in the table; `s!` that is checked before its arguments; a sum of interpolated strings that is created first; `new string(_buffer)` that counts as a move; a struct inside a struct that is taken for one without strings. The report says which ones the tests notice.

**Behaviour of .NET.** These were observed on 2026-12-22 with .NET 10.0.12 in an ordinary project, and need fixtures: the failures in 5 and 7, the order of evaluation of `+`, `+=` and holes, `null` in `+`, `Length` that adds `'\0'`, and the values of integers at their limits. Not observed: a string of exactly the largest length, because it needs 2 GB; one more character threw `OutOfMemoryException`.

**Native AOT.** None of the members uses reflection or creates code at run time, so the filter of docs/04 should not exclude any. This was not tested, because its compiler package is not approved.

**Gate** for part 3: this ADR before the implementation, and an independent adversarial review after it. Every member has a differential fixture, every rejection a negative one. The random tests agree, also in the runs of 1,000. Every existing fixture, random test and example keeps its verdict and output.

## Order of implementation
Part 3 does not need part 2 (ADR-0021): a `StringBuilder` contains a `char[]`, not a type argument. Both change `SubsetTypes`, `ProgramSymbols` and the lowering of expressions, so step 1 of this ADR should start from a `main` that has step 1 of ADR-0021.

1. **Strings as owners in MIR,** still only literals. `Share`, the restricted `Copy`, `Drop` for strings, the layout with a count, `share_text`, `release_text`, and `Join` for hand-built MIR. *Gate:* every existing test passes without a change to a fixture; programs with literals allocate nothing for strings; the verifier tests pass; the benchmarks in docs/benchmarks.md are at most 10 % slower at O3, as the median of five runs.
2. **Creating strings:** `+`, `+=`, interpolation, `Substring`, the constructors, `ToString`, `Concat`, `Equals`, `Empty`, `NewLine`, and the check before writing. Strings are in the places where they are allowed today. *Gate:* the fixtures of this step without their cases for `null`, which come with step 3, no leak on the checked heap, and a first version of the random tests.
3. **`string?`:** `null`, proofs, `??`, `IsNullOrEmpty`, fields and parameters. *Gate:* the fixtures of this step; a unit test for each thing that ends a proof.
4. **Arrays and structs with strings.** *Gate:* the fixtures of this step, and the random tests with both.
5. **`StringBuilder`** without interpolated strings, then with them. The library must find a class without type parameters, which `StandardLibrary.FindClass` does not do today, and accept `override` for `ToString()`. *Gate:* a fixture for each member; the rejected chains.
6. **Random tests in full,** runs of 1,000, and injected faults.
7. **Measuring,** against .NET and Rust with `Rc<[u16]>`: a program that joins, one that copies and one that uses a `StringBuilder`. Only if copies cost much: the last use as a move. *Gate:* the numbers are in docs/benchmarks.md, whatever they are.
8. **Review and documentation:** the adversarial review, docs/01, docs/02, docs/diagnostics.md, docs/STATUS.md, and the example.

## Open questions
Decided on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md)): characters outside ASCII, floating-point numbers as text and the members that use the culture are answered by ADR-0031, with .NET in globalization-invariant mode and UTF-8 as the reference. `Console.ReadLine` and the next members come with ADR-0033, chosen by what the flagship program uses. Threads are not planned before v0.1. The other questions stay open.

- **`string` in structs,** with structs that have no default value. Records of data often have this shape: `struct Token { string Text; int Line; }`. Until then, such a type is a class, or the field is a `string?`.
- **`new string[n]` that a loop fills.** It is common in C#. SafeSharp would have to prove that every element is assigned before the first use.
- **The next members.** `Console.ReadLine()`, which needs `string?`; then `Contains(char)`, `Contains(string)`, `IndexOf(char)`, `StartsWith(char)`, `Replace`, `Trim`, `Split` and `Join`, and `int.TryParse`. The first five ignore the culture. `Trim` needs the table of white space of Unicode, `int.TryParse` the signs of the culture.
- **Characters outside ASCII** in literals and output. Both need an encoding that is the same on every machine (ADR-0011).
- **Floating-point numbers as text,** perhaps only with `CultureInfo.InvariantCulture`.
- **Formats and alignment,** such as `{x,5}` and `{x:D4}`. They depend on the culture only for the minus sign.
- **Patterns** such as `s is { } t` and `s is "a"`, and switch expressions over strings.
- **Whether a chain on a `StringBuilder` should allow** `sb.Append(1).Append(sb.Length)`. It would need loans that begin at the call, for objects that are lent (two-phase loans, as in ADR-0021).
- **Threads,** see Representation.

## Review
An independent reviewer that did not write this ADR attacked the first draft on 2026-12-22, with programs on .NET 10.0.12 and probes of the compiler of `main` (5d22681). Each finding was checked again, with a program or in the source, and confirmed as far as that is possible for a design. The findings and what changed:
1. A sum of interpolated strings as the argument of `Append` also becomes a handler, so the draft would have given `xya2b2` instead of `xya3b5`. The chosen overload now decides; nested interpolated strings are described (7).
2. `s![F()]` checks for `null` after `F` on .NET. The draft did not say so, and an implementation could have failed too early (3, Representation).
3. The inference of effects would have treated `new string(_buffer)` as moving the array out of its object. It needs an exception (Representation).
4. A mark in the type of structs with strings could have been wrong without anybody noticing. The property is now computed from the fields, also by the verifier.
5. The draft said that C# prevents structs with strings as type arguments. This is false for `List<S>`. They are now rejected explicitly (4).
6. `StringBuilder.ToString()` needs `override`, which the subset rejects. The library may use it for this method (Representation).
7. One hold during all holes would have conflicted with the calls of `Append` between them. It now ends before each call (7).
8. Structs as owners in MIR would have changed what `Guard` holds, and rejected programs without a reason. Strings and structs are skipped.
9. Assignments used as values, accepted today, would have failed with an internal error. They are now covered, and new strings go through a temporary.
10. `out string` with a variable of type `string?` was not decided. It is allowed (3).
11. `switch` over `string?` and `case null` were not decided. Both are allowed without a proof (3).
12. More than three forms of `StringBuilder` chains are rejected. The list names two more, and no longer claims to be complete (7).
13. Checking a string before writing did not cover interpolated strings in `Console.Write`. All pieces are now checked first (6).
14. `NewArray` had no element type; constructors do move their fields; a shorter and then longer `StringBuilder` could have shown old characters; faults to inject were missing for findings 1 to 4. All are corrected.

The reviewer tried to break these and could not: the order of evaluation of `+`, `+=` and holes; the exceptions of `Substring`, the constructors and `StringBuilder`; the claims about culture and identity; the proof of counts by the verifier for plain strings, also at joins, loops and early returns; reading places directly; `out` and `ref`; `null` as a text of length zero; the absence of cycles and of an overflow of the count. The reviewer did not check the measurement in Rust, the experiment with dictionaries, the capacities, the largest length or the statement about Native AOT. The corrections themselves were not reviewed again by somebody else.
