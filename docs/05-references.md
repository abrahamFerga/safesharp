# 05 — Official upstream references and licensing

These are starting points, not required dependencies to clone wholesale. Pin a reviewed release/commit of each upstream project before copying code or tests. Paths may move; inspect exact pinned tree. Avoid unstable main as source of reproducible builds. Validate tool options against installed versions. Do not invent package names, APIs, paths or version numbers.

## C# and Roslyn — compatibility oracle
- C# language specification: https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/
- C# language reference: https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/
- C# ref safety / method parameters: https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/method-parameters
- Roslyn source and tests: https://github.com/dotnet/roslyn
- Roslyn SDK: https://learn.microsoft.com/en-us/dotnet/csharp/roslyn-sdk/
- Roslyn ControlFlowGraph: https://learn.microsoft.com/en-us/dotnet/api/microsoft.codeanalysis.flowanalysis.controlflowgraph
- Roslyn IOperation: https://learn.microsoft.com/en-us/dotnet/api/microsoft.codeanalysis.ioperation
- .NET runtime source/tests (later reference library): https://github.com/dotnet/runtime
- .NET Native AOT background (not our no-GC backend): https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/
Use reference assemblies for checked compilation. Inspect tests for arithmetic/conversions, evaluation order, value semantics, escape rules. Do not import unsupported BCL behaviors.

## Rust — reference for safety/IR
- Source: https://github.com/rust-lang/rust
- Compiler developer guide: https://rustc-dev-guide.rust-lang.org/
- MIR: https://rustc-dev-guide.rust-lang.org/mir/index.html
- Borrow checking: https://rustc-dev-guide.rust-lang.org/borrow-check.html
- Region inference: https://rustc-dev-guide.rust-lang.org/borrow-check/region-inference.html
- Drop check: https://rustc-dev-guide.rust-lang.org/borrow-check/drop-check.html
- Tests: https://rustc-dev-guide.rust-lang.org/tests/intro.html
- Rust compiler command line: https://doc.rust-lang.org/rustc/command-line-arguments.html
- Rust Reference: https://doc.rust-lang.org/reference/
- Rust Nomicon: https://doc.rust-lang.org/nomicon/
- Miri: https://github.com/rust-lang/miri
Priority areas in compiler tree (verify pinned path): rustc_middle/src/mir, rustc_borrowck, rustc_mir_dataflow, rustc_mir_transform, rustc_codegen_ssa, rustc_codegen_llvm, rustc_monomorphize. Start by studying precise transfer functions, places, loan conflicts, initialization, regions and drop elaboration, not porting the entire architecture.
Test trees: tests/ui/borrowck, tests/ui, tests/mir-opt, tests/codegen* and tests/run-make (verify location). Rust test formats and compiler internals evolve; pin revision.
Example CLI reference: rustc example.rs --crate-type=lib --emit=mir,llvm-ir -C opt-level=3. Keep target/flags consistent; some internal MIR options require nightly, not needed initially. Inspect Rust compiler source for relevant lowering instead of matching printed LLVM text literally.

## LLVM / native backend
- LLVM LangRef (verify version): https://llvm.org/docs/LangRef.html
- LLVM GEP semantics: https://llvm.org/docs/GetElementPtr.html
- LLVM IR verifier/pass guides: https://llvm.org/docs/
- LLVMSharp C# bindings: https://github.com/dotnet/LLVMSharp
- LLVMSharp releases: https://github.com/dotnet/LLVMSharp/releases
- LLVM project source: https://github.com/llvm/llvm-project
- Clang command reference: https://clang.llvm.org/docs/ClangCommandLineReference.html
LLVMSharp bindings are generated from LLVM C headers; compatible native libLLVM required. Pin and test version pair. Clang can accept textual LLVM IR; verify that installed clang/opt understand selected IR syntax/target. Learn ABI, integer overflow, poison/undef, provenance, GEP, pointer attributes and optimization contracts first.

## Claude Code
- Project instructions / operation: https://code.claude.com/docs/en/how-claude-code-works
- Documentation: https://code.claude.com/docs/en/
Keep CLAUDE.md concise, detailed docs explicit. Do not rely on memory alone for evolving semantics or test results.

## License/provenance policy
Rust project is generally dual MIT/Apache-2.0 except otherwise noted; individual files and third-party materials can differ. See https://github.com/rust-lang/rust/blob/main/COPYRIGHT and exact pinned LICENSE-MIT/LICENSE-APACHE. Do not assume all rustc tests and dependencies carry identical terms. Roslyn/.NET, LLVMSharp, LLVM each have their own licensing; consult exact package and repository license. LLVM generally Apache-2.0 with LLVM exceptions; verify component. Choose SafeSharp repo license with owner before distributing; MIT or Apache-2.0 may be candidates, not a decision already made.

When porting code or translating upstream test:
- Record upstream repository URL, commit SHA, original file path, relevant license, attribution/notice, nature of modifications, mapping to local file.
- Preserve required notices and license texts for incorporated material, comply with dependencies; do not strip copyright headers because translation was AI-produced.
- Maintain THIRD_PARTY_NOTICES.md and provenance manifest. Prefer reimplementation from documented concepts for simple parts. Do not copy unrelated third-party code or unreviewed data. License review is not a legal guarantee; ask owner if terms uncertain.
- Never redistribute Rust/LLVM binaries without checking distribution obligations.

## Floating-point numbers as text
Papers only; no code was copied. The code in `src/SafeSharp.Library` was written from them for ADR-0044.
- Raffaele Giulietti, "The Schubfach way to render doubles", 2020: the shortest text, and why 126 bits of a power of ten are enough. The names in `FindShortest` are ours.
- Daniel Lemire, "Number parsing at a gigabyte per second", Software: Practice and Experience, 2021: one product decides most texts. The bounds in ADR-0044 and the exact comparison are ours.
