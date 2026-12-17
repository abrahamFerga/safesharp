# Starting the project with Claude Code

This package contains the initial technical context for SafeSharp. It does not contain a compiler yet. It is meant for a VM where Claude Code can work on a new or existing repository without overwriting unrelated files.

1. Extract the ZIP at the root of the folder that will become the repository. CLAUDE.md and docs/ must sit directly in that root (not inside an extra folder).
2. Open a terminal in that folder and start Claude Code with the claude command (if it is already installed and authenticated).
3. Copy and paste this prompt:

~~~
Read CLAUDE.md and all five design documents under docs/ (01–05), plus docs/STATUS.md, in full. This is the project specification. Do not assume previous chat context.

I want you to build SafeSharp, a strict source-compatible subset of standard C# that compiles to native machine code without a CLR or garbage collector; the exact same accepted source files must also compile and run under the official C# compiler/.NET GC. The compiler itself must be implemented in C#. Use Roslyn for frontend, our own small typed MIR and static ownership/borrow analysis inspired by Rust, and LLVM for native code generation. Reuse upstream Rust tests and compare behavior with rustc where semantically equivalent, and always use official C# as the compatibility oracle.

Start with M0 and M1 in docs/04-roadmap.md. Inspect the VM and current repo, identify the toolchain, and record a short plan and decisions. Then implement a real end-to-end vertical slice compiling an unchanged C# Program.Main that returns 42, via Roslyn -> SafeSharp MIR -> LLVM -> native executable. Test the same source against ordinary dotnet and verify the native binary does not depend on CLR/GC. Include negative tests for invalid and unsupported programs. Keep the design small and fail closed. Do not attempt arbitrary .NET compatibility or implement all Rust features. Do not claim safety or performance not measured. If prerequisites need global installation, ask me first and continue with locally testable work.

Use tests before broad implementation, run actual builds/tests, fix failures, and update docs/STATUS.md with evidence. Do not stop after only generating a plan if you can safely complete the vertical slice. Do not start M2 until the M1 gate is genuinely passing. Use English for everything: summaries and decisions presented to me, code and technical documentation.
~~~

In later sessions, ask it to read CLAUDE.md, docs/STATUS.md and the relevant documents/ADRs, and to continue with the next acceptance criterion. For an independent review (for example with ChatGPT/Codex), hand over the diff and the docs, and ask the reviewer to look for counterexamples involving aliasing, CFG, escapes, drops and LLVM UB, as well as to reproduce the tests.

The name SafeSharp is provisional. OS, architecture, versions, the project's own license and timelines must be validated. The initial scope decisions are proposals to unblock development, not guarantees or immovable requirements.
