# ADR-0015: A second native target, Linux x64

Status: accepted by the owner on 2026-12-18, with the recommended choices for LLVM, glibc and the stack. The same day the owner approved merging M6, the downloads on the VM and a local Linux. Steps 2 to 9 of the order of work are done and merged into `main`, each at the owner's request: steps 2, 3, 4, 7 and 8 on 2026-12-21, steps 5, 6 and 9 on 2026-12-22; see "Order of work" and the section of each step. The hardening of the output path and of core dumps after the merge of steps 4, 7 and 8 was done on the branch `claude/linux-hardening-dd8794` and merged into `main` on 2026-12-22 (d88d12f), at the owner's request to merge every branch that can be merged; see "Hardening after the merge of steps 4, 7 and 8". The GitHub Actions workflow of decision 8, [ADR-0022](ADR-0022-continuous-integration.md), was merged into `main` on 2026-12-22 and accepted with that merge. The questions to the owner from the two records of step 9 and from the hardening were answered on 2026-12-23 by [ADR-0029](ADR-0029-decisions-and-direction.md); see "Open questions". Steps 2 and 3 were tested on a Claude Code cloud VM and in three full runs on Windows; the first of these had an intermittent failure from a flaw in a test of `NestingTests`, which was corrected (STATUS.md). Before steps 5 and 6 were merged, their code passed the full suite in trial merges with the same code as the merges: on Windows 582 unit tests, and 1,226 passed and 161 Linux-only skipped of 1,387 integration tests; twice on Linux, on cloud VMs, 582 unit tests, and 1,372 passed and 15 Windows-only skipped of 1,387 integration tests (the records of step 9, `docs/reviews/adr-0015-step9-review.md` and `docs/reviews/adr-0015-step9-random-tests.md`). The merge of M7 and M8 into `main` (b9574d1), with steps 2 to 9 and CI, passed the full suite on the cloud VM: 974 unit tests, and 1,677 passed and 15 Windows-only skipped of 1,692 integration tests (STATUS.md); GitHub's `main` at b0590d4 has the same code apart from one comment. In CI on `main`, Windows had no failures, and on Linux 36 crash tests of the checked heap did not finish within 60 seconds; see decision 8. The merges of 2026-12-22 on the owner's Windows computer (9af7224 to b3b7de2), among them the hardening, had not run on Linux when this was written; the owner asked the same day to push them to GitHub's `main`. On Windows, the full suite of b3b7de2 passed: 1,026 unit tests, and 1,614 passed, 0 failed and 238 Linux-only skipped of 1,852 integration tests (STATUS.md). On Windows this ADR leaves the executables the same, but some tests change (see "Consequences"); [ADR-0019](ADR-0019-errors-of-reading-and-writing.md), merged with step 5, changes the Windows executables that write or read. Where it applies, it extends [ADR-0002](ADR-0002-toolchain.md), [ADR-0003](ADR-0003-observable-semantics.md), [ADR-0007](ADR-0007-arrays.md), [ADR-0010](ADR-0010-recursion.md) and [ADR-0011](ADR-0011-text-and-console.md).

## Context
The integration suite can only run on Windows x64. `NativeToolchain.Locate` rejects every other host, so on Linux about 1,049 integration tests would fail, not skip. The 425 unit tests start no processes and look host-independent. That has not been checked on Linux yet. (On 2026-12-21 all unit tests, 560 by then, passed on Linux.)

The motivating host is a Claude Code cloud VM: Ubuntu 24.04 x64, 4 vCPU, 16 GB RAM, 30 GB disk, with rustc, clang and gcc, and without .NET. The session that started this work reported those numbers. Nobody here had inspected that VM when this ADR was accepted; the facts found on 2026-12-21 are in "Implementation of steps 2 and 3".

### What depends on Windows today
| Where | What |
| --- | --- |
| `NativeToolchain` | Rejects hosts other than Windows x64. Finds `opt.exe` and `llc.exe` in the win-x64 pack, `link.exe` and `libcmt.lib` of MSVC, and the libraries of the Windows SDK. |
| `NativeBackend` | `link.exe` with `/STACK:64MB` and `/Brepro`. Removes `LINK`, `_LINK_`, `LIB` and `LINK_REPRO` from the environment of the tools. |
| `LlvmEmitter` | Triple `x86_64-pc-windows-msvc`, data layout with `m:w`. |
| `LlvmRuntime` | `_write` and `_read` with 32-bit counts, `_exit`, `_setmode` for binary mode; every program calls `SetThreadStackGuarantee` of kernel32 ([ADR-0010](ADR-0010-recursion.md)), and programs that write or read also call `GetStdHandle` and `WriteFile` of kernel32 and `_get_doserrno` ([ADR-0019](ADR-0019-errors-of-reading-and-writing.md)). Error messages end with `\n`, and the C runtime's text mode on standard error turns it into `\r\n`. |
| Frontend | `Console.WriteLine` lowers to the literal `"\r\n"` (`MethodLowerer.Calls.cs`). |
| CLI | `Publish` relies on Windows file sharing: renaming onto the open source file fails. On Linux `rename` ignores open files, so `-o link/p.cs`, through a symbolic link to the source's folder, would replace the source. |
| Tests | Exit statuses `0xC00000FD` and `0xC0000005`. `ComSpec`. PE headers, `KERNEL32.DLL` as the only import, 64 MB stack reserve. `VirtualAlloc`, `SetErrorMode` and `_ui64toa` in `CheckedHeap`. `\r\n` in 34 fixture files and in the expected failure messages. `safesharp.exe`, `dotnet.exe`. The `\\?\` path spelling. Planted `kernel32.lib` and `libcmt.lib`. |

The uncommitted M6 (ADR-0014) adds a failure message, `null reference`, but no new imports from the operating system or the C runtime.

### This machine (2026-12-18)
- Windows 11 Pro x64. WSL 2.6.3, kernel 6.6.87. The only distribution is `docker-desktop`, which belongs to Docker Desktop and is not meant for development.
- Docker Engine 29.1.3 is running with linux/amd64 containers. No Ubuntu or .NET image is present.
- No clang, lld or gcc on Windows. rustc 1.92.0.
- The win-x64 `llc.exe` 19.1.0 already writes Linux code. For `x86_64-unknown-linux-gnu` it produced an ELF64 x86-64 relocatable object. `opt.exe` reports the data layout `e-m:e-p270:32:32-p271:32:32-p272:64:64-i64:64-i128:128-f80:128-n8:16:32:64-S128`. A 20,000-byte frame becomes a single `subq $20008, %rsp` without stack probes. With `"probe-stack"="inline-asm"` the frame is allocated one page at a time, and each page is written (`movq $0, (%rsp)`).

### The local Linux (2026-12-18)
`tools/linux/Dockerfile` builds the image `safesharp-linux-dev` in the Docker of this machine. It starts from `mcr.microsoft.com/dotnet/sdk:10.0.401-noble-amd64@sha256:0eeb52c76e35a5431ca707ad2bc75e38006a05393045d8532ae44c15d9474523` and adds gcc, libc6-dev and binutils. Inside, `versions` reports:

| | |
| --- | --- |
| System | Ubuntu 24.04.5 LTS, kernel 6.6.87.2-microsoft-standard-WSL2, x86_64 |
| .NET SDK | 10.0.401 |
| gcc | 13.3.0 (Ubuntu 13.3.0-6ubuntu2~24.04.2), `-dumpmachine` `x86_64-linux-gnu` |
| ld | GNU ld 2.42. `gcc -print-prog-name=ld` prints only `ld`, so gcc finds it through `PATH`. |
| glibc | 2.39 (Ubuntu GLIBC 2.39-0ubuntu8.13) |
| Limits | `ulimit -s` 8192, `ulimit -c` 0. `core_pattern` is a pipe to `/wsl-capture-crash`, which ignores a limit of 0; see "Hardening after the merge of steps 4, 7 and 8". |
| libicu | 74 |
| rustc | not installed |

A throwaway container downloaded the LLVM pack with `<PackageDownload Version="[10.0.12]">` and found:
- NuGet's `.nupkg.sha512` equals the catalog SHA-512 above.
- `Microsoft.NETCore.App.MonoCrossAOT.versions.txt`: `95017c711e6afc1085133d440e42b4bd78155701 10.0.12`.
- NuGet keeps the executable bit for the owner (`rwxr--r--`).
- SHA-256: `opt` `99464211ff7ba2175408c935d17ca375a99c564e88b476581e9b3d59af81d011`, `llc` `8b53230508c94cda4ee541be27e7f9957becd32d5e2522f3be1bbe4c61079662`.
- `opt` has RUNPATH `$ORIGIN:$ORIGIN/../lib`, so it finds its `libc++.so.1`. It also needs `libz.so.1`, `libgcc_s.so.1` and glibc's libraries from the system.
- With only `PATH=/usr/bin:/bin` in the environment, both tools print `LLVM version 19.1.0`, and `llc` lists `x86-64`.

A hand-written module in the form of `Return42` (the method and `main`, both with `"probe-stack"="inline-asm"`) went through the planned pipeline at O0 and O3:
- The executable exits with 42 in an empty environment.
- It is `ET_DYN` (PIE), with interpreter `/lib64/ld-linux-x86-64.so.2`.
- `DT_NEEDED` contains only `libc.so.6`: `--as-needed` dropped `libm`.
- It has `BIND_NOW` and a non-executable `GNU_STACK`, and no RPATH, RUNPATH or TEXTREL.
- Its undefined dynamic symbols all come from the start files: `__libc_start_main@GLIBC_2.34`, `__cxa_finalize@GLIBC_2.2.5`, and the weak `__gmon_start__`, `_ITM_registerTMCloneTable` and `_ITM_deregisterTMCloneTable`. An executable linked against glibc 2.39 therefore needs glibc 2.34 or later to run.
- Two links of the same object were identical.

### Where LLVM 19 for Linux can come from
| Source | Size | Version | License | Notes |
| --- | --- | --- | --- | --- |
| NuGet `Microsoft.NETCore.App.Runtime.AOT.linux-x64.Cross.android-arm` 10.0.12 | 53,788,671 bytes; `opt` 60.5 MB, `llc` 60.5 MB, `libc++.so.1`, `libc++abi.so.1` | Same package version as the Windows pack in `toolchain-lock.json` | Package MIT. LLVM: Apache-2.0 WITH LLVM-exception, listed in its `THIRD-PARTY-NOTICES.TXT` | Microsoft-signed. NuGet catalog SHA-512: `XDocjpdnrL5DjANERySsVqsStpDyPgNWC0g4kt1mAs20eyT0WqbocZLmF+4waAjxvcrs1H1AokOmim2NhCL6Uw==`. Contains `data/UnixFilePermissions.xml`. |
| Official release `LLVM-19.1.0-Linux-X64.tar.xz` | 1,655,916,952 bytes | 19.1.0 | Apache-2.0 WITH LLVM-exception | Signature and attestation published. Also contains clang and lld. |
| Ubuntu 24.04 `llvm-toolchain-19` (universe) | | 19.1.1-1ubuntu1~24.04.2 | Apache-2.0 WITH LLVM-exception | Needs `apt` on the system. Not 19.1.0. |
| clang already on the VM | | Probably 18, the default of Ubuntu 24.04 (`llvm-defaults` 0.59~exp2) | | Wrong major version for the pin. |

The section "The local Linux" above shows that the Linux pack's `opt` and `llc` run on Ubuntu 24.04, report `LLVM version 19.1.0` and include the X86 target.

The pack contains no linker. On Linux, the linker is the system's. The GCC driver and GNU ld (binutils, GPL-3.0-or-later) are tools; nothing of them ends up in the executable. What does end up in a PIE:
- glibc's start files `Scrt1.o`, `crti.o` and `crtn.o`, and members of `libc_nonshared.a`, linked statically. Their license is LGPL-2.1-or-later. The start files carry an exception for linking; that still has to be checked file by file.
- GCC's `crtbeginS.o` and `crtendS.o`, and possibly parts of `libgcc.a`, under GPL-3.0 with the GCC Runtime Library Exception.
- `libc.so.6` and `libm.so.6`, linked dynamically.

LLVM's license is unchanged from ADR-0002.

.NET SDK 10.0.401 for linux-x64: `dotnet-sdk-10.0.401-linux-x64.tar.gz`, 240,059,572 bytes, SHA-512 published in the release metadata, runtime 10.0.12, MIT. Container images: `mcr.microsoft.com/dotnet/sdk:10.0.401-noble-amd64` (Ubuntu 24.04 with this exact SDK, 350,912,387 bytes compressed) and `ubuntu:24.04` (29,795,825 bytes compressed).

## Decision
### Targets
- `NativeTarget` has two values. `WindowsX64` is the current target, unchanged. `LinuxX64` is `x86_64-unknown-linux-gnu` with the data layout above, baseline x86-64 and glibc.
- The host decides the target. `build` writes an executable for the host and nothing else. Every other host stays SS300. On Linux the process must be x86-64, and the check of the linker below rejects musl and every distribution that has not been tested.
- `LlvmEmitter.Emit` takes the target as a parameter. Unit tests emit both targets on any host. On Windows, `opt.exe` verifies the Linux module and `llc.exe` turns it into an ELF object. Linking and running need Linux.
- MIR stays the same for both targets. `WriteLine` lowers to a MIR statement for the end of a line, not to the literal `"\r\n"`. The backend writes `\r\n` on Windows and `\n` on Linux, like .NET's `Environment.NewLine`. `emit-mir` then writes the same text on both hosts.

### Toolchain on Linux
- `opt` and `llc` 19.1.0 come from the Linux pack of the same version that Windows uses, 10.0.12. A tools project in the repository downloads it with `<PackageDownload Version="[10.0.12]">`. It lands in the user's NuGet cache, like every other package of the build, and nothing in the system changes.
- A bootstrap script checks the package before anything uses it. NuGet keeps a `.nupkg.sha512` file next to the package, and it must match the SHA-512 from the NuGet catalog (above). `toolchain-lock.json` records that value before the first download.
- The script then copies `tools/` to a folder in the repository that git ignores, so that discovery only ever sees a checked copy. NuGet keeps the owner's executable bit; the script sets the modes anyway. Last, it compares SHA-256 of `opt` and `llc` with `toolchain-lock.json`.
- Discovery on Linux uses only `SAFESHARP_LLVM_BIN`, which the bootstrap prints. It does not search the NuGet cache: that copy is unchecked and possibly not executable. Without the variable, `build` fails with SS300 and names the script. Both tools must report `LLVM version 19.1.0`, and `llc --version` must list `x86-64`. A wrong value is an error, without a fallback.
- The probes of discovery run like the tools themselves: in a private directory, with the environment below. Today `Probe` inherits both, so `LD_PRELOAD` and `LD_LIBRARY_PATH` would reach `opt` and `llc` there.
- `opt` and `llc` find the `libc++.so.1` of their own folder through their RUNPATH, so they need no `LD_LIBRARY_PATH`. They need `libz.so.1` from the system, which discovery's probe notices if it is missing.
- Linker: the GCC driver `/usr/bin/gcc`, or `SAFESHARP_LINKER` with the absolute path of a driver that accepts the same options.
- `gcc -dumpmachine` must print `x86_64-linux-gnu`, the name that Debian and Ubuntu use. Other distributions print other names. They fail closed with SS300 until they are tested.
- The versions of gcc, ld (`gcc -print-prog-name=ld`) and glibc are discovered and recorded, not pinned, as with MSVC.
- The compiler starts every tool by its absolute path. gcc itself finds `ld` in its own folders and then in `PATH`, which is only `/usr/bin:/bin`.
- Pipeline: `opt -passes=verify`; for O3, `opt -passes=default<O3>` and verify again; `llc -O<n> -filetype=obj -relocation-model=pic`; `gcc -pie -o <output> program.o -Wl,-z,relro -Wl,-z,now -Wl,-z,noexecstack -Wl,--build-id=none -Wl,--as-needed -lm`. The first tests may still change these options. Since 2026-12-23, `-Wl,--fatal-warnings` comes before the other `-Wl` options, so that a warning of ld fails the build ([ADR-0029](ADR-0029-decisions-and-direction.md), 2.17). PIE is Ubuntu's default; it is stated so that the defaults of other distributions do not matter.
- Every tool runs in a private temporary directory. Its environment contains only `PATH=/usr/bin:/bin`, `LC_ALL=C`, and `TMPDIR` set to that directory, so that gcc's temporary files stay in it. This is stricter than the list on Windows. It removes `LIBRARY_PATH`, `COMPILER_PATH` and `GCC_EXEC_PREFIX`, which choose libraries and programs. It removes `LD_RUN_PATH`, which adds an RPATH. It removes `LD_LIBRARY_PATH` and `LD_PRELOAD`, which could replace the `libc++` of `opt` and `llc`.
- glibc is linked dynamically. An executable needs `libc.so.6`. It also needs `libm.so.6`, but only if its object calls `fmod` or `fmodf`. LLVM turns `frem` on `double` and `float` into these calls, unless O3 computes the result in advance.

### Runtime on glibc
The runtime keeps its functions and messages. Only the declarations and a few details depend on the target, and a program still contains only what it uses.

| Windows (C runtime) | Linux (glibc) |
| --- | --- |
| `calloc`, `free` | the same |
| `i32 @_write(i32, ptr, i32)` | `i64 @write(i32, ptr, i64)`. `size_t` and `ssize_t` have 64 bits on x86-64. An `i32` declaration would leave the upper half of the register undefined. |
| `i32 @_read(i32, ptr, i32)` | `i64 @read(i32, ptr, i64)` |
| `_exit` | `_exit` |
| `_setmode` to binary mode | nothing: POSIX has no text mode |
| `\n` in messages, `\r\n` on standard error through text mode | `\n` |
| | `signal`, to ignore SIGPIPE |
| | `poll`, for a non-blocking standard output |
| | `pthread_attr_init`, `pthread_attr_setstacksize`, `pthread_attr_setguardsize`, `pthread_create`, `pthread_join`, for the stack |

- `write` can write less than it was asked to. On Linux the runtime repeats until everything is written. On `EAGAIN`, which happens if standard output was left non-blocking, it waits with `poll` and tries again; .NET also waits there (confirmed on the VM on 2026-12-21; see "Answers to the open questions" below). Other errors end the write and are ignored, as ADR-0011 says. [ADR-0019](ADR-0019-errors-of-reading-and-writing.md), decided on 2026-12-21 and in `main` since 2026-12-22 with step 5, replaces this: on Linux they end the program with a message and 134.
- Writing to a closed pipe ends a Linux process with SIGPIPE, unless the signal is ignored. .NET ignores it (confirmed on the VM on 2026-12-21; see "Answers to the open questions" below). The native program ignores SIGPIPE from its start, so it continues as .NET does and as the Windows build does, whose `_write` simply fails.

### Failing programs (ADR-0007)
- Same messages and status 134, through `_exit(134)`.
- On Linux an unhandled .NET exception also ends with 134: .NET calls `abort`, and `Process.ExitCode` reports a signal as 128 plus its number (confirmed on the VM on 2026-12-21; see "Answers to the open questions" below). The message still tells the two apart. The tests keep running .NET programs that fail inside a host that catches the exception. On Linux this also avoids core dumps.
- Linux exit statuses have 8 bits. Not every test keeps to small statuses, although ADR-0003 asks fixtures to:

  | Test | Expected status |
  | --- | --- |
  | `array_borrowed_by_functions` | 256 |
  | `owner_borrowed_twice_for_reading` | 357 |
  | `owner_moved_and_assigned_again` | 1235 |
  | `negative_exit_code` | -1 |
  | `Optimization_level_3_runs_the_optimizer` in `ReviewRegressionTests` | -1000 |

  Comparing only the low 8 bits would fail open: 256 becomes 0, which looks like success.
- The three M5 fixtures and the review test change, on both hosts: they write their value and return a small status. `negative_exit_code` stays Windows-only.
- Random programs also write their result, so both hosts compare all 32 bits.

### Stack (ADR-0010)
- **Probes.** On Windows, LLVM probes large frames through `__chkstk` by default. On Linux it does not; see the measurement above. Every function of a Linux module gets `"probe-stack"="inline-asm"`, so a frame cannot jump over the guard area. This is the first function attribute that the emitter writes. It only restricts code generation and promises LLVM nothing about the program, so docs/02 allows it. `LlvmEmitterTests` forbids every attribute today, including the word `attributes`. It will allow exactly this one, and only on Linux.
- **Size.** On Linux the main thread's stack comes from `ulimit -s`, usually 8 MiB, not from the executable. To keep ADR-0010's 64 MB on both targets, `main` starts the program on a thread with an explicit stack of 64 MiB (`pthread_attr_setstacksize`) and a guard of 64 KiB (`pthread_attr_setguardsize`), waits for it and returns its status. In glibc 2.34 and later, these functions are in `libc.so.6`. `pthread_attr_t` is an opaque object of 56 bytes in the x86-64 ABI of glibc; the runtime reserves 64 bytes, aligned to 16. This is trusted code at an ABI boundary.
- If one of these calls fails, for example because `RLIMIT_AS` is small, the program ends before any of its own code runs. It writes `safesharp: cannot start the main thread` and exits with status 134. It does not fall back to the stack of the main thread.
- The owner chose this thread on 2026-12-18; the alternatives are listed below.
- **Exhaustion.** SIGSEGV ends the process without a message, as `0xC00000FD` does on Windows. The tests see 139. This is weaker evidence than on Windows: SIGSEGV does not tell a full stack from any other invalid access, while `0xC00000FD` and `0xC0000005` differ. A handler on an alternate signal stack could compare the faulting address with the guard area and write a message. That stays an open question of ADR-0010. Since the review of step 9 (8856368), in `main` since 2026-12-22, every native program of the tests on Linux runs through the launcher, and `NativeProgram.Run` gives a program that signal N ended the exit code -N. So the tests see SIGSEGV as -11, where .NET alone reports 139; see "The guard" of step 8.

### Tests
A test helper `HostTarget` holds what differs: the line end, the status for stack exhaustion (`0xC00000FD` or 139) and for an invalid access (`0xC0000005` or 139), the names `safesharp` and `dotnet` with or without `.exe`, and a shell (`cmd /d /c` or `/bin/sh -c`). Since the review of step 9 (8856368), in `main` since 2026-12-22, both statuses are -11 on Linux, because the tests run native programs through the launcher; see "Stack".

| File | Linux |
| --- | --- |
| `Harness.cs` | Host names of the executables. `ExecuteInHost` stays. |
| `GateTests` | ELF checks instead of PE checks (below). The program runs with an empty environment; Windows keeps only `SystemRoot`. Expected output with the host's line end. |
| `FixtureTests`, `TextTests`, `RandomOwnershipTests`, `CheckedHeapTests` | The failure message ends with the host's line end. |
| Fixture loader | `\r\n` in `expectedOutput` means the host's line end; a lone `\n` stays. This is sound only while no fixture writes `\r` itself; today none does, and a new test keeps it that way. `"platforms": ["windows"]` marks `negative_exit_code`. |
| `StackTests` | 139 (-11 through the launcher since 2026-12-22; see "Stack"). Whether `Very_deep_recursion_works` (50,000 levels) can pass depends on the decision about the stack. With the thread of 64 MiB that the owner chose (see "Stack"), it passes on Linux since step 5. |
| `CheckedHeap` | See below. |
| `ProcessRunnerTests`, timeout test in `ReviewRegressionTests` | `/bin/sh -c` instead of `cmd`. |
| `ReviewRegressionTests`, linking | Files planted in the current directory are not linked: the libraries `libc.so`, `libc.a` and `libm.so`, and the start files `Scrt1.o`, `crti.o`, `crtn.o` and `crtbeginS.o`. These are the names that `-lc`, `-lm` and a PIE look for. The linker's variables have no effect. |
| `ReviewRegressionTests`, tools | `opt` and `llc` that are text files, with and without the executable bit, are SS300. |
| `ReviewRegressionTests`, source path | Instead of `\\?\`, the source path spelled as `./p.cs`, as `d/../p.cs`, and through a symbolic link to its folder. Each must exit with 3 and leave the source unchanged. `./p.cs` and `d/../p.cs` exit with 2 instead, as they did before this ADR: the command line refuses them first. The owner kept that on 2026-12-21 (see "Implementation of step 7"). |
| `ReviewRegressionTests`, temporary files | `Builds_leave_no_temporary_files` sets `TMPDIR`. `TMP` and `TEMP` mean nothing to .NET on Linux, so as it is written, the test would pass without checking anything. |
| The five tests above that expect a large status | They write the value and return a small status. |
| `CliTests`, `LlvmToolchainTests` | The Linux override variables. Tool names without `.exe`. The data layout of each target. |
| `LlvmEmitterTests` (unit) | Both targets, chosen explicitly. Linux: probes on every function, the glibc declarations, `\n`. |
| `RustOracleTests` | Unchanged. rustc must be 1.92.0 on both hosts. |

On Linux, the gate checks the executable with a small ELF reader in the tests: ELF64, little endian, `EM_X86_64`, `ET_DYN`. `PT_INTERP` is `/lib64/ld-linux-x86-64.so.2`.
- `DT_NEEDED` is `libc.so.6`. It also contains `libm.so.6`, exactly if the object calls `fmod` or `fmodf`; the check reads that from the object's undefined symbols, not from the source. `libgcc_s.so.1` must not appear.
- Every undefined dynamic symbol must be on the list of the runtime's imports above, or be one of the five that the start files bring: `__libc_start_main`, `__cxa_finalize`, `__gmon_start__`, `_ITM_registerTMCloneTable` and `_ITM_deregisterTMCloneTable`.
- There is no `DT_RPATH`, `DT_RUNPATH` or `DT_TEXTREL`. `PT_GNU_STACK` is not executable. The names of the .NET runtime must not occur, the same list as on Windows. The bootstrap script compares the result once with `readelf -d -l`.
- Added on 2026-12-22: since the review of step 9 (T2: c3b703d and 4d929c7), in `main` since 2026-12-22, the gate also refuses a loadable segment that is both writable and executable, and an executable without `DF_1_PIE`.

`CheckedHeap` on Linux:
- `mmap` reserves address space with `PROT_NONE`, and `mprotect` makes each object accessible, as `VirtualAlloc` does now.
- On free, the object's pages become `PROT_NONE` again. Memory is never unmapped, so addresses are never reused.
- `mmap` signals failure with `MAP_FAILED`, not with null. Every mapping counts against `vm.max_map_count`, usually 65,530. If `mmap` or `mprotect` fails, the checked heap writes its own message and exits with a status of its own. The tests report that status as a failure of the test environment. A failure there must never look like the SIGSEGV that a test of a crash expects.
- Its own digit loop replaces `_ui64toa`, and `write` replaces `_write`.

Intentional crashes must not create core dumps on the test host. The bootstrap starts the test run with a core file size limit of exactly 1 byte, soft and hard, and records `/proc/sys/kernel/core_pattern` and the limit. A limit of 0, as first planned here, does not stop a helper that `core_pattern` names through a pipe, such as apport, `systemd-coredump` or `/wsl-capture-crash`: the kernel ignores the limit for a pipe, except that 1 aborts the dump. In the local image on this machine, where Docker runs on the WSL kernel, the run of the merge of steps 4, 7 and 8 left 5 dumps, 47 MiB in all, on Windows in `%LOCALAPPDATA%\Temp\wsl-crashes`, despite `ulimit -c 0`. On GitHub's runner, whose `core_pattern` pipes to `systemd-coredump`, 36 crash tests of the checked heap did not finish within 60 seconds while `ulimit -c 0` was set, probably because of the dumps; not confirmed (2026-12-22). Changed on 2026-12-21 on the branch of the hardening, which was merged into `main` on 2026-12-22; see "Hardening after the merge of steps 4, 7 and 8", "Core dumps of intentional crashes".

Tests that apply to one host only are reported on the other as skipped, with the reason (`Assert.Skip` in xunit v3). They never count as passed.

### Both hosts
- Each host compares its own .NET with its own native executables. Fixtures and examples are the same files. Results of Windows and Linux are not compared with each other byte by byte.
- MIR is the same for both targets. A unit test emits LLVM IR for both from the same MIR and accepts only the intended differences: triple, layout, runtime declarations, probes, the line end, the stack thread and, since 2026-12-23, the stack that Windows keeps for its overflow (ADR-0010).
- STATUS.md reports results per host, with the number of skipped tests and the reason.
- `Load` runs half as many processes as there are processors, so 2 on the VM. The Windows run takes about 100 seconds with 32 logical processors. The VM will be much slower; it has to be measured.

### Order of work
1. Done on 2026-12-18: M6 is in `main`, and the Linux work continues on a branch from there. The local Linux exists (`tools/linux`).
2. Done, in `main` since 2026-12-21. On Windows, tests first: `NativeTarget`, the target as a parameter of the emitter, Linux IR for `examples/m1/Return42.cs`, unit tests, and toolchain tests in which `opt.exe` verifies the Linux module and `llc.exe` writes an ELF object.
3. Done, in `main` since 2026-12-21. On Linux, the vertical slice: the bootstrap, which installs the SDK into a folder of the repository and prints `DOTNET_ROOT` (the `safesharp` apphost needs it to find the runtime there); `Locate` and `Build` for Linux; host names in the harness; the ELF reader; `GateTests` with `m1/Return42.cs`; the M1 fixtures with invalid syntax and with an unsupported construct.
4. Done, in `main` since 2026-12-21. The runtime on glibc (`write`, `read`, line end, SIGPIPE), then text, fixtures and failing programs.
5. Done, in `main` since 2026-12-22. The stack thread and `StackTests`.
6. Done, in `main` since 2026-12-22. `CheckedHeap` on `mmap`.
7. Done, in `main` since 2026-12-21. Linux versions of the review regression tests, including the identity check of the output path.
8. Done, in `main` since 2026-12-21. The tests that expect a large exit status, and random programs that write their result. These are needed on Linux and change Windows too.
9. Done, in `main` since 2026-12-22. Rust oracle and random tests, the full suite on Linux, an independent review, STATUS.md. On 2026-12-22, at the owner's request, two cloud sessions worked on the random tests and on an independent review, each on its own branch: `claude/adr15-step9-random-tests` at 952633e, and `claude/adoring-einstein-kr2mko` at 1996098. `claude/adoring-einstein-kr2mko` is the branch of step 7, continued after its merge. Each tip changes only its record: 952633e adds the Windows run of 590361f and the owner's answer on the push, and 1996098 adds the Windows run of b02d2c8. Both were merged into `main` on 2026-12-22, at the owner's request to merge every branch that can be merged: `main` reached 1996098 by fast-forward, and dbba9ec merged 952633e. On `claude/adr15-step9-random-tests`, the random tests ran at scale on Linux (44,000 ownership programs, each also checked by rustc, 10,000 other programs and 4,000,000 MIR programs) and found no fault of SafeSharp; the four failures were faults of the test code, fixed there. On `claude/adoring-einstein-kr2mko`, an independent review closed gaps in the tests and fixed two defects: `build`, `emit-mir` and `emit-llvm` replaced an existing output that is a FIFO, a socket, a device or a link to one (T1 in its record: e81299a, 1dcca0c and b3de04d), and `tools/cloud/setup.sh` sometimes reported libicu as missing (T3: 9fd4866 and 057f577). Since the merge of the hardening on 2026-12-22, the check of "Hardening after the merge of steps 4, 7 and 8" replaces the review's on Linux and also refuses special files on Windows. At the owner's answer to its first question, every native program of the tests on Linux runs through the launcher; see "Open questions". After the merge of both branches and CI (1065b99), the full suite passed on the cloud VM: 586 unit tests, and 1,438 passed and 15 Windows-only skipped of 1,453 integration tests (STATUS.md). The records are `docs/reviews/adr-0015-step9-review.md` and `docs/reviews/adr-0015-step9-random-tests.md`. The review's first question and the question of the random tests about the push are answered; their other questions to the owner are still open.

Steps 4, 7 and 8 were done in parallel, on three branches, and merged together.

The slice is done when:
- all unit tests pass on Linux;
- `GateTests` with `m1/Return42.cs` passes on Linux: `dotnet build` and the native executables at O0 and O3 all exit with 42, the executables run with an empty environment, and the ELF checks pass;
- the full suite on Windows has the same counts as before;
- every other integration test has run once on Linux, and STATUS.md records how many passed, failed and were skipped, and why. Nothing beyond `Return42` is claimed.

## Implementation of steps 2 and 3 (2026-12-21)
Done on a Claude Code cloud VM; the full suite has also run on Windows since. Results per host are in STATUS.md.

### The VM
| | |
| --- | --- |
| System | Ubuntu 24.04.5 LTS, kernel 6.18.44-fc-v3140, x86_64, 4 vCPU, 15 GiB RAM, no swap |
| Limits | `ulimit -s` 8192, `ulimit -c` 0, `core_pattern` `core` (not a pipe), `vm.max_map_count` 65530, `randomize_va_space` 2 |
| .NET SDK | 10.0.401, installed by `tools/cloud/setup.sh` into `/opt/dotnet-10.0.401` after its SHA-512 was checked. The environment had to allow `builds.dotnet.microsoft.com`; `api.nuget.org` was reachable. |
| gcc | 13.3.0-6ubuntu2~24.04.1, `-dumpmachine` `x86_64-linux-gnu`; `gcc -print-prog-name=ld` prints `ld` |
| ld | GNU ld 2.42 (binutils 2.42-4ubuntu2.10) |
| glibc | 2.39-0ubuntu8.12 |
| Other | rustc 1.92.0, git 2.43.0, clang 18.1.3 with `/usr/bin/opt` and `/usr/bin/llc` (LLVM 18, ignored by discovery), `readelf`, libicu 74, zlib 1.3 |

### What exists
- `NativeTarget` (`WindowsX64`, `LinuxX64`) with triple and data layout, and `NativeTargets.Host`. `LlvmEmitter.Emit` takes the target. A Linux module gives every function `#0` and ends with `attributes #0 = { "probe-stack"="inline-asm" }`. Otherwise it equals the Windows module except for the header; a unit test checks exactly that for three programs.
- The runtime failed closed on Linux until step 4: every runtime function was SS300 "the native runtime function '…' is not implemented for x86_64-unknown-linux-gnu yet (ADR-0015)". Of the 297 modules that the Windows target emits for the sources in `tests/fixtures` and `examples`, 66 needed no runtime function and emitted for Linux then. Most of the others needed `free` or the allocation of arrays.
- `NativeToolchain.Locate` and `NativeBackend.Build` for Linux, with the pipeline, options, environment and checks of "Toolchain on Linux". `SAFESHARP_LLVM_BIN` and `SAFESHARP_LINKER` must be absolute paths. Each rejection of the LLVM folder names its reason: a missing tool, a tool that cannot run (with the first line of its error output, such as a missing `libz.so.1`), another version, or an `llc` without x86-64.
- `tools/linux/bootstrap.sh` and the tools project `tools/linux/llvm-pack`. `tools/linux/bootstrap.sh test [arguments]` runs `dotnet test SafeSharp.slnx` with `ulimit -c 0` and the two variables. Since the hardening, written on 2026-12-21 and merged into `main` on 2026-12-22, the limit is 1 byte instead of 0; see "Hardening after the merge of steps 4, 7 and 8".
- Tests: `HostTarget`, `ElfFile` (the ELF reader), `ElfReaderTests`, the Linux check of `GateTests`, toolchain tests for both targets (including probes in a frame of about 8 KB that survives O3), and in `CliTests` tests of the environment, the linker check, the missing LLVM and each reason to reject an LLVM folder. Tests for one host only are skipped on the other, with the reason. Deliberate mutations were caught: removing the probe attribute, the version check, the x86-64 check, the absolute-path check, `environment.Clear()`, and keeping only `LD_PRELOAD`.
- The Windows module of every source in `tests/fixtures` and `examples` is byte for byte what the compiler before this change wrote (297 modules; the other 356 sources are rejected before emission).

