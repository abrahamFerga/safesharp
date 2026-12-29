# ADR-0041: The middle end in SafeSharp

Status: accepted on 2026-12-24 under the authority that the owner delegated on 2026-12-16. Implemented; the table under "Steps" has the parts.

## Context
Stage 2 of [ADR-0004](ADR-0004-self-hosting.md) is a middle end written in the subset: it reads MIR, checks it, and writes LLVM IR. It was planned after interfaces and the API, which exist now. ADR-0004 left three questions open until this stage starts: the format of the MIR file, who starts the LLVM tools, and how to check a checker that checks itself. The trial of 2026-12-23 ported one analysis and needed collections of objects and strings that are created at run time; the language has both since.

## Decision
### What it is for
- The middle end in SafeSharp is a second implementation and the largest program in the language. It shows what the language lacks and tests the compiler on real code. **The compiler on .NET stays the product and uses its own middle end.** Nothing a user runs depends on the port.
- It is an ordinary program of several files, `examples/self-hosting/MiddleEnd`. It has the rules of every other program: valid C#, the same on .NET and natively.
- It needs no new language feature. A feature that would make it shorter is recorded here, and needs its own ADR.

### Who does what
- The compiler on .NET reads the source, lowers it and writes the MIR. The port reads that from its standard input and writes diagnostics or LLVM IR to its standard output. The .NET side keeps starting the LLVM tools: the language has no processes, and that part has no safety rules to learn from.
- The first number of the input says what to do, because programs have no arguments.

### The format of the file
After the line `safesharp-mir 2` (1 before [ADR-0046](ADR-0046-failures.md), [ADR-0051](ADR-0051-objects-behind-interfaces.md) and [ADR-0054](ADR-0054-shared-objects.md)), one decimal number on each line. The number in the first line is the version; a reader accepts exactly the version that it knows.
- Statements, values, operands and projections start with a number for their kind. A list starts with its length. A floating-point constant is written as its bits.
- A string is written where it first occurs, as `0`, its length and its UTF-16 code units, and gets the next number; later it is that number. So names and constants need no escapes, and half of a surrogate pair survives.
- Types are numbered the same way. No type occurs twice, so equal types have equal numbers.
- Everything that the MIR contains is in the file, also source positions, so that diagnostics are the same.
- Numbers instead of names: a file is made and read by programs. `emit-mir` stays the form for humans.

**The file is untrusted.** Both readers reject as malformed, before any analysis: numbers that are not written in the shortest way, kinds that do not exist, numbers of strings and types that were not defined, and anything after the end. Nothing is written for an input with one program that is malformed; with several, the results before the malformed one are already written, so a caller has to look at the exit status. Whether a class, method, field, local or block exists is the business of the MIR verifier, which checks that anyway. So the MIR that tests write by hand to find gaps in the verifier can also be written to a file.

### Checking a checker that checks itself
- The two implementations are independent of each other at run time, and the .NET version decides. A difference is a failed test, never a silent choice.
- A flaw that both have is not found by comparing them. That is what the other judges are for: rustc, the checked heap, and MIR written by hand.

### The runtime is a table
The port does not write the text of the runtime by hand. `RuntimeTable.cs` is generated from the runtime of the compiler with `SAFESHARP_UPDATE_RUNTIME=1`, and a test fails when the two differ. So the port checks the emitter, and not the runtime.

### What the port does not have
The pass of [ADR-0042](ADR-0042-lent-strings.md), which lends strings. The tests compare the port with the compiler without that pass.

## What the language lacks
Found by writing the port. None of it is planned; each needs its own ADR.
- **Two objects cannot be swapped** in places that are never `null`, as `mem::swap` does in Rust. A set that is replaced by a new one has to be built in a variable and assigned.
- **An object cannot give away a field that is never `null`,** also when nobody needs the object any more. The port keeps its program in a `Stack<Mir>` with one element and pops it.
- **A property that returns `_field!`** cannot be passed on with `in` (SS212).
- **A property that lends a part borrows all of `this`** (SS202). The caller has to take the part into a local first.

## Alternatives
- **JSON,** which the language already reads in `examples/v01`: larger, slower to read, and strings need escapes. It gives nothing that numbers lack.
- **A binary file:** needs its own way to read bytes from the standard input, which the language does not have.
- **The output of `emit-mir`:** made for humans. It leaves out positions and some flags, and would need a parser for names that contain any character.
- **The port replaces the .NET version:** the compiler would need a native binary of itself for each host, and a fault in it would decide what is safe. ADR-0004 allows it only after the results agree; nothing asks for it now.

## Consequences
Each change to the MIR now changes the format, both readers and the port. A test fails if they are forgotten, and the version changes with the format. Files are not kept, so no reader needs older versions.

## Steps
Each step is compared with the .NET version for every fixture and example that gets that far, on .NET and natively at O0 and O3.

| Step | What | State |
| --- | --- | --- |
| 1 | The format: writer and reader on .NET; the reader in SafeSharp, which writes the same file again | done |
| 2 | The MIR verifier and the ownership verifier | done |
| 3 | `ReferenceLiveness`, ownership, borrow and null analysis, with the same diagnostics as these analyses and the same MIR after them. `safesharp check` then removes repetitions and explains moves by patterns, which the port does not do | done |
| 4 | The LLVM emitter and the runtime: the same text, byte for byte | done |
| 5 | Random programs, damaged files, the checked heap, and the port compiling itself | done |

## Invariants
- The .NET compiler gives the same results whether the port exists or not.
- A file that a reader accepts gives, when written again, the same bytes.
- No damaged file makes a reader fail other than with "malformed".

## Test coverage
In `MiddleEndTests`, `MiddleEndMovedStructTests` and `MiddleEndMovedUnionTests`; each comparison is with the .NET version.
- Every program of the fixtures and examples: `Every_program_is_written_again_as_it_was`, `The_verifiers_accept_what_the_compiler_accepts`, `The_analyses_give_the_same_result`, and `The_emitter_writes_the_same_module` for both targets.
- Damaged files: `Damaged_files_are_malformed_for_both`. Damaged programs: `The_verifiers_report_the_same_errors_about_damaged_programs`, `The_analyses_give_the_same_result_for_damaged_programs`, `The_emitter_writes_the_same_module_for_damaged_programs`.
- Random programs from 12 generators: `The_middle_end_gives_the_same_result_for_random_programs`.
- The port compiled by itself, twice: `The_port_compiles_itself`. On the checked heap: `The_port_is_correct_on_the_checked_heap`.
- The runtime: `The_table_of_the_runtime_is_up_to_date`.

## Review (2026-12-27)
An agent that had not written the port compared it with the .NET version on about two million damaged programs, 350,000 random graphs of blocks, 45,000 damaged files and every program of the tests. No program was accepted by the port and rejected by the compiler, and no module was different. Six cases at the edges were:
- **Corrected in the compiler:** its reader accepted a number that ends with a character 0, and its verifier failed with an exception, not an error, for a file transfer with a buffer that does not exist. No C# program leads to either.
- **Corrected in the port:** it wrote the result of a program before it found something after the end, and it had another reason in SS203 for a scoped parameter without a name.
- **Left:** the port ends with status 134 for a method whose blocks times locals exceed the largest `int`, such as 50,000 of each; the compiler accepts it. For a diagnostic without a source position, which only damaged programs have, the compiler ends with an exception and the port does not.

The comparison did not notice 20 of 89 reports of the port's verifiers when each was switched off. Since then the damaged programs also have damaged classes, and a program with files is among the fixtures. The number has not been measured again.
