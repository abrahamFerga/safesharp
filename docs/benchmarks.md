# Benchmarks

Small programs and one tool, compared with .NET, Native AOT and Rust. They show where the compiler stands and where time goes. They do not show that SafeSharp is faster or slower than the others in general, and they are not evidence of safety.

## What is compared
| Implementation | Description |
| --- | --- |
| SafeSharp | `tests/SafeSharp.Benchmarks/programs/*.cs`, `examples/m4/*.cs` and `examples/v01`, compiled with `--opt 3` |
| Rust | The same algorithm written by hand with the same checks and wrapping arithmetic, `-C opt-level=3` |
| .NET, same source | The same C# file, compiled by the official compiler and run by CoreCLR, after warmup |
| .NET, Native AOT | The same C# file, compiled to native code with the collector of .NET |
| idiomatic | What a C# programmer would write without the limits of SafeSharp, for the two programs where that makes a difference |

| Program | What it does in one call |
| --- | --- |
| Arithmetic | 10,000,000 steps of an integer loop with a condition that is hard to predict |
| Allocations | 200,000 times an array of 1 to 64 elements and an object, both used briefly |
| Primes | A sieve up to 1,000,000 in an `int[]`. The idiomatic version uses `bool[]` |
| Entities | 1,000 steps for 10,000 moving entities in two arrays, with references to elements. The idiomatic version uses one array of structs |
| Collections | 20,000 objects in a dictionary, each with a list of objects; 200,000 are added, half of the accounts are removed, the rest is summed up |
| TextJoins | 3,000,000 strings joined, compared and dropped |
| TextCopies | 25,000,000 steps that copy strings between arrays |
| TextBuilder | 20,000 texts of 100 numbers in a `StringBuilder` |
| JSON tool | Reads JSON, builds a tree and writes it formatted. The Rust version has the same steps, but keeps text as UTF-8, as is usual there; the others have UTF-16 |

## Method
- Each call is timed on its own with the clock of the process. A round starts a new process. The implementations alternate, so that slow changes of the machine affect all of them.
- Every call must return the expected value, and all four versions of the JSON tool the same output.
- Native allocations are counted in the optimized program. .NET reports allocated bytes instead.
- Process times include creating the process and loading its libraries.

## Results on Linux, 2026-12-24
Measured on af1884c, on a cloud VM on which nothing else ran (load average 1.1 to 1.5, of which the benchmark is 1). **The computer under the VM is shared,** so this is not the quiet computer that ADR-0035 asks for. The five medians of each program show how much it varied.

- Processor: Intel(R) Xeon(R) Processor, 4 logical processors, Ubuntu 24.04.5 LTS; all processes on logical processors 1 to 3, priority above normal
- .NET: .NET 11.0.1, Release, default settings (tiered compilation with PGO, concurrent workstation GC), 200 warmup calls
- Native AOT: the compiler package of `tools/native-aot`, Release, default settings (optimized for a balance of speed and size, concurrent workstation GC), 10 warmup calls
- SafeSharp: LLVM 19.1.0, `--opt 3`, 10 warmup calls
- Rust: rustc 1.92.0 (ded5c06cf 2025-12-08) (LLVM version: 21.1.3), `-C opt-level=3 -C strip=symbols`, 10 warmup calls
- 500 calls per program and implementation: 5 rounds of 100 calls, a new process per round, implementations alternating

### Arithmetic

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 11.99 | 12.45 | 12.88 | 11.80 | 14.14 | 11.96, 12.29, 12.25, 11.84, 11.85 | 0 |
| Rust | 12.23 | 12.65 | 12.85 | 11.97 | 13.08 | 12.24, 12.53, 12.35, 12.00, 12.03 | 0 |
| .NET, same source | 35.90 | 37.23 | 45.41 | 34.93 | 46.24 | 35.75, 36.67, 35.99, 35.05, 35.81 | 0 bytes |
| .NET, Native AOT | 37.75 | 38.90 | 39.26 | 36.75 | 41.24 | 38.58, 37.81, 36.97, 36.86, 38.04 | 0 bytes |

### Allocations

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 7.54 | 7.88 | 9.59 | 7.33 | 10.87 | 7.61, 7.48, 7.50, 7.52, 7.59 | 200000 |
| Rust | 7.82 | 8.04 | 9.91 | 7.57 | 12.47 | 7.79, 7.90, 7.78, 7.79, 7.84 | 400000 |
| .NET, same source | 15.49 | 16.05 | 20.17 | 14.97 | 27.00 | 15.64, 15.37, 15.57, 15.45, 15.41 | 36,000,000 bytes |
| .NET, Native AOT | 15.16 | 19.64 | 20.23 | 14.38 | 20.64 | 15.00, 15.00, 15.09, 15.37, 15.50 | 36,000,000 bytes |

