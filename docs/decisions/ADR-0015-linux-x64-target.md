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

## Implementation
Steps 2 to 9 are implemented. What was built in steps 2 to 8 and in the hardening after them, the deviations from the decision above, the tests, the findings and the reviews: [log/2026-12-21-adr-0015-implementation.md](../log/2026-12-21-adr-0015-implementation.md). A reference to "ADR-0015, Implementation of step N" or to "Hardening after the merge of steps 4, 7 and 8" means that file.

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
