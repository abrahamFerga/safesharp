# ADR-0028: Errors that a caller can handle: `Result<T, E>`

Status: since 2026-12-28, `throw` of a new exception ends the program with its message ([ADR-0046](ADR-0046-failures.md)); `try`, `catch` and `finally` stay rejected. Since 2026-12-26, strings are allowed as well ([ADR-0030](ADR-0030-kinds.md), step 1), and the `unmanaged` below is gone. Proposed on 2026-12-23. Accepted the same day with option A only, by [ADR-0029](ADR-0029-decisions-and-direction.md): `Result<T, E>` and `Option<T>` are C# 15 unions in a reference library, and the struct of option B is not built. Implemented on 2026-12-24 (WP-15), after phase 1 of [ADR-0020](ADR-0020-csharp-15-unions.md); see "As implemented". Written at the owner's question of 2026-12-23, relayed by another Claude session, from `main` at 5d22681. The next commit on the same branch, f5de808, moved the pin to SDK 11.0.101, `net11.0` and C# 15 (ADR-0020, "Step 3 as carried out"). After an independent review the text was brought to that pin, and the questions that need a C# 15 compiler were measured (see "Probes with C# 15"). The proposal was B now and A later; "Decision" is rewritten for A, and the struct of B stays only in "Context" and "Options", where it was measured. Objects in a result depend on [ADR-0021](ADR-0021-owners-as-type-arguments.md), accepted by ADR-0029. It extends [ADR-0023](ADR-0023-library.md) with a reference library for the managed target. It adds two messages to ADR-0007's list of failures (section 5) and changes nothing else in [ADR-0007](ADR-0007-arrays.md) or [ADR-0019](ADR-0019-errors-of-reading-and-writing.md).

## Context
The owner asked: "What about error handling? … Something similar to rust? Do we need union types for that?"

### What SafeSharp does today
- **No exceptions.** `throw`, `try`, `catch` and `finally` are not in the syntax allowlist (`SubsetSyntaxValidator`), so they are SS100. The fixtures `unsupported_throw` and `unsupported_try` in `tests/fixtures/negative/m1`, and `syntax_throw` and `syntax_try_catch` in `tests/fixtures/negative/m5`, expect this, with the reason "exception handling" for `unsupported_try` and "exceptions" for the other three. docs/01 §5 says: "No catch, throw, finally, using, async cancellation or unwinding until designed", and names the two ways forward: "precise supported error/unwind semantics or … explicit Result APIs". docs/01 §6 lists `Option<T>`/`Result<T,E>` as a future idea, and docs/04 M7 says that such types "get names of their own, and a reference library for the managed target".
- **Failures that nobody can handle.** A failed check ends the native program at once: `safesharp: ` and a message on standard error, status 134, nothing freed, no more code of the program (ADR-0007). The causes are an index, a negative length, memory, a division (ADR-0008), `x!` on `null` (ADR-0014), a character outside ASCII (ADR-0011), an error of reading or writing (ADR-0019), a member of the library (ADR-0023) and the start of a Linux program (ADR-0015). .NET throws the matching exception, which no accepted program can catch. The `failing` fixtures compare the output before the failure, the type of the exception (`managedException`) and the message (`nativeFailure`). On Linux the status agrees as well, because an unhandled exception ends .NET with SIGABRT, 134 (ADR-0015); on Windows it does not (ADR-0007). This is Rust's `panic` with `panic = "abort"`, except that a program cannot give its own message.
- **Exit status.** `static int Main()` returns one (ADR-0003). Linux keeps 8 bits.
- **Errors as values.** A program can return codes, enums and structs of values, and use `bool` with `out`, as `int.TryParse` does. The library has `TryPop`, `TryDequeue`, `TryPeek`, `TryAdd` and `TryGetValue` (ADR-0023, ADR-0024). `out` works for values and strings only; `out C?` for objects is planned in ADR-0021 §7.
- **No callbacks or type patterns.** Lambdas and delegates are SS100 (since then, [ADR-0049](ADR-0049-closures.md) added those that do not escape), and so are `switch` expressions and patterns other than tests for `null` (`syntax_switch_expression`, `syntax_pattern`; ADR-0008). So `Match(onOk, onErr)`, `Map` and `AndThen` cannot be written, and neither can a `switch` over types.

### Probes on 2026-12-23, before the move of the pin
These probes ran before f5de808 moved the pin, so they used C# 12 and `net10.0`. They are kept as a record. What depends on the version was measured again with C# 15 (next section).