### Primes

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 3.41 | 3.60 | 3.93 | 3.26 | 7.20 | 3.40, 3.39, 3.43, 3.44, 3.39 | 1 |
| Rust | 3.49 | 4.08 | 4.18 | 3.30 | 4.24 | 3.43, 3.65, 3.56, 3.45, 3.45 | 1 |
| .NET, same source | 5.03 | 5.33 | 6.01 | 4.73 | 7.08 | 5.06, 5.07, 4.96, 5.20, 4.91 | 4,000,024 bytes |
| .NET, Native AOT | 5.14 | 6.49 | 6.60 | 4.87 | 6.86 | 5.08, 6.33, 5.09, 5.13, 5.11 | 4,000,024 bytes |
| .NET, idiomatic | 1.71 | 1.87 | 1.90 | 1.63 | 2.08 | 1.71, 1.72, 1.71, 1.71, 1.70 | 1,000,024 bytes |
| .NET, Native AOT, idiomatic | 1.72 | 1.85 | 1.90 | 1.63 | 1.95 | 1.73, 1.73, 1.71, 1.71, 1.70 | 1,000,024 bytes |

### Entities

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 5.89 | 6.11 | 7.11 | 5.73 | 7.19 | 5.84, 5.92, 5.92, 5.83, 5.87 | 2 |
| Rust | 4.17 | 6.86 | 8.26 | 4.07 | 8.57 | 4.15, 5.66, 4.16, 4.12, 4.18 | 2 |
| .NET, same source | 4.76 | 4.91 | 5.30 | 4.70 | 5.87 | 4.76, 4.84, 4.75, 4.75, 4.75 | 80,048 bytes |
| .NET, Native AOT | 4.93 | 5.08 | 5.99 | 4.82 | 9.81 | 4.91, 5.00, 4.92, 4.90, 4.94 | 80,048 bytes |
| .NET, idiomatic | 5.11 | 5.21 | 6.16 | 5.04 | 10.06 | 5.10, 5.17, 5.10, 5.11, 5.11 | 80,024 bytes |
| .NET, Native AOT, idiomatic | 8.33 | 8.50 | 8.91 | 8.29 | 15.73 | 8.35, 8.33, 8.33, 8.32, 8.36 | 80,024 bytes |

### Collections

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 34.06 | 35.90 | 39.10 | 30.91 | 64.07 | 33.37, 34.63, 34.20, 33.02, 34.56 | 313389 |
| Rust | 26.66 | 27.80 | 28.91 | 25.44 | 44.04 | 26.32, 27.00, 26.69, 26.26, 26.91 | 273341 |
| .NET, same source | 17.33 | 22.38 | 31.26 | 11.41 | 34.90 | 15.17, 15.95, 14.90, 17.43, 17.45 | 13,052,469 bytes |
| .NET, Native AOT | 18.15 | 25.35 | 34.33 | 11.95 | 37.15 | 18.79, 17.95, 18.46, 16.18, 18.46 | 13,052,471 bytes |

### TextJoins

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 123.98 | 125.59 | 127.56 | 122.53 | 139.62 | 123.56, 124.08, 124.26, 124.34, 123.62 | 3003001 |
| Rust | 111.32 | 113.66 | 114.72 | 109.68 | 127.40 | 113.06, 111.40, 110.88, 111.37, 110.34 | 3003753 |
| .NET, same source | 82.94 | 84.78 | 86.61 | 80.58 | 119.21 | 83.62, 82.79, 82.55, 83.37, 81.86 | 307,257,640 bytes |
| .NET, Native AOT | 97.67 | 100.13 | 101.80 | 94.94 | 114.76 | 97.52, 97.91, 97.07, 97.89, 98.18 | 307,257,640 bytes |

### TextCopies

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 127.27 | 133.07 | 191.11 | 121.23 | 195.89 | 128.24, 129.02, 126.29, 125.65, 127.70 | 2002 |
| Rust | 76.10 | 78.07 | 82.30 | 74.69 | 118.97 | 76.68, 75.84, 76.14, 75.96, 75.64 | 8002 |
| .NET, same source | 60.07 | 65.10 | 79.35 | 57.40 | 93.62 | 59.24, 59.52, 60.26, 63.23, 63.37 | 140,768 bytes |
| .NET, Native AOT | 85.65 | 94.35 | 126.58 | 82.38 | 131.95 | 83.77, 88.63, 84.24, 87.62, 84.67 | 140,768 bytes |

