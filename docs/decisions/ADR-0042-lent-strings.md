# ADR-0042: Strings that a method only reads are lent

Status: accepted on 2026-12-26 under the authority that the owner delegated on 2026-12-16; the owner can reverse it. Changes how [ADR-0027](ADR-0027-runtime-strings.md) passes strings. No program means anything else after it.

## Context
A string is counted (ADR-0027). To pass one to a method, the caller adds a share and the method gives it up at its end. In a program with threads, both are atomic (ADR-0038), and LLVM removes no atomic operation, also when it inlines the method.

`POST /format` of the API is the slowest of all seven servers that docs/benchmarks.md compares, on both systems. The reason is this counting: `Utf8.CodeAt(text, i)` is called for every character of an answer. Measured with one connection on a shared cloud VM, for a body of 10 KB, in microseconds for each request:

| | Time |
| --- | ---: |
| As it was | 1,110 |
| With counts that are not atomic, which is wrong with several threads | 410 |
| With `in string` for the parameters of three methods in the source | 390 |
| With this decision, source unchanged | 370 |

A program should not need `in` for that: it is a detail of the implementation, and .NET has no such cost.

## Decision
### 1. A pass after the analyses
After all diagnostics, the compiler changes the program that goes to the backend:
- **A parameter** of type `string` or `string?` that its method never assigns, moves, or borrows exclusively becomes `in`. The method reads through the reference, and no longer gives a share up.
- **A call** then lends its argument. If the argument is a new share of a place that the same block makes only for this call, and neither a statement after it nor the call itself can change the place, the place itself is lent, without counting. A place behind a local reference does not count as such: its owner has another name, and the program can change that before the call or give it to the call, as in `var p = d[k]; d.Remove(p.Name);`. Otherwise the caller keeps the value in a temporary, lends that, and drops it after the call. That counts as often as before.
- Methods that the runtime calls or that do trusted work (`Threads.Run`, `Locked<T>`) and the entry point keep their signatures.

**Nothing new is trusted.** The result has only MIR that exists already. All analyses run on it, and the verifier checks it as every other program. If one of them objects, that is an internal error and no program is written. Diagnostics come from the program before the pass, so no message changes.

### 2. A shared reference to a string is the string
The emitter passes and keeps `in string` as the address of the characters and the length, not as the address of a variable that has them. That is the same for every program, because nothing can assign the variable while the loan lasts. With an address, LLVM would read both words again after each write into memory, such as in the loop of `StringBuilder.Append`.

A lock lends its content, and `Threads.Run` its shared object, through addresses that the runtime knows; there the emitted code reads the string first.

## Alternatives
- **`in` in the examples:** measured above. It helps only these programs, and the rule is hard to explain.
- **Turning the share of the last use of a variable into a move** (ADR-0027, section 4): the loop uses the string again, so it does not help here.
- **A new kind of MIR type for a string that is not counted:** the verifier would need rules of its own for it.
- **Letting the emitter leave out pairs of counts:** nothing would check that.
- **Biased or deferred counting:** much more runtime code, all of it trusted.

## Consequences
- The MIR of `emit-mir` shows `in str` and `scoped` for such parameters. The name of the method stays.
- The analyses of ownership and loans run twice for the native program.
- A string that only the caller holds is freed after the call instead of inside it. No program can observe that.
- The port of the middle end (ADR-0041) has part 2. It does not have the pass: its output is compared with that of the compiler without it.
- A parameter that a method keeps, for example in a field, costs one share as before, now in the method.

## Test coverage
- `StringLendingTests`: when a call counts, when the caller drops, and which parameters are lent, by the MIR.
- The fixtures `string_lent` and `string_lent_reference`: arguments whose place the call changes, elements with an index that changes, `string?`, recursion, `ref` to the same variable, with the results of .NET.
- All other tests of strings, and the random programs of `MiddleEndTests`, go through the pass. `MiddleEndTests` compares part 2 with the port.
