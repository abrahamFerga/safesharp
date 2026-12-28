# ADR-0044: Floating-point numbers as text

Status: accepted under the owner's delegated authority of 2026-12-28. Package L2 of [the plan for v0.2](../plan-v0.2.md). Replaces what [ADR-0011](ADR-0011-text-and-console.md), [ADR-0027](ADR-0027-runtime-strings.md) and point 5 of [ADR-0031](ADR-0031-environment-contract.md) say about `float` and `double`.

## Context
Rust has `Display` and `parse` for `f32` and `f64`. SafeSharp could not write a floating-point number at all, so every example scaled integers. The reasons were the length of the algorithm and the culture; ADR-0031 settled the culture.

## Measured
.NET 11.0.1 on Linux x64, 2026-12-28, with `InvariantGlobalization`:

- **The text without a format is the shortest one that gives the number back**, and the nearest of the shortest ones. It has an exponent if the number is at least 10^17 (`float`: 10^9) or less than 10^-4: `10000000000000000`, `1E+17`, `0.0001`, `1E-05`. Older versions of .NET write `1E+16` for the first one. `ToString("G")` and `("R")` give the same.
- **`F` rounds the exact value, and a value exactly in the middle to the even digit**: `2.5` is `2` with `F0`, `0.125` is `0.12` with `F2`, and `0.05`, which is a little more than its text says, is `0.1` with `F1`. Older versions round the middle away from zero. The sign stays: `-0.001` is `-0.00`. `F` without a number means two digits.
- **`Parse`** accepts white space (9 to 13 and 32) around the number, one sign directly before it, commas anywhere between the first digit and the point, a point without digits on one side, and an exponent with digits. Behind everything there can be any number of `'\0'`. `NaN` and `Infinity` can have a sign and any case, and around them more characters are white space (`char.IsWhiteSpace`).
- The result is the nearest number, and the even one in the middle, for any number of digits. Too large is infinite and too small is zero with the sign; neither is an error. An exponent of any length is accepted, and zeros in front of a digit make up for it (`0.` with 100,000 zeros, then `1e100001`, is 1).

## Decision
### 1. What a program can write
- `ToString()`, `Console.Write` and `WriteLine`, `+` and `+=` with a string, `{x}` and `StringBuilder.Append` for `float` and `double`, everywhere where an integer can be.
- `ToString(format)` and `{x:format}` with the constants `F0` to `F1074`, `f…`, `F`, `G` and `R`. Every `double` is exact with 1,074 digits; more would only be zeros. A format that is not a constant, or another one, is SS100. The alignment of [ADR-0043](ADR-0043-text-numbers-and-bits.md) works for them, too.
- `double.Parse(string)`, `float.Parse(string)` and both `TryParse(string?, out …)`. `Parse` of another text is the new failure `invalid format`, where .NET throws a `FormatException`.
- Members with `NumberStyles`, `CultureInfo` or a span stay SS206.

### 2. The library does it, in the subset
`FloatText`, `FloatParser`, `PowerOfTen` and `BigNumber` in `src/SafeSharp.Library` are written for this project from the papers in [docs/05-references.md](../05-references.md). The compiler calls them and passes the string on; the runtime and MIR stay as they are, except for the new failure. So nothing new is trusted, and an index that is wrong ends the program and does not read other memory.

### 3. Shortest text: Schubfach
Three products of 126 bits by 64 bits, no loop and no second algorithm for hard cases. `float` uses the same code with its own mantissa: its numbers are among those for which the paper proves that 126 bits are enough.

### 4. Reading: one product, then all digits if needed
The first 19 digits, as an integer `w`, are multiplied by 126 bits of the power of ten, rounded down. With `P` as this power, the exact value is in [w·P, w·(P+1)), or in [w·P, (w+1)·(P+1)) if digits were left out. In the unit of the middle word of the product, that is less than 2 more, or less than 2^66 + 2 more. If the middle between two numbers is not in this interval, the product decides. Otherwise, all digits are compared with the middle, exactly, with large integers.

The middle has at most 768 digits, so 800 digits and whether a digit other than 0 follows are enough. Then both sides are below 2^4096: the digits, with one more that stands for all after them, have at most 2,661 bits, the power of five is at most 5^1,124, which has 2,610 bits, and both sides are nearly equal when they are compared.

### 5. `F`: exact digits
The fraction is multiplied by ten for each digit. It fits into 64 bits for numbers of at least 2^-8 and otherwise needs large integers, which give nine digits at a time.

### 6. Powers of ten
The table has every 27th power from 10^-351 with 128 bits, 27 powers of five, and one bit for each product that is one too small: 736 bytes. It is a `switch` for each column, since the subset has no static tables; LLVM makes read-only tables of them. A test compares all 667 powers with exact numbers. An array would have to be created and kept by someone, and computing the powers costs up to 26 products for each number.

### 7. The bits of a number
The subset cannot look at the bits of a `double`. The library multiplies by powers of two instead until the number is an integer below 2^53, and the reverse. Every such product is exact, also for subnormal numbers, so no rounding can differ between hosts or levels of optimization. A new instruction for the bits would save a few nanoseconds, and the verifiers, the analyses, the file format and the port would have to know it.

## Alternatives
- **`snprintf` and `strtod` of the C library:** other texts than .NET, a trusted function for each target, and the locale of the process.
- **Ryu** needs larger tables. **Grisu** needs a second algorithm for about one number in 200. **Dragon4** needs large integers for every number.
- **Only `F` with few digits:** then `0.1 + 0.2` could not be shown as it is.

## Consequences
- With optimization, the code of a program for Linux that writes a `double` is about 6 KB larger, and with `F2` and `Parse` about 11 KB. One without them does not change.
- Two million random numbers on a shared cloud VM, in seconds, with creating them, and .NET with its start:

| | Native | .NET |
| --- | ---: | ---: |
| Amounts such as 1234.56, shortest | 0.26 | 0.32 |
| The same, `F2` | 0.24 | 0.47 |
| The same, to text and back | 0.34 | 0.43 |
| 17 digits, shortest | 0.25 | 0.41 |

- A text for `Console.Write` or `+` is a string for a moment, so it costs two allocations. `StringBuilder.Append` without a format costs none.
- A managed build on an older .NET, or with another culture, gives other texts (ADR-0031). With `de-DE`, `1.5` is written as `1,5`, and `TryParse("1.5")` gives 15. The compiler warns about a project without `InvariantGlobalization` (SS104, [ADR-0043](ADR-0043-text-numbers-and-bits.md), section 2).

## Invariants
- For every number and text, the result has the characters or bits of the pinned .NET, or the program does not compile, or it ends where .NET throws.
- No arithmetic on `double` in this code rounds.

## Test coverage
- `FloatTextTests`: the library, compiled as it is, against .NET: all powers of ten, the neighbours of all powers of two and ten, random bits, random texts, every character in 14 places, and middles with up to 768 digits.
- Fixtures `float_text_*` run natively without and with optimization; `float_parse_*` and `float_format_*` end or are rejected.
- Before this was accepted, larger runs outside the suite, with their seeds in the report of the package.

## Open questions
- `E`, `N`, `P` and custom formats, and formats that are not constants.
- `BitConverter.DoubleToInt64Bits` for programs. The library would use it, too.
