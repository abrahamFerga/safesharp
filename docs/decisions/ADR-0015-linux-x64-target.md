# ADR-0015: A second native target, Linux x64

Status: accepted by the owner on 2026-12-18, with the recommended choices for LLVM, glibc and the stack. The same day the owner approved merging M6, the downloads on the VM and a local Linux. Only the GitHub Actions workflow is still open; see "Decisions for the owner". Steps 2 and 3 of the order of work were implemented on 2026-12-21 and tested on a Claude Code cloud VM; see "Implementation of steps 2 and 3". On Windows another Claude session ran the full suite three times on 2026-12-21, at the owner's request. The first run had one intermittent failure in `NestingTests`. The cause was a flaw in the test that also fails on `main`, and the test was corrected. The second run and the run on the corrected test had the predicted counts: 560 unit tests, and 1,205 passed and 16 Linux-only skipped of 1,221 integration tests (STATUS.md). Steps 4 to 9 are open. On Windows the executables stay the same, but some tests change (see "Consequences"). Where it applies, it extends [ADR-0002](ADR-0002-toolchain.md), [ADR-0003](ADR-0003-observable-semantics.md), [ADR-0007](ADR-0007-arrays.md), [ADR-0010](ADR-0010-recursion.md) and [ADR-0011](ADR-0011-text-and-console.md).

## Context
The integration suite can only run on Windows x64. `NativeToolchain.Locate` rejects every other host, so on Linux about 1,049 integration tests would fail, not skip. The 425 unit tests start no processes and look host-independent. That has not been checked on Linux yet. (On 2026-12-21 all unit tests, 560 by then, passed on Linux.)

The motivating host is a Claude Code cloud VM: Ubuntu 24.04 x64, 4 vCPU, 16 GB RAM, 30 GB disk, with rustc, clang and gcc, and without .NET. The session that started this work reported those numbers. Nobody here had inspected that VM when this ADR was accepted; the facts found on 2026-12-21 are in "Implementation of steps 2 and 3".

### What depends on Windows today
| Where | What |
| --- | --- |
| `NativeToolchain` | Rejects hosts other than Windows x64. Finds `opt.exe` and `llc.exe` in the win-x64 pack, `link.exe` and `libcmt.lib` of MSVC, and the libraries of the Windows SDK. |
| `NativeBackend` | `link.exe` with `/STACK:64MB` and `/Brepro`. Removes `LINK`, `_LINK_`, `LIB` and `LINK_REPRO` from the environment of the tools. |
| `LlvmEmitter` | Triple `x86_64-pc-windows-msvc`, data layout with `m:w`. |
| `LlvmRuntime` | `_write` and `_read` with 32-bit counts, `_exit`, `_setmode` for binary mode. Error messages end with `\n`, and the C runtime's text mode on standard error turns it into `\r\n`. |
| Frontend | `Console.WriteLine` lowers to the literal `"\r\n"` (`MethodLowerer.Calls.cs`). |
| CLI | `Publish` relies on Windows file sharing: renaming onto the open source file fails. On Linux `rename` ignores open files, so `-o ./p.cs` would replace the source. |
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
| Limits | `ulimit -s` 8192, `ulimit -c` 0. `core_pattern` is a pipe to `/wsl-capture-crash`. |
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

The section "The local Linux" below shows that the Linux pack's `opt` and `llc` run on Ubuntu 24.04, report `LLVM version 19.1.0` and include the X86 target.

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
- Pipeline: `opt -passes=verify`; for O3, `opt -passes=default<O3>` and verify again; `llc -O<n> -filetype=obj -relocation-model=pic`; `gcc -pie -o <output> program.o -Wl,-z,relro -Wl,-z,now -Wl,-z,noexecstack -Wl,--build-id=none -Wl,--as-needed -lm`. The first tests may still change these options. PIE is Ubuntu's default; it is stated so that the defaults of other distributions do not matter.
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

- `write` can write less than it was asked to. On Linux the runtime repeats until everything is written. On `EAGAIN`, which happens if standard output was left non-blocking, it waits with `poll` and tries again; .NET also waits there (to be confirmed). Other errors end the write and are ignored, as ADR-0011 says.
- Writing to a closed pipe ends a Linux process with SIGPIPE, unless the signal is ignored. .NET ignores it; a test must confirm this before the decision relies on it. The native program ignores SIGPIPE from its start, so it continues as .NET does and as the Windows build does, whose `_write` simply fails.

### Failing programs (ADR-0007)
- Same messages and status 134, through `_exit(134)`.
- On Linux an unhandled .NET exception also ends with 134: .NET calls `abort`, and `Process.ExitCode` reports a signal as 128 plus its number (to be confirmed by the first run). The message still tells the two apart. The tests keep running .NET programs that fail inside a host that catches the exception. On Linux this also avoids core dumps.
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
- **Exhaustion.** SIGSEGV ends the process without a message, as `0xC00000FD` does on Windows. The tests see 139. This is weaker evidence than on Windows: SIGSEGV does not tell a full stack from any other invalid access, while `0xC00000FD` and `0xC0000005` differ. A handler on an alternate signal stack could compare the faulting address with the guard area and write a message. That stays an open question of ADR-0010.