### Deviations from the decision above
- The bootstrap does not install the SDK. On the cloud VM `tools/cloud/setup.sh` does that, after checking its SHA-512; in the local image the SDK is part of the image. The bootstrap needs `dotnet` and prints `DOTNET_ROOT` for the SDK that it finds.
- The bootstrap copies only `opt`, `llc`, `libc++.so.1` and `libc++abi.so.1`, not all of `tools/`, which also contains `mono-aot-cross`. It checks the SHA-256 of all four; the hashes of the two libraries were added to `toolchain-lock.json`. Besides NuGet's `.nupkg.sha512` file, it also hashes the `.nupkg` itself, and it compares `versions.txt`.
- The bootstrap replaces the checked copy with `rm -rf` and `mv`. A build that starts in that moment fails with SS300; it cannot use an unchecked file.
- Discovery cannot tell a checked copy from another, contrary to "so that discovery only ever sees a checked copy" above. It trusts whatever absolute folder `SAFESHARP_LLVM_BIN` names if its `opt` and `llc` report 19.1.0 and x86-64; the NuGet cache's own `tools/` folder passes. Through their RUNPATH, `opt` and `llc` also load libraries that someone places next to them or in `../lib` later. The bootstrap prints a checked folder, and nothing else is ever searched. Checking the hashes in the compiler as well would close this; it is not decided.
- The comparison with `readelf` is a test (`ElfReaderTests`) that runs on every Linux run, not a single step of the bootstrap.
- Whether `libm.so.6` must be needed is read from the undefined dynamic symbols of the executable, not from the object. With `--as-needed` the two agree: `fmod` and `fmodf` can only come from the object.
- More checks than listed above: `BIND_NOW` (`DF_BIND_NOW` or `DF_1_NOW`), exactly one `PT_GNU_RELRO` and exactly one `PT_GNU_STACK`.
- The executables ran on the main thread with the stack of `ulimit -s` until step 5. `Unlimited_recursion_with_large_frames_ends_the_program` ended with 139 at O0 and O3, where the test then expected the status of Windows. That status alone does not show the probes; the toolchain tests check them in the assembly.
- The linker drops the property for Intel CET (IBT and shadow stack), because `llc`'s object does not have it. Nothing in this ADR asks for CET.

### Known gaps until later steps
- Step 7: closed, in `main` since 2026-12-21. Before it, a command that wrote its output through a symbolic link to the source's folder (`-o link/p.cs`) replaced the source on Linux; this was tried on 2026-12-21. Such a path, a symbolic link to the source and a hard link to it are now refused with SS300 and exit status 3. `CommandLine` compares full paths only, so `-o ./p.cs` stays refused with exit status 2. See "Implementation of step 7".
- Step 4: closed, in `main` since 2026-12-21; see "Implementation of step 4".
- Step 6: closed, in `main` since 2026-12-22; see "Implementation of step 6".
- Step 8: closed, in `main` since 2026-12-21. `negative_exit_code` runs on Windows only, and the O3 test writes -1000 and returns 0. See "Implementation of step 8".
- The injection test of `CliTests` cannot see whether `LIBRARY_PATH` was removed: Ubuntu's gcc searches it after the system's folders. Every other variable changes the result if it reaches the tools. `LD_PRELOAD` names a library that the test builds, which marks each program that loads it: `safesharp` must load it and no tool may.

### Findings for later steps
- At O3, LLVM turned the zero initialization of a struct of 4,000 bytes into a call to `memset`, which a Linux executable imports from `libc.so.6` (`memset@GLIBC_2.2.5`). Copies of large values can likewise become `memcpy`. Neither is on the list of imports above, so the gate would reject such a program, although it needs no runtime function. No fixture that builds for Linux today does this. The list needs `memset`, `memcpy` and probably `memmove` before such programs are tested; on Windows they come from the static C runtime.
- A program that uses `%` on `double` imports `fmod@GLIBC_2.38` when linked against glibc 2.39. The oldest glibc that runs an executable therefore depends on the program; "glibc 2.34 or later" above holds for `Return42`. The gate does not check symbol versions.
- On Windows, `opt -S` and `llc -filetype=asm` probably write `\r\n` to standard output: LLVM 19 opens text output with `OF_TextWithCRLF` and leaves standard output in text mode then. This was read in the LLVM sources, not observed. The toolchain tests turn the output into `\n` before they match it.

