# 2026-12-24, WP-17a: the flagship, on .NET first

A Claude Code agent on a cloud VM (Linux x64), in a git worktree, started by a session that manages several packages. Base: 138b448.

## The request
WP-17a of docs/DIRECTION.md: a JSON formatter as ordinary C# 15 in several files in `examples/v01/`, running on .NET, with inputs and expected outputs, and a list of what `safesharp check` rejects in it today.

## What changed
Only `examples/v01/` and this file are new. Nothing in `src/`, `tests/`, docs/DIRECTION.md or docs/STATUS.md changed.
- `JsonFormat/`: the program, 685 lines in 6 files. README.md says what it does in each case, which members of .NET it uses, and why it was written this way.
- `SafeSharp.Core/`: a stand-in with `Result<T, E>` and `Option<T>` as in ADR-0028, section 2, until WP-15.
- `cases/`: 19 valid and 44 invalid inputs with their expected outputs, and `compare.sh`, which runs them.
- `DIAGNOSTICS.md`: every diagnostic, by feature and package, and `check-today.sh` with two patches in `today/`, which reproduce it.

## What was found
Three things in the flagship have no package before v0.1. DIAGNOSTICS.md, section 1, has the details.
1. Constant, relational, `and`, `or` and parenthesized patterns on `char` and `string`. ADR-0020 rejects them in phase 1.
2. `switch` expressions over a `char` or an enum. ADR-0020 allows them only over unions.
3. `var x = o.P;` moves the object if `P` is `{ get; }`, and lends it if `P` is `=> _p`. docs/01 says that a property without `set` lends.

Recommendation: 1 and 2 become part of WP-14, because they are comparisons and share the syntax. 3 needs an amendment of ADR-0025, as it changes verdicts; or the flagship uses `public readonly` fields, which pass today.

Two things that a tool of this kind should have are left out, because no accepted ADR plans them: `Console.Error` and the arguments of `Main`.

The flagship needs `Console.ReadLine`, and nothing else that accepted ADRs do not list already. It uses no collection of strings and no string as a key, the larger part of WP-13.

## Commands and results
SDK 11.0.101, .NET 11.0.1, Ubuntu 24.04. Builds with `-m:2`.
- `dotnet build examples/v01/JsonFormat/JsonFormat.csproj -m:2`: 0 warnings, 0 errors. Unions compile with `LangVersion` 15.0, without `preview`.
- `examples/v01/compare.sh`: 83 passed, 0 failed. These are the 19 valid inputs, each of their outputs formatted again, the 44 invalid inputs, and 512 levels. The expected files were written by the tool; this session then compared them with the inputs, and Python's `json` read the same data from every valid input and its output. Python rejects every invalid input too, except `too_deep`, which is a limit of this tool.
- `examples/v01/check-today.sh src/SafeSharp.Cli/bin/Debug/net11.0/safesharp.dll`: 32 errors in round 1, 4 in round 2, none in round 3.
- `dotnet build SafeSharp.slnx -m:2`, with the new files: 0 warnings, 0 errors.

Checks that are not in the repository:
- JSONTestSuite (github.com/nst/JSONTestSuite at 1ef36fa01286573e846ac449e8683f8833c5b26a), `test_parsing`: all 95 inputs that must be accepted are, with the same data by Python's `json`; all 188 that must be rejected are; of the 35 that are free, 32 are accepted and 3 rejected, which are UTF-16. No other exit code.
- A file of 12 MB on one line: formatted in 1.0 s, the same data. One run, no measurement.
- The program with `public readonly` fields instead of the three properties: 83 passed, and `check` accepts it with the stand-ins of round 2.
- One small program for each construct that round 1 hides, and for `Console.Error` and `Main(string[] args)`, to see its diagnostic.

## Not verified
- Windows: neither the program nor the scripts ran there. The code page of its console decides about text outside ASCII.
- Native AOT (WP-06) and any native build of the flagship.
- The test suite was not run. `ReferenceLivenessPortTests` reads every `.cs` file in `examples/`, so it now also reads these. Alone, each is rejected by `check` with an ordinary diagnostic, as many fixtures are.
- Whether the real strings, `StringBuilder` and unions pass the ownership rules in this program. Round 3 only shows it for stand-ins of the same shape.
- No independent review.

## Next
- A decision on the three findings, and on `Console.Error` and arguments, by the session that merges.
- WP-08, WP-09 and ADR-0033 can take their requirements from README.md and DIAGNOSTICS.md.
- WP-15 replaces `examples/v01/SafeSharp.Core`, and WP-17 adds the flagship to the test suite.