`safesharp check` and `safesharp emit-mir` ran on programs in a scratch folder, outside the repository. They used a Release build in the working tree of `main` at 5d22681 (built 2026-12-23 04:40 UTC, before any uncommitted change in that tree, and not rebuilt for this ADR). `check` first compiles with Roslyn 5.9.0 at C# 12 against `net10.0`, so an accepted program is also valid C# 12.
- A `readonly struct Result<T, E> where T : unmanaged where E : unmanaged` of the program, with a `byte` tag, one field per case, a private constructor, static `Ok` and `Err`, `IsOk`, `IsErr`, `TryGetOk(out T)`, `TryGetErr(out E)`, `Unwrap()` and `UnwrapErr()` (with a stand-in `Failure` class of the program), and the examples of section 3 of the proposal (the text of ec71e75): accepted. `emit-mir` shows `struct SafeSharp.Result<int, ParseError>` with the fields `u8 _tag`, `i32 _value` and `i32 _error`. Functions pass and return it by value.
- The same struct without the constraints, used as `Result<Node, int>`: SS100, "type parameter 'T' without exactly the constraint 'unmanaged'".
- `default`, `new Result<int, int>()`, an element of `new Result<int, int>[3]`, a field of a struct, and a field of a class that no constructor assigns: all accepted. Each gives a value with tag 0. A type of the program cannot prevent that.
- `static Node? Parse(string text, out ParseError error)`, which returns `null` and an error code, or a list: accepted. `static bool TryMake(int v, out Node? node)`: SS100, "parameter 'node' of type 'Node?' in this form".
- `Equals` and `ToString` on a struct of the program: SS206, "'System.ValueType.Equals(object?)' is not one of the members of the .NET library that SafeSharp supports", and the same for `ToString()`.
- Not run: `emit-llvm`, native builds and .NET. The pinned LLVM 19.1.0 is not installed in this VM (SS300; only a system LLVM 18 exists). `LlvmEmitter.FieldTypeNames` maps the struct above to `{ i8, i32, i32 }`; that is read from the code, not emitted. No C# 15 compiler was used for these probes, although SDK 11.0.101 was already unpacked on this VM (its `csc.dll` was created at 04:40 UTC). No Native AOT compiler was available.

### Probes with C# 15 on 2026-12-23, after the move of the pin
Section numbers in this subsection are those of the proposal, as in the text of ec71e75: section 2 was the struct of option B, now under "B" in "Options", and section 3 a program that used it, now only in that text. Section 9 keeps its number and its listing. The last bullet uses the numbering of the accepted text, which it measured.
The official compiler: `csc` 5.12.0-1.26569.104 of SDK 11.0.101, with `-langversion:15 -nullable:enable -checked-`, against the reference assemblies of `net11.0` 11.0.1, run on .NET 11.0.1. SafeSharp: `safesharp check --diagnostics-format json` and `emit-mir`, from a Debug build of the CLI for `net11.0` in this working tree, not rebuilt for this ADR (its files are dated 2026-12-23 04:54 to 04:55 UTC; f5de808 was committed at 05:00). It parses at C# 15: it rejects a `union` with SS100, not with a syntax error. The probe files were in a scratch folder, outside the repository.
- **Option A, as printed:** compiles without diagnostics and exits with 9 (7 + 2). The declaration `union Result<T, E>(Ok<T>, Err<E>) where T : unmanaged where E : unmanaged` and the implicit conversions from `Ok<int>` and `Err<ParseError>` compile. Without the `Err` arm: warning CS8509, "the pattern 'Err<ParseError>' is not covered", and at run time a `SwitchExpressionException` and status 134. `safesharp check` rejects the file with SS100 for `UnionDeclaration` and for `SwitchExpression`.
- **What a union generates,** read by reflection from the compiled assembly of option A: a struct with `[Union]` that implements `IUnion`, one public constructor per case type, one private readonly field of type `object`, and a public property `Value` of type `object`. No other member: no `HasValue` and no `TryGetValue`. So on .NET every case is boxed, as ADR-0020 says (source S2).
- **A union with the members of section 2 in its body** (the listing of section 9): compiles. Static `Ok` and `Err` do not conflict with the case types `Ok<T>` and `Err<E>`, and `this is Ok<T> ok` works in the union's own body. Reflection shows the generated members above, plus exactly the members of the body. The program of section 3 compiled against it unchanged and wrote the same four lines as with B.
- **Other members with these names,** each in the body of a union `Result<T, E>(Ok<T>, Err<E>)` used with `T` and `E` both `int`:
  - `public T Value => …`: error CS0102, "The type 'Result<T, E>' already contains a definition for 'Value'".
  - `public bool TryGetValue(out T value)` that returns `false`: compiles. `is Ok<int>` and a `switch` over the two cases give the same results as without it, and `r is int` is error CS8121.
  - `public bool TryGetValue(out Ok<T> value)` that returns `false`: compiles without a diagnostic, and patterns then depend on it: a `switch` over an Ok value matches no arm and throws `SwitchExpressionException`.
  - `public bool HasValue => false`: compiles. `r is null` becomes `true` for an Ok value, while `r is Ok<int>` stays `true`.
- **Option B, as printed:** compiles with `csc` without diagnostics, at C# 15 and also at `-langversion:12`. On .NET it writes `8080`, `missing port`, `bad port` and `bad port`, and exits with 0. `safesharp check` accepts it. `emit-mir` gives the same fields as before the move of the pin: `u8 _tag`, `i32 _value` and `i32 _error` for `Result<int, ParseError>`, and `u16 _value` in `Result<ushort, ConfigError>`.
- **The namespace of `Failure`:** the library's `Failure` is `internal static class Failure` in `namespace SafeSharp.Library` (`src/SafeSharp.Library/Failure.cs`). Without the line `using SafeSharp.Library;` in the listing of section 2, `csc` reports error CS0103, "The name 'Failure' does not exist in the current context", for `Unwrap` and for `UnwrapErr`. The listing now has that line, as `Stack.cs` does.
- **The four fixtures of exceptions:** `check` gives SS100 for `ThrowStatement` (`unsupported_throw`, `syntax_throw`) and for `TryStatement` (`unsupported_try`, `syntax_try_catch`).
- Not run: native builds, `emit-llvm` and Native AOT, as before.