### Answers to the open questions
Measured with .NET 10.0.12 on the VM:
- `Process.ExitCode` reports a signal as 128 plus its number: SIGSEGV 139, SIGABRT 134. An exit status keeps only 8 bits: `exit 256` gives 0, `exit 300` gives 44.
- An unhandled exception ends with SIGABRT, so `Process.ExitCode` is 134, and standard error starts with `Unhandled exception. System.InvalidOperationException`.
- .NET ignores SIGPIPE (`SigIgn` is `0x1000`, the bit of signal 13). 200,000 lines written into `head -c 1` ended with status 0; the failed writes were dropped silently.
- Children started with `Process.Start` inherit SIGPIPE ignored. A native program started by the tests therefore ignores SIGPIPE even without the runtime's `signal` call, and a test of that call would pass vacuously. Step 4 must start such a test with SIGPIPE at its default, for example through `env --default-signal=PIPE` (coreutils 9.4 on the VM has it). A shell cannot do it: POSIX does not let a non-interactive shell reset a signal that was ignored when it started.
- On `EAGAIN` .NET waits and tries again: a program that wrote 2,000,000 bytes into a non-blocking pipe with a slow reader wrote all of them and ended with 0.

## Implementation of step 4 (2026-12-21)
Done on the same cloud VM, on the branch `claude/beautiful-clarke-cxjkqk`, and merged into `main` on 2026-12-21 together with steps 7 and 8. On Windows the full suite ran on 049dce7 in the owner's Windows session and had the predicted counts: 575 unit tests passed, and of 1,239 integration tests 1,206 passed, none failed and 33 Linux-only tests were skipped. Results per class are in STATUS.md. This section confirms what "Runtime on glibc" left "to be confirmed", and answers the open question of how a test starts a program with SIGPIPE at its default.

### What exists
- MIR has a statement for the end of a line, `write_line_end` (`MirStatement.WriteLineEnd`), and `WriteLine` lowers to it. `NativeTarget.LineEnd` is `"\r\n"` or `"\n"`, and the emitter writes it like any other constant text. The verifiers and analyses treat the statement as one that uses no place. `emit-mir` now prints `write_line_end` where it printed `write const "\r\n"`, on both hosts.
- The runtime on glibc is `LlvmRuntime.Linux.cs`, a second part of the class `LlvmRuntime`. The Linux table replaces the six functions that call the C runtime of Windows and keeps all others, such as `calloc`, `free`, `_exit` and the conversions of numbers to text:

  | Function | On Linux |
  | --- | --- |
  | `c_write`, `c_read` | `i64 @write(i32, ptr, i64)`, `i64 @read(i32, ptr, i64)` |
  | `ignore_broken_pipe` (new) | `signal(SIGPIPE, SIG_IGN)`. `c_write` needs it. |
  | `error_number` (new) | `errno`, read through `__errno_location()` |
  | `c_poll`, `wait_for_output` (new) | `poll` of one `struct pollfd`, `{ i32, i16, i16 }`, for `POLLOUT`, without a time limit |
  | `write_all` (new) | `write` until every byte is written, see below |
  | `fail` | `write_all` to descriptor 2, then `_exit(134)` |
  | `write_bytes` | `write_all` to descriptor 1 |
  | `read_input` | the buffer of the Windows version, filled by `read(0, …, 4096)` |

- `main` first calls each start function that the program uses: `keep_stack_for_overflow` (every program, since ADR-0010 was amended on 2026-12-23) and `set_binary_mode` on Windows, `ignore_broken_pipe` on Linux. Every program that can write therefore ignores SIGPIPE before any of its own code runs, also one whose only output is a failure message.
- A runtime function that the target does not have is SS300 "the native runtime function '…' is not implemented for <triple> (ADR-0015)". Every function that a program can use now exists for both targets. Of the functions that `main` calls first, `set_binary_mode` and `keep_stack_for_overflow` belong to Windows and `ignore_broken_pipe` to Linux, and a unit test checks the message for each on the other target.
- All 297 sources that the Windows target emits now emit for Linux too, and every Linux module passes `opt -passes=verify`. The Windows module of each is byte for byte what `main` (0de5afe) writes; the other 356 sources are rejected before emission, as before.

### Each result of the system
This table describes the runtime of steps 4 and 5. Since ADR-0019 is implemented on Linux, a `write` of 0, a failed `poll` and every error of `write` other than `EPIPE`, `EINTR` and `EAGAIN` end the program with `cannot write the output` and 134; every error of `read` other than `EINTR` ends it with `cannot read the input` and 134.

| Call | Result | The runtime | .NET 10 on Linux |
| --- | --- | --- | --- |
| `write` | fewer bytes than asked for | writes the rest | the same |
| `write` | 0 | stops | writes again |
| `write` | `EINTR` | writes again | the same |
| `write` | `EAGAIN` | waits with `poll`, then writes again | the same |
| `write` | `EPIPE` | stops; the error is ignored | the same |
| `write` | any other error | stops; the error is ignored (ADR-0011) | throws `IOException` |
| `poll` | `EINTR` | waits again | the same |
| `poll` | any other error | the write stops; the error is ignored | ignores the result and writes again |
| `read` | `EINTR` | reads again | the same |
| `read` | `EAGAIN` or any other error | -1, as at the end of the input, and as on Windows | throws `IOException` |

The column for .NET was read in the sources of .NET 10.0.0 (`ConsolePal.Unix.cs`, and `pal_io_common.h` of the native part); the two exceptions were also observed with .NET 10.0.12 on the VM (below). The reasons for each difference:
- **EINTR.** .NET repeats `write`, `read` and `poll` after `EINTR`, and so does the runtime. A SafeSharp program installs no signal handler, so `EINTR` is rare. The runtime repeats only as long as signals keep interrupting it.
- **A result of 0.** A `write` of at least one byte is not expected to return 0 for a pipe, a file or a terminal; POSIX leaves 0 to special files. .NET would write again; the runtime stops, so that a 0 cannot make it loop forever.
- **A failed `poll`.** .NET ignores the result and writes again, which repeats forever if `poll` keeps failing. The runtime stops instead. `poll` reports `POLLERR`, `POLLHUP` and `POLLNVAL` as a result above 0. The runtime does not read `revents`; the next `write` fails with its own error and stops.
- **Other errors of `write`.** The runtime ignores them, as ADR-0011 says. On Linux .NET does not: writing to `/dev/full` ended .NET with "Unhandled exception. System.IO.IOException: No space left on device" and status 134, where the native program ends normally with its own status. ADR-0011's remark that ".NET also ignores most of them" does not hold on Linux. The rule is kept for now; see "Open questions of step 4".
- **Errors of `read`.** The runtime returns -1, as it does on Windows for every error. On Linux, .NET throws: a non-blocking, empty standard input ended it with an `IOException` for `EAGAIN` and status 134. Also kept for now; see "Open questions of step 4".
- `signal`'s result is not checked. It fails only for an invalid signal number. `read_input` truncates the result of `read` to `i32`; it is at most 4,096.

### Deviations from the decision above
- The runtime also imports `__errno_location`, which is not in the table of "Runtime on glibc". `errno` belongs to each thread, and in glibc the macro `errno` is `*__errno_location()`. It is in `libc.so.6`, and the gate's list now allows it.
- `memset`, `memcpy` and `memmove` stay off the gate's list. On 52c393e, the 297 sources at O0 and O3, 594 executables, imported nothing beyond the list: the five symbols of the start files in all 594, `signal` in 462, `write`, `poll` and `__errno_location` in 385, `_exit` in 381, `free` in 275, `calloc` in 274, `read` in 8 and `fmod` in 1. A program that needs one of the three fails the gate, which is closed. The `memset` of "Findings for later steps" came from a test program, not from a fixture.
- `memset` is on the list since 2026-12-24 (WP-12), as "Findings for later steps" expected. `examples/m7/Route.cs` and `examples/self-hosting/ReferenceLiveness.cs` import it at O3: `safesharp_fail` is no longer inlined (see its comment), so its loop is no longer inside theirs, and LLVM recognizes a loop that fills an array. `memcpy` and `memmove` stay off the list until an example needs them.
- On 52c393e, 77 of the executables at O3 called `signal` but no longer `write`: O3 removed every write, and `main` keeps the call. Ignoring SIGPIPE in a program that does not write changes nothing.
- The tests do not use `env --default-signal=PIPE`, which "Answers to the open questions" suggests. They build a small launcher in C with gcc. It sets SIGPIPE to its default, or makes standard output non-blocking, and then calls `execv`. It does not depend on the version of coreutils.
- `LlvmRuntime.cs` changes only where it chooses the table of the target; the Windows functions keep their place and their text.

### Declarations of a Linux module
These are the only lines of a Linux module that start with `declare`, each exactly as written here, and each only if the program needs it. `CheckedHeap` and other tests that rewrite declarations as text must match these lines. `write` and `read` are those of the table in "Runtime on glibc"; `__errno_location` is new.

~~~llvm
declare ptr @calloc(i64, i64)
declare void @free(ptr)
declare void @_exit(i32)
declare i64 @write(i32, ptr, i64)
declare i64 @read(i32, ptr, i64)
declare ptr @signal(i32, ptr)
declare ptr @__errno_location()
declare i32 @poll(ptr, i64, i32)
~~~

A Linux module can also call `@llvm.` intrinsics, such as `@llvm.sqrt.f64`, as on Windows. `Declarations_and_constants_match_the_c_headers_of_the_system` emits every runtime function and checks that the module declares exactly these eight and, since step 5, `mallopt` and the five pthread functions: 14 in all (see "Declarations of a Linux module" in "Implementation of step 5").

At O3, LLVM itself adds attributes to the declarations of the functions that it knows from the C library of the Linux triple. Seen for `examples/m5/Calculator.cs`: `write` gets `noundef` on every argument and on the result, `nocapture readonly` on the buffer, and `nofree`; `read` the same, without `readonly`. They match what POSIX says of these functions. On Windows, LLVM adds such attributes to `calloc` and `free` as well, but not to `_write` and `_read`. The emitter writes none of them.

### Tests
- Unit: the MIR of `WriteLine`; each target's line end; the exact declarations of Linux modules, in order; which programs ignore SIGPIPE before anything else (those that write, divide or read, but not `Return42` or a program that only computes); the SS300 message for a function of the other target; every Linux runtime function calls only glibc; and the probe attribute on four more programs.
- `LinuxRuntimeTests`, Linux only:
  - A closed pipe: a launcher starts the program with SIGPIPE at its default. As a control, `/usr/bin/yes` then ends with 141. .NET and the native program at O0 and O3 write 1,100,000 bytes into a pipe whose reader stops after the first line, ignore SIGPIPE (`SigIgn` in `/proc/<pid>/status`), and end with their own status 3. A failure whose standard error is a closed pipe still ends with 134.
  - A full non-blocking output: the launcher sets `O_NONBLOCK`, which the test confirms in `/proc/<pid>/fdinfo/1`. A slow reader receives all 1,100,000 bytes from .NET and from both native programs.
  - Each result of the system: the native program is linked with a fake `write`, `read`, `poll` and `__errno_location` in C, which return what a script says and record every call. Twelve scenarios at O0 and O3 cover partial writes, `EINTR`, `EAGAIN`, `EPIPE`, `EIO`, a result of 0, a failing `poll`, failure messages, and `read`.
  - The declarations and constants against the C headers: gcc must accept each declared function as a pointer of the declared type, with `-Wall -Wextra -Werror`, and `_Static_assert` checks `EINTR`, `EAGAIN`, `POLLOUT`, `SIGPIPE`, the layout of `struct pollfd` and the sizes of the types. The program checks that `SIG_IGN` is the address 1.
  - Every test has a time limit, so that a write loop that never ends fails the test.
- `FixtureRuleTests` reads every differential and failing fixture with Roslyn and fails if a constant string or character, or the text of an interpolated string, contains `\r`, or if an expected output has `\r` outside of `\r\n`. A character computed at run time, such as `(char)x`, is beyond it; such a gap fails closed, because the output of .NET is compared as well.
- Deliberate mutations of the runtime were caught: SIGPIPE not ignored (3 failures), `EAGAIN` that ends the write (4), no repeat after a partial write (4), `EINTR` not repeated (1), and the events at the wrong field of `struct pollfd` (4). A `"x\r"`, a `(char)13` and an expected `"a\rb"` planted in fixtures were each reported.

### Known gaps until later steps
- Step 5: closed, in `main` since 2026-12-22; see "Implementation of step 5". Until then the program ran on the main thread, with 8 MiB of stack: `Very_deep_recursion_works` failed at O0 with 139, and the two tests of unlimited recursion got 139 at O0 and O3, where they still expected the status of Windows.
- Step 6: closed, in `main` since 2026-12-22; see "Implementation of step 6". Until then every program on the checked heap failed when gcc linked it (undefined `VirtualAlloc`, `VirtualFree`, `SetErrorMode`, `ExitProcess`, `_ui64toa`, `_write`).
- Step 8: closed, `list_reversed` included; see "Implementation of step 8".

### Open questions of step 4
- Errors of `write` and `read` on Linux. .NET throws for every error of `write` except `EPIPE`, and for every error of `read`; an unhandled exception ends with 134 there. The native program ignores the errors of `write` and reads -1 after an error of `read`, as ADR-0011 says and as the request for step 4 asked for writes. So the invariant "On each host, a native program writes the same bytes as .NET on that host, or fails as ADR-0007 says" does not hold when the system reports an error; on Windows this was not checked. The independent review measured on the VM, with .NET 10.0.12 and the native program at O0 and O3:
  - Standard output `/dev/full` (`ENOSPC`) or closed (`EBADF`): .NET ends with 134; the native program ends with its own status and writes nothing.
  - A single `EIO`, injected into the first of two writes: .NET ends with 134; the native program loses the first line, writes the second, and ends with its own status.
  - Standard input that is a directory (`EISDIR`) or non-blocking and empty (`EAGAIN`): .NET ends with 134; the native program reads -1 and goes on. A later `Console.Read` reads again and can get data after the -1, which a fake `read` in `LinuxRuntimeTests` shows.
  The review rated the case of `read` a blocker, because the program computes on an input that it did not get. Ending with a message such as `cannot read the input` or `cannot write the output` and status 134, as ADR-0007 does for other failures, would match .NET on Linux. It needs new messages and would change Windows too. Step 4 records it instead, as its request said to do with a decision that turns out to be wrong. Decided by the owner on 2026-12-21: such errors become failures, after step 5. See [ADR-0019](ADR-0019-errors-of-reading-and-writing.md), which was implemented on Linux at faa675e on 2026-12-21 and on Windows on 2026-12-22, and merged into `main` together with step 5 on 2026-12-22. In `LinuxRuntimeTests`, the fake system now has 17 scenarios, 16 since ADR-0019 and one more from the review of step 9 (d63c8f3), and the real system 7 cases. In the measurement above with a closed standard output, .NET ends with 134, but not because it sees a closed descriptor: its runtime opens pipes of its own when it starts, the lowest free descriptor goes to one of them, and .NET fails writing to that pipe's read end (ADR-0019, "Deviations from the plan").

## Implementation of step 5 (2026-12-21)
Done on the same cloud VM, on the branch `claude/beautiful-clarke-cxjkqk`, as "Stack" above decided. The owner's Windows session ran the full suite on 1310161 and reported the predicted counts, with no failures: 578 unit tests, and 1,206 passed and 45 Linux-only skipped of 1,251 integration tests (STATUS.md). Results per class are in STATUS.md. As in step 4, the rest of this ADR is left as it was: this section takes the place of the step-5 entries in "Known gaps until later steps" of steps 2 to 4, and it changes some statements of step 4, listed below.

This section was written on the branch `claude/beautiful-clarke-cxjkqk`. The merge of that branch for the review of step 9 (f7e2a23) dropped it, and it was put back unchanged on 2026-12-22. Step 5 has been in `main` since 2026-12-22; where this section says otherwise, it describes the branch.

### What exists
- A Linux `main` calls `safesharp_ignore_broken_pipe`, then `safesharp_run_main_thread(ptr @safesharp_main_thread)`, and returns its result. Windows keeps its `main`: the 297 modules of the examples and fixtures are byte-identical to those before step 4.
- `safesharp_main_thread(ptr %status)` is written by the emitter, next to `main`. It calls the entry point, stores its status, or 0 for `void Main`, at the address that it is given, and returns `null`.
- `safesharp_run_main_thread`, in `LlvmRuntime.Linux.cs`, initializes the attributes of a thread, sets a stack of 67,108,864 bytes (64 MiB, `NativeBackend.StackReserve` of Windows) and a guard of 65,536 bytes, creates the thread with the status on its own stack, joins it, and returns the status. The attributes are an `alloca [4 x i128]`: 64 bytes, aligned to 16 by `i128:128` of the data layout, because the unit tests forbid the word `align`. `pthread_t` is an `alloca i64`.
- A program that allocates calls `safesharp_use_one_heap` before the thread starts: `mallopt(M_ARENA_MAX, 1)`, so that the thread uses the heap of the first thread. See the deviations below.
- Every result of the five calls is checked. Any other result than 0 calls `safesharp_fail_thread_not_started`, which writes `safesharp: cannot start the main thread` to standard error and ends the process with 134, through `_exit`. There is no fallback to the main thread. The result of `mallopt` is ignored since 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), 2.15); before, any other result than 1 ended the program with the same message.
- A failure of the program ends the whole process from the program's thread: glibc's `_exit` is the system call `exit_group`. The same C program, calling `_exit(77)` on its thread, ended with 77 while `main` waited in `pthread_join`. A stack overflow of the program's thread is SIGSEGV, which ends the whole process with 139.

### Deviations from the decision above
- Every Linux program now ignores SIGPIPE and contains the code that writes a failure, because every program can fail to start its thread. In step 4 a program that does not write, divide or read declared nothing, and `main` called nothing before the program; "Tests" and "Declarations of a Linux module" of step 4 said so. Ignoring SIGPIPE in a program that does not write changes nothing.
- "Stack" says that the program ends before any of its own code runs. That holds for the first four calls. `pthread_join` runs after the program, and POSIX lets it fail only for a thread that cannot be joined, a deadlock with itself, or a thread that does not exist; none of these can happen to the thread that was just created. If it failed all the same, the program's output would stand and the same message would follow, with 134. A separate message for a case that cannot happen did not seem worth a second string; the fake `pthread_join` of the tests shows what happens.
- One heap, which "Stack" did not foresee; found by the independent review. On a thread other than the first, glibc's `malloc` creates an arena of its own: it maps 128 MiB without access to keep an aligned 64 MiB of it, or else 64 MiB. With the stack of the thread, that needs about 190 MiB of address space; under a lower `RLIMIT_AS` it fails, and `malloc` then maps each object on its own and tries the reservations again each time. A program that built a list of 100,000 objects ran under 16 MiB of address space before step 5; with the thread it ended with `safesharp: out of memory` at 68, 80 and 140 MiB, and `strace` counted 42,639 calls of `mmap` at 100 MiB, 34,105 of them failed. `mallopt(M_ARENA_MAX, 1)` before the thread starts makes the thread use the arena of the first thread, which grows with `brk` as before; `glibc.malloc.arena_max=1` showed the same. Now the program runs from 70 MiB: its stack of 64 MiB and its heap. Below that, it ends with `cannot start the main thread` (66 MiB and less) or `out of memory` (68 MiB), as intended. Only programs that allocate call `mallopt`, because only they use `malloc`; `M_ARENA_MAX` is -8 in glibc's `malloc.h`, which the test of the C headers checks.
- The attributes are not destroyed. In glibc, `pthread_attr_init` allocates nothing; only `pthread_attr_setaffinity_np` and `pthread_attr_setsigmask_np` do, and the runtime calls neither. The process ends after the join.
- glibc places the thread's descriptor and static TLS at the top of the 64 MiB and adds the guard below it, so the program has a little less than 64 MiB. Measured with glibc 2.39 in a C program with the same attributes: a read-write mapping of 67,108,864 bytes, a separate inaccessible one of 65,536 bytes below it, and the first frame of the thread 5,049 bytes below the top. On Windows, `/STACK:64MB` reserves the stack of the main thread, which also holds what runs before `main`. Neither target promises the program exactly 64 MiB.

