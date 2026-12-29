# ADR-0031: The environment contract: invariant globalization and UTF-8

Status: accepted on 2026-12-24 by the session that implements WP-09, under the authority of [ADR-0029](ADR-0029-decisions-and-direction.md), which decided the direction (section "The direction", 6). Replaces what [ADR-0011](ADR-0011-text-and-console.md) says under "Limits of the equivalence" about the minus sign and characters outside ASCII, its rule that literals are ASCII, and section 6 of [ADR-0027](ADR-0027-runtime-strings.md) and the rule of [ADR-0033](ADR-0033-collections-of-strings.md) that such a character ends the program.

## Context
What a .NET program writes depends on its environment: the culture decides about the minus sign, and the console about the bytes of a character. SafeSharp had no reference for that, so a native program failed for every character outside ASCII. The flagship reads and writes JSON, which is UTF-8.

## Measured
.NET 11.0.1 on Linux x64, 2026-12-24, standard input and output redirected, with `InvariantGlobalization`:

**The encoding.** `Console.InputEncoding` and `OutputEncoding` are UTF-8 without `LANG` and `LC_ALL`, with `C`, `POSIX` and `en_US.UTF-8`; with `en_US.ISO-8859-1`, they are ISO-8859-1. On Windows, .NET takes the code pages of the console, which is known and was not measured here.

**Cultures.** `new CultureInfo("sv-SE")` throws `CultureNotFoundException`. Every program has the invariant culture, and `-5` is `-5`.

**Writing.** Each surrogate pair is 4 bytes. The encoder remembers a high surrogate at the end of a call:

| Calls | Bytes |
| --- | --- |
| `Write('\ud83d'); Write('\ude00');` | `f0 9f 98 80` |
| `Write('\ud83d'); Write("x\ude00y");` | `ef bf bd` `78` `ef bf bd` `79` |
| `Write('\ud83d'); WriteLine();` | `ef bf bd` `0a` |
| `Write('\ud83d'); Write(""); Write('\ude00');` | `f0 9f 98 80` |
| `Write('\ud83d'); Write(5);` | `ef bf bd` `35` |
| `Write("a\ud83d");` and the end of the program | `61` |

**Reading.** `Read` and `ReadLine` give UTF-16 units, so a character of 4 bytes takes two calls of `Read`. A byte order mark is U+FEFF, an ordinary character. Bytes that are not UTF-8 become U+FFFD, one for each longest start of a valid sequence:

| Bytes | Characters |
| --- | --- |
| `ff c3 a9` | FFFD E9 |
| `e2 82 41` | FFFD 41 |
| `f0 9f 98` and the end | FFFD |
| `c0 80` | FFFD FFFD |
| `ed a0 80` (a surrogate) | FFFD FFFD FFFD |
| `f4 90 80 80` (above U+10FFFF) | FFFD four times |
| `e2 c3 a9` | FFFD E9 |

## Decision
1. **The reference is .NET in globalization-invariant mode with UTF-8 as the encoding of the console's input and output.** A program that should behave the same on both targets is built with `<InvariantGlobalization>true</InvariantGlobalization>`, and runs on Windows in a console with code page 65001 (`chcp 65001`), or sets nothing on Linux, where UTF-8 is the default.
2. **Native programs always write and read UTF-8,** whatever the environment says. They behave as in "Measured", also for a high surrogate between two calls and at the end of the program. Nothing about text ends a program any more, so the message `character outside of ASCII` is gone.
3. **On a Windows console,** the native program does not change the code page, because that would stay changed after its end. In a console with another code page, text outside ASCII is shown wrongly, as it would be by every program that writes UTF-8.
4. **Literals** can have every character, also halves of surrogate pairs, written as `\ud83d`.
5. **Members that use the culture** are possible now, because they have one meaning. None is added: neither the flagship nor an accepted ADR needs one. Floating-point numbers as text are not added for the same reason.

   *Note of 2026-12-28:* [ADR-0043](ADR-0043-text-numbers-and-bits.md) and [ADR-0044](ADR-0044-floating-point-text.md) have added both. Since `dotnet new console` does not set the property of point 1, the compiler warns (SS104) if a program depends on it and the project does not set it.
6. Messages of failures stay ASCII.

## Implementation
- `encode_character` in `LlvmRuntime` gives the bytes of one UTF-16 unit, at most 6: the replacement of a remembered high surrogate, and those of the unit. A global variable has the remembered one. `write_bytes` is only used after it is settled: numbers, `bool` and line ends write the replacement first.
- `read_input` decodes one character, looking at each following byte before it takes it, so a byte that does not belong to the sequence is read again. It keeps the second half of a surrogate pair for the next call.
- `peek_input` still looks at one byte. Its only use is after `\r`, where nothing is remembered, and `\n` is one byte.
- The analysis, the verifiers and MIR do not change, but the text of MIR now shows halves of pairs, which the JSON encoder refuses.
- The managed side of the tests runs in invariant mode, in a host that sets both encodings to UTF-8. On Windows, that changes the code page of the console that the tests run in.

## Alternatives
- Taking the encoding from the environment, as .NET does: other bytes on each machine, tables for each encoding, and no benefit for files and pipes.
- Failing for halves of pairs: .NET does not, and a program that writes a `char[]` one by one needs them.
- `WriteConsoleW` for a console on Windows, as Rust does: right on every code page, but a second way to write that no redirected test covers. It can be added later without a change of this contract.

## Invariants
- For every input and every sequence of writes, the bytes are those of the reference.
- The runtime reads and writes no byte outside its buffers, for every input.

## Test coverage
- `TextTests`: every UTF-16 unit alone, all orders of halves and other characters over several calls, texts around the size of the buffer; every sequence of one and two bytes, and random sequences of the bytes where the rules change, also at the border of the input buffer. Both are compared with .NET.
- Differential fixtures with literals and input outside ASCII, and the cases of the flagship, which has text outside ASCII and byte order marks.
- `WindowsRuntimeOnLinuxTests` runs the Windows version of the runtime.

## Open questions
- `WriteConsoleW`, see above.
- On a terminal, .NET on Linux decodes keys itself. Not compared.
