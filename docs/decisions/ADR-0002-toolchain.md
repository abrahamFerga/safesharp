# ADR-0002: Target, toolchain and backend

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16.

## Context
docs/04 prefers Linux x86-64 if the machine is Linux. This machine is Windows 11 x64, and its only WSL distribution belongs to Docker Desktop. LLVM and Clang are not installed. Global installation requires owner approval.

The .NET SDK's Mono AOT cross-compiler packs, already installed as a workload dependency, contain `opt.exe` and `llc.exe` 19.1.0 signed by Microsoft. They include the X86 target, default to `x86_64-pc-windows-msvc` and produce COFF objects. The MSVC linker and the Windows SDK are installed with Visual Studio.

## Decision
- Single target: `x86_64-pc-windows-msvc`, baseline x86-64 (no host CPU features).
- SDK 10.0.401 through `global.json`. Roslyn package 5.9.0, the same version as that SDK's `csc`. Package versions are exact and lock files are committed. (Replaced by [ADR-0020](ADR-0020-csharp-15-unions.md) on 2026-12-23: SDK 11.0.101, Roslyn 5.12.0, `net11.0`. The rule that the package has the version of the SDK's `csc` stays.)
- Application sources use C# 12, the version proposed in docs/01. (Replaced by ADR-0020: C# 15, whose syntax beyond C# 12 stays outside the subset except where an ADR admits it.) The compiler itself uses C# 14. Managed options: nullable enabled, overflow checking off, unsafe off.
- The backend is textual LLVM IR written by C# code. Pipeline: `opt -passes=verify`; for O3, `opt -passes=default<O3>` and verify again; `llc`; `link.exe` with the static C runtime (`libcmt.lib`).
- Discovery requires LLVM 19.1.0 exactly. (Since WP-02 on 2026-12-24, [ADR-0029](ADR-0029-decisions-and-direction.md) 2.4: LLVM comes from NuGet on every host. The compiler takes `SAFESHARP_LLVM_BIN`, or the folder in `artifacts/` where the bootstrap put the tools that it checked, if the compiler is in the repository. It no longer searches the packs of the .NET SDK in `C:\Program Files\dotnet\packs`, whose tools can have the same version and other bytes.) MSVC and the Windows SDK are found in known locations. `SAFESHARP_LLVM_BIN`, `SAFESHARP_MSVC_DIR` and `SAFESHARP_WINSDK_LIB` override it. A wrong override is an error; there is no fallback.
- Pinned and observed versions and hashes are recorded in `docs/toolchain-lock.json`.

## Alternatives
- Installing LLVM/Clang globally: not needed, and it would need approval.
- LLVMSharp with libLLVM: typed module building, but it adds a large native dependency and makes output harder to inspect. Reconsider when IR construction becomes error-prone.
- Linux x86-64 in a container: closer to the original preference, but requires downloading a toolchain image.
- Generating C or Rust: excluded by the project instructions.

## Consequences
- The LLVM build is an implementation detail of .NET, and a package on NuGet could be withdrawn. Its hash is pinned, so any copy will do.
- The pack has no `clang`, `llvm-as` or sanitizer runtimes, so ASan/UBSan builds are not available yet.
- MSVC and Windows SDK versions are discovered (highest usable version), not pinned.

## Invariants
- Only `VerifiedMirProgram` can be given to the emitter.
- No module reaches `llc` without passing the LLVM verifier.
- Tools are started without a shell, in a private temporary directory. `link.exe` searches the current directory for libraries first, so running it in the caller's directory would let a local `libcmt.lib` or `libucrt.lib` replace the C runtime.
- `LINK`, `_LINK_`, `LIB` and `LINK_REPRO` are removed from the environment of the tools.
- Output is written to a temporary file and renamed only on success, except with `-o -`, which writes the text of `emit-mir` and `emit-llvm` to standard output ([ADR-0029](ADR-0029-decisions-and-direction.md), 2.9). The source file stays open without write or delete sharing until then, so no spelling of the output path can replace it. This holds on Windows only: Linux ignores open files when it renames. There, since step 7 of [ADR-0015](ADR-0015-linux-x64-target.md), the commands compare the device and inode of the output path with those of the source and refuse the path if they are equal; before, a symbolic link to the source's folder could replace the source. On both hosts the output path must name a regular file or nothing: a device, a pipe, a socket or a folder is refused before anything is written (ADR-0015, "Hardening after the merge of steps 4, 7 and 8"). Without that check, the rename would replace a device, a FIFO or a socket with a regular file on Linux, and on Windows the file of a Unix domain socket and the files that WSL makes for a FIFO and for devices. The rename fails on a folder. For a device or a named pipe on Windows, the command would fail before the rename, with a message about the temporary file.
- Every external process has a time limit that also covers descendants holding its output open.

## Test coverage
`LlvmToolchainTests` (verifier rejects bad modules, data layout matches), `LlvmEmitterTests` (no unjustified attributes or flags), `CliTests` (determinism, unusable toolchain, linker variables), `ReviewRegressionTests` (library search, optimizer use, temporary files, time limits), `GateTests` (PE header, imports and image contents).

## Open questions
Looked at again on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), section 3): the second target is ADR-0015; no sanitizer toolchain for now (2.22).

- Whether to add Linux x86-64, and with which LLVM distribution: decided in [ADR-0015](ADR-0015-linux-x64-target.md), which extends this ADR for Linux. Its steps 2, 3, 4, 7 and 8 were implemented and merged into `main` on 2026-12-21. Steps 5, 6 and 9 were merged into `main` on 2026-12-22.
- Whether a sanitizer-capable toolchain should be installed before M2 introduces heap memory.