### Declarations of a Linux module
These six lines join the eight of step 4. Every Linux module now declares the five pthread functions, and also `_exit`, `write`, `signal`, `__errno_location` and `poll`, which the message of a failure needs; a module that declares `calloc` also declares `mallopt`. `CheckedHeap` and other tests that rewrite declarations as text must match them.

~~~llvm
declare i32 @mallopt(i32, i32)
declare i32 @pthread_attr_init(ptr)
declare i32 @pthread_attr_setstacksize(ptr, i64)
declare i32 @pthread_attr_setguardsize(ptr, i64)
declare i32 @pthread_create(ptr, ptr, ptr, ptr)
declare i32 @pthread_join(i64, ptr)
~~~

`GateTests` already allowed the pthread functions; `mallopt` was added to its list. The 297 sources at O0 and O3, 594 executables of f1631d4, import nothing beyond the list: the five symbols of the start files, `write`, `signal`, `poll`, `__errno_location`, `_exit` and the five pthread functions in all 594, `mallopt` in 398, `free` in 258, `calloc` in 257, `read` in 8 and `fmod` in 1. At O0, the 199 programs that allocate import `mallopt` and `calloc` together. At O3, 141 executables keep the call of `mallopt` in `main` although LLVM removed every `calloc` and `free` of the program, which is harmless. 17 of these 141 still imported `calloc` with the compiler of step 4, for example `m2/owner_discarded`: there, `safesharp_allocate` stayed a function of its own beside `main`; now LLVM inlines it into `safesharp_main_thread` and removes the unused allocations, as it did before in the other 124. The differential tests show the same output.

### Tests
- `HostTarget.StackExhaustion` is `0xC00000FD` on Windows and 139 on Linux. `StackTests` expects it from unlimited recursion, with small and with large frames.
- Unit: the Linux `main` and `safesharp_main_thread` for `int Main` and `void Main`; the whole text of `safesharp_run_main_thread`, which on a Windows host is the only check of its calls, their arguments and the check of each result; `safesharp_use_one_heap` in programs that allocate, and not in others; the message; the declarations of every Linux module, in order; SIGPIPE ignored before the thread in every Linux program, also `Return42` and a program that only computes; and the comparison of both targets, which now leaves out the runtime and `main` and checks the rest as before.
- `LinuxRuntimeTests`, Linux only:
  - A launcher lowers the soft limit of the main thread's stack to 1 MiB; a shell started by it reports `ulimit -s` 1024. A recursion of 200,001 levels, which needs more than 1 MiB at O0 and at O3, still ends with its status.
  - A program that allocates 100,000 objects runs under an address space of 96 MiB, at O0 and O3. Without `mallopt` it ended with `out of memory` there.
  - The launcher lowers the address space (`RLIMIT_AS`) to 32 MiB: the program writes nothing of its own, writes `safesharp: cannot start the main thread`, and ends with 134. With 1 GiB, the control, it runs.
  - Fakes of the five functions, linked into the executable, call glibc's own through `dlsym(RTLD_NEXT)`, unless a variable makes one of them fail. They record each call, and `pthread_create` records the stack and guard sizes that the attributes hold, as glibc's own getters read them. Six scenarios at O0 and O3: no failure, and a failure of each call. A fake that cannot work ends with 99, which no SafeSharp program uses.
  - The declarations against the C headers now include the five functions, with `pthread_attr_t *` and `pthread_t` as their types, and `mallopt` too; `_Static_assert` checks that `pthread_attr_t` fits into 64 bytes aligned to 16, that `pthread_t` has 8 bytes, that `PTHREAD_STACK_MIN` is below 64 MiB, and that `M_ARENA_MAX` is -8.
- The independent review mutated the code of 6dd23f2 (before the heap fix) and ran the unit tests of the emitter and the Linux and stack integration tests. Caught by both: stack sizes of 8 and 32 MiB and the sizes swapped, a guard of 4,096 bytes and of 0, each of the five checks removed, null attributes, a status of 0 or stored before the program runs, `Main` itself as the start routine, the program called from `main` with or without the thread code, a fallback to the program after a failure, a failure without the message, SIGPIPE not ignored, and an attribute buffer of 32 bytes. Caught only by the integration tests at that commit: skipping `setstacksize` or `setguardsize`, and returning the result of `pthread_join` or `pthread_create`; on f1631d4 the unit test of the whole function fails for each of the four as well. Caught only by the unit tests, with no effect at run time: SIGPIPE ignored on the thread instead of in `main`, and `align 1` on the buffer. The only survivor was the store of 0 into the status before the thread starts, which was dead and is gone. The test of the address space was written before `mallopt` was added, and failed then with `out of memory` at O0 and O3.

### Known gaps until later steps
- Step 6: closed, in `main` since 2026-12-22; see "Implementation of step 6". Until then every program on the checked heap failed when gcc linked it; `StackTests.Frees_every_object_of_deep_structures` was one of them.
- Step 8: closed, in `main` since 2026-12-21; see "Implementation of step 8". The branch of this step did not have it, so there the tests whose status does not fit in 8 bits failed on Linux, as in step 4.
- Stack exhaustion still ends without a message on both targets; "Stack" above leaves that open.
- A program needs about 70 MiB of address space on Linux, most of it for its stack, where it needed a few MiB before step 5. On Windows the 64 MB are reserved as well. A message for an address space that is too small is `cannot start the main thread`.
- That the thread can use more than 32 MiB of stack: closed, in `main` since 2026-12-22. The independent review of step 9 (R4 in its record) added `The_program_thread_has_a_stack_of_64_MiB`, which runs 8,000 frames of 8,144 bytes at O0 and expects stack exhaustion at 8,500 frames, so the stack is between 62 and 66 MiB. Before it, this was not shown end to end. The size was checked in the module's text, in the attributes that `pthread_create` receives, and in the mapping that glibc made for the same attributes in a C program; no test recursed that deep, because the frame sizes of O0 and O3 would make the depth fragile.

## Implementation of step 6 (2026-12-21)
`CheckedHeap` on `mmap`, in `tests/SafeSharp.IntegrationTests/CheckedHeap.cs`. It replaces the gap "Step 6" under "Known gaps until later steps". Written on a Claude Code cloud VM, on the branch `claude/admiring-cannon-p08icz`, while step 4 was not merged. That VM had no .NET SDK, so the C# was not compiled there. Another session compiled and tested it on 2026-12-21 on a cloud VM like the one above, on the branch `claude/intelligent-planck-yk4hma`, with the pinned LLVM 19.1.0. It also ran it merged locally with step 4 (049dce7) and with step 5 (1310161); those merges are not pushed. See "Compiled and tested" below. The owner's Windows session ran the full suite on 6816633 with the predicted counts and no failure. The branch `claude/intelligent-planck-yk4hma` was merged into `main` on 2026-12-22, at the owner's request. Results are in STATUS.md.

This section was written on the branches `claude/admiring-cannon-p08icz` and `claude/intelligent-planck-yk4hma`. The merge of the latter for the review of step 9 (bee3e4a) dropped it, and it was put back unchanged on 2026-12-22. Step 6 has been in `main` since 2026-12-22; where this section says otherwise, it describes the branches.

### The Linux heap
`CheckedHeap.Instrument` rewrites the module as on Windows: `main` becomes `checked_program`, and `calloc` and `free` become `checked_calloc` and `checked_free`. On Linux it then appends its own runtime, `LinuxRuntime`. The Windows branch is the old code; its output is unchanged (see `The_Windows_module_is_unchanged` under "Tests" below).
- `main` reserves 1 TiB with `mmap(NULL, 1 << 40, PROT_NONE, MAP_PRIVATE | MAP_ANONYMOUS | MAP_NORESERVE, -1, 0)` and compares the result with `MAP_FAILED`, -1. The constants are glibc's for x86-64; a C program compiled with gcc printed them.
- Each object gets its own pages, which `mprotect` makes `PROT_READ | PROT_WRITE`. The object ends at their last byte, and a `PROT_NONE` guard page follows. The pages start with a header of 16 bytes: their address and size. The layout is that of Windows.
- `free` makes the pages `PROT_NONE` again and then releases their memory with `madvise(MADV_DONTNEED)`. Nothing is ever unmapped, so no address is used twice.
- `count * size` is computed in 128 bits. A size above the region, or one that no longer fits into the rest of it, is refused before any arithmetic on addresses.
- Its own digit loop writes the counters behind the marker, with a single `i64 @write(i32, ptr, i64)` to standard output.
- If `mmap`, `mprotect`, `madvise` or that `write` fails, or an object does not fit, the heap writes `checked heap: <call> failed, errno <n>` (or `checked heap: an object does not fit into the region`) to standard error and calls `_exit(125)`.
  - `CheckedHeap.Judge` reports status 125 with that line as "a failure of the test environment, not of the program", so the test fails with that reason.
  - 125 is neither 139 (SIGSEGV), nor 134 (a failing program), nor 99 (too many objects).
- The heap declares `mmap`, `mprotect`, `madvise`, `__errno_location`, `write` and `_exit` only if the module does not already declare them. A module that declares one of them differently makes the test fail with a message; step 4 must use exactly these forms.
- Every function of the heap has the stack probes `#0`. `Instrument` requires the emitter's `attributes #0` line in the module.

### Deviations from the decision above, and why
- **`MAP_NORESERVE`.** Without it, the kernel accounts the pages that `mprotect` makes writable and marks their mapping. Marked mappings do not merge with the unmarked reservation again, so every object ever allocated keeps two mappings. Measured with the heap built by the VM's LLVM 18 and gcc: a program that allocates and frees one object at a time ended with ENOMEM from `mprotect` after about 32,700 objects. With `MAP_NORESERVE`, 199,999 such objects end with the 25 mappings of the start.
- **A primed first page.** The independent review found that freed objects still did not always merge. An object that is written while untouched pages surround it gets an anon_vma of its own, and mappings with different anon_vmas do not merge. Two rounds of 26,212 live objects ended the second round with ENOMEM, although each round alone needs only about 52,000 of the 65,530 mappings. The heap therefore makes the first page writable, writes it, makes it `PROT_NONE` and releases it, before the program runs. From then on the whole region has one anon_vma that every split shares. Objects start behind that page, so the region holds 4 KiB less. With it, three rounds of 26,212 live objects passed, also when every other object was freed first.
  - This relies on how Linux merges mappings, which no interface promises.
  - `Live_objects_give_their_mappings_back` would fail if a kernel merged differently.
- **`madvise(MADV_DONTNEED)` on free.** The decision only asks for `PROT_NONE`, which keeps the pages in memory. Allocating and freeing 199,999 written objects of one page each then left 800 MB resident; with `madvise` it stayed at 1.6 MB. This matches Windows, where `VirtualFree` decommits.
- **The free checks the header.** The review found that a free of an address whose 16 bytes in front are zero ran `mprotect(NULL, 0)`, which succeeds, and counted the free. So a leak could hide behind a wrong free, and garbage would have looked like a failure of the environment.
  - Now the address in the header must be page-aligned and between the region's start and the next free place. The size must be a non-zero multiple of the page size and fit in front of that place, and the object must lie inside the pages, behind the header.
  - Otherwise the heap writes `checked heap: free of an address that the heap did not allocate` and ends with 98. `Judge` reports that as a program error. A header forged with valid values is not detected.
  - The Windows heap does not check the header and stays as it is.

### `vm.max_map_count`
- It is 65,530 on the VM.
- Each live object needs two mappings: its pages and the guard page behind them. Freed objects need none, because of the two measures above.
- Measured on 2026-12-21 with a compiled SafeSharp program on step 4's runtime, at O0. It keeps N objects live in a list and then waits for input, while `/proc/<pid>/maps` is read:
  - The process has 23 mappings besides the region, and the region has 2 × live + 1. So the total is 24 + 2 × live: 26, 3,026, 64,026 and 65,506 mappings for 1, 1,501, 32,001 and 32,741 live objects.
  - `/proc/<pid>/maps` also lists `[vsyscall]`, which the kernel does not count against the limit.
  - So at most 32,753 objects can be live at once, exactly 65,530 mappings. 32,753 passed. 32,754 ended with status 125 and `checked heap: mprotect failed, errno 12`.
  - With step 5 (1310161) merged, the thread adds three mappings: its stack, its guard area, and glibc's `[heap]` from `brk`. A program then has 27 + 2 × live mappings, and at most 32,751 objects can be live: 32,751 passed, 32,752 ended with 125 and the heap's message.
  - The earlier estimates, made with hand-written modules and LLVM 18: 32,700 passed and 32,800 failed; the review found 32,754.
- `MaxObjects`, 200,000, still limits the objects of a whole run; it was chosen on Windows.
- A program that keeps more objects live ends with status 125 and that message; `Judge` reports it as a failure of the test environment.
- How close the suite comes, measured with step 4 merged, in a copy of the heap that also counts the peak of live objects:
  - Of the 200 fixtures that `CheckedHeapTests` runs, `m6/classes_that_contain_each_other` has the most, 53 live objects (130 mappings), then `m5/nested_owners` with 30.
  - The largest of all runs is `StackTests.Frees_every_object_of_deep_structures`: 1,500 live objects of 3,550, so 3,024 mappings, 4.6 % of the limit.
  - The random ownership programs of that run reached at most 58 live objects.
- With `vm.overcommit_memory` 2, the kernel ignores `MAP_NORESERVE`. Then mappings stop merging again, and an object of nearly 1 TiB cannot be made writable. The heap still fails closed with 125 there. The three tests that depend on `MAP_NORESERVE` are skipped then, with that reason. The VM has 0.
- With `MAP_NORESERVE`, a program that writes more memory than the machine has is ended by the OOM killer with SIGKILL, 137, not with 139.

### Tests
`CheckedHeapLinuxTests` tests the heap with modules written by hand in the form of the compiler's Linux modules: the declarations of the table "Runtime on glibc", `main` with `#0`, and the attribute line. Every test runs at O0 and O3. They mirror what `CheckedHeapTests` checks on Windows:
- zero initialization and the place of the object at the end of its pages, for sizes 0 to 100,000;
- a leak in the counters;
- the marker and the counters behind the output, with every digit, for 0 and 123,456 objects;
- 139 for an access after the free, a double free, a write 1, 2 or 3 bytes behind a one-byte object, and 8,000,000 bytes behind it;
- the refusal of 200,001 objects.

They add the cases of Linux:
- 199,999 objects freed one after the other, and three rounds of 40 % of `vm.max_map_count` live objects;
- too many live objects for `vm.max_map_count` (125, `mprotect` ENOMEM);
- a failing `mmap` under `ulimit -v` of 1 GiB, a failing `mprotect` under `ulimit -d` of 64 MiB, and a closed standard output (`write` EBADF);
- sizes whose product overflows, and sizes beyond the region;
- the last object that fits into the region, and one byte more;
- frees of addresses that the heap did not allocate;
- the declarations that the module already has, and a conflicting one.

Except for the Windows test below, they are skipped on Windows with the reason "Linux only". `CheckedHeapTests` itself changed in one place: an invalid access is `HostTarget.InvalidAccess`, `0xC0000005` on Windows and 139 on Linux.

`The_Windows_module_is_unchanged` runs on both hosts. It instruments two hand-written Windows modules, with and without `_write`, and compares their SHA-256 with values that a Python script computed independently from the source of `CheckedHeap.cs` at 0de5afe. The independent review recomputed both values and compared the Windows runtime text with the old one.

Without step 4, most compiled programs of `CheckedHeapTests` stop at SS300. With step 4 merged, they run on the heap; see below.

### Compiled and tested (2026-12-21)
On the branch `claude/intelligent-planck-yk4hma`, which starts with the three commits of step 6 on `main` (0de5afe). The VM: Ubuntu 24.04.5, kernel 6.18.44-fc-v3140, gcc 13.3.0-6ubuntu2~24.04.2, GNU ld 2.42 (binutils 2.42-4ubuntu2.11), glibc 2.39-0ubuntu8.13, `vm.max_map_count` 65530, `vm.overcommit_memory` 0. Counts per class are in STATUS.md.
- The C# compiled at the first attempt, with warnings as errors. Nothing of the heap or its tests had to change.
- `CheckedHeapLinuxTests`: all 51 passed at O0 and O3 with the pinned `opt` and `llc` 19.1.0.
- Deliberate mutations of the heap, one at a time. Each was caught, at O0 and O3:

  | Mutation | Tests that failed |
  | --- | --- |
  | Without `MAP_NORESERVE` | 10: freed objects and the map count, live objects, the counters of 123,456 objects, too many objects, the last object that fits |
  | Without the write to the primed page | 2: `Live_objects_give_their_mappings_back` |
  | A free that does not check the header | 4: the frees of addresses that the heap did not allocate |
  | `mmap` compared with null instead of `MAP_FAILED` | 2: the failing `mmap` |
  | No limit for the size | 4: the sizes whose product overflows, and size -1 |

- `The_Windows_module_is_unchanged` pins two SHA-256 values that a script had computed. The `RunModule` of 0de5afe was run in a separate copy, with its `Execute` changed to write the module that it would build. The text it wrote has the same two values, so they hold for the real old code, not only for the script.
- With step 4 (049dce7) merged locally:
  - All 297 sources that emit write only the eight declarations of step 4. The three that the heap shares, `_exit`, `write` and `__errno_location`, are written exactly as the heap expects. Every module has the attribute line and one `main`.
  - All 297, instrumented, contain each declaration once and pass `opt -passes=verify`. 200 of them also ran at O0 and O3 in `CheckedHeapTests`.
  - The instrumented executable of a program that allocates and reads, at O0, imports only `mmap`, `mprotect`, `madvise` and step 4's `__errno_location`, `write`, `_exit`, `poll`, `read` and `signal` from glibc, and the five symbols of the start files. The 128-bit multiplication calls nothing from libgcc.
  - `CheckedHeapTests`: 221 of 225 passed. The other 4 are fixtures that return a status above 255 (step 8). Their counters balance, and their status is the expected one modulo 256. Every other test that runs programs on the heap passed: `RandomOwnershipTests`, and `Frees_every_object_of_deep_structures` of `StackTests`.
- With step 5 (1310161) merged locally:
  - Its six new declarations, `mallopt` and five `pthread_*` functions, are none of the heap's six. Every module now declares `_exit`, `write` and `__errno_location`, in the heap's exact text. All 297 instrumented modules pass `opt -passes=verify`.
  - `main` is still `define i32 @main()`. The heap renames it, so the program's thread starts inside `checked_program`, and the heap writes its counters after the join. A failure of the heap on the program's thread ends the whole process with 125, because `_exit` ends every thread.
  - `CheckedHeapTests` 221 of 225, failing only for step 8 as above, and all 10 `StackTests` passed, among them `Frees_every_object_of_deep_structures` on the heap.
  - `HostTarget.cs` conflicts: steps 5 and 6 each add a property at the same place. Both properties are kept.
  - Nothing of the heap had to change for step 5.
- On Windows, the owner's Windows session ran the full suite on 6816633: 560 unit tests passed, and 1,207 passed and 65 skipped integration tests, as predicted. The two cases of `The_Windows_module_is_unchanged` passed there. This session did not observe that run.
- The region can lie directly above other accessible memory. In the run with step 5, the thread's stack ended where the region begins, with only the primed page between. The heap detects accesses past the end of an object, as on Windows, not accesses far in front of the first object. Checked indexing never produces them, and no test of the heap expects them.

