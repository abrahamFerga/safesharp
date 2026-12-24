# ADR-0032: Programs of more than one file

Status: accepted on 2026-12-24 in the terms of [ADR-0029](ADR-0029-decisions-and-direction.md), direction 7, which decided the command, the single compilation and that `partial` stays rejected. The details below were decided under the authority that the owner delegated on 2026-12-16. It is WP-08 in docs/DIRECTION.md. Extends [ADR-0012](ADR-0012-structs-and-classes.md) and [ADR-0015](ADR-0015-linux-x64-target.md) (outputs).

## Context
Every command takes exactly one source file. The flagship (`examples/v01`) has seven, and a script joins them to find out what SafeSharp rejects. The official compiler takes any number of files into one compilation; for most programmers, `dotnet build` finds the files in the folder of the project.

In C#, a file is a unit only for `using` directives, for `namespace N;` and for types that are `file`. Everything else belongs to the compilation. The language does not say in which order files are: only the initializers of static fields of a `partial` type could tell, and SafeSharp has neither.

## Decision
### 1. Sources
- `check`, `contracts`, `emit-mir`, `emit-llvm` and `build` take one or more paths. All files are **one compilation and one native program**, with one entry point.
- A path to a file is that source file, whatever its name ends with, as today.
- A path to a folder stands for **the files that `dotnet build` compiles for a project in that folder with default settings**: every `*.cs` file in it and in the folders below, except those in `bin` and `obj` directly in the folder, and those in any folder whose name starts with a dot. Measured with SDK 11.0.101 on Linux: `sub/bin/E.cs` and `sub/.G.cs` are compiled, `bin/x/B.cs`, `obj/C.cs`, `.hid/D.cs` and `sub/.h/F.cs` are not. The names are compared without regard to case on every host. That is what MSBuild does on Windows. On Linux it takes `X.CS` too, but whether it leaves out `OBJ` depended on the other folders in two experiments; SafeSharp always leaves it out.
- Project files are not read. A project that adds or removes files, has implicit `using` directives or references another project is described wrongly by its folder. The error then comes from the official compiler, such as CS0246, or from the tests on .NET; nothing is accepted that the listed files do not contain.
- A folder that is reached through a link, below the folder that was named, is an error (SS001). Links could form a cycle or lead out of the folder, and no program needs them.
- A folder without a source file is SS001, and so is a file that cannot be read. The same full path twice, also through a folder, is wrong usage (exit code 2): .NET warns there and ignores one of them.

### 2. Order
- **The order on the command line decides nothing.** The compiler first sorts all files by their path, as diagnostics show it, compared by UTF-16 units with `/` as the separator on every host.
- This order is needed. Lowering takes the types and methods in the order of their declarations, so MIR, LLVM IR and the names of functions with equal names depend on it. Whether a program is accepted and what it does must not.
- The LLVM module names the file with the entry point as its source, which for one file is what it does today.

### 3. Diagnostics
- Each has the path of its own file: as it was given, or the given folder and the path below it with the separator of the host.
- Those without a place come first, then by path, then by line and column.
- SS002 (encoding) has no line. It names the file in its message.
- The limits of SS103 on nesting and arrays hold for each file, all others for the program, as today.
- The stages stay: a stage runs only if the one before found no error in any file. So an error of the official compiler in one file hides those of SafeSharp in another.

### 4. Language
- `using` directives belong to their file, as in C#. `global using` stays SS100: a file would no longer say what it needs. `file` types and `partial` stay SS100.
- Everything is one assembly, so `internal` reaches across files. A second project, such as `SafeSharp.Core` of the flagship, is WP-15.

### 5. Outputs
- All sources stay open until the output is published, as the one source does today, and the output must not be any of them. On Windows, this protects each of them under every name; on Linux, the device and inode of each are compared (ADR-0015).
- An output inside a named folder is allowed if it is not a source. An output that ends in `.cs` in such a folder would be a source of the next run; that is the user's choice.

### 6. Tests
- A fixture can be a folder `id/` next to `id.json`. `diagnosticFile` in the metadata names the file of the expected diagnostic, with `/`. .NET compiles the same files.

## Alternatives
- **Reading the project file.** Then the folder would never be described wrongly. But a project is a program for MSBuild: running it runs arbitrary code, and reading only a part of it guesses. The caller can list the files instead.
- **Only a list of files,** which the shell can expand. Enough on Linux; `cmd.exe` does not expand `*.cs`, and `**` differs between shells.
- **Every `.cs` file of a folder, or none of the folders below.** Simpler to say, but the same folder would then be another program for `dotnet build`, which is the comparison that matters.
- **Following links to folders,** as .NET does, with a check for cycles. More code for no known use.
- **Ignoring a file that is given twice.** It would hide a mistake in a script.
- **One module for each file, compiled separately.** Needed for speed one day, not for a program of seven files; the analyses look at the whole program (ADR-0009, ADR-0021).

## Invariants
- The set of files of a folder is the one of `dotnet build` with default settings, for a folder without links and without another spelling of `bin` and `obj`.
- Every order of the same paths gives the same diagnostics, the same MIR and the same LLVM IR.
- No command replaces any of its sources.
- A diagnostic never has the path of another file.

## Test coverage
- **Command line:** two files; a folder; a file and a folder; the same file twice, also written in another way and through the folder; an empty folder; a missing file among others; an output that is the second source, also through a link; `bin`, `obj` and names with a dot at each level, compared with the files that MSBuild lists for the same folder; a link to a folder.
- **Diagnostics:** in the second file, in the text and JSON format; in both files, in the order of the paths; an error of the official compiler across files; SS002 in one of two; two entry points; none; `global using`, `partial` and `file` types over two files.
- **Differential fixtures:** a folder with `using` directives that differ by file, one namespace in two files, two namespaces, generic code used from another file, and a method that lends across files.
- **Order:** the files of every such fixture, rotated and reversed, give the same LLVM IR.
- **Example:** `examples/m7/Ledger/`, a program of several files, on both targets, as the gate of WP-08 asks.

## Files that look generated
The official compiler does not track null in files such as `Model.g.cs` or those that start with `// <auto-generated/>`. That changes its warnings but no program. SafeSharp needs to know which types can be null, so it treats every file as written by hand.

## Corrected during the implementation
The first version of this decision said that lowering numbers everything by its first use from the entry point, so that no order could matter. The test of the order showed on the same day that this is wrong. Sorting the files replaced the claim.