### TextBuilder

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 22.02 | 22.41 | 23.21 | 21.44 | 26.24 | 22.03, 22.07, 22.00, 22.03, 21.97 | 20008 |
| Rust | 17.22 | 17.46 | 17.77 | 17.08 | 19.22 | 17.14, 17.30, 17.20, 17.14, 17.31 | 20007 |
| .NET, same source | 19.11 | 19.78 | 20.33 | 18.72 | 26.04 | 19.23, 19.04, 18.88, 19.22, 19.11 | 36,024,024 bytes |
| .NET, Native AOT | 29.95 | 31.35 | 32.86 | 29.11 | 37.68 | 29.75, 29.63, 29.78, 29.91, 30.89 | 36,024,024 bytes |

### Whole processes

Milliseconds from creating the process to its end, 100 runs each after one that is not counted, implementations alternating, and the largest peak working set. The .NET sizes exclude the shared runtime.

| Program | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Startup | SafeSharp | 0.95 | 1.05 | 1.23 | 1,868 KB | 16.0 KB |
| Startup | Rust | 1.03 | 1.13 | 1.37 | 2,280 KB | 346.1 KB |
| Startup | .NET | 13.62 | 14.29 | 15.59 | 21,388 KB | 2.0 KB |
| Startup | .NET, Native AOT | 1.61 | 1.75 | 2.14 | 3,332 KB | 863.3 KB |
| Allocations | SafeSharp | 8.60 | 9.96 | 12.05 | 1,812 KB | 16.1 KB |
| Allocations | Rust | 8.85 | 11.35 | 13.04 | 2,280 KB | 346.9 KB |
| Allocations | .NET | 38.74 | 40.76 | 42.99 | 57,008 KB | 2.5 KB |
| Allocations | .NET, Native AOT | 21.57 | 23.47 | 26.28 | 38,564 KB | 863.3 KB |
| Primes | SafeSharp | 4.98 | 5.68 | 6.00 | 5,532 KB | 16.1 KB |
| Primes | Rust | 5.20 | 5.51 | 5.62 | 5,876 KB | 346.7 KB |
| Primes | .NET | 21.18 | 23.43 | 25.23 | 25,496 KB | 2.5 KB |
| Primes | .NET, Native AOT | 7.14 | 7.80 | 8.65 | 7,196 KB | 863.3 KB |
| Entities | SafeSharp | 6.82 | 7.18 | 7.49 | 1,812 KB | 16.1 KB |
| Entities | Rust | 5.20 | 5.39 | 6.19 | 2,280 KB | 347.0 KB |
| Entities | .NET | 22.56 | 23.50 | 24.98 | 21,940 KB | 3.0 KB |
| Entities | .NET, Native AOT | 6.55 | 9.15 | 9.92 | 3,368 KB | 863.3 KB |
| Collections | SafeSharp | 28.10 | 31.93 | 36.30 | 12,384 KB | 20.2 KB |
| Collections | Rust | 22.18 | 25.69 | 27.26 | 12,504 KB | 362.3 KB |
| Collections | .NET | 43.27 | 45.88 | 46.46 | 36,808 KB | 3.0 KB |
| Collections | .NET, Native AOT | 16.94 | 19.16 | 20.80 | 15,716 KB | 867.4 KB |

### The JSON tool of `examples/v01`

Whole processes that read JSON from the standard input, build a tree and write it formatted. 20 runs each after one that is not counted. Every output is compared.

| Input | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 10 records, 1 KB | SafeSharp | 1.02 | 1.31 | 1.45 | 1,824 KB | 33.5 KB |
| 10 records, 1 KB | Rust | 1.06 | 1.36 | 1.39 | 2,280 KB | 375.1 KB |
| 10 records, 1 KB | .NET | 19.98 | 20.66 | 20.83 | 23,584 KB | 11.5 KB |
| 10 records, 1 KB | .NET, Native AOT | 1.76 | 1.82 | 1.83 | 3,800 KB | 1,237.5 KB |
| 50,000 records, 7,110 KB | SafeSharp | 352.63 | 362.00 | 362.12 | 146,992 KB | 33.5 KB |
| 50,000 records, 7,110 KB | Rust | 124.68 | 134.98 | 140.26 | 90,608 KB | 375.1 KB |
| 50,000 records, 7,110 KB | .NET | 479.31 | 508.24 | 523.54 | 252,944 KB | 11.5 KB |
| 50,000 records, 7,110 KB | .NET, Native AOT | 214.66 | 242.99 | 297.94 | 230,020 KB | 1,237.5 KB |