Not verified: `vm.overcommit_memory` 2, where three tests are skipped; and other kernels, whose merging of mappings no interface promises. This branch merged with step 4 or 5 was not run on Windows; merged with both, as the trial merge 44552f0, it passed the full suite there, with 161 Linux-only tests skipped (`docs/reviews/adr-0015-step9-random-tests.md`, "The full suite on Windows, reported by another session").

Added on 2026-12-22: on GitHub's runner (ADR-0022), 36 crash tests of the checked heap did not finish within 60 seconds in both CI runs on `main`, and `Live_objects_give_their_mappings_back` is skipped at O0 and O3, because the runner's `vm.max_map_count` is too large for its rounds; see "Core dumps of intentional crashes" under "Hardening after the merge of steps 4, 7 and 8", and decision 8.

### Independent review
A reviewer subagent that had not written the code reviewed the heap adversarially before the C# was compiled. It checked constants and signatures against glibc 2.39, the size arithmetic, the failure paths at O0 and O3 (with LLVM 18), and the Windows identity. Its findings:
1. A test that replaced `i64 1` also changed the size of the object. Fixed.
2. Freed objects did not always merge again (anon_vma). Fixed with the primed page; a test was added.
3. A free trusted its header. Fixed on Linux, recorded for Windows.
4. Only `write` and `_exit` were checked for a second declaration; `__errno_location` from step 4 would have broken every program. Fixed: all six.
5. `vm.overcommit_memory` 2 ignores `MAP_NORESERVE`. Recorded above; the dependent tests are skipped there.
6. The OOM killer ends a program with 137. Recorded above.
7. The heap's message was recognised only at the start of standard error. Fixed: at the start of any line.

That review took place before the C# was compiled. The heap's IR has not changed since (b5007eb), so it was not reviewed again.

## Implementation of step 7 (2026-12-21)
Done on a Claude Code cloud VM like the one above (glibc 2.39-0ubuntu8.12, gcc 13.3.0, .NET SDK 10.0.401), on the branch `claude/adoring-einstein-kr2mko`, and merged into `main` on 2026-12-21 together with steps 4 and 8. Results per host are in STATUS.md. On Windows, another Claude session ran the full suite on accbe51 in the owner's Windows session and reported the predicted counts: 560 unit tests passed, and of 1,254 integration tests 1,209 passed, none failed and 45 were skipped. This session did not observe that run. Nothing of step 7 needs a runtime function: every program in its tests has the form of `Return42`, so no test waits for step 4.

### The identity check
- Before this step, `emit-mir src/p.cs -o link/p.cs`, with `link` a symbolic link to `src`, exited with 0, and `src/p.cs` held the MIR afterwards. `emit-llvm` and `build` did the same.
- `CliApplication.Publish` now receives the open source. On Linux it compares `stat` of the output path with `fstat` of the open source, and with `stat` of the source's path, before the output is produced and again just before the rename. If device and inode equal either, the command fails with SS300 "the output file '…' is the source file" and exit status 3, and nothing is written. The path that is checked is the path that the rename uses: `Path.GetFullPath` of the argument.
- `stat` follows every symbolic link in the path, so a symbolic link to the source's folder, a symbolic link to the source itself and a hard link to it are all refused. `lstat` would not follow the last component.
- The comparison with the source's path goes beyond the invariant as this ADR first wrote it, which named only `fstat`; "Invariants" below now names both. Editors often save by writing a new file and renaming it over the old one. If that happens while the compiler runs, the open source is the old file, and `-o link/p.cs` would replace the newly saved one. The comparison with `fstat` stays, for a source that was moved away after it was opened. Comparing `stat` with `stat` also does not depend on `stat` and `fstat` agreeing, which the review doubts for overlayfs on kernels before 4.19 (not reproducible here).
- Fail closed. Only `ENOENT` means that there is no file to compare. Every other error is SS300 with the error's text, for example `ENOTDIR` or `ELOOP` for a link to itself; before, `rename` would have replaced such a link. A path with a null character is refused, because the C string would end there. On hosts other than Windows and Linux x64 every output command is now SS300; before, `emit-mir` worked there. A C library without the two functions is SS300 as well: glibc before 2.33, for example Ubuntu 20.04 and Debian 11 (2.31) or RHEL 8 (2.28), and every system without `libc.so.6`, such as musl.
- Windows: `RefuseSource` returns at once, and the source stays open without write or delete sharing as before. Nothing else changes there.
- Not detected: a change of the path between the second check and the rename. The check protects against mistakes, such as a link that the user forgot. It does not protect against another process that changes the folders while the compiler runs.

### The P/Invoke
`FileIdentity` (`src/SafeSharp.Cli/FileIdentity.cs`) is new trusted code in the compiler. .NET has no public API for the device and inode of a file. Equivalents were considered and rejected: `File.ResolveLinkTarget` and path arithmetic cannot see hard links, and `SystemNative_Stat` of .NET's own `libSystem.Native` is internal, with a layout that .NET may change.
- `[DllImport("libc.so.6")]` for `stat` and `fstat`, with `SetLastError` for `errno`. The soname, because `/usr/lib/x86_64-linux-gnu/libc.so` on Ubuntu is a linker script (`file` reports ASCII text) that `dlopen` cannot load. The process has `libc.so.6` loaded already.
- A `DllImportResolver` for the assembly binds `libc.so.6` with `NativeLibrary.Load("libc.so.6")`, which is `dlopen` of a bare name and returns the glibc that the process has loaded. Without it, .NET first searches every folder of native files that the host names (`NATIVE_DLL_SEARCH_DIRECTORIES`) and the folder of the assembly. A copy of the compiler with a planted `libc.so.6` next to it, whose `stat` reports every file as missing, called that `stat` and replaced the source. The first version used `[DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]`, which only drops the folder of the assembly. The review showed that it is not enough: without `safesharp.deps.json`, or with a dependency that has native files, the host names the compiler's folder, and the planted library was loaded again. With the resolver, a copy without `safesharp.deps.json` and with the planted library refused the source, and `strace -e trace=openat` showed that only `/lib/x86_64-linux-gnu/libc.so.6` was opened. Whoever can write into that folder can also replace `safesharp.dll`; the resolver keeps the check from depending on that folder anyway. Self-contained and single-file layouts were not tried.
- The path is marshalled as UTF-8, like every file API of .NET on Linux.
- The descriptor comes from the `SafeFileHandle` of the open source. A reference is held during the call (`DangerousAddRef`), so the descriptor cannot be closed and reused meanwhile, and it is passed as an `int`, the type of `fstat`'s parameter.
- `struct stat` is a buffer of 144 bytes with explicit layout. Only `st_dev` (offset 0, 8 bytes) and `st_ino` (offset 8, 8 bytes) are read. Since the review of step 9 (1dcca0c), in `main` since 2026-12-22, `st_mode` (offset 24, 4 bytes) is read as well. The merge of the hardening kept the hardening's `FileIdentity.cs`, which reads the same field; see "Order of work", item 9, and "Hardening after the merge of steps 4, 7 and 8". Evidence on the VM:
  - `bits/struct_stat.h` of glibc 2.39: on `__x86_64__`, `st_dev` (`__dev_t`), then `st_ino` (`__ino_t`), then `st_nlink` before `st_mode`, `int __pad0`, and three reserved `long` at the end. `__USE_TIME_BITS64` only applies to 32-bit targets.
  - A C program compiled with gcc 13.3.0 printed `sizeof(struct stat) 144`, `st_dev offset 0 size 8`, `st_ino offset 8 size 8`, `st_nlink offset 16`, `st_mode offset 24`, alignment 8. With `-D_FILE_OFFSET_BITS=64` the first three are the same.
  - `nm -D` of `libc.so.6`: `stat@@GLIBC_2.33`, `fstat@@GLIBC_2.33` (with the aliases `stat64` and `fstat64`), and the older `__xstat` and `__fxstat`.
  - `FileIdentityTests` compiles such a program against the headers of the host on every Linux run and compares the offsets, the sizes and the size of the managed and the marshalled buffer. It also compares each identity with GNU `stat -L -c '%d %i'`, an independent reader of the same fields.

### Tests
| Test | Linux | Windows |
| --- | --- | --- |
| `Linux_source_cannot_be_overwritten_through_a_link`, 9 cases | `emit-mir`, `emit-llvm` and `build` through a symbolic link to the source's folder, a symbolic link to the source and a hard link: exit 3, the message, the source, the link and every entry of the folder unchanged. All 9 failed before the check (exit 0). | Skipped. `Source_cannot_be_overwritten_through_an_equivalent_path` stays. |
| `Linux_output_path_is_checked_again_before_the_rename` | The link appears while the output is produced; `Publish` refuses. | Skipped |
| `Linux_output_through_a_link_to_the_source_folder_is_written` | Only the source is refused: `-o link/p.mir` writes `src/p.mir`. | Skipped |
| `Linux_output_is_not_the_file_that_the_source_path_names_now` | A new file is renamed over the source after it was opened; `Publish` refuses to replace it through the link. Failed before the review's correction. | Skipped |
| `Linux_output_is_not_the_open_source_after_it_moved` | The source is moved after it was opened and another file takes its path; `Publish` refuses the moved source. | Skipped |
| `Linux_output_that_is_the_source_is_refused_before_it_is_produced` | Nothing is produced for a path that already names the source. | Skipped |
| `Linux_output_path_that_cannot_be_checked_is_refused` | `-o loop`, a symbolic link to itself: exit 3 with the text of `ELOOP`, the link and the source unchanged. | Skipped |
| `Source_spellings_with_dots_are_refused_by_the_command_line`, 4 cases | `./p.cs` and `d/../p.cs` with `emit-mir`, `emit-llvm` and `build`: exit 2, the source unchanged. See "Deviations" below. | Runs, the same |
| `Linux_files_in_the_current_directory_are_not_linked`, 7 cases | `libc.so`, `libc.a`, `libm.so`, `Scrt1.o`, `crti.o`, `crtn.o` and `crtbeginS.o` planted in the current directory, with `LIBRARY_PATH` and `COMPILER_PATH` set to `.` and `GCC_EXEC_PREFIX` to `./`. The build succeeds, the program exits with 42 and passes the ELF checks. | Skipped. `Libraries_in_the_current_directory_are_not_linked` stays. |
| `Linux_tools_that_are_text_files_are_toolchain_errors`, 2 cases | `opt` and `llc` that are text files, with and without the executable bit: SS300 that names the tool and ends with the error of `execve`, "Exec format error" or "Permission denied". | Skipped |
| `Processes_that_leave_their_output_open_are_bounded_by_the_timeout` | `/bin/sh -c "sleep 90 &"` through `HostTarget.Shell`. | Runs as before, `cmd /d /c` |
| `ProcessRunnerTests` | `HostTarget.Shell("echo done")`, the same commands as before on both hosts. | Runs as before |
| `A_failure_after_partial_output_publishes_nothing` | Passes an open source to `Publish`. | Runs; expects the source next to the output |
| `FileIdentityTests`, 5 | The layout against the headers, identities against coreutils, errors other than `ENOENT`, and a planted `libc.so.6` next to a copy of the compiler, with and without `safesharp.deps.json`. The case without failed before the review's correction. | Skipped |
| `Builds_leave_no_temporary_files` | Unchanged: steps 2 and 3 already set `TMPDIR` on Linux. The mutation below shows that it checks something there. | Runs as before |

### Deliberate mutations
Each was applied alone to the final code, the solution rebuilt, and the tests above run; the file was restored afterwards.