How the printed code was checked on 2026-12-23: a script copied the listings out of this file, unchanged, into these files, and added only what is named here.
- Option A: the listing of option A, with `ParseError` from the last listing of section 3, and with `Digit` and `Code` inside `public static class Program`, whose `Main` is `public static int Main() => Code(Digit('7')) - Code(Digit('x'));`.
- Option B, for `csc`: three files. The listing of section 2. A stand-in for the library's `Failure`, with empty methods like the library's: `namespace SafeSharp.Library { internal static class Failure { public static void NoResultValue() { } public static void NoResultError() { } } }`. The last listing of section 3, with its comment line replaced by `Number` and `Port` from section 3.
- Option B, for `safesharp check`, which takes one file: the same three files joined into one, with all `using` directives first and a block-scoped `namespace SafeSharp { … }` instead of the file-scoped one. It also compiles with `csc`, with the same output.
- Section 9: its listing instead of the listing of section 2, with the same other two files, for `csc` only.
- Not checked: the listings of sections 2 and 9 as part of the library itself, which needs the implementation.
- After ADR-0029, the text as accepted: the listing of section 2, a stand-in `Failure` whose three methods throw `InvalidOperationException`, and the program of section 3, as three files. `csc` 5.12.0 at C# 15 compiles them without diagnostics; on .NET 11.0.1 the program writes `8080`, `missing port`, `bad port`, `bad port` and `True 3 True`, and exits with 0. `safesharp` was not run, as it rejects unions.

So a program can already write a Rust-like result of values. What it cannot do: fail closed when it reads the wrong case (only the library can call `Failure`, ADR-0023), share one type with other programs and with the library, keep empty values out, or have the compiler check that both cases are handled.

### Why values and not exceptions
- In native code, an exception must unwind through the frames of the callers and free the owners that are live in each of them. Every call that can throw then needs a second exit: LLVM `invoke`, a landing pad, a personality function, and an unwinder in every executable (the Itanium C++ ABI unwinder on Linux, SEH on Windows). That is new trusted code in the runtime and in code generation (CLAUDE.md lists both as trusted boundaries).
- The analyses of ADR-0005 to ADR-0026 would have to hold on each such exit as well: a place that counts as moved, an object held by a statement (ADR-0014), and a place behind a reference that must be assigned again before the reference ends (SS210).
- C# exceptions are classes with inheritance, `Message`, `StackTrace` and `GetType`. SafeSharp has no inheritance (ADR-0012). `catch (Exception)` also catches `IndexOutOfRangeException` and the other failures above, so every check of the native program would have to become catchable to stay equal to .NET. `finally` and `using` need the same exits.
- A result is a value that a function returns. A `return` already frees every live owner on every path (ADR-0005, docs/01 §5); `Parse` in the probe returns `null` in the middle of building a list, and by ADR-0005 that frees the part that was built (accepted by `check`, not run). Results of values need no new analysis and no new runtime code.

Rust makes the same split: `Result` for errors that a caller can handle, `panic` for bugs. SafeSharp has the second half, status 134. This ADR is about the first.

## The answer in short
- **Similar to Rust:** yes, a `Result<T, E>` with the cases Ok and Err, and an `Option<T>` with Some and None. **Without `?`:** C# has no such operator, and SafeSharp cannot add syntax (docs/01 §1). Propagation is written out: `if (r.IsErr) return r;`, or a conversion of the error when the types differ.
- **Unions are not needed for the type, but they are chosen for it.** A struct with a tag is valid C# 12 and therefore C# 15, and inside the subset (probes with both pins; option B). Unions bring two things that a struct cannot: the official compiler checks that a `switch` handles every case (CS8509, a warning that ADR-0020 makes an error; measured), and the type patterns `Ok<int> ok =>`. ADR-0029 chose the union alone (option A), so there is one type and not two. It needs phase 1 of ADR-0020. Until phase 1 was implemented (2026-12-24), programs used `bool` with `out`, as today.
- **Objects in a result** do not come soon; see section 8.

## Options
### A. A C# 15 union
As in ADR-0020 §6, with a case type for each case, because `union Result<T, E>(T, E)` could not tell Ok from Err when `T` and `E` are the same:

~~~csharp
// C# 15. Compiled with csc on 2026-12-23 (see "Probes with C# 15"); SafeSharp rejects it until phase 1 of ADR-0020.
public readonly struct Ok<T> where T : unmanaged { public Ok(T value) { Value = value; } public T Value { get; } }
public readonly struct Err<E> where E : unmanaged { public Err(E error) { Error = error; } public E Error { get; } }
public union Result<T, E>(Ok<T>, Err<E>) where T : unmanaged where E : unmanaged;

