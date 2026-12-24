# What SafeSharp rejected in the flagship at first

**Since 2026-12-24 it accepts the flagship.** WP-12 to WP-15 and WP-08 brought what sections 1a, 1b and 2 to 5 list. For section 1c, the program changed: `Items`, `Members` and `Value` are `readonly` fields, which can be passed with `in`; letting `{ get; }` properties lend would change the meaning of accepted programs. The script and the stand-ins that this list was made with are in the history (138b448 and the commits after it). The rest of this file is as it was written.

Measured on 2026-12-24 at 138b448 with SDK 11.0.101 on Linux x64. `safesharp check` reports 32 errors, and 4 more behind them. This is a snapshot; when the language grows, run the script again.

## How the list was made
~~~bash
dotnet build src/SafeSharp.Cli/SafeSharp.Cli.csproj -m:2
examples/v01/check-today.sh src/SafeSharp.Cli/bin/Debug/net11.0/safesharp.dll
~~~

- **Several files.** `check` takes one file ("exactly one source file is supported", exit code 2). The script joins the files of `JsonFormat/` and the stand-in for `SafeSharp.Core` into one file and prints the places in the original files. All `using` lines move to line 1, and `namespace N;` becomes `namespace N { … }`; nothing else changes. The compiler was not changed.
- **Three rounds.** The checks run one after the other, and a later one does not run after an error. So one run does not show everything.
  1. The flagship as it is: 32 errors.
  2. With stand-ins for all that round 1 rejects (`today/1-stand-ins.patch`): `if` and `switch` statements for patterns and `switch` expressions, structs for the two unions, a class of the program with the same shape for `StringBuilder`, and methods that return literals for `Substring` and `ReadLine`. 4 errors, about ownership.
  3. With `=> _field` in place of three `{ get; }` properties too (`today/2-properties.patch`): no error.
- **What this does not show.** SafeSharp reports only the outermost rejected syntax, so what is inside it is listed below under "Not reported". Round 3 says that the ownership of the rest passes today's rules with stand-ins. It does not say that the real `StringBuilder`, strings and unions will pass.

## 1. No package plans this
These would still reject the flagship after every package of v0.1. They need a decision: a package, or a change of the flagship.

### 1a. Patterns that are not type patterns: 8 errors
~~~
JsonFormat/Lexer.cs(85,62): error SS100: not supported: C# syntax 'OrPattern'
JsonFormat/Lexer.cs(146,18): error SS100: not supported: C# syntax 'OrPattern'
JsonFormat/Lexer.cs(158,30): error SS100: not supported: C# syntax 'ParenthesizedPattern'
JsonFormat/Lexer.cs(191,24): error SS100: not supported: C# syntax 'OrPattern'
JsonFormat/Lexer.cs(193,36): error SS100: not supported: C# syntax 'OrPattern'
JsonFormat/Lexer.cs(207,27): error SS100: not supported: C# syntax 'OrPattern'
JsonFormat/Lexer.cs(212,57): error SS100: not supported: C# syntax 'OrPattern'
JsonFormat/Lexer.cs(219,29): error SS100: not supported: C# syntax 'AndPattern'
~~~
`c is ' ' or '\t'`, `c is >= '0' and <= '9'` and, for a string, `word is "true" or "false" or "null"`. ADR-0020, section 2, rejects constant and relational patterns, `and` and `or` in phase 1. ADR-0029 says that constant patterns follow after it, without a package. ADR-0027 leaves `s is "a"` open. Only the language needs work here: these are comparisons.

Not reported, because it is inside: relational patterns and constant patterns. Each is SS100 in a program of its own.

### 1b. `switch` expressions over a `char` and an enum: 2 errors
~~~
JsonFormat/JsonError.cs(49,30): error SS100: not supported: C# syntax 'SwitchExpression'
JsonFormat/Lexer.cs(59,16): error SS100: not supported: C# syntax 'SwitchExpression'
~~~
WP-14 brings `switch` expressions, but ADR-0020, section 2, allows them only over a union. Both have a `_` arm, so nothing can stay unmatched. The one in the lexer also needs the patterns of 1a.

### 1c. Reading a `{ get; }` property with an object into a variable: 4 errors, in round 2
~~~
JsonFormat/Writer.cs(20,21): error SS209: 'value.Items' cannot be moved from here, because 'value' is a shared reference; use 'ref' instead of 'in' or 'ref readonly'
JsonFormat/Writer.cs(21,23): error SS209: 'value.Members' cannot be moved from here, because 'value' is a shared reference; use 'ref' instead of 'in' or 'ref readonly'
JsonFormat/Writer.cs(73,26): error SS209: 'members' cannot be changed here, because 'members' is a shared reference; use 'ref' instead of 'in' or 'ref readonly'
JsonFormat/Writer.cs(75,25): error SS210: 'member.Value' cannot be moved, because the place that owns the object would be left without one; borrow it instead, or declare the place as nullable
~~~
`var items = value.Items;` **moves** the object if `Items` is `{ get; }`, and **lends** it if `Items` is `=> _items`. In C# the two are the same for the caller, and the first is what programmers write. The third error follows from the fourth.

