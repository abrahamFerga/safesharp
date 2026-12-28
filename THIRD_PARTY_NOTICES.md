# Third-party components

No third-party source code or tests have been copied into this repository (for data, see below), and no third-party binaries are redistributed. The components below are restored from NuGet or used from existing installations.

| Component | Version | License | Use |
| --- | --- | --- | --- |
| Microsoft.CodeAnalysis.CSharp (Roslyn) | 5.12.0 | MIT | C# parsing and semantic analysis in the compiler |
| .NET SDK and runtime | 11.0.101 with 11.0.1 | MIT | Builds and runs the compiler. Nothing of it is in produced executables |
| `Microsoft.DotNet.ILCompiler` with its runtime packages, and `Microsoft.NET.ILLink.Tasks` | 11.0.1 | MIT | Tests and benchmarks with Native AOT only |
| Docker image `mcr.microsoft.com/dotnet/sdk` | 10.0.401-noble-amd64, by digest | MIT for .NET; the packages of Ubuntu have their own licenses | Base of `tools/linux/Dockerfile`, a place to run the tests |
| Microsoft.NET.Test.Sdk | 18.10.2 | MIT | Tests only |
| xunit.v3 | 3.2.2 | Apache-2.0 | Tests only |
| xunit.runner.visualstudio | 3.1.5 | Apache-2.0 | Tests only |
| LLVM `opt.exe` and `llc.exe` for Windows x64 from NuGet | 19.1.0 | Apache-2.0 with LLVM exceptions; the NuGet package itself is MIT | External tools on Windows (ADR-0029, 2.4). `tools/windows/bootstrap.ps1` restores `Microsoft.NETCore.App.Runtime.AOT.win-x64.Cross.android-arm` 10.0.12 from NuGet, checks it against `toolchain-lock.json` (`llvm`) and copies the two files to `artifacts/`, which git ignores. Nothing of them is in produced executables. |
| rustc | 1.92.0 | MIT or Apache-2.0 | Tests and benchmarks only: external tool that judges hand-written and generated Rust programs, and compiles the Rust side of the benchmarks |
| Microsoft Visual C++ linker and static C runtime | Discovered, not pinned; last recorded 14.51.36231 | Visual Studio license terms | External linker; runtime code is linked into produced executables |
| Windows SDK libraries | Discovered, not pinned; last recorded 10.0.26100.0 | Windows SDK license terms | Import and C runtime libraries linked into produced executables |
| LLVM `opt` and `llc` for Linux x64, with their `libc++.so.1` and `libc++abi.so.1` | 19.1.0 | Apache-2.0 with LLVM exceptions; the NuGet package itself is MIT | External tools on Linux (ADR-0015). `tools/linux/bootstrap.sh` restores `Microsoft.NETCore.App.Runtime.AOT.linux-x64.Cross.android-arm` 10.0.12 from NuGet, checks it against `toolchain-lock.json` and copies these four files to `artifacts/`, which git ignores. Nothing of them is in produced executables. |
| GitHub Actions `actions/checkout` | v7.0.1, commit `3d3c42e5aac5ba805825da76410c181273ba90b1` | MIT | CI only: checks out the repository on the runners (`.github/workflows/ci.yml`). Runs on GitHub's runners, never in produced executables. Its bundled npm dependencies are listed in `.licenses/` of its repository and have not been reviewed individually. |
| GitHub Actions `actions/upload-artifact` | v7.0.2, commit `cf430e030ddbb5b0abf93d22962f4752f3646cd9` | MIT | CI only: uploads the TRX files. Same remarks as `actions/checkout`. |
| GCC driver and GNU ld (binutils) | Discovered, not pinned; recorded in `toolchain-lock.json` | GPL-3.0-or-later | External linker on Linux; nothing of them is in produced executables |
| GCC `crtbeginS.o` and `crtendS.o` | Same as the GCC driver | GPL-3.0-or-later with the GCC Runtime Library Exception | Linked into produced Linux executables. `libgcc.a` is searched, but no member of it was linked into `Return42`. |
| glibc start files `Scrt1.o`, `crti.o` and `crtn.o` | Same as glibc | LGPL-2.1-or-later; the start files carry an additional permission for linking, not yet checked file by file | Linked into produced Linux executables. `libc_nonshared.a` is searched, but no member of it was linked into `Return42`. |
| glibc `libc.so.6` and `libm.so.6` | Discovered, not pinned; recorded in `toolchain-lock.json` | LGPL-2.1-or-later | Linked dynamically: produced Linux executables need them at run time, but do not contain them |

## Algorithms from published descriptions
These are implementations of published algorithms, written for this project. Their names and constants are those of the authors.

| Algorithm | Author | Where |
| --- | --- | --- |
| SipHash-1-3 | Jean-Philippe Aumasson, Daniel J. Bernstein | `src/SafeSharp.Library/TextHash.cs` |
| The finalizer of MurmurHash3 | Austin Appleby | `src/SafeSharp.Frontend.Roslyn/MethodLowerer.Calls.cs` |
| FNV-1a | Glenn Fowler, Landon Curt Noll, Kiem-Phong Vo | `examples/m5/WordCount.cs` |

## Data
| Data | Origin | License | Where |
| --- | --- | --- | --- |
| Categories and simple case mapping of characters | Read from the running .NET 11.0.1 by `CharTablesTests`; .NET takes them from the Unicode Character Database | Unicode License v3; .NET is MIT | `src/SafeSharp.Library/CharTables.cs`, and with it every produced executable that uses them |

## Notes
Package licenses come from the metadata of the restored packages. Transitive NuGet dependencies are listed in each project's `packages.lock.json` and have not been reviewed individually. Review the Visual Studio and Windows SDK redistribution terms before distributing produced executables. On Linux, which members of `libgcc.a` and `libc_nonshared.a` are linked depends on the program; the list above was read from the link map of `examples/m1/Return42.cs` on 2026-12-21 (`-Wl,-Map`).
