# 2026-12-24, `claude/safesharp-sessions-management-54013c-ue8hng`: WP-12, strings created at run time

A Claude Code session on a cloud VM (Linux x64, 4 processors, SDK 11.0.101, rustc 1.92.0). Started from 138b448, the commit that `main` gets when its CI has passed.

## The request
The owner, on 2026-12-24: "Continue, everything is on main now I thinki. Continue with the next milestones".

## Packages
- WP-12, ADR-0027: this session. Started.
- WP-07 (printed contracts) and WP-17a (the flagship on .NET): one agent each, in its own copy of the repository, with logs of their own. Started.
- What a second group of agents had begun on the owner's computer on 2026-12-23 was not used. It is only on that computer.

## WP-12
### Step 1: strings are owners in MIR (32060d0)
Strings have a count in front of their characters, every C# copy is a share, and every scope releases what it holds. Programs mean what they meant.
- Linux: the integration tests, 2,167 passed, 0 failed, 68 skipped, in three processes. 1,045 fixtures and examples have the same verdict and message as with the compiler of 138b448. In the full run of the unit tests, 1,318 passed and 6 failed, all because they expected the old layout or an old message. After they were changed, only the test classes concerned ran again (148 passed), and all of them in step 2.
- `Join` for hand-built MIR moved from this step to step 2, where the lowering needs it.
- **Not measured:** the limit of 10 % for the slowdown at O3. The benchmark program runs on Windows only.
- **Hole, closed in step 2:** `s += box` with an operator of the program copied the old string without a share, which ended the compiler with an internal error.

### Step 2: strings are created
`+`, `+=`, interpolated strings, `Substring`, `string.Concat`, the constructors with a `char` and a count or a `char[]`, `ToString` of integers, `char`, `bool` and strings, `Equals`, `Environment.NewLine`.
- A text is checked for characters outside of ASCII before any of it is written, also if it has several parts.
- Two fixtures of rejected syntax, `m5/syntax_string_concatenation` and `m5/syntax_string_interpolation`, are gone: SafeSharp now accepts what they show. Fixtures of the forms that stay rejected replace them.
- `RandomLibraryTests.Texts_are_those_of_dotnet_and_freed_exactly_once` runs random programs with strings on .NET and, at O0 and O3, on the checked and on the normal heap. Its 40 seeds pass.
- Found by the new fixtures: `Console.Write(a + F())` added the write to the block in front of the call, so the verifier refused the program.
- Fixtures with `null` strings come with step 3.
