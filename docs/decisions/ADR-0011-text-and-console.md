# ADR-0011: Strings, the console and other methods of .NET

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16. Implements M5.

## Context
Until M4, a program could only return an `int`. Realistic programs read and write text. .NET's `string` is a class with a large API, and its formatting depends on the culture and the encoding of the console.

## Decision
### Strings
- `string` is a value that can be copied freely. It is never `null`, and nothing can change it. Every string in a program is a literal, so nothing has to be freed.
- `s.Length`, `s[i]` with a checked index, `==`, `!=`, `foreach` and `switch`.
- Literals can only contain ASCII characters. They are stored as UTF-16, so `Length` and `s[i]` are the same as on .NET.
- A string field of a class needs a value from its initializer or every constructor (SS211). Structs and arrays cannot contain strings, because their default value would be `null`.
- Rejected: concatenation, every method of `string`, and everything else that creates a string at run time. It would need shared ownership or a copy for each assignment.

### Methods of .NET
Only these methods can be called (SS206 for any other). Each is identified by its exact signature.

| Method | Contract |
| --- | --- |
| `Console.Write(x)`, `Console.WriteLine(x)` with a `string`, `char`, `bool`, `int`, `uint`, `long` or `ulong`; `Console.WriteLine()` | Writes the same bytes as .NET. A line ends with .NET's `Environment.NewLine` of the target: `\r\n` on Windows and `\n` on Linux ([ADR-0015](ADR-0015-linux-x64-target.md)). |
| `Console.Read()` | The next character of the input, or -1 at its end. |
| `Math.Sqrt(double)` | Correctly rounded, as IEEE 754 requires. |

- An interpolated string can only be the argument of `Write` or `WriteLine`. It can contain the same types as above and the smaller integers, without alignment or format. All values are evaluated before anything is written.
- Floating-point numbers cannot be written. The shortest text that gives the same number back needs a long algorithm, and the decimal separator depends on the culture. `examples/m5/Particles.cs` writes scaled integers instead.

### Limits of the equivalence
- Negative numbers are written with `-`. .NET takes the minus sign from the culture, and a few cultures use another one.
- Writing a `char` outside of ASCII, or reading a byte outside of ASCII, ends the native program with `character outside of ASCII` and the status of [ADR-0007](ADR-0007-arrays.md). What .NET does depends on the code page of the console: with code page 437, it writes `é` as the byte 82 and reads the byte E9 as `Θ`. No result would be right on every machine, so the program fails instead of continuing with another character.
- The native program writes directly, without a buffer. On Linux, [ADR-0019](ADR-0019-errors-of-reading-and-writing.md) replaces the rest of this item: an error of reading or writing, except a closed pipe, ends the program with a message and 134, as .NET ends with an exception and 134. On Windows, until ADR-0019 is implemented there, the native program ignores errors of the operating system, and an error of reading counts as the end of the input. .NET on Windows ignores most errors of writing; that was not checked again.

### Representation
- A string is a pair of a pointer to constant UTF-16 data and a length.
- The runtime functions are LLVM IR in `LlvmRuntime`. On Windows they call `_read` and `_write` of the C runtime in binary mode. On Linux they call `read` and `write` of glibc, ignore SIGPIPE, and wait with `poll` if the output is non-blocking and full (ADR-0015). On Linux an error of the system ends the program, see ADR-0019. They belong to the trusted code. A program only contains the ones that it uses.

## Alternatives
- Strings as owners: `string s = t;` would be a move, although every C# programmer expects a copy.
- UTF-8 strings: docs/01 forbids pretending that a C# string is UTF-8.
- Accepting non-ASCII literals and writing them as UTF-8: .NET would write other bytes, depending on the console.
- Replacing characters outside of ASCII by `?`: an earlier version of M5 did this. The independent review rejected it, because it changes the meaning of a program without a message.

## Consequences
- Programs build text in a `char[]` or in a class of their own, as `TextBuffer` in `examples/m5/Calculator.cs`.
- Output is slower than with a buffer, because every call goes to the operating system.

## Invariants
- In a culture that uses `-`, a native program either writes the same bytes as .NET or fails.

## Test coverage
`TextTests` for characters outside of ASCII, differential fixtures with input and output, `GateTests` with the examples in `examples/m5`, and `RandomProgramTests`, which write values of every type.

## Open questions
- Strings that are created at run time.
- Writing floating-point numbers with the invariant culture.
- Buffered output.
- Text outside of ASCII. It needs an encoding that both targets use on every machine, such as UTF-8.
