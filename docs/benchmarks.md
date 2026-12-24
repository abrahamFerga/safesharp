# Preliminary benchmarks

Four small programs on one machine, measured on 2026-12-16. They show where the compiler stands and where time goes. They do not show that SafeSharp is faster or slower than .NET or Rust in general, and they are not evidence of safety.

## What is compared
| Implementation | Description |
| --- | --- |
| SafeSharp | `tests/SafeSharp.Benchmarks/programs/*.cs` and `examples/m4/*.cs`, compiled by SafeSharp with `--opt 3` |
| Rust | The same algorithm written by hand with the same checks and wrapping arithmetic, `-C opt-level=3` |
| .NET, same source | The same C# file, compiled by the official compiler and run by CoreCLR after warmup |
| .NET, idiomatic | What a C# programmer would write without the limits of SafeSharp, for the two programs where that makes a difference |

| Program | What it does in one call |
| --- | --- |
| Arithmetic | 10,000,000 steps of an integer loop with a condition that is hard to predict |
| Allocations | 200,000 times an array of 1 to 64 elements and an object, both used briefly |
| Primes | A sieve up to 1,000,000 in an `int[]`. The idiomatic version uses `bool[]` |
| Entities | 1,000 steps for 10,000 moving entities in two arrays, with references to elements. The idiomatic version uses one array of structs |

## Method
- Each call is timed on its own with the clock of the process. A round starts a new process. The implementations alternate, so that slow changes of the machine affect all of them.
- Every call must return the expected value.
- Native allocations are counted in the optimized program. .NET reports allocated bytes instead.
- Process times include creating the process and loading its DLLs.
- The total processor load was recorded during the run. It stayed below 10 %, and the benchmark alone can use up to 12.5 %. An earlier run was discarded because another program was busy.

## Results

Measured on .NET 10.0.12, before ADR-0020 moved the pin to SDK 11.0.101 on 2026-12-23. The native side went through the frontend at C# 12; the managed side was compiled by Roslyn 5.9.0 at its default, C# 14, since `tests/SafeSharp.Benchmarks/Program.cs` passed no parse options then. Not measured again since.

- Processor: AMD Ryzen 9 9955HX 16-Core Processor, Microsoft Windows 10.0.26300; all processes on logical processors 2 to 5, priority above normal
- .NET: .NET 10.0.12, Release, default settings (tiered compilation with PGO, concurrent workstation GC), 200 warmup calls
- SafeSharp: LLVM 19.1.0, `--opt 3`, 10 warmup calls
- Rust: rustc 1.92.0 (ded5c06cf 2025-12-08) (LLVM version: 21.1.3), `-C opt-level=3`, 10 warmup calls
- 500 calls per program and implementation: 5 rounds of 100 calls, a new process per round, implementations alternating

### Arithmetic

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 7.38 | 7.53 | 7.67 | 7.32 | 8.40 | 7.38, 7.38, 7.41, 7.40, 7.37 | 0 |
| Rust | 5.65 | 5.73 | 5.88 | 5.62 | 6.14 | 5.65, 5.65, 5.66, 5.67, 5.65 | 0 |
| .NET, same source | 26.71 | 29.10 | 30.14 | 26.42 | 31.57 | 26.63, 26.73, 26.74, 26.70, 26.72 | 0 bytes |

### Allocations

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 4.57 | 4.79 | 4.80 | 4.52 | 5.24 | 4.64, 4.77, 4.55, 4.56, 4.54 | 200000 |
| Rust | 8.21 | 8.72 | 8.82 | 8.09 | 10.69 | 8.34, 8.70, 8.18, 8.15, 8.19 | 400000 |
| .NET, same source | 3.46 | 3.66 | 3.73 | 3.19 | 4.76 | 3.43, 3.36, 3.43, 3.53, 3.46 | 36,000,000 bytes |

### Primes

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 1.27 | 2.27 | 2.38 | 1.08 | 2.66 | 1.34, 1.20, 1.33, 1.83, 1.18 | 1 |
| Rust | 1.14 | 1.26 | 1.31 | 1.04 | 1.35 | 1.14, 1.16, 1.10, 1.18, 1.13 | 1 |
| .NET, same source | 1.88 | 3.40 | 3.50 | 1.73 | 3.58 | 2.35, 1.88, 1.85, 1.86, 1.86 | 4,000,024 bytes |
| .NET, idiomatic | 0.90 | 1.21 | 1.27 | 0.87 | 1.41 | 0.89, 0.90, 0.89, 0.91, 0.90 | 1,000,024 bytes |

### Entities

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 3.94 | 4.23 | 4.81 | 3.92 | 4.93 | 3.95, 3.95, 3.93, 3.92, 3.95 | 2 |
| Rust | 3.94 | 4.04 | 4.31 | 3.93 | 5.01 | 3.97, 3.95, 3.94, 3.95, 3.94 | 2 |
| .NET, same source | 3.98 | 4.05 | 4.27 | 3.35 | 4.55 | 3.97, 3.99, 4.01, 3.99, 3.36 | 80,048 bytes |
| .NET, idiomatic | 3.07 | 3.90 | 3.92 | 3.03 | 5.55 | 3.16, 3.06, 3.06, 3.06, 3.07 | 80,024 bytes |

### Whole processes

Milliseconds from creating the process to its end, 100 runs each after one that is not counted, and the largest peak working set. The .NET sizes exclude the shared runtime.