static Result<int, ParseError> Digit(char c)
{
    if (c < '0' || c > '9') return new Err<ParseError>(ParseError.NotADigit); // implicit union conversion
    return new Ok<int>(c - '0');
}

static int Code(Result<int, ParseError> result) => result switch
{
    Ok<int> ok => ok.Value,
    Err<ParseError> err => -(int)err.Error, // Without this arm: warning CS8509 in C#, an error with a code of its own in SafeSharp.
};
~~~

- The best fit for Rust's `match`: a missing case is rejected at compile time.
- As of `main` at 5d22681, blocked by every step of ADR-0020 that was not done: decision 1 (C# 15 and .NET 11, an STS release), the downloads (decision 3), the move of the pin (step 3), phase 1 itself (step 4), and the Native AOT question (decision 10). Since then, the owner's go-ahead settled decisions 1 to 3, step 3 moved the pin (ADR-0020, "Step 3 as carried out", which records its gate), and ADR-0029 took decisions 4 to 10 of ADR-0020, approving the Native AOT compiler package among them. What remains is phase 1 itself (step 4).
- On .NET, a union boxes every value case (ADR-0020, source S2; measured: the generated struct holds the case in one field of type `object`). That is one allocation per result on the managed target, none in native code. Only speed and memory differ.
- Values only in phase 1; see section 8.

### B. A `readonly struct Result<T, E>` in the library, under C# 15
A struct with a tag and one field per case, with static `Ok` and `Err` and members that read a case. Section 2 of the proposal had this code, and section 3 a program that used it (both in the text of ec71e75); ADR-0029 rejected B, and they are kept here as what the probes measured:

~~~csharp
// C# 15, and valid C# 12. Measured on 2026-12-23; not built (ADR-0029).
using SafeSharp.Library;

namespace SafeSharp;

public readonly struct Result<T, E>
    where T : unmanaged
    where E : unmanaged
{
    private readonly byte _tag; // 1 Ok, 2 Err; 0 only in a value that C# made by default
    private readonly T _value;
    private readonly E _error;

    private Result(byte tag, T value, E error) { _tag = tag; _value = value; _error = error; }

    public static Result<T, E> Ok(T value) => new Result<T, E>(1, value, default);
    public static Result<T, E> Err(E error) => new Result<T, E>(2, default, error);

    public bool IsOk => _tag == 1;
    public bool IsErr => _tag == 2;

    public bool TryGetOk(out T value) { value = _value; return _tag == 1; }
    public bool TryGetErr(out E error) { error = _error; return _tag == 2; }

    public T Unwrap() { if (_tag != 1) Failure.NoResultValue(); return _value; }
    public E UnwrapErr() { if (_tag != 2) Failure.NoResultError(); return _error; }
}
~~~

- Valid C# 12 and therefore C# 15, and inside the subset (probes with both pins). The compiler needs no new MIR, analysis or LLVM construct: it is a struct of values (ADR-0012, ADR-0013).
- Not checked at compile time. Reading the wrong case through `Unwrap` or `UnwrapErr` fails closed: the native program ends with a message and 134, .NET throws `InvalidOperationException`, after the same output. `TryGetOk` and `TryGetErr` never fail.
- Values only, for good: ADR-0012 forbids owners in structs. ADR-0021 §1 keeps that rule: the type parameters of a struct of the program still need `unmanaged`, and the library's `KeyValuePair<int, Person>` stays SS100.

### C. Failures and exit statuses only (today)
- Nothing to build. Errors that a caller can handle stay `bool` with `out`, codes, `Node?` with an `out` error, and result types that each program writes itself, without a failure on the wrong case.
- Does not answer the question, and leaves every program to invent its own type.

### Comparison
| | A: union | B: library struct | C: today |
| --- | --- | --- | --- |
| Valid C# | 15 | 12 and later | 12 and later |
| Can start | after phase 1 of ADR-0020 (the pin has moved) | now | done |
| Missing case | compile-time error | defined failure at run time | the program's own code |
| Empty value | rejected (phase 1) | rejected by a check of its own, checked at run time | possible |
| Objects in `T` or `E` | not in phase 1 (section 8) | never | `Node?` with `out` error today; `out C?` after ADR-0021 §7 |
| Allocation on .NET | a box per value | none | none |
| Native layout | `{ i32, Ok<T>, Err<E> }` (ADR-0020 §3) | `{ i8, T, E }` | — |
| Work in the compiler | union type, `match`, patterns, `switch` expressions (ADR-0020) | reference library, check for empty values, two failures | none |

## Decision
Accepted on 2026-12-23 by ADR-0029, with option A only. Sections 1 to 5 and 7 were written for the struct of option B and are rewritten for the union. Section 8 stays as proposed, and section 6 too, except that its last bullet now says that `Option<T>` is decided (decision 7 of ADR-0029).

### 1. Option A: unions, after phase 1 of ADR-0020
- `Result<T, E>` and `Option<T>` are C# 15 unions in the reference library of section 6, in the namespace `SafeSharp`. They come after phase 1 of ADR-0020 (WP-14 of docs/DIRECTION.md), in WP-15 (`SafeSharp.Core`), as step 5 of ADR-0020's order of work plans; `Option<T>` comes in the same step as `Result<T, E>` (decision 7 of ADR-0029).
- The struct of option B is not built. Until phase 1 was implemented (2026-12-24), programs used `bool` with `out`, codes and their own structs of values, as today.
- No `?` operator and no other syntax.

### 2. The types
The case types and the unions, with the members that ADR-0029 names: `IsOk`, `IsErr`, `Unwrap()` and `UnwrapErr()` for a result, and the matching members of an option, which this ADR reads as `IsSome`, `IsNone` and `Unwrap()`. A value is made with the case type and the union's implicit conversion, `new Ok<int>(5)`. With `Failure` of the library replaced by a stand-in that throws, this listing compiles with `csc` 5.12.0 at C# 15 against `net11.0`, without diagnostics, and so does the program of section 3 against it (measured on 2026-12-23, see "Probes with C# 15"):

~~~csharp
// C# 15. In the reference library (section 6); SafeSharp rejects it until phase 1 of ADR-0020.
using SafeSharp.Library;

namespace SafeSharp;

public readonly struct Ok<T> where T : unmanaged { public Ok(T value) { Value = value; } public T Value { get; } }
public readonly struct Err<E> where E : unmanaged { public Err(E error) { Error = error; } public E Error { get; } }

public union Result<T, E>(Ok<T>, Err<E>)
    where T : unmanaged
    where E : unmanaged
{
    public bool IsOk => this is Ok<T>;
    public bool IsErr => this is Err<E>;

    public T Unwrap() { if (this is Ok<T> ok) return ok.Value; Failure.NoResultValue(); return default; }
    public E UnwrapErr() { if (this is Err<E> err) return err.Error; Failure.NoResultError(); return default; }
}

public readonly struct Some<T> where T : unmanaged { public Some(T value) { Value = value; } public T Value { get; } }
public readonly struct None { }

public union Option<T>(Some<T>, None)
    where T : unmanaged
{
    public bool IsSome => this is Some<T>;
    public bool IsNone => this is None;

    public T Unwrap() { if (this is Some<T> some) return some.Value; Failure.NoOptionValue(); return default; }
}
~~~

- No member is called `Value`, `HasValue` or `TryGetValue` in the body of a union, because there they would not keep their meaning (measured, see "Probes with C# 15"). A union already has a generated property `Value` of type `object`, so a `Value` of type `T` in its body is error CS0102. A `HasValue` changes what `is null` gives. A `TryGetValue` whose `out` parameter is a case type is used by the compiler for patterns. A `TryGetValue(out T)` compiled and changed no pattern in the probe, but the specification still has open questions on how both are found (ADR-0020, "Risks"). The case types have `Value` and `Error`; they are ordinary structs.
- Not in ADR-0029's list, so not decided: the static `Ok` and `Err` and the `TryGetOk` and `TryGetErr` of the proposal. The probes showed that they compile in a union's body. WP-15 decides whether to add them, as an amendment of this ADR.
- No `==`, `Equals`, `GetHashCode` or `ToString`, as for unions in phase 1. A program compares `IsOk` and the contents.
- `T` and `E` are numbers, `bool`, `char`, enums and structs of the program without owners, the rule of ADR-0013 and of phase 1. Not `string`, owners, or a union. An error with text needs strings that are created at run time, a later part of M7.

### 3. Using it
A `switch` with type patterns reads a result. A missing case is warning CS8509 of the official compiler, and an error with a code of its own in SafeSharp (ADR-0020 §2). `IsErr` with `Unwrap()` propagates it. Propagation is one line per call, longer than Rust's `?`. This program compiles with the listing of section 2, runs on .NET 11.0.1, writes `8080`, `missing port`, `bad port`, `bad port` and `True 3 True`, and exits with 0. Not run natively, which needs phase 1.

~~~csharp
using System;
using SafeSharp;

public enum ParseError { Empty = 1, NotADigit, TooLarge }
public enum ConfigError { MissingPort = 1, BadPort }

public static class Program
{
    public static int Main()
    {
        Show(Port("8080"));
        Show(Port(""));
        Show(Port("80a"));
        Show(Port("70000"));
        Option<int> first = FirstDigit("ab3c");
        Option<int> none = FirstDigit("abc");
        Console.WriteLine($"{first.IsSome} {first.Unwrap()} {none.IsNone}");
        return 0;
    }

    static void Show(Result<ushort, ConfigError> port)
    {
        string text = port switch
        {
            Ok<ushort> ok => ok.Value.ToString(),
            Err<ConfigError> err => err.Error == ConfigError.MissingPort ? "missing port" : "bad port",
        };
        Console.WriteLine(text);
    }

    static Result<int, ParseError> Digit(char c)
    {
        if (c < '0' || c > '9') return new Err<ParseError>(ParseError.NotADigit);
        return new Ok<int>(c - '0');
    }

    static Result<int, ParseError> Number(string text)
    {
        if (text.Length == 0) return new Err<ParseError>(ParseError.Empty);
        int sum = 0;
        foreach (char c in text)
        {
            var digit = Digit(c);
            if (digit.IsErr) return digit; // Rust: let d = digit(c)?;
            if (sum > 214748363) return new Err<ParseError>(ParseError.TooLarge);
            sum = sum * 10 + digit.Unwrap();
        }
        return new Ok<int>(sum);
    }

    static Result<ushort, ConfigError> Port(string text)
    {
        var number = Number(text);
        if (number.IsErr)
        {
            var error = number.UnwrapErr() == ParseError.Empty ? ConfigError.MissingPort : ConfigError.BadPort;
            return new Err<ConfigError>(error); // Rust: .map_err(...)?
        }
        int value = number.Unwrap();
        if (value > 65535) return new Err<ConfigError>(ConfigError.BadPort);
        return new Ok<ushort>((ushort)value);
    }

    static Option<int> FirstDigit(string text)
    {
        foreach (char c in text)
        {
            if (c >= '0' && c <= '9') return new Some<int>(c - '0');
        }
        return new None();
    }
}
~~~

`ToString` of a number and the `switch` expression are not in the subset today; phase 1 of ADR-0020 brings `switch` expressions over unions.

### 4. No empty results
A result or option that C# makes with `default` holds neither case. ADR-0029 decided that empty results are rejected at compile time, with the rule of phase 1 for empty unions (ADR-0020 §2), which applies to these unions as to any other. The tag is still checked at run time, so a gap in that rule gives a defined failure, not undefined behaviour.

### 5. Failures
| Member | Native message, status 134 | .NET |
| --- | --- | --- |
| `Result<T, E>.Unwrap()` when the result is not Ok | `result has no value` | `InvalidOperationException` |
| `Result<T, E>.UnwrapErr()` when the result is not Err | `result has no error` | `InvalidOperationException` |

- `InvalidOperationException` is what `Nullable<T>.Value` throws without a value, and what ADR-0023 uses for `empty collection`.
- The message of `Option<T>.Unwrap()` on None is not decided; the listing uses `option has no value`, and WP-15 decides, as an amendment of this ADR.
- When implemented, the messages join ADR-0007's list of failures and `docs/diagnostics.md`; nothing else in ADR-0007 changes. `Failure` gets a method and `MirFailure` a member for each, with a message in the runtime.

### 6. The reference library for the managed target
.NET has no `Result<T, E>`, so the official compiler must find it in an assembly. CLAUDE.md allows this ("with a compatible reference library when needed"), and docs/04 M7 plans it.
- A new project builds one assembly for the target framework of the pin (`net11.0` since step 3 of ADR-0020) from the library files of the types that .NET lacks (`Result.cs`), and from a managed `Failure.cs` whose methods throw `InvalidOperationException`. The files that replace types of .NET (`List.cs` and the others) are not in it: their types would collide with those of .NET.
- The frontend compiles programs against the .NET reference assemblies and this assembly. ADR-0023 maps a symbol to the library by its documentation comment identifier only if its type comes from the assemblies of .NET; this assembly is added to that check by identity, so that a program's own `SafeSharp.Result` stays a different type. The native program keeps using the embedded source, as today.
- The managed oracle (`csc` in `tests/SafeSharp.IntegrationTests/Harness.cs`), the host that runs managed programs, and the projects of `GateTests` reference the assembly and load it. These files are not changed by this ADR.
- The only code that differs between the targets is `Failure`: empty methods that the compiler replaces with `fail` (ADR-0023), against methods that throw. docs/01 §1 allows "managed/native implementations if contracts match"; the `failing` fixtures test the contract.
- `Option<T>` is in the same assembly (ADR-0020 §6, decision 7 of ADR-0029).

### 7. Representation in MIR and LLVM
- That of every union of phase 1 (ADR-0020 §3): a tag and one field per case, `{ i32, Ok<T>, Err<E> }` in LLVM, with the case types in their storage types, passed by value like every struct. The fields do not overlap; overlapping storage is deferred, as there.
- `Unwrap` compares the tag and branches to a block with `fail`. The backend emits `fail` as a call followed by a branch back to its own block, with no `unreachable` and no `noreturn` (`LlvmEmitter`, `MirTerminator.Fail`). LLVM may remove the check where it can see the tag; that is its own analysis.
- No attribute, metadata or flag is added: no `noalias`, `nonnull`, `nsw`, `nuw`, `inbounds`, `readonly` or alignment.

### 8. Objects in a result
- **B** never holds an owner, see option B.
- **A** holds values in phase 1. ADR-0020 phase 2 allows owner cases, and a declaration pattern then moves the contents out and leaves the union moved (ADR-0020 §5), as Rust's `match r { Ok(node) => … }` does. But `Ok<T>` in ADR-0020 §6 is a struct, and a struct cannot contain an owner, also after ADR-0021 (§1). So `Result<Node, E>` would need `Ok<T>` as a `sealed class`, which costs an allocation per Ok on both targets, or a new decision that allows structs with owners that are never copied. This is an inference from ADR-0012, ADR-0020 §5 and §6, and ADR-0021 §1; none of them says it.
- **Until then**, a fallible function that makes an object returns `Node?` and gives its error through `out` (accepted today, probe), or uses `bool TryX(…, out Node? node)` once ADR-0021 §7 is implemented.

### 9. The union with the members of option B (measured, not built)
The proposal kept B's members in the body of the union, so that programs of B would compile against A unchanged. This listing compiled with `csc` at C# 15, and the program of option B compiled against it unchanged and wrote the same output as with B (see "Probes with C# 15"). It is kept as the record of that probe; section 2 is what is built.

~~~csharp
// C# 15. Compiled with csc on 2026-12-23. Not built: see section 2.
using SafeSharp.Library;

namespace SafeSharp;

public readonly struct Ok<T> where T : unmanaged { public Ok(T value) { Value = value; } public T Value { get; } }
public readonly struct Err<E> where E : unmanaged { public Err(E error) { Error = error; } public E Error { get; } }

public union Result<T, E>(Ok<T>, Err<E>)
    where T : unmanaged
    where E : unmanaged
{
    public static Result<T, E> Ok(T value) => new Ok<T>(value);
    public static Result<T, E> Err(E error) => new Err<E>(error);

    public bool IsOk => this is Ok<T>;
    public bool IsErr => this is Err<E>;

    public bool TryGetOk(out T value) { if (this is Ok<T> ok) { value = ok.Value; return true; } value = default; return false; }
    public bool TryGetErr(out E error) { if (this is Err<E> err) { error = err.Error; return true; } error = default; return false; }

    public T Unwrap() { if (this is Ok<T> ok) return ok.Value; Failure.NoResultValue(); return default; }
    public E UnwrapErr() { if (this is Err<E> err) return err.Error; Failure.NoResultError(); return default; }
}
~~~

Measured with it: static `Ok` and `Err` in the body of a union do not conflict with the case types `Ok<T>` and `Err<E>`, and `this is Ok<T> ok` works in a union's own body. These are two of the three questions that decision 4 of ADR-0029 asks to measure before anything is written; the third, a member named `Value`, is error CS0102. All three are in "Probes with C# 15".

## As implemented
WP-15, 2026-12-24.
- The six types are in `src/SafeSharp.Library`, one file for each. `src/SafeSharp.Core` builds the assembly from the same files and a `Failure` that throws. The compiler has it next to itself and binds every program against it, and its types are found as those of .NET are (`StandardLibrary`). `StandardLibraryTests` compares both sides, member by member.
- `Option<T>.Unwrap()` without a value fails with `option has no value`, and `InvalidOperationException` on .NET.
- The static `Ok` and `Err`, `TryGetOk`, `TryGetErr` and `UnwrapOr` are not added: neither the flagship nor another accepted ADR needs them.
- The members of the unions are `readonly`, so they can be called through `in` without a copy. The case types have a field and a property instead of an automatic property, because the native library has no automatic properties of its own types, like `KeyValuePair`.
- `Value` of a union, which C# generates, is not a member of the library.
- An empty result is rejected as every empty union is ([ADR-0039](ADR-0039-patterns.md), section 5).
- Tests: `result_propagation` (the program of section 3), `result_and_option`, three failing and three negative fixtures. Not written: random programs with results; `PatternTests` has them with generic unions of the same shape that the program declares. Native AOT is WP-06.

## Alternatives
- **Exceptions with unwinding:** see "Why values and not exceptions".
- **B now and A later,** which this ADR proposed: programs would not wait for phase 1. Rejected by ADR-0029: two implementations and two sets of tests for a type that holds only values either way.
- **`Value` and `TryGetValue` as names,** as C# programmers expect: a `Value` of type `T` does not compile in the union of A (CS0102, measured), and whether a `TryGetValue` changes patterns depends on its `out` type and on open questions of the specification (section 2).
- **Empty results allowed,** with tag 0 as a third state on which `Unwrap` and `UnwrapErr` fail: no new check in the compiler, but phase 1 rejects empty unions, and these are unions.
- **`Result` as a `sealed class`:** an owner, with an allocation per result on both targets, and a `null` to rule out. It could hold objects after ADR-0021.
- **`Match`, `Map` and `AndThen` with delegates:** lambdas and delegates are rejected.
- **A type built into the compiler,** like arrays: every member would be trusted code. ADR-0023 rejected this for collections.
- **Tuples `(T, E)`:** rejected by ADR-0008, and both parts always exist.
- **Exit statuses as error codes:** Linux keeps 8 bits, and only `Main` can return one.

## Consequences
- Programs get one shared result type and one option type for values, without new syntax, after phase 1 of ADR-0020. Until then, nothing changes for programs.
- The managed target needs an assembly of SafeSharp for the first time.
- A `switch` that forgets a case is rejected at compile time. `Unwrap` on the wrong case is a defined failure.
- On .NET, a union boxes every value case (measured), one allocation per result; none in native code. Only speed and memory differ.
- A result cannot hold an object, a string or another union.
- Two decided failure messages, one more for `Option<T>`, and the diagnostic of phase 1 for empty unions.

## Invariants
- `Unwrap` and `UnwrapErr` never return a value of the wrong case. The native program fails with its message and 134, .NET throws `InvalidOperationException`, and both wrote the same output before.
- No accepted program can make a result with tag 0. The tag is checked at run time anyway.
- `Result<T, E>` comes from the same source on both targets; only `Failure` differs.
- No `unreachable`, attribute, metadata or flag is emitted for a result.

## Test coverage
This is the plan of the proposal; "As implemented" lists the tests that exist.
- **Differential fixtures** `result_*` and `option_*`: every member, `switch` expressions with type patterns, propagation through several calls, conversion of errors, `T` and `E` of each allowed kind (also `double` with NaN and a struct of the program), results in fields of classes and through `ref`, `in` and `out`. Compared on .NET, at O0, at O3 and with the checked heap, on Windows and Linux.
- **Failing fixtures:** `Unwrap()` of an Err and `UnwrapErr()` of an Ok, after some output, with `managedException` `System.InvalidOperationException` and the messages of section 5.
- **Negative fixtures**, each with its intended diagnostic: every place where phase 1 rejects an empty union; `T` or `E` an owner or `string` (SS100); a `switch` expression without a case (the new code of ADR-0020 §2; CS8509 stays a warning of the official compiler); `Equals` and `ToString`; `==` (CS0019 of the official compiler). A program's own `SafeSharp.Result` is accepted as a type of the program and not mapped to the library.
- **The reference library:** a unit test that compares its public members with the library source, as ADR-0023 compares the library with .NET; a test that only its types are mapped.
- **Random programs:** `RandomProgramTests` with functions that return results and propagate them, on .NET, at O0 and at O3.
- **LLVM:** every module is verified, as now; an emitter test finds no `unreachable` and no attribute or metadata in the code of a result.
- **Rust:** results of values involve no ownership, so rustc has no verdict to compare (docs/03 uses it for ownership only). Owner cases get the Rust oracle with `enum` and `Box`, with the phase 2 that ADR-0030 designs.
- **Native AOT:** the open question of ADR-0020 §7. ADR-0029 approved the Native AOT compiler package, and phase 1 measures unions with it.
- An independent adversarial review before the implementation is accepted.

## Decisions for the owner
The questions as the proposal asked them; their section numbers are those of the proposal (the text of ec71e75).
1. The path: B now and A later (proposed), A only after ADR-0020, or C (no type in the library).
2. The reference library for the managed target: one assembly built from the library files of types that .NET lacks, with a managed `Failure` that throws (proposed); and how programs built with `dotnet build` outside the tests get it.
3. The namespace: `SafeSharp` (proposed; the working name is provisional, and renaming it later breaks the `using` of every program) or another. Never `System` (ADR-0020 §6).
4. The member names: `Ok`, `Err`, `IsOk`, `IsErr`, `TryGetOk`, `TryGetErr`, `Unwrap`, `UnwrapErr` (proposed), or C#-style `Value` and `TryGetValue` at the cost of section 9 (a `Value` of type `T` does not compile in a union, section 2).
5. Empty results: rejected in the places of section 4 (proposed), or allowed with a failure at run time.
6. The failures: the messages `result has no value` and `result has no error`, and `InvalidOperationException` on .NET.
7. Whether `Option<T>` for values follows in the same step with the same design. `C?` stays the option of an object (ADR-0014).

Decisions 3 to 7 are language decisions that the owner delegated on 2026-12-16. They are listed because they only make sense together with 1.

### Taken on 2026-12-23
By [ADR-0029](ADR-0029-decisions-and-direction.md), under the authority that the owner gave that day, which has the reasons.
1. Option A only. Until phase 1 was implemented (2026-12-24), programs used `bool` with `out`.
2. Yes, the reference library: one assembly with the namespace `SafeSharp` for everything that .NET lacks; a NuGet package when v0.1 is released.
3. `SafeSharp`.
4. The case types `Ok<T>`, `Err<E>`, `Some<T>` and `None`; in the body of the union `IsOk`, `IsErr`, `Unwrap()` and `UnwrapErr()`, and the matching members of `Option<T>`; no `Value`, `HasValue` or `TryGetValue`. Its three questions for the C# 15 compiler were measured on this branch the same day (see "Probes with C# 15"); ADR-0029 was written from an earlier text of this ADR, which did not have those probes.
5. Rejected at compile time with the rule of phase 1 for empty unions; the tag is still checked at run time.
6. As proposed.
7. Yes, in the same step. `C?` stays the option of an object.

## Open questions
- With the C# 15 compiler: static `Ok` and `Err` next to the case types `Ok<T>` and `Err<E>`; `is` patterns on `this` in a union's body; whether a member `Value` of another type is a duplicate: answered on 2026-12-23, see "Probes with C# 15". There is no conflict, the patterns work, and such a `Value` is error CS0102.
- Objects in a result: `Ok<T>` as a class, or structs with owners (section 8).
- Errors with text, once strings can be made at run time and be type arguments.
- Whether an analysis like SS212 should prove `IsOk` before `Unwrap`, as ADR-0014 proves an object before `x.Value`. It is a new analysis.
- Static `Ok` and `Err`, `TryGetOk` and `TryGetErr` in the body of the union (section 2), and the failure message of `Option<T>.Unwrap()` (section 5): for WP-15.
- Overlapping storage and a smaller layout.
- Helpers such as `UnwrapOr(T fallback)`.