### Tests
A test helper `HostTarget` holds what differs: the line end, the status for stack exhaustion (`0xC00000FD` or 139) and for an invalid access (`0xC0000005` or 139), the names `safesharp` and `dotnet` with or without `.exe`, and a shell (`cmd /d /c` or `/bin/sh -c`).

| File | Linux |
| --- | --- |
| `Harness.cs` | Host names of the executables. `ExecuteInHost` stays. |
| `GateTests` | ELF checks instead of PE checks (below). The program runs with an empty environment; Windows keeps only `SystemRoot`. Expected output with the host's line end. |
| `FixtureTests`, `TextTests`, `RandomOwnershipTests`, `CheckedHeapTests` | The failure message ends with the host's line end. |
| Fixture loader | `\r\n` in `expectedOutput` means the host's line end; a lone `\n` stays. This is sound only while no fixture writes `\r` itself; today none does, and a new test keeps it that way. `"platforms": ["windows"]` marks `negative_exit_code`. |
| `StackTests` | 139. Whether `Very_deep_recursion_works` (50,000 levels) can pass depends on the decision about the stack. |
| `CheckedHeap` | See below. |
| `ProcessRunnerTests`, timeout test in `ReviewRegressionTests` | `/bin/sh -c` instead of `cmd`. |
| `ReviewRegressionTests`, linking | Files planted in the current directory are not linked: the libraries `libc.so`, `libc.a` and `libm.so`, and the start files `Scrt1.o`, `crti.o`, `crtn.o` and `crtbeginS.o`. These are the names that `-lc`, `-lm` and a PIE look for. The linker's variables have no effect. |
| `ReviewRegressionTests`, tools | `opt` and `llc` that are text files, with and without the executable bit, are SS300. |
| `ReviewRegressionTests`, source path | Instead of `\\?\`, the source path spelled as `./p.cs`, as `d/../p.cs`, and through a symbolic link to its folder. Each must exit with 3 and leave the source unchanged. |
| `ReviewRegressionTests`, temporary files | `Builds_leave_no_temporary_files` sets `TMPDIR`. `TMP` and `TEMP` mean nothing to .NET on Linux, so as it is written, the test would pass without checking anything. |
| The five tests above that expect a large status | They write the value and return a small status. |
| `CliTests`, `LlvmToolchainTests` | The Linux override variables. Tool names without `.exe`. The data layout of each target. |
| `LlvmEmitterTests` (unit) | Both targets, chosen explicitly. Linux: probes on every function, the glibc declarations, `\n`. |
| `RustOracleTests` | Unchanged. rustc must be 1.92.0 on both hosts. |

On Linux, the gate checks the executable with a small ELF reader in the tests: ELF64, little endian, `EM_X86_64`, `ET_DYN`. `PT_INTERP` is `/lib64/ld-linux-x86-64.so.2`.
- `DT_NEEDED` is `libc.so.6`. It also contains `libm.so.6`, exactly if the object calls `fmod` or `fmodf`; the check reads that from the object's undefined symbols, not from the source. `libgcc_s.so.1` must not appear.
- Every undefined dynamic symbol must be on the list of the runtime's imports above, or be one of the five that the start files bring: `__libc_start_main`, `__cxa_finalize`, `__gmon_start__`, `_ITM_registerTMCloneTable` and `_ITM_deregisterTMCloneTable`.
- There is no `DT_RPATH`, `DT_RUNPATH` or `DT_TEXTREL`. `PT_GNU_STACK` is not executable. The names of the .NET runtime must not occur, the same list as on Windows. The bootstrap script compares the result once with `readelf -d -l`.

`CheckedHeap` on Linux:
- `mmap` reserves address space with `PROT_NONE`, and `mprotect` makes each object accessible, as `VirtualAlloc` does now.
- On free, the object's pages become `PROT_NONE` again. Memory is never unmapped, so addresses are never reused.
- `mmap` signals failure with `MAP_FAILED`, not with null. Every mapping counts against `vm.max_map_count`, usually 65,530. If `mmap` or `mprotect` fails, the checked heap writes its own message and exits with a status of its own. The tests report that status as a failure of the test environment. A failure there must never look like the SIGSEGV that a test of a crash expects.
- Its own digit loop replaces `_ui64toa`, and `write` replaces `_write`.

Intentional crashes must not create core dumps on the test host. The bootstrap starts the test run with `ulimit -c 0` and records `/proc/sys/kernel/core_pattern`. Whether a helper such as apport, called through a pipe in that pattern, respects the limit is not checked yet.

Tests that apply to one host only are reported on the other as skipped, with the reason (`Assert.Skip` in xunit v3). They never count as passed.

### Both hosts
- Each host compares its own .NET with its own native executables. Fixtures and examples are the same files. Results of Windows and Linux are not compared with each other byte by byte.
- MIR is the same for both targets. A unit test emits LLVM IR for both from the same MIR and accepts only the intended differences: triple, layout, runtime declarations, probes, the line end and the stack thread.
- STATUS.md reports results per host, with the number of skipped tests and the reason.
- `Load` runs half as many processes as there are processors, so 2 on the VM. The Windows run takes about 100 seconds with 32 logical processors. The VM will be much slower; it has to be measured.

### Order of work
1. Done on 2026-12-18: M6 is in `main`, and the Linux work continues on a branch from there. The local Linux exists (`tools/linux`).
2. On Windows, tests first: `NativeTarget`, the target as a parameter of the emitter, Linux IR for `examples/m1/Return42.cs`, unit tests, and toolchain tests in which `opt.exe` verifies the Linux module and `llc.exe` writes an ELF object.
3. On Linux, the vertical slice: the bootstrap, which installs the SDK into a folder of the repository and prints `DOTNET_ROOT` (the `safesharp` apphost needs it to find the runtime there); `Locate` and `Build` for Linux; host names in the harness; the ELF reader; `GateTests` with `m1/Return42.cs`; the M1 fixtures with invalid syntax and with an unsupported construct.
4. The runtime on glibc (`write`, `read`, line end, SIGPIPE), then text, fixtures and failing programs.
5. The stack thread and `StackTests`.
6. `CheckedHeap` on `mmap`.
7. Linux versions of the review regression tests, including the identity check of the output path.
8. The tests that expect a large exit status, and random programs that write their result. These are needed on Linux and change Windows too.
9. Rust oracle and random tests, the full suite on Linux, an independent review, STATUS.md.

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
- The runtime fails closed on Linux. Every runtime function is SS300 "the native runtime function '…' is not implemented for x86_64-unknown-linux-gnu yet (ADR-0015)" until step 4. Of the 297 modules that the Windows target emits for the sources in `tests/fixtures` and `examples`, 66 need no runtime function and emit for Linux. Most of the others need `free` or the allocation of arrays.
- `NativeToolchain.Locate` and `NativeBackend.Build` for Linux, with the pipeline, options, environment and checks of "Toolchain on Linux". `SAFESHARP_LLVM_BIN` and `SAFESHARP_LINKER` must be absolute paths. Each rejection of the LLVM folder names its reason: a missing tool, a tool that cannot run (with the first line of its error output, such as a missing `libz.so.1`), another version, or an `llc` without x86-64.
- `tools/linux/bootstrap.sh` and the tools project `tools/linux/llvm-pack`. `tools/linux/bootstrap.sh test [arguments]` runs `dotnet test SafeSharp.slnx` with `ulimit -c 0` and the two variables.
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
- The executables run on the main thread with the stack of `ulimit -s` until step 5. `Unlimited_recursion_with_large_frames_ends_the_program` ended with 139 at O0 and O3, where the test still expects the status of Windows. That status alone does not show the probes; the toolchain tests check them in the assembly.
- The linker drops the property for Intel CET (IBT and shadow stack), because `llc`'s object does not have it. Nothing in this ADR asks for CET.

### Known gaps until later steps
- Step 7: a command that writes its output through a symbolic link to the source's folder (`-o link/p.cs`) replaces the source on Linux; this was tried on 2026-12-21. `CommandLine` compares full paths only, so `-o ./p.cs` is refused with exit status 2. A hard link or a symbolic link to the file itself is replaced as a link and leaves the source alone.
- Step 4: `WriteLine` still lowers to `"\r\n"`; on Linux it fails closed with the rest of the runtime.
- Step 6: `CheckedHeap` still calls `VirtualAlloc` and `_write`. On Linux every program on the checked heap fails, either for the missing runtime or when gcc links it (undefined `VirtualAlloc`, `VirtualFree`, `SetErrorMode`, `ExitProcess`, `_ui64toa`, `_write`).
- Step 8: `negative_exit_code` (255 instead of -1) and `Optimization_level_3_runs_the_optimizer` (24 instead of -1000) fail on Linux.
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

## Implementation of step 6 (2026-12-21)
`CheckedHeap` on `mmap`, in `tests/SafeSharp.IntegrationTests/CheckedHeap.cs`. It replaces the gap "Step 6" under "Known gaps until later steps". Written on a Claude Code cloud VM, on the branch `claude/admiring-cannon-p08icz`, while step 4 was not merged. That VM had no .NET SDK, so the C# was not compiled there. Another session compiled and tested it on 2026-12-21 on a cloud VM like the one above, on the branch `claude/intelligent-planck-yk4hma`, with the pinned LLVM 19.1.0. It also ran it merged locally with step 4 (049dce7) and with step 5 (1310161); those merges are not pushed. See "Compiled and tested" below. The owner's Windows session ran the full suite on 6816633 with the predicted counts and no failure. Results are in STATUS.md.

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

Not verified: this branch merged with step 4 or 5 on Windows; `vm.overcommit_memory` 2, where three tests are skipped; and other kernels, whose merging of mappings no interface promises.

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

## Alternatives
- The official LLVM 19.1.0 release: 1.66 GB compressed, a different build than on Windows, but it includes clang and lld, and probably the sanitizer runtimes (not checked). It is a candidate for later sanitizer builds, which STATUS.md lists as missing.
- Ubuntu's `llvm-19`: needs `apt` on the system, and it is 19.1.1.
- The VM's clang as the compiler of the IR: probably LLVM 18, against the pin.
- `ld.lld` with explicit start files: the pack has no lld, and the paths of `Scrt1.o`, `crtbeginS.o` and the dynamic loader would have to be written into the compiler.
- Static glibc: no dependencies, like the static C runtime on Windows. But it would make every distributed SafeSharp executable a combined work with LGPL code, with relinking obligations. musl (MIT) avoids that, but is not installed (`musl-tools`).
- Stack: the default of the system (no code, but deep recursion fails earlier than on Windows and depends on `ulimit -s`). `setrlimit(RLIMIT_STACK)` at the start (one call, but it relies on the kernel growing the main stack up to the current limit, and on a hard limit of at least 64 MiB). A stack of its own from `mmap`, with a switch in assembly (more trusted code).
- `--target` with builds for the other system: not needed for the goal, and it would need a sysroot.
- A GitHub Actions workflow on `ubuntu-24.04` instead of the VM, or as well: free for a public repository and repeatable, but it needs a push.

## Consequences
- Two toolchains and two variants of the trusted runtime have to be kept in step.
- On Linux, the evidence for stack exhaustion and invalid accesses is weaker (SIGSEGV), and exit statuses have 8 bits.
- A result on one host proves nothing about the other.
- The command line needs an identity check on Linux before it replaces the output. .NET has no public API for the device and inode of a file, so this is a P/Invoke of `stat` and `fstat`: new trusted code in the compiler.
- Five tests and the random programs change on Windows as well. They write values that they now return as the exit status.

## Invariants
- The invariants of ADR-0002 hold on Linux as well: only verified modules reach `llc`; tools run without a shell, in a private temporary directory, with a time limit and the environment above; output is written to a temporary file and renamed only on success.
- On Linux, every command refuses an output path whose existing file is the source. That is: `stat` of the output path, which follows symbolic links, gives the same device and inode as `fstat` of the open source. A hard link to the source is refused as well, although replacing it would do no harm.
- Every function of a Linux module has inline stack probes.
- A Linux executable needs only glibc (`libc.so.6`, `libm.so.6`), imports only the runtime's functions, has no RPATH, and runs with an empty environment.
- No test compares an exit status that does not fit in 8 bits on Linux.
- On each host, a native program writes the same bytes as .NET on that host, or fails as ADR-0007 says.

## Test coverage
Planned; see "Tests" above. What exists after steps 2 and 3 is listed in "Implementation of steps 2 and 3".

## Decisions for the owner
Taken on 2026-12-18:
1. This ADR is accepted.
2. LLVM on Linux comes from the Microsoft pack 10.0.12.
3. glibc is linked dynamically.
4. The program runs on a thread with a stack of 64 MiB.
5. M6 is committed and merged into `main`.
6. The downloads on the VM are allowed: the .NET SDK 10.0.401, the NuGet restore including the LLVM pack, and rustc 1.92.0 through rustup if the VM has another version. Whether the VM's network allows `builds.dotnet.microsoft.com`, `api.nuget.org` and `static.rust-lang.org`, and whether it has `libicu`, is checked when the work reaches the VM.
7. The local Linux is the image `safesharp-linux-dev`, see "The local Linux" above.

Still open:
8. Optionally, a GitHub Actions workflow on `ubuntu-24.04`. It needs a push.

## Open questions
- A message for stack exhaustion on both targets.
- Sanitizer builds with the official LLVM release.
- Whether .NET on Linux ignores SIGPIPE and waits on `EAGAIN`, and how `Process.ExitCode` reports signals: answered on 2026-12-21, see "Answers to the open questions" above.
- How a test of step 4 starts a native program with SIGPIPE at its default, so that the runtime's own `signal` call is what the test sees (see "Answers to the open questions" above).
- Whether `Unusable_tools_are_toolchain_errors` and the other review regressions cover what step 7 asks for on Linux.
