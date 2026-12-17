# SafeSharp — standing instructions for Claude Code

Working name: SafeSharp (provisional). Owner is an experienced C#/.NET Lead Engineer. The whole project is in English: communication with the owner, code, identifiers, commits, tests and documentation.

## Mission
Build a small, memory-safe systems language that is a STRICT SUBSET of standard C#. Every accepted application source file must also compile, unchanged, with the official C# compiler (with a compatible reference library when needed). Native target uses deterministic ownership-based memory management, no tracing GC, no CLR. Managed target is ordinary .NET with its usual GC. Preserve observable C# semantics within the specified subset; additional static restrictions may reject valid C# programs. Do NOT implement all C#, .NET or Rust. Production compiler implementation must be C#; external open-source tools/libraries (Roslyn, LLVM, Clang/linker, rustc as test oracle) are allowed. Do NOT use Rust as permanent backend.

## Read first
Read in full before implementing:
- docs/01-language-spec.md — normative experimental subset.
- docs/02-architecture.md — IR, analysis and backend.
- docs/03-verification.md — mandatory tests and safety gates.
- docs/04-roadmap.md — milestones, workflow and immediate task.
- docs/05-references.md — upstream references and license rules.
If these disagree, language spec governs semantics; document unresolved ambiguities in an ADR instead of guessing. Keep this file short and detailed docs current. Maintain docs/STATUS.md and docs/decisions/ as work evolves.

## Non-negotiable
- Fail closed. Unsupported syntax, operations, types, unresolved symbols, unsafe APIs or incomplete analysis produce actionable diagnostics; no silent fallback or fake backend output.
- Validate with Roslyn, then enforce semantic allowlist. No new syntax, changed observable C# behaviour, arbitrary NuGet/BCL, reflection, unsafe user code, or hidden CLR dependency in native output.
- Correctness before optimization. No unjustified LLVM noalias, nsw, nuw, inbounds, readonly, nonnull or alignment metadata. Verify LLVM IR; test optimized/unoptimized binaries.
- Codegen, runtime intrinsics, allocators, ABI and FFI are trusted boundaries. Tests do not prove soundness. Never claim production safety or superiority to Rust/.NET without evidence.
- Use Rust for ownership, IR and equivalent safety tests; use C# specification and execution for actual C# semantics. Do not blindly port all of rustc or its type system.
- Do not count skipped/unsupported tests as passed. Rejections must be for intended reasons. Track third-party provenance and licenses.
- Do not access secrets, change system configuration, install global packages, push remotes or delete unrelated files without owner approval. Inspect VM first; report missing prerequisites. Prefer repo-local tooling/pinned versions.
- Use small vertical slices, tests first, reproducible commands and deterministic diagnostics. Commit only if authorized. No scope creep. Separate implementation from adversarial review; use independent reviewers if available.
- Update docs/STATUS.md with completed work, exact command results, failures, next task and exclusions each session.

## Immediate action
Follow bootstrap and M0/M1 in docs/04-roadmap.md. Inspect repo, OS/architecture, SDK, Rust, LLVM/Clang, Git and disk. Write concise plan and implement smallest genuine vertical slice: one C# method returning an int, Roslyn validation, own typed MIR, actual LLVM output, native executable and automated .NET-vs-native differential test. If toolchain setup blocked, report evidence and do independently testable work. Continue ownership only after vertical slice passes.
