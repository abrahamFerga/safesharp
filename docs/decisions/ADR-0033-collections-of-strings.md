# ADR-0033: `Console.ReadLine`, and collections of strings

Status: section 1 decided and implemented on 2026-12-24, under the authority that the owner delegated on 2026-12-16. Section 2 is open: it lists what has to be decided, and nothing of it is implemented. It is WP-13 in docs/DIRECTION.md. Extends [ADR-0011](ADR-0011-text-and-console.md), [ADR-0023](ADR-0023-library.md) and [ADR-0027](ADR-0027-runtime-strings.md).

## Context
WP-13 has two parts: the members that the flagship of v0.1 uses, and strings as type arguments and keys. A search of `examples/v01` on 2026-12-24 found only one member that is missing, `Console.ReadLine()`. The flagship uses `Length`, `Substring` and the indexer of `string`, which exist, and no collection of strings. So `ReadLine` comes first and alone.

## 1. `Console.ReadLine()`
Measured with .NET 11.0.101 on Linux, input from a pipe or a file:

| Input | Calls | Results |
| --- | --- | --- |
| nothing | `ReadLine`, `ReadLine`, `Read` | `null`, `null`, -1 |
| `a` | `ReadLine`, `ReadLine` | `"a"`, `null` |
| `a\n` | `ReadLine`, `ReadLine` | `"a"`, `null` |
| `a\r\nb`, `a\rb`, `a\nb` | `ReadLine`, `ReadLine`, `ReadLine` | `"a"`, `"b"`, `null` |
| `\r\r\n\n` | four times `ReadLine` | `""`, `""`, `""`, `null` |
| `a\r\nb` | `ReadLine`, `Read` | `"a"`, `b` |
| `a\r\nb` | `Read`, `Read`, `ReadLine`, `ReadLine` | `a`, `\r`, `""`, `"b"` |
| `x\r`, a pause, `\ny` | `ReadLine`, `Read` | `"x"`, `y`; `ReadLine` returns only after the pause |
| `a\0b`, form feed, vertical tab, U+001A | `ReadLine` | part of the line |

Decision:
- `static string? ReadLine()` is supported. A line ends with `\n`, `\r` or `\r\n`, on every host. `null` means that the input was at its end before the call.
- After `\r`, the next byte is looked at and taken only if it is `\n`. This can wait for the next piece of a pipe, as on .NET.
- The result is `string?`, so a program has to prove that it is not `null` (ADR-0027, section 3).
- A character outside ASCII that is read ends the program, as in `Console.Read` (ADR-0011), until ADR-0031 decides about the encoding (since 2026-12-24: input is UTF-8, and nothing ends the program). One that is only looked at after `\r` does not.
- `ReadLine` counts as a method that can replace a `char[]` of its caller, as every method that fills a collection of its own (ADR-0014). `a[0] = ReadLine()...` with a `char[]` that the statement has loaded can therefore be SS202, although it is safe.
- The line has no limit but the memory and the longest string.

Representation: `ReadLine` is a method of the library in the subset, on `StringBuilder`. MIR's `ReadInput` has a second form that leaves the byte where it is, which only the library can use. In the runtime, filling the buffer is a function of its own, `fill_input`, for each host; `read_input` and `peek_input` are the same for both. A program that uses only the other supported members of `Console` does not load the library.

**A terminal as the input differs in rare cases.** The independent review measured it on Linux: typed lines and Ctrl-D on an empty line are the same. After text without Enter, Ctrl-D gives .NET the end of the line (`ab`, Ctrl-D, `cd`, Enter: `"ab"`, `"cd"`), and the native program goes on in the same line (`"abcd"`). .NET reads a terminal with a reader of its own (`StdInReader`). `Console.Read` already differed in the same way. This is a known limit; a console of Windows was not tried.

### Test coverage
- A differential fixture with every form of line end, empty lines, control characters, `Read` and `ReadLine` mixed, and a last line without an end; lines longer than the buffer of 4,096 bytes, with the line end on each side of its border.
- A pipe whose writer pauses between `\r` and `\n`.
- A byte outside ASCII after `\r`: no failure if it is not read, a failure if it is.
- The line end without a proof of the result is SS212.
- The text of the runtime functions, and the functions of Windows on Linux, with a line end before the end of the input.

### Reading all lines
`for (string? line = Console.ReadLine(); line != null; line = Console.ReadLine())` is accepted. The common `while ((line = Console.ReadLine()) != null)` is SS212 at the first use of `line`, because an assignment inside a comparison proves nothing (ADR-0014).

## 2. Open: strings as type arguments and keys
ADR-0027, "What part 4 needs", has the requirements. To be decided here, each with measurements on .NET, before anything of it is implemented:
1. The third kind of type argument, which copies but needs freeing, in the placeholder check, in effects and in lending.
2. `ToArray()` and other places where the library creates arrays of elements that cannot be `null`.
3. `KeyValuePair<string, V>`, a struct with a string that cannot be `null`.
4. Which members compare strings, and that `Sort()` stays rejected.
5. Keys: comparison, the hash with a random seed and its source of random bytes on both hosts, and `string?` as a key.

## Alternatives
- **`ReadLine` in the runtime, in LLVM IR.** It would need a growing buffer and an allocation there: more trusted code for something that the subset can say.
- **A flag "skip the next `\n`"** in place of looking ahead. `Read` after `ReadLine` would then have to know about it, and a pause would not make the program wait. .NET waits.
- **Supporting only `\n`.** Files from Windows would then have a `\r` at the end of each line, unlike on .NET.