| Program | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Startup | SafeSharp | 3.00 | 3.60 | 4.52 | 3,884 KB | 105.0 KB |
| Startup | Rust | 2.84 | 3.47 | 3.61 | 3,884 KB | 117.5 KB |
| Startup | .NET | 30.01 | 33.41 | 34.37 | 22,180 KB | 2.0 KB |
| Allocations | SafeSharp | 8.84 | 9.81 | 10.88 | 3,936 KB | 106.0 KB |
| Allocations | Rust | 12.66 | 13.70 | 14.05 | 3,948 KB | 118.5 KB |
| Allocations | .NET | 43.66 | 47.24 | 48.11 | 38,716 KB | 2.5 KB |
| Primes | SafeSharp | 4.93 | 6.35 | 6.92 | 7,300 KB | 105.5 KB |
| Primes | Rust | 4.74 | 6.35 | 6.97 | 7,652 KB | 118.5 KB |
| Primes | .NET | 33.53 | 36.93 | 37.64 | 26,140 KB | 2.5 KB |
| Entities | SafeSharp | 7.36 | 8.04 | 8.54 | 3,876 KB | 106.0 KB |
| Entities | Rust | 6.39 | 7.31 | 8.17 | 3,972 KB | 119.0 KB |
| Entities | .NET | 37.27 | 40.88 | 42.94 | 22,344 KB | 2.5 KB |

## Reading the results
- **Arithmetic:** SafeSharp and Rust replace the unpredictable branch by a conditional move. The .NET JIT keeps the branch, so the processor guesses wrong often. Rust is faster than SafeSharp here, because its newer LLVM also combines two steps of the loop.
- **Allocations:** LLVM removes the 200,000 small objects from the SafeSharp program, because it can see that they are not needed on the heap, and keeps the arrays. The Rust program keeps both. .NET allocates by moving a pointer, so it can be faster than both, but it needs far more memory until the garbage collector runs.
- **Primes:** most of the time is memory access, and the times vary more than for the other programs. In one of the five rounds SafeSharp needed 1.83 ms instead of about 1.25 ms, so the difference to Rust means little. The idiomatic .NET version uses `bool[]`, which needs a quarter of the memory. SafeSharp has no `bool[]` yet.
- **Entities:** SafeSharp and Rust take the same time. .NET switches between two speeds from one process to the next (3.4 and 4.0 ms for the same source).
- **Whole processes:** the native programs do not load a runtime. This matters for short programs only. Why the Entities process of SafeSharp takes about 1 ms longer than the one of Rust, although the calls take the same time, was not investigated.

## Limits
- One machine, one operating system, one run. Other processors can change the order.
- The programs are tiny and were written for this comparison. They do not represent real applications.
- The .NET numbers are for warmed-up code with default settings. No NativeAOT build was measured, because its compiler is not installed here. It would probably start faster than CoreCLR.
- rustc uses LLVM 21, SafeSharp LLVM 19.
- File sizes of .NET exclude the shared runtime. The peak working set of .NET includes memory that the garbage collector has not returned yet.
- Percentiles come from calls in the same few processes, so they are not independent samples.

## Repeat
Close other programs first, then:

~~~powershell
dotnet run --project tests/SafeSharp.Benchmarks -c Release -- artifacts/benchmarks.md
~~~

## Strings on Linux, 2026-12-24
Three programs that create and copy strings, for step 7 of [ADR-0027](decisions/ADR-0027-runtime-strings.md). Measured on a shared cloud VM (Intel Xeon, 4 virtual processors, load average 1.4 before and after), so the numbers are rougher than those above: the largest time was often 1.5 to 2 times the median. They are whole processes and **contain the start**, which is about 1 ms for SafeSharp and Rust and tens of milliseconds for .NET. Do not compare them with the tables above.

Command: `tools/linux/measure.sh 21 TextJoins TextCopies TextBuilder`, on f027d16. 21 runs of each side, alternating. SafeSharp with `--opt 3`, rustc 1.92.0 with `-C opt-level=3` and `Rc<[u16]>` for the strings, .NET 11.0 from SDK 11.0.101 in Release with default settings.

| Program | SafeSharp, median (min) | Rust | .NET, same source |
| --- | ---: | ---: | ---: |
| `TextJoins`: 3,000,000 strings joined, compared and dropped | 141.0 (135.7) ms | 120.5 (114.9) ms | 188.3 (167.2) ms |
| `TextCopies`: 25,000,000 steps that copy strings between arrays | 123.3 (119.3) ms | 108.9 (99.2) ms | 91.0 (85.5) ms |
| `TextBuilder`: 20,000 texts of 100 numbers in a `StringBuilder` | 34.3 (29.6) ms | 28.0 (24.2) ms | 63.0 (57.9) ms |

- Copies are where counting costs: .NET copies a reference and is faster although its start is in the time. A last use that moves instead of sharing would remove some of these counts. It is not done; no program that needs it is known yet.
- Three small programs on one machine say nothing about programs in general.

The cost of WP-12 for programs without such strings, at `--opt 3`, medians of 41 runs, the compiler before WP-12 (138b448) against f027d16: Arithmetic +1.0 %, Allocations -1.0 %, Startup +0.1 %, Entities +0.5 %, Primes +6.9 % (its smallest time is 2 % lower, so this is probably noise). The limit of ADR-0027 was 10 %.