- ADR-0025 treats a property with a field of its own like the field, and reading a field into a variable moves (ADR-0014). docs/01, M8, says that a "property without `set`" lends, without this exception.
- Nothing else in C# gives the object away here: `in value.Items` is an error of the official compiler for a property (CS8156), so a variable is the only way to pass it on.
- Letting `{ get; }` lend would change verdicts. Today `var v = box.Value; Take(v);` is accepted for `public Item? Value { get; }` and takes the object.
- Using the property in place works today: `value.Items.Count`, `foreach (var item in value.Items)`.

If neither is wanted, the flagship can use `public readonly` fields and `in value.Items`, as `examples/m7/Workshop.cs` has such fields. That passes today.

## 2. WP-12, strings created at run time (ADR-0027): 19 errors
**`string?`** (3), section 3:
~~~
JsonFormat/JsonValue.cs(24,12): error SS100: not supported: type 'string?'; only a class, an array or a type parameter without a constraint can be nullable
JsonFormat/Lexer.cs(95,13): the same
JsonFormat/Writer.cs(89,13): the same
~~~
**`??`** (1), section 3:
~~~
JsonFormat/Lexer.cs(45,17): error SS100: not supported: C# syntax 'CoalesceExpression'
~~~
**`Substring`** (3), section 5:
~~~
JsonFormat/Lexer.cs(48,21): error SS206: 'string.Substring(int)' is not one of the members of the .NET library that SafeSharp supports
JsonFormat/Lexer.cs(77,16): error SS206: 'string.Substring(int, int)' …
JsonFormat/Lexer.cs(212,16): error SS206: 'string.Substring(int, int)' …
~~~
**`StringBuilder`** (12), section 7, all SS206 in `JsonFormat/Writer.cs`:

| Member | Places |
| --- | --- |
| `ToString()` | (17,27) |
| `Append(string?)` | (33,13), (44,17), (66,13), (75,13) |
| `Append(char)` | (41,13), (47,13), (107,9), (115,13), (125,9) |
| `AppendLine()` | (130,9) |
| `Append(char, int)` | (132,9) |

Not reported, because it is inside a rejected `switch` expression: the interpolated string in `JsonError.cs`, line 65, which is a value and not an argument of `Console.WriteLine`. Section 5 of ADR-0027 plans it. It is SS100 in a program of its own.

## 3. WP-13, the next members (ADR-0033, not written): 1 error
~~~
JsonFormat/Lexer.cs(95,28): error SS206: 'System.Console.ReadLine()' is not one of the members of the .NET library that SafeSharp supports
~~~
Not reported: the call in line 45, inside `??`.

## 4. WP-14, unions of values (ADR-0020), and WP-15, `SafeSharp.Core` (ADR-0028): 2 errors
~~~
SafeSharp.Core/Results.cs(10,1): error SS100: not supported: C# syntax 'UnionDeclaration'
SafeSharp.Core/Results.cs(24,1): error SS100: not supported: C# syntax 'UnionDeclaration'
~~~
Both are in the stand-in, not in the program. The type patterns and `throw` in its bodies are not reported; `throw` is there only because the stand-in cannot use the library's `Failure`. The program itself needs the union conversions and the members named in README.md.

## 5. No diagnostic, but needed
- **WP-08, more than one file:** exit code 2, see above.
- **WP-15, the reference library:** `check` must find `SafeSharp.Core` for `using SafeSharp;`.
- **WP-09, the environment contract:** when this list was made, `check` accepted text outside ASCII at run time, but a native program ended with `character outside of ASCII` when it read or wrote it. The six cases with bytes outside ASCII, three of them with a byte order mark, needed WP-09, and pass since 2026-12-24.
- **WP-10, buffered output:** not needed. The program writes its output with one call.

## 6. What the program would have, if v0.1 had it
Left out because of the rules for v0.1, so `check` cannot report it. The first two have no package.
- **`Console.Error`.** A tool should write errors to the standard error, so that `format < a > b` does not put the message into `b`. The exit code is the only signal today. In a program of its own: SS206.
- **Arguments,** `Main(string[] args)`, for example for the width of the indent. In a program of its own: SS101.
- **The text of a token inside `Token`.** A type argument of `Result<T, E>` must be `unmanaged`, so `Token` can have no string. It has its length, and `Lexer.TextOf` creates the text.
- **`Result<JsonValue, JsonError>`** and a union for the three kinds of `JsonValue`: unions with owners, after v0.1 (ADR-0030).
- **`readonly record struct`** for `Position`, `Token` and `JsonError`: it implements an interface.

## 7. What v0.1 plans and the flagship does not use
Rule in docs/DIRECTION.md: what neither the flagship nor an accepted ADR needs is not added.
- Strings as type arguments, elements and keys: `List<string>`, `Dictionary<string, V>`, `HashSet<string>` (the larger part of WP-13). The names of members are in objects, and duplicate names are kept, so nothing is looked up.
- Of ADR-0027: `+` and `+=` with strings, arrays of strings, strings in structs, `IsNullOrEmpty`, `ToString()` of numbers, `Insert`, `Remove` and `Clear`.
- `switch` with type patterns over a result. The program asks with `IsErr` and `IsNone`.