| Mutation | Result |
| --- | --- |
| No identity check | Caught: 16 tests, among them the 9 link cases |
| Compare only the paths (`fullPath` with the `FileStream`'s name) | Caught: 15 tests |
| Do not follow the last symbolic link (`lstat`) | Caught: the 3 cases of a symbolic link to the source, `-o loop`, and 2 `FileIdentityTests`. The folder link is still caught: `lstat` follows the links before the last component. |
| No second check before the rename | Caught by `Linux_output_path_is_checked_again_before_the_rename` |
| No first check | Caught by `Linux_output_that_is_the_source_is_refused_before_it_is_produced` (survived before the review) |
| Every error counts as a missing file | Caught by `Errors_other_than_a_missing_file_are_failures` and `-o loop` |
| `RefuseSource` treats an error of `stat` as no file | Caught by `-o loop` (survived before the review) |
| No comparison with the source's path | Caught by `Linux_output_is_not_the_file_that_the_source_path_names_now` |
| `stat` of the source's path instead of `fstat` | Caught by `Linux_output_is_not_the_open_source_after_it_moved` (survived before the review) |
| `st_ino` read at offset 16 | Caught: the layout test, the coreutils test, and `A_failure_after_partial_output_publishes_nothing`, because every output then had the identity of the source |
| No resolver for `libc.so.6` | Caught: both cases of `A_libc_next_to_the_compiler_is_not_loaded` |
| The work directory of the tools is not deleted | Caught by `Builds_leave_no_temporary_files`, through `TMPDIR` |
| The tools inherit the environment | Caught by all 7 cases of `Linux_files_in_the_current_directory_are_not_linked`. gcc fails because `GCC_EXEC_PREFIX=./` hides its LTO plugin, not because it took a planted file. |
| Survived: compare only the inode | Expected: a test would need the source and the output on two file systems with the same inode number. |
| Survived: the tools run in the caller's directory | Expected, see the answer below. |

### Independent review
A separate agent that had not written the code reviewed the P/Invoke and the identity check adversarially, in its own copy of the repository, on 880cb64. It tried path spellings through `/proc/self/cwd` and `/proc/thread-self/cwd`, chains of links, links to `.`, `link/./p.cs` and `link//p.cs`, a trailing slash, dangling and looping links, a bind mount of the source's folder, the source given as `/dev/stdin` or `/proc/self/fd/N`, a working directory that is a symbolic link, non-UTF-8 bytes and a newline in names, a component of 300 bytes and a path of 4,200 bytes, a folder and a FIFO as output, and the temporary file. Each was refused, or was harmless where a link or a FIFO was replaced as such. The independent review of step 9 rated replacing a FIFO a defect; see "Order of work", item 9. The hardening refused it on its branch from 2026-12-21. Both were merged into `main` on 2026-12-22, and there a FIFO at the output path is refused, by the check of "Hardening after the merge of steps 4, 7 and 8". The agent checked the layout itself with gcc, also with `-D_TIME_BITS=64`, and `typesizes.h`. Findings and what was done:
- Should fix: the search-path attribute did not stop a planted `libc.so.6` when the host names the compiler's folder. Reproduced without `safesharp.deps.json` and with a native file in it. Corrected with the resolver above; the test now also runs without `safesharp.deps.json`.
- Should fix: only the open source was compared. A source saved by rename during the compile was destroyed through `-o link/p.cs`; reproduced at several moments of an `emit-llvm`. Corrected: the source's path is compared too; test added.
- Test gaps: errors of `stat` were not tested on the command line, `stat` of the path instead of `fstat` survived, and so did removing the first check. Three tests added; all three mutations are caught now.
- Notes, recorded and not changed: older glibc fails closed (above); a code comment called the old `stat` an inline function, corrected; the window between the check and the rename, which also includes `File.Move`'s own `lstat`, does not matter for a check against mistakes, and in sticky folders `fs.protected_symlinks` blocks the known attacks; the refusal is reported as SS300, a code for the backend, although the cause is the user's path. The message names the path.
- Not covered by the review: `EACCES`, because the VM runs as root; self-contained and single-file layouts; Windows.

### Answer to the open question
Whether `Unusable_tools_are_toolchain_errors` and the other review regressions cover what step 7 asks for on Linux:
- `Unusable_tools_are_toolchain_errors` already ran on Linux and passed. It writes `opt` and `llc` without the executable bit and checks only for SS300, not the reason, and it never tries the executable bit. `Linux_tools_that_are_text_files_are_toolchain_errors` covers both and checks the reason.
- `Builds_leave_no_temporary_files` already set `TMPDIR` on Linux since step 3, and it checks something there: keeping the work directory makes it fail.
- `ProcessRunnerTests` already used `/bin/sh -c` on Linux. The timeout test did not run there; now it does.
- `Libraries_in_the_current_directory_are_not_linked` and `Source_cannot_be_overwritten_through_an_equivalent_path` test Windows mechanisms and stay Windows-only; the Linux tests above replace them.
- Linking: gcc and ld never search the current directory by themselves. With `gcc -print-file-name`, no planted file was found from the current directory without variables, nor with `LIBRARY_PATH=.` or `COMPILER_PATH=.`. With `GCC_EXEC_PREFIX=./`, gcc names the planted `crti.o`, `Scrt1.o`, `crtbeginS.o`, `libc.so` and `libm.so` in the current directory, and a link fails because the LTO plugin is not found there. So on Linux the private work directory of the tools cannot be observed through gcc, and its mutation survives. The test shows that neither the caller's directory together with the variables nor the variables alone reach gcc. `CliTests` checks the variables with absolute folders.

### Deviations from the decision above
- `./p.cs` and `d/../p.cs` exit with 2, not 3 as "Tests" says. `CommandLine.Parse` compares `Path.GetFullPath` of both paths before anything is opened, and that removes `.` and `..` without asking the file system. This check predates ADR-0015 and is shared with Windows; refusing such a spelling earlier, as invalid usage, is not weaker. Making these 3 would change Windows and `CliTests.Rejects_invalid_usage`. The owner confirmed exit 2 on 2026-12-21.
- `d/../p.cs` with `d` a symbolic link to a subfolder of the source's folder does not reach the source: .NET removes `..` from the text of the path, so the output is `p.cs` next to `d`. The identity check stats the same normalized path that the rename uses.
- The lexical comparison is case-insensitive on Linux too: `-o P.cs` for the source `p.cs` exits with 2, although on Linux these are two files. This only rejects more; it is unchanged.

## Implementation of step 8 (2026-12-21)
Done and tested on Windows, on the branch `claude/adr15-step8-exit-status-4ab337`, while steps 4 to 7 were in progress elsewhere. Merged into `main` on 2026-12-21 together with steps 4 and 7, where Linux ran it for the first time; see "Checked on Linux" below. Results are in STATUS.md.

### What changed
| Test | Before | Now, on both hosts |
| --- | --- | --- |
| `array_borrowed_by_functions` | status 256 | writes 256, status 56 |
| `owner_borrowed_twice_for_reading` | status 357 | writes 357, status 57 |
| `owner_moved_and_assigned_again` | status 1235 | writes 1235, status 35 |
| `list_reversed` (M6) | status 321, the last three digits of 54321 | also writes 54321, status 21 |
| `owner_types_of_different_sizes` (M2) | status 131 | writes 131, status 31 |
| `Optimization_level_3_runs_the_optimizer` | status -1000 | writes -1000, status 0 |
| `negative_exit_code` | status -1 | unchanged, marked `"platforms": ["windows"]` |
| Random programs, four generators | the result, or its low 7 bits | write the result, status `result & 127` |
| `NestingTests.The_deepest_accepted_program_behaves_like_dotnet` | the result, up to 32 bits | writes the result, status `result & 127` |
| `object_array_element_taken` (M7, merged 2026-12-22) | status 131 | writes 131, status 31 |
| `object_array_elements_exchanged` (M7, merged 2026-12-22) | status 171 | writes 171, status 71 |
| `returned_reference_from_parameter` (M8, merged 2026-12-22) | status 140 | status 40; it already wrote `105 35` |
| Random programs of M8, `LentObjectGenerator` and `ObjectArrayGenerator` (merged 2026-12-22) | the result | write the result, status `result & 127` |

- The fixtures write the value they returned and return its last two digits. Their computation, objects, ownership and borrowing are unchanged, and the output carries every digit. The Rust equivalents of the three M5 fixtures print the value too; `list_reversed.rs` already did, and `owner_types_of_different_sizes` has none. rustc still accepts all four.
- The O3 test still proves that O3 ran the optimizer: 2^31 × 1,000 iterations finish within the limit of 60 seconds only if the loops are replaced by their result. Built at O0 instead, as a trial, the test failed with "p.exe did not finish within 60 seconds". It now compares status, output and error output; the output ends with the host's line end. It needs `WriteLine` now, which Linux has since step 4; without step 4 it would fail there with SS300 instead of getting 24. That was not tried: Linux first ran the changed test on the merge with step 4, where it passed.
- The random generators write the result with `Console.WriteLine` (`println!` in Rust, on the same line, so the lines of both programs still match). In `ProgramGenerator`, `Main` could also return early through a generated `return`; its body is now `Run()`, and `Main` writes what `Run()` returns.
- To find out whether a random program that can fail throws, the test ran it inside the test process (`ManagedOracle.ExceptionOf`). Its output would now reach the console of the test host, so it runs in the managed host of the failing fixtures instead (`ExecuteInHost`), in a process of its own. `ExceptionOf` had no other user and is gone. The managed output of a failing program must now be empty, like the native one. The host's own status after an exception, -1, is not compared, as before.
- The fixture loader reads `"platforms"`, a non-empty list of `windows` and `linux`; any other value fails to load, so a misspelled host cannot skip a fixture everywhere. Without it a fixture applies to both hosts. `FixtureRun`, which every fixture class uses (`DifferentialFixtureTests`, `FailingFixtureTests`, `NegativeFixtureTests`, `CheckedHeapTests` and `RustOracleTests`), skips the fixture's tests on other hosts with `Assert.Skip` and the fixture's reason, and does not run the fixture there. Tried on Windows in throwaway copies: with `array_borrowed_by_functions` marked `["linux"]`, its tests in `DifferentialFixtureTests`, `CheckedHeapTests` and `RustOracleTests` were reported as skipped with "array_borrowed_by_functions applies to linux only: …", and the program did not run; the reviewer saw the same in `FailingFixtureTests`.

### Deviations from the decision above
- Three more tests compared statuses that are not safe on Linux, and none is in the table of "Failing programs". `list_reversed` (321) came with M6, which was not merged when the table was written. `NestingTests` compares .NET with native code instead of expecting a status, and 3 of its 27 constructs end with 265, 7,645 and -1,428,489,830. Reading the tests found these two; the checks below then failed on them before they were changed. `owner_types_of_different_sizes` (131) fits in 8 bits; the stricter rule below caught it.
- The guard is stricter than the invariant "No test compares an exit status that does not fit in 8 bits on Linux". .NET reports a Linux process that a signal ended as 128 plus the signal's number, 129 to 192. A test that expects such a status, and no error output, passes if the native program crashes after writing everything, for example while freeing at the end: 139 is SIGSEGV. So a status that a test of Linux expects or compares must be 0 to 128 or 193 to 255. The independent review proposed this. On 2026-12-21 the owner decided to keep it ("Keep the stricter rule"), when asked whether the guard should keep refusing statuses 129 to 192: on Linux, .NET reports a process killed by a signal as 128 plus the signal's number, so such a status cannot tell a crash from success. Written when steps 4, 7 and 8 were merged, and not yet put to the owner: the rule is about programs that should end normally, and about statuses compared between .NET and the native program. A test may expect a signal on purpose: `LinuxRuntimeTests` expects 141 from `/usr/bin/yes`, its control for SIGPIPE. Since step 5, `StackTests` expect 139 (SIGSEGV) for stack exhaustion; since step 6, `CheckedHeapTests` and `CheckedHeapLinuxTests` expect 139 for invalid accesses. Since the launcher change of the review of step 9 (8856368), in `main` since 2026-12-22, all three expect -11 on Linux instead (`HostTarget.Signaled`). Failures expect 134 with their message, except where the message cannot be written: two tests of step 4 and two scenarios of ADR-0019, named in "The guard".
- On Windows, all 32 bits of each result are now compared through the output instead of the status, which keeps only a part of it. Nothing is compared less than before. On Linux, the random programs and `NestingTests` compare all 32 bits instead of the low 8 or 7.

### The guard
- `ExitStatusTests` reads every fixture, of all three kinds. Each one that applies to Linux must expect no status, or one from 0 to 128 or from 193 to 255 (`ExitStatus.IsPortable`). Only `negative_exit_code` may have a platform marker, and it must be `["windows"]`, so that skipping a host is a decision, not a way around the check or around one host's tests. Other tests give the check a fixture expecting 256, -1, 1235, `int.MinValue`, `int.MaxValue`, 129, 134, 139 or 192 and want it reported; 0, 1, 127, 128, 193, 200, 255, no status, and the marked `negative_exit_code` must be accepted, the unmarked or Linux-only one reported. It also checks the expected statuses of the twelve examples of `GateTests`.
- Before the fixtures were changed, the check failed on exactly `array_borrowed_by_functions`, `list_reversed`, `owner_borrowed_twice_for_reading` and `owner_moved_and_assigned_again`, and with the stricter rule on exactly `owner_types_of_different_sizes`. The reviewer added, each in a throwaway copy, a fixture expecting 256, the same with -1 and no marker, the same marked `["windows"]`, and the same marked `["Windows"]`: each failed. The misspelled marker fails to load, so `DifferentialFixtureTests` fails too.
- `RandomProgramTests`, `RandomOwnershipTests` and `NestingTests` fail every program whose status under .NET is not portable. This check works on Windows only, where the status has all 32 bits; on Linux the system has already cut it to 8. The generated programs are the same on both hosts, so Windows catches a generator that returns too much. Before the change it failed 5 of 6 random programs, seeds 1 and 2 of the objects and arrays about ownership, and the three constructs of `NestingTests`; and, with the result written only at the end of `Main`, still 5 of 100 random programs.
- Programs written into other tests were checked by reading them, by this session and by the reviewer, and nothing checks a new one automatically. `CliTests`, `ReviewRegressionTests`, `TextTests`, `SourceTextTests`, `StackTests`, `CheckedHeapTests`, `ProcessRunnerTests` and `LlvmToolchainTests` expect constants from 0 to 99, a value `& 1` or `& 63`, or the compiler's own statuses 0 to 3. Native failures expect 134 together with their message on standard error. That does not tell them apart from SIGABRT, as the independent review of step 9 showed (M-F1 in its record): a runtime that writes its message and then calls `abort()` failed only one integration test, `Declarations_and_constants_match_the_c_headers_of_the_system`; by its text, the unit test `Linux_errors_of_writing_and_reading_are_failures`, which compares the whole of `safesharp_fail`, would fail too (not run). On the review's branch, `claude/adoring-einstein-kr2mko`, merged into `main` on 2026-12-22, the launcher of `LinuxRuntimeTests` has a new option, `--report`, that records whether the program exited or was killed by a signal. It closes the gap in `LinuxRuntimeTests`, and that runtime then fails 29 integration tests instead of 1 (28 before the branch added the test of a `mallopt` that refuses). At the owner's answer, the branch then started every native program of the tests on Linux through the launcher, with `--report` wherever a status above 128 is expected (b02d2c8). Through `NativeProgram.Run`, a program that signal N ended gets the exit code -N, and SIGKILL fails the test. With `abort()` planted after the failure message, `TextTests`, `FailingFixtureTests`, `CheckedHeapTests` and `RandomOwnershipTests` fail 96 tests, where they failed none. Steps 4 and 7 were written at the same time as this step, and their tests were checked when the steps were merged: `FileIdentityTests` and the new cases of `ReviewRegressionTests` expect 0, 2, 3 or 42. `LinuxRuntimeTests` expects 0, 3 or 7 from its programs, 141 from `/usr/bin/yes` as its control for SIGPIPE, and 134 with the message in the fake system's scenario for division by zero. Two of its expectations are 134 without a message: `A_failure_ends_with_its_status_when_the_standard_error_is_a_closed_pipe`, whose standard error is closed, and the scenario in which the fake `write` fails the failure message with `EIO`. These two cannot tell `_exit(134)` from SIGABRT. The check that the Linux runtime declares no `abort`, in `Declarations_and_constants_match_the_c_headers_of_the_system`, does not rule SIGABRT out either: in M-F1, a runtime that lets glibc's `free` abort passed both that check and the test of a closed standard error. In the scenario with `EIO`, the call log shows that the failure path was reached. ADR-0019 adds two more expectations of 134 without a message: scenarios of `The_runtime_handles_every_result_of_the_system` in `LinuxRuntimeTests` and in `WindowsRuntimeOnLinuxTests`, in which writing the message fails as well. Their call logs also show the failure path. In `main`, `--report` covers the three in `LinuxRuntimeTests`, and since 8856368 also the scenario of `WindowsRuntimeOnLinuxTests`, whose programs start there through `NativeProgram.Run`. Two constants broke the invariant on Linux: `StackOverflow` (`0xC00000FD`) in `StackTests` and `AccessViolation` (`0xC0000005`) in `CheckedHeapTests`. Step 5 replaced the first with the status of each host, `HostTarget.StackExhaustion`. Step 6 replaced the second with `HostTarget.InvalidAccess`. Step 5 and ADR-0019 were written on the branch of step 4, without this step. Apart from the two scenarios above, their cases in `LinuxRuntimeTests` and `WindowsRuntimeOnLinuxTests` expect 0, 7 or 91 from their programs and 134 with a message from failures, with one exception: `Programs_that_allocate_need_no_address_space_beyond_their_stack_and_heap` of step 5 expects 131, and nothing on standard output or error, from a program that allocates 100,000 objects. `ExitStatus.IsPortable` refuses 131; the test still expects it, in `main`, where it also requires the launcher's report `exited 131` (eb45e5b), so that SIGQUIT (128 + 3) cannot pass it. Step 6 was also written without this step. Its `CheckedHeapLinuxTests` expect `HostTarget.InvalidAccess` from invalid accesses, 125 with the heap's message from failures of the test environment, and 98 with the heap's message from a free of an address that the heap did not allocate. The statuses of their other programs are not listed here yet. The unit tests start no processes.

### Independent review
A separate agent that did not write the change reviewed commits 0de5afe..6b829da. It found no blocking defect, and that every changed test still proves what it proved. It built and ran the changed fixtures by hand at O0 and O3, and type-checked their Rust versions with rustc 1.92.0. Its findings:
- A fixture marked `["linux"]` was skipped on Windows without failing any check. Fixed: every marker is pinned.
- Statuses 129 to 192 can mean a signal on Linux. Fixed as described above; `owner_types_of_different_sizes` changed. The owner kept this rule on 2026-12-21.
- The run-time checks of the random and nesting tests cannot fail on Linux. Recorded above; the documentation no longer claims it.
- The managed output of a failing random program was not checked. Fixed.
- A program that can fail and does not now runs twice under .NET, in the host and in `DifferentialResult.Run`. Not changed; it only costs time.
- `CheckedHeapTests` reads `Run.Fixture(id)` inside `Assert.All`, where a skip would become a failure; `Run.Result(id)` skips before that. Not changed.

### Checked on Linux
Checked on 2026-12-21 on the merge of steps 4, 7 and 8 (02cfa20), in the local image, which has no rustc; results per class are in STATUS.md:
- `negative_exit_code` is reported as skipped by `DifferentialFixtureTests`, with the reason "negative_exit_code applies to windows only: …", and does not run. Linux skips 7 tests in all, as many as in the run of step 4, whose seventh was the timeout test; it runs on Linux since step 7.
- The five changed fixtures pass in `DifferentialFixtureTests`, with `\n` as the line end of the output. So do `Optimization_level_3_runs_the_optimizer`, `RandomProgramTests` and all 54 `NestingTests`.
- All 5 `ExitStatusTests` pass.
- None of the six failures that the run of step 4 gave to step 8 remains.
- Not checked: the Rust versions of the fixtures and `RandomOwnershipTests`, which need rustc, and the cases of the five fixtures in `CheckedHeapTests`, which need step 6. On a host with rustc, `RandomOwnershipTests` would fail when gcc links the checked heap, until step 6 is merged; predicted, not run. (Added on 2026-12-22: all of these tests have run since, and passed: on the trial merge f7e2a23, which has the code of the merge of steps 5 and 6, on a Linux cloud VM with rustc 1.92.0 (`docs/reviews/adr-0015-step9-review.md`, "Results of the full suite"), and on b9574d1, the merge of M7 and M8 into `main` (STATUS.md, "M7 and M8 merged into `main`").)

## Hardening after the merge of steps 4, 7 and 8 (2026-12-21)
Done on the branch `claude/linux-hardening-dd8794`, from `main` at 20dc7c4, and merged into `main` on 2026-12-22 (d88d12f), at the owner's request to merge every branch that can be merged. The review of the merge of steps 4, 7 and 8 found two defects, both older than that merge: on Linux, `-o` replaced an existing special file, and the test runs in the local image left core dumps on Windows. An independent review of the first fix found more on Windows; see "Independent review" below.

The review of step 9, merged into `main` before this change the same day, had fixed the same Linux defect another way (1dcca0c; see "Order of work", item 9). The merge kept this change's `CliApplication.cs`, `FileIdentity.cs` and `FileIdentityTests.cs`, which replace the review's `CheckOutput`, `FileIdentity.Describe` and `RegularFile`. It also kept every test of both in `ReviewRegressionTests.cs`, where the review's Linux tests of refused outputs now expect this change's messages; see "Tests" below. Results per host:
- Windows, on the branch: the full suite passed on 03d926e, the last commit that changes code, with 575 unit tests, and 1,328 passed and 83 Linux-only skipped of 1,411 integration tests (STATUS.md of the branch, b7e8004).
- Windows, after the merge: a targeted run of `ReviewRegressionTests`, `FileEntryTests`, `FileIdentityTests` and `CliTests.Replaces_previous_output_on_success` had 131 passed, 0 failed and 61 Linux-only skipped of 192. The full suite of b3b7de2: 1,026 unit tests, and 1,614 passed, 0 failed and 238 Linux-only skipped of 1,852 integration tests (STATUS.md).
- Linux: the last run was of 7f97032. Nothing later of this change has run there, neither on its branch nor after the merge, and the full suite never ran on Linux with this change; see "Failing first, and mutations".

### Output paths that are not regular files
`Publish` writes the output to `<path>.<guid>.tmp` next to the path and renames it over the path, and a rename replaces whatever the path names (corrected on 2026-12-22: except a folder, onto which it fails, on Linux with `EISDIR`, as the review of step 9 found). Before this change:
- Linux, as root, which the cloud VM and the local image are: `emit-mir` replaced a character device made with `mknod`, a FIFO and the container's own `/dev/null` with a regular file of 98 bytes, and exited with 0. As a normal user, `-o /dev/zero` failed with SS300 "Access to the path '/dev/zero.<guid>.tmp' is denied.", because the temporary file cannot be created in `/dev`.
- Windows, tried with the compiler of 20dc7c4: devices, pipes and folders already failed closed with exit status 3 and left nothing behind, but the message named the temporary file, or no file at all (table below). Special files that are reparse points did not fail: with the compiler of 64d9d41, the first commit of this change, which did not read reparse tags yet, `emit-mir -o` replaced the file of a listening Unix domain socket with a regular file of 98 bytes and exited with 0, and a client could not connect afterwards. The independent review found the same for the files that WSL makes for a FIFO and a character device. The compiler of 20dc7c4 renames in the same way; not tried with it.

| Output | Message before |
| --- | --- |
| `NUL`, `\\.\NUL` or `<folder>\NUL`, with `emit-mir` and `emit-llvm` | "Could not find file '\\.\NUL.<guid>.tmp'." |
| The same with `build` | "link.exe failed with exit code 1104: LINK : fatal error LNK1104: cannot open file '\\.\NUL.<guid>.tmp'" |
| An existing folder | "Access to the path is denied." |
| `\\.\pipe\<name>`, with a server waiting | "Could not find file '\\.\pipe\<name>.<guid>.tmp'.", and LNK1104 with `build`. The server was not connected. |
| `out:stream`, a name with a colon | "The parameter is incorrect.", and an empty file `out` was left behind, the file of the temporary stream (`NUL:x` left a file named `NUL`; found by the review) |

`Path.GetFullPath` turns `NUL`, also in a folder, into `\\.\NUL`; `NUL.txt` stays an ordinary path.

Now `emit-mir`, `emit-llvm` and `build`, the three commands that take `-o`, refuse an output path whose existing file is not a regular file, with SS300 "the output file '…' is a FIFO, not a regular file; -o must name a regular file or a path that does not exist" and exit status 3. Since 2026-12-23, the message for a device or a FIFO goes on with "; emit-mir and emit-llvm write to standard output with '-o -'" ([ADR-0029](ADR-0029-decisions-and-direction.md), 2.9). Like the identity check of step 7, `Publish` checks before the output is produced and again just before the rename, so nothing is written, and the source and the special file stay as they were. Both checks are in `OutputPath.Check` (`src/SafeSharp.Cli/OutputPath.cs`). The identity check moved there from `CliApplication.RefuseSource` unchanged and still comes first, so a link to the source is still reported as the source.
- Linux: `FileIdentity.StatusOfPath` also returns the type of the file, the bits of `S_IFMT` in `st_mode`, from the same call of `stat`. `st_mode` has offset 24 and 4 bytes; `FileIdentityTests` checks both against the headers of the host, with the value of `S_IFMT` and of each type. `stat` follows every symbolic link, so a link to `/dev/null` is refused as a character device. Refused: a folder, a character device, a block device, a FIFO, a socket, and any other type, which the message names by its bits. A dangling link is no file, as before: the rename replaces the link.
- Windows: two steps, and neither opens the file, because on Windows even reading the attributes of a named pipe opens it, which connects to it.
  1. The spelling (`OutputPath.WindowsDevice`). Device paths, which start with `\\.\`, `\\?\` (either separator) or `\??\`, are refused as "a device", except paths below a volume: below a drive (`\\?\C:\…`), `Volume{GUID}`, the DOS device `HarddiskVolume3` or the NT device `GLOBALROOT\Device\HarddiskVolume3`. Every other path below `GLOBALROOT` is a device, also `GLOBALROOT\Device\Mup\…`, which reaches network shares and through them IPC$. Named pipes and mailslots are refused by the name of their share, also on other servers: `\\.\pipe\…`, `\\server\pipe\…`, `\\server\IPC$\…`, `\\?\UNC\server\pipe\…` and the same with `mailslot`. IPC$ is the share through which SMB serves the named pipes of a server; `\\localhost\IPC$\<name>` reaches a local pipe.
  2. The entry of the path in its folder (`FileEntry.Of`, `src/SafeSharp.Cli/FileEntry.cs`), a P/Invoke of kernel32's `FindFirstFileExW`. It opens the folder and reads the entry of the file: its attributes and, for a reparse point, its reparse tag, for which .NET has no API. Refused are a folder, also a folder link or a junction, whose own attributes say so; the file of a Unix domain socket (`IO_REPARSE_TAG_AF_UNIX`, 0x80000023, in `winnt.h`); and the files that WSL makes for a FIFO, a character device and a block device (`IO_REPARSE_TAG_LX_FIFO`, `_LX_CHR` and `_LX_BLK`, 0x80000024 to 0x80000026, from [MS-FSCC] 2.1.2.1; `winnt.h` of the SDK 10.0.26100.0 does not define them). Tried on 2026-12-21: WSL, through a bind mount of Docker Desktop, gave these three tags to a FIFO, a character device and a block device, and 0xA000001D, `IO_REPARSE_TAG_LX_SYMLINK`, to a symbolic link, all four with the attributes Archive and ReparsePoint and no data. Any other entry is a file: a regular file, a file link, the link of WSL, and the reparse points that mark regular files, such as the cloud files of OneDrive and compressed files (`IO_REPARSE_TAG_WOF`).

  A separator at the end of the path is left out before the entry is read, so `out\` is judged like `out`. A root, for which .NET finds no parent folder, has no entry in a folder: it is a folder if `Directory.Exists` says so, and it is no pipe, because the spelling has ruled out the pipes and IPC$, unless a drive letter itself was redefined (see "Not detected"). The root of a volume spelled through `GLOBALROOT`, `\\?\GLOBALROOT\Device\HarddiskVolume3\`, has a parent for .NET, `\\?\GLOBALROOT\Device`, so its entry is read, which fails with "cannot check '…'" and refuses it as well (found by the second review, not run with the command). An error of `FindFirstFileExW` other than "file not found" or "path not found" fails closed with SS300 "cannot check '…': <the message of Windows>", like an error of `stat` on Linux. The call reads the folder, so it needs the right to list the folder, which creating and renaming the temporary file do not: in a folder where the user may add files but not list them, the command is refused, and the message adds "The check needs the right to list the folder '…'." (see "Deviations from the request"). A name with a colon, the syntax of an alternate data stream, is such an error, `ERROR_INVALID_NAME`, so `out:stream`, `NUL:stream` and the stream `p.cs:stream` of the source are refused before anything is written. A name with a wildcard of `FindFirstFileExW` (`* ? < > "`) is no file, without a call, because the call would match other files; creating the temporary file then fails as before.

  `Directory.Exists`, which the first version of this change used, and `File.GetAttributes` open the file. The review found that through a junction to `\??\pipe\`, `Directory.Exists` connected to the pipe behind it, which the command before the check never did. Tried: `FindFirstFileExW` reads the entry of that pipe, attributes `FILE_ATTRIBUTE_NORMAL` and no tag, and the pipe sees no client.

  `FileEntry` binds its P/Invokes through the resolver of the assembly (`NativeLibraries`), which loads kernel32 by its full path in the system folder; glibc goes through the same resolver as in step 7 ("The P/Invoke"). For kernel32 this keeps the choice independent of how .NET searches, and nothing more: the second review planted a `kernel32.dll` of its own next to the compiler, and it was not used, with or without this binding; without `safesharp.deps.json`, where the host names the compiler's folder for native files, the runtime itself loaded it before the compiler ran, and the process crashed, with or without the binding. So the folders of the compiler must be trusted, as on Linux. `FileEntryTests` checks the binding itself: the handle is that of the module in the system folder. The layout of `WIN32_FIND_DATAW` is that of `minwinbase.h` of the SDK 10.0.26100.0: 592 bytes, with the attributes at offset 0 and `dwReserved0`, the tag, at offset 36. `FileEntryTests` checks the size of the buffer, and the attributes and tags of a file, a folder, a junction, a socket and the three files of WSL; another offset would not give all of them. The documentation calls `dwReserved0` undefined without `FILE_ATTRIBUTE_REPARSE_POINT`, so the tag is taken only with that attribute; kernel32 of build 26300 wrote 0 there also for a file with an extended attribute, whose size NTFS keeps in the same place of the folder entry (tried with `NtSetEaFile`). Every path gets the prefix `\\?\`, or `\\?\UNC\` for a network path, which lifts the limit of 260 characters. .NET's own file APIs add it only to long paths; that makes no difference here, because `Path.GetFullPath` has already removed what the prefix would keep literally.

Writing the output into a special file in place, for example into a FIFO that another program reads, is not supported, and the message says so. It would need rules of its own: there is no temporary file to throw away when a command fails after part of the output, so a reader could receive half an output. The owner may ask for it; see "Open questions".

### Deviations from the request
- On Windows, a file link at the end of the path is not followed, unlike on Linux; the link of WSL is such a link. Following it to its final target without opening the target would mean reading each link's reparse data, which is more trusted code. A rename replaces a name, so `MoveFileEx` should replace the link itself and not write through it. Microsoft's documentation of `MoveFileEx` does not say what happens to a link at the destination, and it was not tried: creating a symbolic link on this machine needs administrator rights or developer mode, which this session does not have.
- On Linux the rule refuses more than the rename needs: `rename` replaces a symbolic link itself ("the link will be overwritten", rename(2)), so a link to `/dev/null` became a regular file and `/dev/null` stayed. The request asked for the type after following links, and the `stat` of the identity check already gives it. So a link to a folder and a link to `/dev/null`, which the command replaced before and exited with 0, are refused now, as a directory and as a character device.
- The review proposed to refuse every reparse point except symbolic links and junctions. Not done, because the reparse points that mark regular files would be refused too: on this machine 396 of 400 sampled files in OneDrive showed the attribute ReparsePoint to PowerShell, and compressed files, deduplicated files and the placeholders of other cloud providers are reparse points as well. Only the tags of special files are refused. A kind of special file with a tag of its own that this list does not know would be replaced, as before.
- On Windows, an output in a folder that the user may add files to but not list is refused now, with SS300 "cannot check '…': Access is denied. The check needs the right to list the folder '…'."; 7f97032 wrote it. Without the folder entry, the check cannot tell a regular file from the file of a socket or of WSL. Querying the file by name instead, with `GetFileAttributesExW`, `CreateFileW` or `NtQueryInformationByName`, opens the file, and through a junction that can connect to a named pipe. Found by the second review, for example `-o C:\Windows\Temp\x.exe` for this account. On Linux, `stat` needs only the right to search the folders, so nothing changed there. Whether to accept the risk of a fallback is the owner's decision; see "Open questions".
- `FileIdentity`'s message on other hosts changed from "cannot check whether the output file is the source file on …" to "cannot check the output file on …", because it now gives the type as well. No test or document quoted it.

### Not detected
- A change of the path between the second check and the rename, as for step 7. Both checks protect against mistakes, not against another process that changes the folders meanwhile.
- On Linux, as root, `-o /dev/stdout` while the standard output is redirected to a regular file. `stat` follows `/dev/stdout` through `/proc/self/fd/1` to that file, a regular file, so the path is accepted, and the rename replaces the link `/dev/stdout` itself with the output, and the command exits with 0. The output does not reach the file, and `/dev/stdout` stays a regular file until `/dev` is made again; on a host, `/dev` is the system's. Found by the review in the local image, and older than this change: the compiler of 20dc7c4 does the same. As a normal user the temporary file cannot be created in `/dev`. The same holds for `/dev/stderr` and `/dev/stdin`, and for other links in `/dev` to regular files, such as `/dev/core` to `/proc/kcore` where it exists (not tried). The rule of the request, the type after following links, accepts these paths. Which fix, if any, is the owner's decision: the review proposed refusing a last component that is a link into `/proc`, refusing a folder on devtmpfs or procfs, or a message that `-o` cannot be the standard output. See "Open questions".
- On Linux, `-o /proc/self/fd/1` and an output that is a bind mount still fail with a message about the temporary file, "Could not find file '/proc/self/fd/1.<guid>.tmp'" and "Device or resource busy" from the rename. Nothing is written. Older than this change; found by the review.
- On Windows, a folder link in the middle of the path that leads into the namespace of named pipes, such as a junction to `\??\pipe\`, which `mklink` refuses but `FSCTL_SET_REPARSE_POINT` makes without administrator rights. The path is not known as a pipe, so the command fails as before, when it creates the temporary file: "Could not find file '…\<name>.<guid>.tmp'". Nothing connects to the pipe (tested). A drive letter that `DefineDosDevice` or `subst` maps to `\Device\NamedPipe` should behave the same in the middle of a path; as the root of the output path, `Directory.Exists` would query it, which may connect to a pipe (the second review's reasoning). Not tried, because it changes the drive letters of the logon session.
- On Windows, a special file under a second name, a hard link that was made before the file became special. NTFS keeps the attributes of a file in the entry of each name, and updates the entry of the other names only when the file is opened through them; `FindFirstFileExW` says that this information may not be current. The second review gave a file `a` the tag of a FIFO of WSL after a hard link `b` was made: `-o b` replaced `b` with a regular file and exited with 0, while `a` stayed a FIFO; after `b` had been opened once, it was refused. Detecting it would mean opening the file, which the rule about pipes forbids. Not tried: whether WSL itself makes such names, for example with `mkfifo a` and then `ln a b`.
- On Windows, special files whose reparse tag is not one of the four above, such as the special files that NFS keeps under `IO_REPARSE_TAG_NFS`, where only the reparse data tells a FIFO from a link.

### Tests
| Test | Linux | Windows |
| --- | --- | --- |
| `Linux_special_files_are_not_replaced`, 18 cases | `emit-mir`, `emit-llvm` and `build` with a character device (`mknod c 1 3`, the numbers of `/dev/null`), a block device (`mknod b 0 0`, which no driver serves, so that a compiler that writes through the path as root writes to no disk), a FIFO, a socket, a folder and a symbolic link to `/dev/null` at the output path: exit 3, the message, and unchanged the special file (type, device, inode, device numbers and size from `stat`, with and without `-L`), every entry of the folder and the source. The device cases need root and are skipped otherwise ("Linux as root only: mknod needs CAP_MKNOD"). .NET deletes the file of a Unix domain socket that it bound when the socket is disposed, so the test binds the socket under another name and renames the file. | Skipped |
| `Linux_special_output_is_refused_before_it_is_produced` | A FIFO at the output path: `Publish` refuses before `produce` runs. | Skipped |
| `Linux_output_type_is_checked_again_before_the_rename` | The FIFO appears while the output is produced: `Publish` refuses, and the FIFO stays. | Skipped |
| `Windows_devices_pipes_and_directories_are_not_outputs`, 19 cases | Skipped | `emit-mir`, `emit-llvm` and `build` with `NUL`, `\\.\NUL`, `d\NUL`, the name of a named pipe whose server waits, the same pipe as `\\localhost\IPC$\<name>`, and a folder, and `emit-mir` with the folder as `out\`: exit 3, the message with the full path, the entries of the folder and the source unchanged. The pipe's server has one instance, and a new client still connects to it afterwards, which it could not if the compiler had connected; this replaced a wait of 200 ms, which could miss a late connection (found by the review). |
| `Windows_special_reparse_points_are_not_outputs`, 15 cases | Skipped | The three commands with the file of a listening Unix domain socket, the files of WSL for a FIFO, a character device and a block device, and a junction to a folder: exit 3, the message, the attributes of the file, the entries and the source unchanged, and the socket still accepts a client. The files of WSL are made with `FSCTL_SET_REPARSE_POINT`, an empty file with the tag and no data, as WSL makes them. |
| `Windows_output_through_a_junction_into_the_pipe_namespace_connects_to_nothing`, 3 cases | Skipped | A junction to `\??\pipe\` and `-o <junction>\<name>` of a waiting pipe: exit 3 with SS300, the folder and the source unchanged, and no client took the pipe. |
| `Windows_paths_below_a_volume_device_are_outputs`, 2 cases | Skipped | `\\?\GLOBALROOT\Device\HarddiskVolumeN\…` and `\\.\HarddiskVolumeN\…` of the temporary folder, from `QueryDosDevice`: exit 0 and the output written. Skipped if the temporary folder is not on a volume of a disk. |
| `Windows_output_path_that_cannot_be_checked_is_refused`, 3 cases | Skipped | `out:stream`, `NUL:stream` and `p.cs:stream`: exit 3, "cannot check '…': " and the message of `ERROR_INVALID_NAME`, and nothing written. |
| `Windows_device_output_is_refused_before_it_is_produced` | Skipped | `NUL`: `Publish` refuses before `produce` runs. |
| `Windows_output_type_is_checked_again_before_the_rename` | Skipped | A folder appears at the path while the output is produced: `Publish` refuses. |
| `Windows_devices_and_pipes_are_known_from_the_path`, 47 cases | Runs | Runs. The spellings above as text, 17 of them ordinary paths. |
| `Windows_folder_entries_that_are_not_files_are_known`, 13 cases, and `Windows_no_folder_entry_is_no_file` | Runs | Runs. Which attributes and tags are refused, as data: also a file link, the link of WSL, `IO_REPARSE_TAG_CLOUD_6` and `IO_REPARSE_TAG_WOF`, which are not. |
| `Windows_roots_and_paths_with_a_separator_at_the_end_are_judged` | Skipped | The root of the temporary folder's drive is a folder; a folder, a file and a missing name with a separator at the end. |
| `Windows_output_in_a_folder_that_cannot_be_listed_is_refused` | Skipped | A folder with an entry that denies the current user the right to list it: exit 3, the message that names the folder, and nothing written there. |
| `FileEntryTests`, 6 tests | The size of the buffer runs; the rest is skipped | The size of the buffer; the attributes and tags of the files above; the entry of a pipe through a junction to `\??\pipe\`, with no client taking the pipe; a path longer than 260 characters; `ERROR_INVALID_NAME` as an `IOException`; the binding of kernel32 to the module of the system folder. |
| `FileIdentityTests.Type_is_the_one_that_coreutils_reports` | Type and identity of a file, an empty file, a folder, a FIFO, a socket, `/dev/null`, a link to it and a link to the folder, against `stat -L -c %f` and `%d %i` of coreutils. | Skipped |
| `FileIdentityTests.Layout_of_struct_stat_is_that_of_the_glibc_headers` | Also the offset and size of `st_mode`, and the values of `S_IFMT` and of the seven types. | Skipped |

Since the merge into `main` on 2026-12-22, `ReviewRegressionTests` also holds the three Linux tests of the review of step 9 (e81299a, b3de04d). The first two now expect the messages of this change: `Linux_output_that_is_not_a_regular_file_is_refused`, 8 cases (a FIFO, a bound socket, a folder and a symbolic link to `/dev/null`, at a path relative to the working folder), and `Linux_output_path_that_becomes_a_special_file_is_refused_before_the_rename`, 2 cases (a FIFO and a folder that appear while the output is produced). The third, `Linux_output_that_is_a_link_to_a_regular_file_is_replaced_as_a_link`, pins that such a link is replaced by a regular file with the output, and that its target stays as it was (see "Open questions"). On Windows they are skipped, and Linux has not run them since the merge.

### Failing first, and mutations
Each group of tests was committed before the code that it tests and run against the code of the commit before, and failed for the reason it names. Tests that came with the code or after it are covered by a mutation of the code instead.
- 29846bf, Windows: the 15 cases of `Windows_devices_pipes_and_directories_are_not_outputs` of then failed on the message, and `Windows_device_output_is_refused_before_it_is_produced` because creating the temporary file threw `FileNotFoundException`, not the `IOException` of the check.
- 29846bf, Linux, in the local image as root, with the bootstrap of then: the 18 cases of `Linux_special_files_are_not_replaced` failed, the devices, the FIFO and the link with exit status 0 where 3 was expected, the folder with the old message "Is a directory : '…'", and the socket in the test's own setup, because .NET deletes the file of a socket that it bound when it disposes the socket (corrected in 7f97032). `Linux_output_type_is_checked_again_before_the_rename` failed as well. This run, about 1.5 minutes at `--cpus=16`, overlapped a full Windows suite of another session that had started 2 minutes before, so for that time the test runs on this machine used more than the half of its CPUs that the owner allows.
- 7588130, Windows: the 3 cases of the socket failed with exit status 0 where 3 was expected. The 3 cases of a junction passed, because the first version already refused folders.
- 81fa48f, Windows, the tests of the review's findings: 28 of the 94 tests of `ReviewRegressionTests.Windows_*` and `ReparseTagTests`, as `FileEntryTests` was named then, failed, each on its finding: the 9 cases of the files of WSL with exit status 0, the 3 cases of IPC$ with "cannot check '\\localhost\IPC$\…'" where "a named pipe" was expected, the 2 cases below volume devices with "a device", 11 spellings, and the 3 cases of the junction into the pipe namespace, because the compiler had connected to the pipe. The second review built 81fa48f itself and got the same 28 failures of the 90 tests of `ReviewRegressionTests.Windows_*`.
- 822ccf0, Windows, the tests of the second review's findings: `Windows_output_in_a_folder_that_cannot_be_listed_is_refused` failed because the message ended after "Access is denied.". `Kernel32_is_the_module_of_the_system_folder` passed, because it tests code that existed; the mutation below shows that it can fail.

Mutations, each reverted afterwards. The tests in the filter were run against the mutated code; "caught" means that at least one failed.

| Commit, host, filter | Mutation | Failed |
| --- | --- | --- |
| 64d9d41, Windows | No second check in `Publish` | `Windows_output_type_is_checked_again_before_the_rename`: `UnauthorizedAccessException` instead of SS300 |
| 7f97032, Linux as root, by the reviewer below; `ReviewRegressionTests.Linux_*` and `FileIdentityTests` | No check of the type | 20: the 18 cases and both tests of the two checks, each for the intended reason |
| | No second check | 2: the new test and step 7's |
| | No first check | 2: the new test and step 7's |
| | `st_mode` read at offset 28 | 22, among them the tests of the layout and of the type, and also `CliTests.Replaces_previous_output_on_success` |
| 5516625, Windows, 26 tests | No check of the tag | 4: the 3 cases of the socket and the stream |
| | The tag read from `dwReserved1` | 4: the test of the tags and the 3 cases of the socket |
| | No check of wildcards | 1 |
| | No prefix for long paths | 1: `Long_paths_are_read` |
| | Every error means no file | 2 |
| | The attribute ReparsePoint ignored, the tag always taken | None. Equivalent on this build: kernel32 writes 0 to `dwReserved0` for a file without a reparse point, also when the file has an extended attribute (tried with `NtSetEaFile`) |
| 3a7f57b, Windows, `ReviewRegressionTests.Windows_*` and `FileEntryTests`, 111 tests | IPC$ not a share of pipes | 8: the 3 commands and 5 spellings |
| | `Directory.Exists` before the folder entry | 3: the junction into the pipe namespace, connected |
| | The FIFO of WSL not refused | 4: the 3 commands and the case of the data |
| | The block device of WSL not refused | 4: the same |
| | The attribute Directory ignored | 12 |
| | No volume below `GLOBALROOT` | 5 |
| | Any name after `HarddiskVolume` | 2 |
| | The separator at the end kept | 2 |
| | A root never a folder | 1 |
| 822ccf0, Windows, the same filter, 113 tests | The binding of kernel32 returns `IntPtr.Zero`, which leaves the search to .NET | 1 of the tests that existed then: `Kernel32_is_the_module_of_the_system_folder`. At 23c7a33, before that test, the second review found no test that failed |

Not run on Linux after 7f97032: the commits since then changed the resolver of glibc (5516625, now in `NativeLibraries`), the block device of the tests (81fa48f) and the bootstrap (23c7a33 and 03d926e), and `FileEntryTests.Buffer_has_the_size_of_WIN32_FIND_DATAW` runs on Linux too. Docker's Linux engine on this machine failed before these runs: every request returned "500 Internal Server Error". Restarting Docker Desktop would stop the containers of other projects, which is the owner's decision. See "Core dumps" below and STATUS.md. Still so on 2026-12-22, after the merge into `main`: Docker's Linux engine on this machine still answers with HTTP 500, and CI or a cloud VM can run the merged code only after a push, which the owner asked for the same day.

### Independent review
A separate agent that had not written the change reviewed 20dc7c4..7f97032 adversarially and read-only: on Linux in the local image, as root and as a user without root, with two runs of its own container at `--cpus=1`, one at a time; on Windows with the compiler of 64d9d41, since a test host of another session ran the whole time. It confirmed every claim for Linux: the 18 cases fail without the check of the type for the intended reason; the layout of `st_mode` on glibc 2.39; refusals with the exact message and nothing changed for FIFOs, devices, sockets, folders and links to them, also through `/proc/self/cwd`; and the parsing of `prlimit`, the hard limit of 0 that fails closed, and the kernel's rules in v6.6 and in the mainline. Its findings, and what was done:

| # | Finding | Done |
| --- | --- | --- |
| 1 | `\\localhost\IPC$\<name>` reaches a named pipe, which the spelling did not know, and `Directory.Exists` connected to it. | IPC$ is a share of pipes (3a7f57b). |
| 2 | The files that WSL makes for a FIFO and a character device, and the file of a Unix socket, were replaced on Windows with exit 0. | The socket since 5516625, the files of WSL since 3a7f57b. Its proposal to refuse every reparse point except links was not taken; see "Deviations from the request". |
| 3 | On Linux as root, `-o /dev/stdout` with the standard output redirected to a file replaces `/dev/stdout`. Older than this change. | Not changed; the owner's decision. See "Not detected" and "Open questions". |
| 4 | Through a junction into the pipe namespace, `Directory.Exists` connected to the pipe. | The entry is read from the folder with `FindFirstFileExW` (3a7f57b); the message is still about the temporary file. |
| 5 | `\\?\GLOBALROOT\Device\HarddiskVolume3\…` and `\\.\HarddiskVolume3\…` were refused as "a device", although the rename works with them. | Paths below the volume devices are paths (3a7f57b). |
| 6 | A `core_pattern` that names a socket (`@…`) ignores the limit of the core file size in the mainline kernel. | The bootstrap warns; see "Core dumps". |
| 7 | The pipe test's wait of 200 ms could miss a late connection. | A new client checks that the one instance of the pipe is free (81fa48f). |
| 8 | The block device of the Linux tests had the numbers of `/dev/loop0`. | 0:0 (81fa48f). |
| 9 | Comments and changed behaviour: the doc comment said that links are followed on both hosts; links to folders and to `/dev/null` are refused now on Linux; the message on other hosts changed. | The comment was corrected in c006d20; the rest is under "Deviations from the request". |
| 10 | Older than this change: messages about the temporary file for `/proc/self/fd/1` and for a bind mount; an alternate data stream as output left an empty file behind. | The streams are refused by the error of `FindFirstFileExW` (5516625); the rest is under "Not detected". |

A second separate agent, which had written neither the change nor the first review, reviewed 7f97032..23c7a33 adversarially in its own clone, on Windows only, because Docker's Linux engine had failed. It built 23c7a33 without warnings, with the same output after a rebuild, ran the Windows tests of the change (111 passed) and the red run of 81fa48f, and tried about 60 spellings through the code and the command: other cases, trailing dots and spaces, `.\` and `..`, forward slashes, short 8.3 names, a path of 342 characters, streams, case-sensitive folders, junctions to `\??\pipe\`, to IPC$ and to `\??\UNC\…`, and, as outputs that must stay possible, compressed files and files with the tags of WSL's links, of app execution aliases and of NFS. Nothing connected to a named pipe, and no regular file was refused. Its findings, and what was done:

| # | Finding | Done |
| --- | --- | --- |
| S1 | Should fix: `FindFirstFileExW` needs the right to list the folder, so a folder where the user may add files but not list them is refused now; 7f97032 wrote the output there. | Still refused, because without the folder entry a socket there would be replaced; the message names the right and the folder, with a test (822ccf0, d44b67f). A fallback is the owner's decision; see "Deviations from the request". |
| S2 | Should fix: the binding of kernel32 changed nothing that it could observe, and no test failed when it returned `IntPtr.Zero`. | The claim is corrected here and in the comment of `NativeLibraries`. The binding stays, with a test that fails without it (822ccf0, d44b67f). |
| N1 | A special file under a second name, a hard link made before the file became special, is replaced, because the folder entry of that name is not current. | Under "Not detected". |
| N2 | The root of a volume spelled through `GLOBALROOT` is not known as a root and is refused with "cannot check" instead of "a directory". | Described above; not changed. |
| N3 | Every path gets the prefix `\\?\`, not only long ones. | This ADR and the comment are corrected. |
| N4 | A drive letter redefined to the namespace of pipes, as the root of the output path. | Under "Not detected"; not tried. |
| N5 | The warning about a pattern with `@` also appears on kernels that do not send dumps to sockets. | The warning and its comment say so (03d926e). |

Not covered by it: Linux; network shares other than IPC$, DFS, WebDAV and `\\wsl.localhost`; files that WSL itself makes, rather than files with its tags; file symbolic links, which need administrator rights or developer mode; and a standard account without administrator rights.

### Core dumps of intentional crashes
Some tests crash programs on purpose; on Linux, the five programs of `StackTests` that exhaust the stack end with SIGSEGV. `ulimit -c 0` did not keep their dumps from the test host: in the local image, where Docker runs on the WSL kernel, `core_pattern` is `|/wsl-capture-crash %t %E %p %s`, and the run of the merge left 5 dumps, 47 MiB in all, on Windows in `%LOCALAPPDATA%\Temp\wsl-crashes`.
- The cause is in the kernel (`fs/coredump.c`, `do_coredump`): when `core_pattern` is a pipe, the limit of the core file size does not apply, except that a limit of exactly 1 aborts the dump. The kernel uses 1 to stop the helper from dumping itself, and logs "has RLIMIT_CORE set to 1" and "Aborting core" each time. When `core_pattern` names a file, a limit below `min_coredump` of the ELF dumper, one page, writes nothing either. The review read the same in v6.6 and in the mainline.
- `tools/linux/bootstrap.sh test` now sets the soft and the hard limit to 1 byte with `prlimit --pid $$ --core=1:1` of util-linux, before it starts `dotnet test`; the hard limit keeps unprivileged tests and programs from raising it again; a process with `CAP_SYS_RESOURCE`, such as root on the cloud VM, still could, and nothing in the tests does. bash's `ulimit -c` counts in blocks of 1,024 bytes and cannot set 1 byte. The script fails if `prlimit` is missing or the limit is not 1 byte afterwards, and prints `core_pattern` and the limit, as it printed `ulimit -c` before.
- Newer kernels also send a dump to a socket, for a pattern `@/path`, and the review found that the mainline does not stop such a dump for a limit of 1. For a pattern that starts with `@`, the bootstrap prints a warning that crashing tests may leave dumps, and runs the tests anyway: the dumps waste space but do not change a result. Older kernels read such a pattern as the name of a file, which the limit does stop, so there the warning is needless (the second review). The kernels that run these tests have no such pattern.
- Tried on this machine, in the local image, with a C program that ends with SIGSEGV: with `ulimit -c 0`, bash reported "(core dumped)" and a dump of 303,104 bytes appeared in `%LOCALAPPDATA%\Temp\wsl-crashes`; with a limit of 1 byte, neither. The dump of that trial was moved to the Recycle Bin.
- Not run: the full Linux suite through the new bootstrap, in which the five programs of `StackTests` crash, with the files in `%LOCALAPPDATA%\Temp\wsl-crashes` counted before and after, because Docker's Linux engine failed (see "Failing first, and mutations"). That folder held one file of another program, from before this work, and nothing else after every run of this work and of its reviewers; the only dump of this work, that of the trial with `ulimit -c 0`, was moved to the Recycle Bin.
- Not checked: the cloud VM, whose `core_pattern` is `core`. There 1 byte should write nothing, from the kernel source above; not tried. The kernel log lines were read in the source, not observed: the container cannot read the kernel log.
- Found in CI on 2026-12-22, before this change was merged: in runs 51094465546 (997c0d4) and 51108532964 (b0590d4), all 36 failures on Linux were cases of `CheckedHeapTests` and `CheckedHeapLinuxTests` that expect a crash, and each ended with "did not finish within 60 seconds". GitHub's runner pipes dumps to `systemd-coredump` through `core_pattern`, and the bootstrap of that `main` set `ulimit -c 0`, which the kernel ignores for a pipe. The likely cause, from STATUS.md and not yet confirmed: the checked heap reserves 1 TiB (see "Implementation of step 6"), part of which the dump then writes, so these programs did not end within the 60 seconds. The same tests pass on the cloud VM, whose `core_pattern` names a file. CI's Linux job runs `tools/linux/bootstrap.sh test --no-build --logger trx`, so since the merge of this change into `main` on 2026-12-22 it sets the limit of 1 byte, and the merged `main` should not time out there. This stays a hypothesis until CI runs on the pushed `main`; the owner asked for the push on 2026-12-22. When this was written, the full Linux suite through the new bootstrap had not run anywhere.

## Alternatives
- The official LLVM 19.1.0 release: 1.66 GB compressed, a different build than on Windows, but it includes clang and lld, and probably the sanitizer runtimes (not checked). It is a candidate for later sanitizer builds, which STATUS.md lists as missing.
- Ubuntu's `llvm-19`: needs `apt` on the system, and it is 19.1.1.
- The VM's clang as the compiler of the IR: probably LLVM 18, against the pin.
- `ld.lld` with explicit start files: the pack has no lld, and the paths of `Scrt1.o`, `crtbeginS.o` and the dynamic loader would have to be written into the compiler.
- Static glibc: no dependencies, like the static C runtime on Windows. But it would make every distributed SafeSharp executable a combined work with LGPL code, with relinking obligations. musl (MIT) avoids that, but is not installed (`musl-tools`).
- Stack: the default of the system (no code, but deep recursion fails earlier than on Windows and depends on `ulimit -s`). `setrlimit(RLIMIT_STACK)` at the start (one call, but it relies on the kernel growing the main stack up to the current limit, and on a hard limit of at least 64 MiB). A stack of its own from `mmap`, with a switch in assembly (more trusted code).
- `--target` with builds for the other system: not needed for the goal, and it would need a sysroot.
- A GitHub Actions workflow on `ubuntu-24.04` instead of the VM, or as well: free for a public repository and repeatable, but it needs a push. Chosen in addition to the VM: built with ADR-0022, and in `main` since 2026-12-22; see "Decisions for the owner", decision 8.

## Consequences
- Two toolchains and two variants of the trusted runtime have to be kept in step.
- On Linux, the evidence for stack exhaustion and invalid accesses is weaker (SIGSEGV), and exit statuses have 8 bits.
- A result on one host proves nothing about the other.
- The command line needs an identity check on Linux before it replaces the output. .NET has no public API for the device and inode of a file, so this is a P/Invoke of `stat` and `fstat`: new trusted code in the compiler. In `main` since 2026-12-22, the same `stat` also gives the type of the file, first through the review of step 9 (1dcca0c) and then through the hardening's code, which the merge of the hardening kept. Since the merge of the hardening, the command line refuses outputs that are not regular files on both hosts.
- Six tests (five fixtures and the O3 review test), `NestingTests` and the random programs changed on Windows as well: they write the values that they returned as the exit status before, and return a small status. `negative_exit_code` runs on Windows only. `emit-mir` writes `write_line_end` instead of `write const "\r\n"` on both hosts (step 4).

## Invariants
- The invariants of ADR-0002 hold on Linux as well: only verified modules reach `llc`; tools run without a shell, in a private temporary directory, with a time limit and the environment above; output is written to a temporary file and renamed only on success.
- On Linux, every command refuses an output path whose existing file is the source. That is: `stat` of the output path, which follows symbolic links, gives the same device and inode as `fstat` of the open source, or as `stat` of the source's path (step 7). A hard link to the source is refused as well, although replacing it would do no harm. This does not hold on overlayfs for a source in the upper layer and the same file seen through the merged view, which are not recognised as one file (independent review of step 9; `docs/reviews/adr-0015-step9-review.md`, "Open: notes, no change made").
- On both hosts, every command refuses an output path whose existing file is not a regular file, before anything is written and again just before the rename: on Linux the type that `stat` of the output path gives, after following symbolic links; on Windows a device path, a named pipe or mailslot by its spelling, then, from the entry of the path in its folder, which is read without opening the file, a folder, a directory link or a junction, the file of a Unix domain socket and the files that WSL makes for a FIFO and for devices (on the branch of the hardening since 2026-12-21, in `main` since 2026-12-22). A file link at the end of the path is not followed on Windows.
- Every function of a Linux module has inline stack probes.
- A Linux executable needs only glibc (`libc.so.6`, `libm.so.6`), imports only the runtime's functions, has no RPATH, and runs with an empty environment.
- On Linux, no test compares an exit status that does not fit in 8 bits, and a program that should end normally is expected to end with 0 to 128 or 193 to 255, because 129 to 192 mean a signal (step 8; the owner kept the guard's refusal of 129 to 192 on 2026-12-21). One test of step 5 in `LinuxRuntimeTests` does not keep to this yet; see "The guard" of step 8.
- On each host, a native program writes the same bytes as .NET on that host, or fails as ADR-0007 says. Before ADR-0019 this did not hold when the system reported an error of reading or writing; see "Open questions of step 4". On Linux it holds for pipes and files, but not on a terminal with a capable `TERM`, where .NET first writes `keypad_xmit` bytes; see "Open questions".

## Test coverage
Planned; see "Tests" above. What exists is listed in the sections of steps 2 and 3, 4, 5, 6, 7 and 8, in the two records of step 9 (`docs/reviews/adr-0015-step9-review.md` and `docs/reviews/adr-0015-step9-random-tests.md`), and in "Hardening after the merge of steps 4, 7 and 8".

## Decisions for the owner
Taken on 2026-12-18:
1. This ADR is accepted.
2. LLVM on Linux comes from the Microsoft pack 10.0.12.
3. glibc is linked dynamically.
4. The program runs on a thread with a stack of 64 MiB.
5. M6 is committed and merged into `main`.
6. The downloads on the VM are allowed: the .NET SDK 10.0.401, the NuGet restore including the LLVM pack, and rustc 1.92.0 through rustup if the VM has another version. Whether the VM's network allows `builds.dotnet.microsoft.com`, `api.nuget.org` and `static.rust-lang.org`, and whether it has `libicu`, is checked when the work reaches the VM.
7. The local Linux is the image `safesharp-linux-dev`, see "The local Linux" above.

Taken on 2026-12-21:

8. Optionally, a GitHub Actions workflow on `ubuntu-24.04`. It needs a push. The owner approved building it on 2026-12-21, on the branch `claude/ci-github-actions-52ae3b`, with ADR-0022. It was merged into `main` on 2026-12-22 (1065b99), at the owner's request to merge every branch that can be merged, and [ADR-0022](ADR-0022-continuous-integration.md) was accepted with that merge. Branch protection is still the owner's decision. CI ran on GitHub's `main` twice on 2026-12-22, both times before the merge of the hardening:
   - Run 51094465546 on 997c0d4: on Windows 586 of 586 unit tests, and 1,236 passed, 0 failed and 217 Linux-only skipped of 1,453 integration tests, in 29 min 5 s; on Linux 586 of 586 unit tests, and 1,400 passed, 36 failed and 17 skipped of 1,453 integration tests, in 27 min 38 s. The Linux job took 28.5 minutes of its limit of 30.
   - Run 51108532964 on b0590d4: on Windows 974 unit tests, and 1,475 passed, 0 failed and 217 skipped of 1,692 integration tests; on Linux 974 unit tests, and 1,639 passed, 36 failed and 17 skipped of 1,692 integration tests.
   - The 36 failures are crash tests of the checked heap in both runs; see "Core dumps of intentional crashes" under "Hardening after the merge of steps 4, 7 and 8". Linux skipped 2 tests more than the cloud VM, which skips 15. In the first run these were `Live_objects_give_their_mappings_back` at O0 and O3, because the runner's `vm.max_map_count` is too large for its rounds (STATUS.md).
9. `./p.cs` and `d/../p.cs` exit with 2, from the check of the command line, not with 3 (step 7).
10. The guard of step 8 also refuses statuses 129 to 192 ("Keep the stricter rule").
11. Steps 4, 7 and 8 are merged into `main`.
12. Steps 5 and 6 are merged into `main`.

Taken on 2026-12-22:

13. Every branch that can be merged is merged into `main`: steps 5, 6 and 9, with both branches of step 9, ADR-0019 and CI, then M7 and M8. On GitHub, steps 5 and 6 came into `main` with the branch of the review of step 9, which had merged them for its work (bee3e4a, f7e2a23). The same day, on the owner's Windows computer, the branches that were not on GitHub were merged on top of that `main` (9af7224 to b3b7de2): the local `main` at dca4036, which had merged steps 5 and 6 itself (fb975e5, 12e7cdc), the hardening, the corrections of step 3a of M7 (arrays of objects) with the renumbering to ADR-0024 to ADR-0026, and the proposals ADR-0021 and ADR-0020. On 2026-12-22 the owner asked to push them to GitHub's `main`.

## Open questions
All answered on 2026-12-23 by [ADR-0029](ADR-0029-decisions-and-direction.md), sections 2 and 4. In short: no message for stack exhaustion before v0.1, and no sanitizer builds now. A `mallopt` that returns 0 is ignored and the program goes on. ADR-0011 says that "the same bytes" holds for pipes and files. The rule for links at the output path stays, and `-o -` writes `emit-mir` and `emit-llvm` to the standard output, so that nobody needs `/dev/stdout`. `-Wl,--fatal-warnings` and `tar --no-same-owner`: yes. A SIGSEGV handler in the checked heap: no. ADR-0009 lists moves; a rejected move still counts as a change; the generator stays as it is; a short write on Windows stays a failure. On Windows, a folder that cannot be listed stays refused, and nothing writes into a special file in place. Work on the output path ends here: later findings about it go to "Known limits" in docs/STATUS.md. The code changes were made on 2026-12-23 as WP-03 of docs/DIRECTION.md. The list below is kept as the record of the questions.

- A message for stack exhaustion on both targets.
- Sanitizer builds with the official LLVM release.
- Whether .NET on Linux ignores SIGPIPE and waits on `EAGAIN`, and how `Process.ExitCode` reports signals: answered on 2026-12-21, see "Answers to the open questions" above.
- How a test of step 4 starts a native program with SIGPIPE at its default, so that the runtime's own `signal` call is what the test sees: answered by step 4, with a launcher in C; see "Implementation of step 4", "Deviations from the decision above".
- Whether `Unusable_tools_are_toolchain_errors` and the other review regressions cover what step 7 asks for on Linux: answered on 2026-12-21, see "Implementation of step 7" above.
- From the independent review of step 9; see "Open: questions for the owner" in its record, `docs/reviews/adr-0015-step9-review.md`:
  - Running every native program of the tests on Linux through the launcher's `--report`, so that every test tells an exit with 134 from SIGABRT, and SIGSEGV from an exit with 139: answered by the owner on 2026-12-22: "run every native program of the tests through the launcher". Done at b02d2c8, merged into `main` on 2026-12-22, with `--report` wherever a test expects a status above 128.
  - A `mallopt` that returns 0, for example under an allocator put in with `LD_PRELOAD` that does not know `M_ARENA_MAX`, ends every program that allocates with `cannot start the main thread`, although the thread could start. Keep that, with a message of its own, or go on with glibc's default arenas?
  - On a terminal with a capable `TERM`, .NET writes `keypad_xmit` bytes before the program's output, and the native program does not. So "the same bytes" under "Invariants" holds for pipes and files, not for such a terminal. Say so in ADR-0011, as the review recommends?
  - Links to regular files as the output on Linux, a question of this review and of the hardening. `-o` with a symbolic link to a regular file that is not the source replaces the link with a regular file, and the target stays as it was. As root, `-o /dev/stdout` while the standard output is redirected to a regular file replaces the system's link `/dev/stdout` with the output and exits with 0; when the standard output is a pipe or a terminal, it is refused as a FIFO or a character device (by the rule; not tested). Older than the hardening, and outside its rule, which judges the type after following links. Keep that, or refuse such links? Options from the two reviews: refuse such links, at least those in `/dev`; refuse a last component that is a link into `/proc`; refuse a folder on devtmpfs or procfs; or refuse with the message that `-o` cannot be the standard output. See "Hardening after the merge of steps 4, 7 and 8", "Not detected".
  - `-Wl,--fatal-warnings` for the link, so that warnings of ld, which are dropped today, become errors.
  - A SIGSEGV handler in the checked heap that writes a message of its own, so that the crash tests tell the heap's guard from other crashes.
  - `tar --no-same-owner` in `tools/cloud/setup.sh`, which as root installs the SDK with the archive's owner, uid 2001.
- From the random tests of step 9: the open questions in "Open questions for the owner" of their record, `docs/reviews/adr-0015-step9-random-tests.md`, on moves in ADR-0009, on SS209 after SS210, on moves that the generators keep, and on short writes of the Windows runtime (ADR-0019).
- From the hardening after the merge of steps 4, 7 and 8, in `main` since 2026-12-22 (its question on links to regular files is the one above):
  - On Windows, whether the output check should query the file by name when the folder cannot be listed, as the command did before the check read folder entries. Such a query opens the file, and through a junction it can connect to a named pipe; so it is refused for now. See "Hardening after the merge of steps 4, 7 and 8", "Deviations from the request".
  - Whether `-o` should write into a special file in place, such as a FIFO that another program reads, instead of refusing it. Not planned; the owner may ask for it. See "Hardening after the merge of steps 4, 7 and 8".