## Reading the results
- **Arithmetic and Allocations:** LLVM decides. SafeSharp and Rust use a conditional move where .NET keeps an unpredictable branch, and LLVM removes the 200,000 small objects from the SafeSharp program. Rust keeps them.
- **Primes:** the idiomatic C# with `bool[]` needs half of the time of the others. SafeSharp could use `bool[]` as well; the program is from the time when it could not.
- **Entities:** SafeSharp is the slowest of the same source, by a fifth to two fifths. On the laptop of 2026-12-16 it was as fast as Rust. Not investigated.
- **Collections:** .NET and Native AOT need about half of the time. They allocate by moving a pointer, and the collector rarely has to run in so short a program; SafeSharp and Rust call `calloc` or `malloc` and `free` for each object. The hash tables differ as well: that of Rust uses SipHash, the others take the number itself.
- **Strings:** SafeSharp is the slowest in the two programs that mostly create and copy strings: 1.5 to 2.1 times the time of .NET. Every copy counts the places that hold a string, and each new string is a call of the allocator. .NET pays for this with 307 MB of allocations in `TextJoins`.
- **JSON tool:** on a file of 7 MB, Native AOT is 1.6 times and Rust 2.8 times as fast as SafeSharp, which is 1.4 times as fast as CoreCLR with its start. For the small file only the start counts.
- **Start, memory and size:** the SafeSharp programs start as fast as Rust, use the least memory in most rows, and are 16 to 34 KB large.

## Limits
- One computer for each table, one run. Other processors can change the order.
- The programs are small and were written for this comparison, except for the JSON tool.
- The numbers of CoreCLR are for warmed-up code, those of whole processes include its start and its compiler.
- rustc uses LLVM 21, SafeSharp LLVM 19.
- File sizes of .NET exclude the shared runtime. The peak working set of .NET includes memory that the collector has not returned yet.
- Percentiles come from calls in the same few processes, so they are not independent samples.

## Repeat
Close other programs first, then, on Windows or Linux:

~~~powershell
dotnet run --project tests/SafeSharp.Benchmarks -c Release -- artifacts/benchmarks.md
~~~

It needs `rustc` on the path, and the first run downloads the compiler of Native AOT from NuGet.

## Older results on Windows, 2026-12-16
**Outdated:** measured with the compiler of milestone M4 and .NET 10, on the laptop of the owner. They stay until the laptop measures again.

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

### Reading the results of 2026-12-16
- **Arithmetic:** SafeSharp and Rust replace the unpredictable branch by a conditional move. The .NET JIT keeps the branch, so the processor guesses wrong often. Rust is faster than SafeSharp here, because its newer LLVM also combines two steps of the loop.
- **Allocations:** LLVM removes the 200,000 small objects from the SafeSharp program, because it can see that they are not needed on the heap, and keeps the arrays. The Rust program keeps both. .NET allocates by moving a pointer, so it can be faster than both, but it needs far more memory until the garbage collector runs.
- **Primes:** most of the time is memory access, and the times vary more than for the other programs. In one of the five rounds SafeSharp needed 1.83 ms instead of about 1.25 ms, so the difference to Rust means little. The idiomatic .NET version uses `bool[]`, which needs a quarter of the memory. SafeSharp has no `bool[]` yet.
- **Entities:** SafeSharp and Rust take the same time. .NET switches between two speeds from one process to the next (3.4 and 4.0 ms for the same source).
- **Whole processes:** the native programs do not load a runtime. This matters for short programs only. Why the Entities process of SafeSharp takes about 1 ms longer than the one of Rust, although the calls take the same time, was not investigated.

### Limits of the results of 2026-12-16
- One machine, one operating system, one run. Other processors can change the order.
- The programs are tiny and were written for this comparison. They do not represent real applications.
- The .NET numbers are for warmed-up code with default settings. No NativeAOT build was measured, because its compiler is not installed here. It would probably start faster than CoreCLR.
- rustc uses LLVM 21, SafeSharp LLVM 19.
- File sizes of .NET exclude the shared runtime. The peak working set of .NET includes memory that the garbage collector has not returned yet.
- Percentiles come from calls in the same few processes, so they are not independent samples.

## Older results for strings on Linux, 2026-12-24
The tables above replace these, which were measured on an earlier commit while other programs ran.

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
