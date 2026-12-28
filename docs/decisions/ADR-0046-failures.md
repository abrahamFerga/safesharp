# ADR-0046: Failures: checked arithmetic, `throw`, and the place of a failure

Status: accepted under the owner's delegated authority of 2026-12-28. Package L4 of [the plan for v0.2](../plan-v0.2.md). Extends [ADR-0007](ADR-0007-arrays.md).

## Context
Rust finds an overflow in a debug build or with `checked_add`, ends a program with `panic!("...")` and says in which file and line it failed. SafeSharp had none of these.

## Decision
### `checked`
- `checked(...)`, `checked { }`, `unchecked(...)` and `unchecked { }` mean what C# says: the nearest one around an operation in the same method decides, and without one nothing is checked. It does not reach into methods that are called.
- MIR has separate operators, `AddChecked`, `SubtractChecked`, `MultiplyChecked` and `NegateChecked`, and `Convert` has a flag. The alternative, comparisons in the frontend, would hide from the backend what the instruction is; LLVM has intrinsics for exactly these. The verifier accepts them for integers only; for `Convert` the target must be an integer.
- A failure is `arithmetic overflow`, status 134, where .NET throws an `OverflowException`. `int.MinValue / -1` was this failure before, checked or not, and stays it.
- `++`, `--` and compound assignments also check the conversion back to a small type, also after a shift. Conversions of floating-point numbers fail for NaN and if the truncated number does not fit. Conversions to a floating-point type never fail.
- An implicit conversion of the result of `unchecked(...)` belongs to the outer context: in `checked { b += unchecked((byte)(300 + o)); }`, the addition and the conversion back to `byte` are checked. Roslyn gives such a conversion the syntax of its operand, so for it the flag of Roslyn decides, and for everything else the syntax, because Roslyn does not mark `<<=`.
- User-defined `checked` operators stay rejected.

### `throw`
- `throw new X()` and `throw new X("message")`, as a statement and as an expression, end the program: `catch` does not exist, so in .NET it would end there too. X is one of a short list of exceptions of .NET (docs/library.md). The message can be any `string` or `string?`.
- The text is that of .NET in the invariant culture: without a message, or if it is `null`, the standard one of the exception, such as `Operation is not valid due to the current state of the object.`; for an empty message only the type; and `(Parameter 'x')` only if the name is neither `null` nor empty. The compiler has a table of the standard messages, which a test compares with .NET. If only the running program knows whether a text is `null` or empty, a method of the library (`Pieces.Thrown`) puts the line together.
- What .NET prints first is `Unhandled exception. X: message`; the native program writes `safesharp: file:line: X: message` and ends with status 134. Nothing after it runs, also no `Dispose` of an open `using` block ([ADR-0058](ADR-0058-own-disposables.md)), and nothing is freed, as for every failure. So an exception is never an object: it exists only between `throw` and the end.
- `throw;`, `throw e;`, an exception as a variable, inner exceptions and exceptions of the program are rejected with that explanation.
- MIR: the text is written with `Write` to standard error, and the block ends with `Fail(Thrown)`, which writes nothing more. No new terminator.
- `Environment.FailFast` is left out: it would be a second way to do the same.

### `Debug.Assert`
Accepted and left out of the program with its arguments, as C# does without the symbol `DEBUG`, which is how the managed half of the contract is compiled (docs/03-verification.md). The arguments are still checked by both compilers. An assertion that stays is `if (!condition) throw new InvalidOperationException("...")`.

### The place
- `safesharp: Program.cs:12: index out of range`. The path is relative to the folder that all files of the program have in common, with `/` on every system, so the same source gives the same program wherever it is built, and no path of the machine is in it.
- A failure in a method of the library names the line of the program that called it, as Rust does with `#[track_caller]`: methods of the library get a hidden last parameter with the place, and pass it on.
- Failures without a line of the program have no place: memory for an object, or for a string that is joined from others, input and output of the console that fail, a path with a character that cannot be in it, threads that do not start, and random numbers of the system. An array and a repeated character name theirs.
- A control character in the name of a file, such as a line break on Linux, is written as `?`, so that a message stays one line.
- A build option leaves the places out: `--no-locations`. It removes the paths and lines of the messages, and nothing else. The symbol table of a Linux executable still has the names of the methods and their types and the name of the main file without its folder; `strip` removes them.
- In MIR, the program has the list of its files with their short names, a method of the library is marked (never the entry point, and always a method whose code is in the runtime; the verifier checks both), and `Fail` has a span like the other statements. MirFile has version 2 for that and for ADR-0051. The constants `@place.N` hold the text; each line is there once.
- Cost: measured on Linux with `--opt 3` against the compiler before this change, on a computer that other work used at the same time. A small program grows by 0.5 to 0.7 KB, the JSON tool from 22.5 to 24.7 KB (23.1 KB without places), and the middle end in SafeSharp has 783 KB, 720 KB without places. No difference in time was larger than 2 %, which is within the noise of that computer. So places are on by default.
