# Third-party components

No third-party source code or tests have been copied into this repository, and no third-party binaries are redistributed. The components below are restored from NuGet or used from existing installations.

| Component | Version | License | Use |
| --- | --- | --- | --- |
| Microsoft.CodeAnalysis.CSharp (Roslyn) | 5.9.0 | MIT | C# parsing and semantic analysis in the compiler |
| Microsoft.NET.Test.Sdk | 18.10.2 | MIT | Tests only |
| xunit.v3 | 3.2.2 | Apache-2.0 | Tests only |
| xunit.runner.visualstudio | 3.1.5 | Apache-2.0 | Tests only |
| LLVM `opt` and `llc` | 19.1.0 | Apache-2.0 with LLVM exceptions | External tools, from a .NET SDK workload pack |
| rustc | 1.92.0 | MIT or Apache-2.0 | Tests and benchmarks only: external tool that judges hand-written and generated Rust programs, and compiles the Rust side of the benchmarks |
| Microsoft Visual C++ linker and static C runtime | 14.51.36231 | Visual Studio license terms | External linker; runtime code is linked into produced executables |
| Windows SDK libraries | 10.0.26100.0 | Windows SDK license terms | Import and C runtime libraries linked into produced executables |

Package licenses come from the metadata of the restored packages. Transitive NuGet dependencies are listed in each project's `packages.lock.json` and have not been reviewed individually. Review the Visual Studio and Windows SDK redistribution terms before distributing produced executables.
