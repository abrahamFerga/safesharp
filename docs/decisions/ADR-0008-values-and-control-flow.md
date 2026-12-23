# ADR-0008: Numbers, operators and control flow

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16. Implements M5.

## Context
M1 to M4 only had `int`, `bool`, `+ - *`, `if` and `while`. Realistic programs need the other numeric types, all operators and the usual loops. docs/01 requires exact semantics before any of them is accepted.

## Decision
### Types
- `sbyte`, `byte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`, `char`, `float`, `double` and `bool`, and enums with any underlying type.
- Rejected: `decimal`, `nint`, `nuint`, `Half`, `Int128`, `object`, `dynamic`, nullable types and tuples.

### Operators
- Arithmetic: `+ - * / %`, unary `+` and `-`, `++` and `--`. Integers wrap. Types smaller than `int` are calculated as `int`, as C# requires.
- Bits: `& | ^ ~` for integers, enums and (without `~`) `bool`; `<< >> >>>` for integers. A shift uses only the lowest 5 or 6 bits of its count.
- Comparisons, `! && ||`, `?:` and every compound assignment. Enums can be compared and combined, but not added to.
- `/` and `%` fail if the divisor is zero, and for the smallest `int` or `long` divided by -1. .NET throws `DivideByZeroException` or `OverflowException`; the native messages are `division by zero` and `arithmetic overflow`. [ADR-0007](ADR-0007-arrays.md) describes how a native program fails.
- `float` and `double` follow IEEE 754. Nothing is contracted or reordered, so results have the same bits as on .NET. The bits of a NaN are not part of the contract.

### Conversions
- All implicit and explicit conversions between numbers, `char` and enums.
- A conversion from floating point to an integer that cannot hold the value is unspecified in C#. SafeSharp does what .NET 11 does at run time: the value is rounded toward zero, a result outside the integer type becomes its smallest or largest value, and NaN becomes zero. This holds for `sbyte`, `byte`, `short`, `ushort` and `char` as for `int`, `uint`, `long` and `ulong`. A conversion of a constant is folded by the official compiler, and SafeSharp takes the folded value: out of range, also for NaN, it is error CS0221, and inside `unchecked` it gives 0 (Roslyn 5.12.0, measured on 2026-12-23). Until ADR-0020 moved the pin to .NET 11 on 2026-12-23, SafeSharp did what .NET 9 and 10 do: types smaller than `int` took the lowest bits of the `int` that the value converts to (rounded toward zero, saturated to the range of `int`, NaN to 0), so that `(byte)300.7` was 44 where it is now 255. Measured on .NET 10.0.12 and 11.0.1 on Linux x64, the same with and without tiered compilation.

### Statements
- `if`, `while`, `do`, `for`, `switch`, `break`, `continue`, `return`, empty statements and blocks.
- `foreach` over an array or a string. The variable is a copy of the element.
- `switch` with constant cases and `default`. A variable that one section declares cannot be used in another.
- `const` fields and locals.
- `unchecked(…)` as an expression changes nothing at run time and is accepted. For a constant, it makes the official compiler fold an overflow instead of reporting CS0220 or CS0221 (see "Consequences").
- Rejected: `checked`, `goto`, patterns, switch expressions, `when`, local functions, lambdas, top-level statements and everything about exceptions.

### Order of evaluation
As C# requires, and tested with programs that write text in every operand:
- `a[i] = v` evaluates `a`, `i` and `v`, and then checks the index.
- `a[i] += v`, `a[i].X = v`, `ref a[i]` and a call on `a[i]` check the index before they evaluate what follows.

## Alternatives
- Accepting `checked`: useful, but it needs a failure for every operator. Deferred.
- Leaving conversions that do not fit unspecified: LLVM would return an arbitrary value, which can differ between two uses. Rejected.

## Consequences
- Numbers behave like on the pinned .NET ([ADR-0029](ADR-0029-decisions-and-direction.md), section 1). Other versions of .NET can convert floating point to integers differently: .NET 9 and 10 did for types smaller than `int`, and versions before 9 did for others too.
- A constant expression that overflows is an error of the official compiler outside `unchecked` (CS0220, and CS0221 for a conversion); inside `unchecked` the compiler folds it, to 0 for a conversion of a floating-point constant out of range. A constant integer division by zero is always an error (CS0020); a floating-point one gives an infinity or NaN. Measured with Roslyn 5.12.0 on 2026-12-23.

## Invariants
- No LLVM instruction gets an operand for which it is undefined or returns poison: shift counts are masked, divisions are checked, and conversions use the saturating instructions.
- No fast-math flags, `nsw` or `nuw`.

## Test coverage
Fixtures in `tests/fixtures/{differential,failing,negative}/m5`; `RandomProgramTests` with every type, operator and statement; `EvaluationOrderTests`.

## Open questions
Looked at again on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), section 3): `checked` is in the backlog; `switch` expressions come with phase 1 of ADR-0020, and constant patterns after it. Not a question when this ADR was written: .NET 11 converts floating point to types smaller than `int` differently from .NET 10. The rule above changes with the move of the pin, after it was measured; ADR-0029, section 1, decided that the pinned runtime is the reference. Done with step 3 of ADR-0020 on 2026-12-23: the rule in "Decision" is that of .NET 11, and the fixture `differential/m5/floating_point_to_integer_at_the_borders` checks it for every pair of a floating-point and an integer type at the borders, with NaN and the infinities, and checks the folded constants too.

- `checked` arithmetic.
- `switch` expressions and constant patterns.
