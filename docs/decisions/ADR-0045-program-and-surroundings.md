# ADR-0045: The program and its surroundings: arguments, exit, environment, clocks, standard error

Status: accepted under the owner's delegated authority of 2026-12-28. Package L3 of [the plan for v0.2](../plan-v0.2.md).

## Context
A native program could not see its arguments or its environment, could only end by returning from `Main`, could not measure time and could not write to standard error. Every Rust program can (`std::env`, `std::process::exit`, `Instant`, `eprintln!`).

## Decision
**System access is numbers.** `MirRvalue.SystemCall` (ADR-0037) gets more functions. They take and return integers only: the number of arguments, one code unit of one argument, one code unit of one entry of the environment, a clock, the number of processors, the end of the program. What is made of the numbers (decoding UTF-8, comparing names, building the array) is C# in the library, so that ownership and bounds are checked there as everywhere. No new kind of MIR value is needed.

**Arguments.** `Main` may have one parameter `string[]`. `Main` stays a method without parameters in MIR: `args` is a local variable that a method of the library, `Streams.Arguments`, fills first. So `Main` with a parameter cannot be called by the program (SS100). The library creates the array with `new string[n]`, which gives it empty strings ([ADR-0043](ADR-0043-text-numbers-and-bits.md)) that it then replaces; programs still cannot write that.
- Linux: the bytes of `argv`, also the ones that are not valid UTF-8. .NET decodes them with its own native decoder, which differs from `Encoding.UTF8` for bytes that are not UTF-8: after E0, ED, F0, F4 a continuation byte outside of the valid range belongs to the same error, so `E0 80` is one U+FFFD and not two. This was measured with 20,000 sequences, and the library does the same.
- Windows: the program defines `wmain`, so the C runtime splits the command line, as it does for the program that starts a .NET application. The UTF-16 units are taken as they are.

**`Environment.GetEnvironmentVariable(string)`** returns `string?`. As measured with .NET: the first of several entries counts; a name ends at a `\0` in it; an empty name and a name with `=` give null; a variable without a value gives `""`. Names are compared by their bytes on Linux and without regard to case on Windows, as the system does it. The environment is read at each call and nothing in the subset can change it.

**`Environment.Exit(int)`** ends the process at once with that status, of which Linux keeps 8 bits. Nothing is freed and no `using` closes anything, as in .NET. The system closes files and sockets; there is nothing to flush, because no write is held back in the program (ADR-0036, ADR-0040). Other threads just stop. For the compiler `Exit` is an ordinary call: code after it needs a `return`, as in C#.

**Standard error.** `Console.Error.Write` and `WriteLine` have the overloads that `Console` has. Bytes, line ends and lone surrogates are treated as for standard output (ADR-0031), with a waiting half of a pair of its own. `Console.Error` is only accepted directly before such a call; it is not a value. A write that fails ends the program like one to standard output (`cannot write the output`, status 134), where .NET throws. Both outputs share one lock, so a program with threads never mixes the parts of two texts. The backend switches the output of the runtime before and after such a write; the instruction `Write` has a flag for it.

**Input.** `Console.In.ReadToEnd()`, accepted as a whole. `Console.In` is not a value either.

**Clocks and processors.** `Environment.TickCount64`, `Environment.ProcessorCount` (the processors of the affinity mask; limits of containers, which .NET also reads, are not looked at, and on Windows the mask has the processors of one processor group, so the number is at most 64 on a larger computer), and `Stopwatch` with `StartNew`, `Start`, `Stop`, `Reset`, `Restart`, `IsRunning`, `ElapsedMilliseconds`, `ElapsedTicks`, `GetTimestamp` and `Frequency`. `Stopwatch` is a class of the library over the monotonic clock: nanoseconds on Linux, the performance counter on Windows, as in .NET.

## Left out
- `Environment.ExitCode`: a second, global way to give what `Main` returns.
- `DateTime.UtcNow`, `Stopwatch.Elapsed`, `Stopwatch.GetElapsedTime`: they need `DateTime` and `TimeSpan`, which are not in the subset. `ElapsedMilliseconds` and `GetTimestamp` with `Frequency` give the same numbers.
- `Console.Out`: the same as `Console`.
