# The flagship of v0.1: a JSON formatter

A tool that reads one JSON value from the standard input and writes it formatted, or says where and why the input is not JSON. It is ordinary C# 15 of several files, written before SafeSharp can compile it (WP-17a in [docs/DIRECTION.md](../../docs/DIRECTION.md)). It runs on .NET only today. What SafeSharp still rejects in it is in [DIAGNOSTICS.md](DIAGNOSTICS.md).

~~~bash
dotnet run --project examples/v01/JsonFormat < data.json
examples/v01/compare.sh        # builds it and compares every case in cases/
~~~

| Path | What it is |
| --- | --- |
| `JsonFormat/` | The program. |
| `SafeSharp.Core/` | A stand-in for the library of [ADR-0028](../../docs/decisions/ADR-0028-error-handling.md) with `Result<T, E>` and `Option<T>`. WP-15 replaces it. Not part of the program. |
| `cases/valid`, `cases/invalid` | Inputs (`.json`) and what the tool writes for them (`.expected`). |
| `compare.sh` | Runs the cases. With a command as its arguments, it runs that build of the tool instead of the one for .NET. |
| `check-today.sh`, `today/` | Reproduce DIAGNOSTICS.md. |

The projects are not in `SafeSharp.slnx`, like all other examples. Their build output goes to `artifacts/v01`.

## Exit codes
| Code | Meaning | Standard output |
| --- | --- | --- |
| 0 | The input is valid JSON. | The formatted value and a line end. |
| 1 | The input is not valid JSON, or is nested too deeply. | One line, `error: line L, column C: reason`, and nothing else. |

Nothing is written before the whole input was read, so an error never follows half of the output. Errors go to the standard output, because no accepted ADR has a standard error for programs. A program that fails for other reasons, such as missing memory, ends as every program does (docs/diagnostics.md).

## The format
- Two spaces for each level. Every member of an object and every item of an array has a line of its own.
- An array stays on one line if it has only scalars (strings, numbers, `true`, `false`, `null`) and its line, without a comma behind the array, has at most 80 UTF-16 units: `[1, 2, 3]`. Empty arrays and objects are `[]` and `{}`.
- Formatting the output again changes nothing.
- Line ends are those of the system: `\r\n` on Windows, `\n` on Linux.

## What it does with
- **Numbers:** the text stays as it is, also `1.50`, `-0`, `1E+5` and numbers that fit no type of C#. Only the grammar of JSON is checked, so `01`, `+1`, `.5`, `1.`, `0x10` and `NaN` are errors.
- **Escape sequences:** checked and kept: `\u0041`, `\/` and `\u00E9` do not change. Half of a surrogate pair, such as `\ud800`, is valid JSON and is kept. A character below U+0020 in a string is an error.
- **Duplicate names:** all members are kept, in their order. The tool never drops data, and RFC 8259 does not forbid them.
- **Depth:** at most 512 arrays and objects inside each other. One more is an error at its bracket. Each level is a recursive call, so without a limit an input could use up the stack.
- **Blank input:** an error, "the input ends too early". JSON needs a value.
- **An input that ends too early:** the place is behind the last character of the last line. A line end after that line does not count.
- **Trailing data:** anything but white space after the value is an error at its first character. So several values in one input, one on each line, are not supported.
- **Line ends in the input:** `\n`, `\r\n` and `\r` each end a line. White space is what JSON allows: space, tab and line ends.
- **A byte order mark** at the start is skipped and has no column.
- **Lines and columns** start at 1. A column is a UTF-16 unit, so a tab counts as 1 and most emoji as 2.
- **Comments, trailing commas and single quotes** are errors.

## Text
Text outside ASCII passes through unchanged. **Assumption, because WP-09 (ADR-0031) is not decided:** the input and the output are both UTF-8, as [ADR-0029](../../docs/decisions/ADR-0029-decisions-and-direction.md) plans, and the managed program runs in globalization-invariant mode, which `Directory.Build.props` sets. The program does not choose an encoding itself, because no accepted ADR has a member for it. Two consequences:
- On Windows, .NET uses the code page of the console, so text outside ASCII may need `chcp 65001` first. Not tried.
- Bytes that are not UTF-8 arrive as U+FFFD, and the tool writes U+FFFD. It cannot notice this. Input in UTF-16 is an error at one of its first characters.

## Choices
- **Unions are available.** SDK 11.0.101 compiles the unions of `SafeSharp.Core/Results.cs` with `LangVersion` 15.0, without `preview`, and .NET 11.0.1 runs them.
- **`Result<Token, JsonError>` and `Option<int>` are used** where the lexer can fail, because WP-15 wants the flagship to use them and WP-17 wants it unchanged. SafeSharp has no `SafeSharp.Core` yet, so the stand-in has the types and members of ADR-0028, section 2, and nothing else. The program uses `IsErr`, `IsNone`, `Unwrap`, `UnwrapErr` and the conversions from `Ok`, `Err`, `Some` and `None`.
- **The parser returns `JsonValue?`** and keeps the error in a property, because a result cannot hold an object in v0.1 (ADR-0028, section 8).
- **`in` for parameters** with objects that a method only reads: without it, the call would take the object.

## Members of .NET that it uses
| Member | Where it is planned |
| --- | --- |
| `Console.WriteLine(string)`, also with an interpolated string | exists (ADR-0011) |
| `List<T>` of objects: constructor, `Add`, `Count`, indexer | exists (ADR-0021, ADR-0023) |
| `string.Length`, indexer | exists |
| `string.Substring(int)`, `string.Substring(int, int)` | ADR-0027, WP-12 |
| `StringBuilder()`, `Length` (read), `Append(string?)`, `Append(char)`, `Append(char, int)`, `AppendLine()`, `ToString()` | ADR-0027, WP-12 |
| `Console.ReadLine()` | WP-13 (ADR-0033, section 1; accepted since 2026-12-24) |

`Console.ReadLine` is the only member that this program adds to what accepted ADRs already list. It needs no further member of `string`.
