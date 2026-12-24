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
| Files | Writes one file of 512 MB, or 5,000 of 4,000 bytes, in parts of at most 64 KB, and reads them again |
| Threads | A sum in parts; 20,000,000 objects and arrays; one lock that all threads want; objects through a queue; threads that take turns. The work is the same for every number of threads |
| API | The server of `examples/v02`: four requests over HTTP/1.1. The Rust version uses only its standard library, with one thread for each connection |
| JSON tool | Reads JSON, builds a tree and writes it formatted. The Rust version has the same steps, but keeps text as UTF-8, as is usual there; the others have UTF-16 |

## Method
- Each call is timed on its own with the clock of the process. A round starts a new process. The implementations alternate, so that slow changes of the machine affect all of them.
- Every call must return the expected value, and all four versions of the JSON tool, of the files and of the threads the same output. Every answer of a server is checked.
- Native allocations are counted in the optimized program. .NET reports allocated bytes instead.
- Process times include creating the process and loading its libraries.

## Results on Windows, 2026-12-24
Measured on f1c2059, on the laptop of the owner.

**Other programs were open, at the owner's decision, so this is not the quiet computer that ADR-0035 asks for.** The main run took 58 minutes and the API run 34. Other programs used about a third of all processor time:

| Program | Share of all 32 logical processors, main run | API run |
| --- | ---: | ---: |
| WSL, which Docker Desktop uses | 14.0 % | 22.9 % |
| `rae_control` | 4.0 % | 4.4 % |
| Windows Defender | 3.8 % | 1.4 % |
| Windows itself ("System") | 2.9 % | 1.7 % |
| Docker Desktop | 1.8 % | 0.6 % |
| ChatGPT | 0.9 % | 0.5 % |
| Chrome, Discord | 0.3 % | 0.2 % |
| **All programs that ran before and after, without the benchmark** | **32.5 %** | **34.6 %** |

The numbers therefore vary a lot. The median of the slowest round is 1.2 to 4 times that of the fastest one for SafeSharp, depending on the program. p95, p99 and the maximum say more about the other programs than about the implementations. **Read a difference below about 1.5 times as no difference,** unless the text below says otherwise.

- Processor: AMD Ryzen 9 9955HX 16-Core Processor, 32 logical processors, Microsoft Windows 10.0.26300; all processes on logical processors 2 to 5, priority above normal
- .NET: .NET 11.0.1, Release, default settings (tiered compilation with PGO, concurrent workstation GC), 200 warmup calls
- Native AOT: the compiler package of `tools/native-aot`, Release, default settings (optimized for a balance of speed and size, concurrent workstation GC), 10 warmup calls
- SafeSharp: LLVM 19.1.0, `--opt 3`, 10 warmup calls
- Rust: rustc 1.92.0 (ded5c06cf 2025-12-08) (LLVM version: 21.1.3), `-C opt-level=3 -C strip=symbols`, 10 warmup calls
- 500 calls per program and implementation: 5 rounds of 100 calls, a new process per round, implementations alternating
- Computer: 16 cores, 31 GB of memory, NTFS, on mains, power scheme "Balanced"; MSVC 14.51.36231, Windows SDK 10.0.26100.0

### Where SafeSharp is slower
Times of SafeSharp divided by those of the other side, medians; for the API, requests per second of the other side divided by those of SafeSharp. "In every round" means that the slowest round of the other side is still faster than the fastest one of SafeSharp.

| What | Slower than | How much | How sure |
| --- | --- | ---: | --- |
| `POST /format` of the API, 10 KB of JSON | ASP.NET Core | 4.1 and 6.2 times | SafeSharp is the slowest of all seven servers. One measurement for each server, but its median latency at 630 requests per second is also the highest: 0.76 ms against 0.19 to 0.30 ms |
| | .NET, same source | 3.0 and 4.3 times | |
| | Rust, standard library | 3.8 times | |
| | Native AOT, same source | 2.6 times | |
| `GET /items/7` and `PUT /items/8` of the API | all six others | 1.0 to 1.3 times | the slowest of seven in both, but the differences are small |
| Many small objects: 20,000,000 objects and arrays, 1 to 16 threads | .NET | 1.4 to 4.9 times | the same direction for all five numbers of threads |
| | Native AOT | 1.6 to 6.0 times | the same |
| 5,000 small files | .NET | 2.7 times | Native AOT, with the same library as .NET, is as slow as SafeSharp, so the library is probably not the reason. Not investigated |
| JSON tool, 7 MB | Rust | 1.9 times | the same direction as on Linux; it also needs 1.7 times the memory. The Rust version keeps text as UTF-8, SafeSharp as UTF-16 |
| Threads that take turns, 8 and 16 threads | Rust | 2.0 and 1.6 times | with 8 threads they were equal in a short trial before |
| `TextJoins` | .NET | 1.8 times | not in every round |
| `TextCopies` | Rust | 1.7 times | not in every round |
| | .NET | 1.6 times | in every round |
| `Primes` | idiomatic C# with `bool[]` | 1.6 times | not in every round |
| `Collections` | .NET | 1.4 times | not in every round; the same order as on Linux |
| `Allocations` | .NET | 1.3 times | not in every round; the same as on 2026-12-16 |
| `Arithmetic` | Rust | 1.3 times | not in every round; the same as on 2026-12-16 |

Smaller differences are in the tables below.

### Where SafeSharp is faster
- **One lock that 2 to 16 threads want:** 2.0 to 3.8 times as fast as Rust, 4.9 to 6.6 times as fast as .NET.
- **Objects through a queue, 2 to 16 threads:** 1.8 to 2.4 times as fast as Rust, 2.1 to 2.9 times as fast as .NET. The Rust program wakes a thread for each object, as is usual there, and its `Condvar` calls the system each time.
- **A sum in parts:** 2.2 to 2.6 times as fast as Rust and 2.9 to 3.5 times as fast as .NET. Not investigated.
- **`Arithmetic`:** 3.5 times as fast as .NET, in every round. **`Allocations`:** 1.8 times as fast as Rust, in every round.
- **Start:** as fast as Rust, half of the time of Native AOT, a sixth of that of .NET. **Memory:** always less than .NET and Native AOT, and in 29 of 34 rows at most as much as Rust.

There is no clear difference to Rust in `Primes`, `Entities`, `Collections`, `TextJoins`, `TextBuilder` and in files.

### Arithmetic

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 9.00 | 13.17 | 18.85 | 7.75 | 26.23 | 9.54, 10.45, 8.46, 9.32, 8.01 | 0 |
| Rust | 6.73 | 12.13 | 15.24 | 5.88 | 19.01 | 7.97, 8.38, 6.45, 6.49, 6.53 | 0 |
| .NET, same source | 31.10 | 37.89 | 46.53 | 26.93 | 57.95 | 32.43, 33.69, 29.93, 28.85, 31.95 | 0 bytes |
| .NET, Native AOT | 34.28 | 46.12 | 59.67 | 29.44 | 66.79 | 35.31, 32.15, 35.51, 34.75, 33.64 | 0 bytes |

### Allocations

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 5.69 | 8.90 | 9.39 | 4.72 | 9.68 | 8.64, 5.91, 6.41, 5.09, 5.07 | 200000 |
| Rust | 10.29 | 14.95 | 16.76 | 8.59 | 20.89 | 11.24, 12.79, 9.68, 9.44, 9.64 | 400000 |
| .NET, same source | 4.43 | 6.80 | 7.26 | 3.51 | 7.94 | 6.10, 3.92, 4.26, 4.29, 4.45 | 36,000,000 bytes |
| .NET, Native AOT | 5.13 | 7.00 | 7.96 | 3.81 | 9.43 | 5.18, 4.88, 4.56, 5.30, 5.31 | 36,000,000 bytes |

### Primes

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 1.87 | 8.71 | 14.38 | 1.21 | 22.93 | 1.73, 1.74, 1.41, 5.70, 2.40 | 1 |
| Rust | 1.97 | 4.74 | 6.77 | 1.18 | 9.51 | 1.58, 2.05, 1.40, 3.77, 2.13 | 1 |
| .NET, same source | 2.80 | 6.00 | 8.45 | 1.92 | 13.40 | 2.13, 2.67, 2.73, 5.17, 3.38 | 4,000,024 bytes |
| .NET, Native AOT | 2.73 | 5.23 | 6.93 | 2.02 | 11.23 | 2.57, 2.54, 2.47, 4.23, 3.75 | 4,000,024 bytes |
| .NET, idiomatic | 1.20 | 2.07 | 3.46 | 0.91 | 5.90 | 1.02, 1.03, 1.67, 1.21, 1.20 | 1,000,024 bytes |
| .NET, Native AOT, idiomatic | 1.31 | 6.54 | 10.86 | 0.91 | 31.70 | 1.07, 1.04, 5.00, 1.40, 1.32 | 1,000,024 bytes |

### Entities

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 4.80 | 7.18 | 9.38 | 3.97 | 10.67 | 5.76, 5.28, 4.69, 4.48, 4.45 | 2 |
| Rust | 5.46 | 7.65 | 9.33 | 4.02 | 13.64 | 6.26, 4.60, 5.48, 6.01, 5.29 | 2 |
| .NET, same source | 4.69 | 6.87 | 8.42 | 3.39 | 11.71 | 3.87, 5.73, 5.29, 4.89, 3.63 | 80,048 bytes |
| .NET, Native AOT | 6.23 | 10.74 | 11.77 | 4.14 | 12.65 | 7.94, 6.98, 5.71, 6.05, 5.12 | 80,048 bytes |
| .NET, idiomatic | 5.04 | 8.47 | 9.00 | 4.04 | 11.89 | 6.00, 4.78, 4.62, 6.70, 4.47 | 80,024 bytes |
| .NET, Native AOT, idiomatic | 11.17 | 16.06 | 17.64 | 10.00 | 19.36 | 10.63, 10.80, 12.36, 13.26, 10.81 | 80,024 bytes |

### Collections

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 30.20 | 67.97 | 97.07 | 20.55 | 277.88 | 23.49, 31.50, 30.35, 45.70, 26.58 | 313389 |
| Rust | 24.81 | 41.98 | 57.42 | 16.36 | 97.27 | 25.53, 25.21, 24.39, 28.30, 20.81 | 273341 |
| .NET, same source | 21.95 | 57.02 | 70.32 | 5.45 | 112.01 | 21.65, 19.54, 18.71, 25.94, 22.12 | 13,052,514 bytes |
| .NET, Native AOT | 27.96 | 47.74 | 56.85 | 6.79 | 76.94 | 29.49, 24.58, 26.80, 29.24, 28.53 | 13,052,474 bytes |

### TextJoins

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 167.60 | 330.19 | 479.76 | 103.86 | 943.13 | 136.40, 138.26, 222.16, 192.94, 174.91 | 3003001 |
| Rust | 182.59 | 1013.58 | 1239.69 | 119.75 | 1487.76 | 280.55, 171.58, 146.51, 177.62, 242.60 | 3003753 |
| .NET, same source | 94.70 | 288.69 | 483.34 | 38.38 | 881.53 | 113.51, 143.71, 53.55, 89.30, 81.05 | 307,257,640 bytes |
| .NET, Native AOT | 131.35 | 402.50 | 683.00 | 65.88 | 1061.92 | 98.56, 248.09, 74.05, 227.67, 116.04 | 307,257,640 bytes |

### TextCopies

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 117.28 | 177.16 | 242.96 | 85.43 | 328.01 | 119.72, 110.69, 115.76, 127.58, 107.46 | 2002 |
| Rust | 69.53 | 176.25 | 250.63 | 51.14 | 317.33 | 66.51, 63.26, 73.05, 144.30, 61.77 | 8002 |
| .NET, same source | 74.41 | 140.11 | 181.52 | 50.99 | 226.16 | 71.90, 75.87, 75.87, 97.68, 59.11 | 140,768 bytes |
| .NET, Native AOT | 97.62 | 332.21 | 610.45 | 58.65 | 729.03 | 72.77, 125.66, 125.24, 221.53, 69.42 | 140,768 bytes |

### TextBuilder

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 21.60 | 31.77 | 36.42 | 16.42 | 46.97 | 27.46, 21.23, 18.97, 19.67, 22.18 | 20008 |
| Rust | 20.98 | 43.69 | 69.96 | 14.44 | 99.67 | 32.79, 21.89, 19.66, 18.79, 19.12 | 20007 |
| .NET, same source | 19.07 | 39.16 | 81.01 | 11.24 | 145.51 | 19.15, 18.34, 25.13, 20.79, 13.43 | 36,024,024 bytes |
| .NET, Native AOT | 32.22 | 62.04 | 87.40 | 19.18 | 141.56 | 43.99, 33.97, 28.06, 37.77, 21.63 | 36,024,024 bytes |

### Whole processes

Milliseconds from creating the process to its end, 100 runs each after one that is not counted, implementations alternating, and the largest peak working set. The .NET sizes exclude the shared runtime.

| Program | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Startup | SafeSharp | 12.44 | 23.16 | 34.94 | 3,828 KB | 105.0 KB |
| Startup | Rust | 12.37 | 21.59 | 22.47 | 3,828 KB | 117.5 KB |
| Startup | .NET | 79.06 | 132.19 | 149.69 | 20,412 KB | 2.0 KB |
| Startup | .NET, Native AOT | 23.56 | 40.28 | 54.72 | 7,900 KB | 838.5 KB |
| Allocations | SafeSharp | 32.37 | 52.75 | 71.72 | 3,868 KB | 106.0 KB |
| Allocations | Rust | 41.73 | 85.62 | 129.89 | 3,876 KB | 118.5 KB |
| Allocations | .NET | 123.98 | 235.70 | 261.85 | 36,996 KB | 2.5 KB |
| Allocations | .NET, Native AOT | 48.36 | 80.76 | 96.86 | 24,456 KB | 839.0 KB |
| Primes | SafeSharp | 9.99 | 16.89 | 21.98 | 7,292 KB | 105.5 KB |
| Primes | Rust | 9.69 | 15.78 | 19.46 | 7,636 KB | 118.5 KB |
| Primes | .NET | 49.41 | 79.43 | 104.42 | 24,644 KB | 2.5 KB |
| Primes | .NET, Native AOT | 17.88 | 27.45 | 35.51 | 11,820 KB | 839.0 KB |
| Entities | SafeSharp | 14.64 | 23.15 | 39.92 | 3,812 KB | 106.0 KB |
| Entities | Rust | 13.36 | 20.97 | 36.63 | 3,908 KB | 119.0 KB |
| Entities | .NET | 57.99 | 112.75 | 121.98 | 20,900 KB | 3.0 KB |
| Entities | .NET, Native AOT | 22.67 | 37.14 | 45.49 | 7,988 KB | 839.5 KB |
| Collections | SafeSharp | 83.27 | 177.06 | 228.65 | 12,272 KB | 110.0 KB |
| Collections | Rust | 74.33 | 141.07 | 289.53 | 12,384 KB | 125.0 KB |
| Collections | .NET | 117.94 | 256.56 | 375.80 | 35,276 KB | 3.0 KB |
| Collections | .NET, Native AOT | 58.07 | 124.70 | 134.36 | 20,392 KB | 845.5 KB |

### The JSON tool of `examples/v01`

Whole processes that read JSON from the standard input, build a tree and write it formatted. 20 runs each after one that is not counted. Every output is compared.

| Input | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 10 records, 1 KB | SafeSharp | 14.07 | 22.02 | 22.51 | 3,892 KB | 127.0 KB |
| 10 records, 1 KB | Rust | 13.47 | 19.52 | 19.98 | 3,924 KB | 154.5 KB |
| 10 records, 1 KB | .NET | 86.23 | 127.18 | 128.69 | 21,548 KB | 11.5 KB |
| 10 records, 1 KB | .NET, Native AOT | 24.33 | 31.77 | 34.00 | 8,064 KB | 930.5 KB |
| 50,000 records, 7,110 KB | SafeSharp | 492.47 | 1133.11 | 1360.65 | 152,184 KB | 127.0 KB |
| 50,000 records, 7,110 KB | Rust | 263.53 | 548.26 | 981.15 | 89,608 KB | 154.5 KB |
| 50,000 records, 7,110 KB | .NET | 947.27 | 1767.16 | 3037.10 | 175,584 KB | 11.5 KB |
| 50,000 records, 7,110 KB | .NET, Native AOT | 758.30 | 1723.05 | 2117.39 | 157,028 KB | 930.5 KB |

### Files

Whole processes that write files in parts of at most 64 KB, and read them again. The system keeps the files in memory. 20 runs each after one that is not counted.

| Files | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| one of 512 MB | SafeSharp | 735.78 | 2915.55 | 3052.08 | 4,544 KB | 116.5 KB |
| one of 512 MB | Rust | 685.06 | 1883.59 | 2428.36 | 4,096 KB | 149.0 KB |
| one of 512 MB | .NET | 710.19 | 2316.87 | 2925.72 | 25,540 KB | 3.5 KB |
| one of 512 MB | .NET, Native AOT | 913.36 | 2903.11 | 3249.72 | 8,352 KB | 1,100.0 KB |
| 5,000 of 4,000 bytes | SafeSharp | 5461.81 | 7652.38 | 7990.63 | 4,552 KB | 116.5 KB |
| 5,000 of 4,000 bytes | Rust | 4703.38 | 6619.06 | 8727.24 | 4,100 KB | 149.0 KB |
| 5,000 of 4,000 bytes | .NET | 2022.44 | 2867.84 | 2901.94 | 30,904 KB | 3.5 KB |
| 5,000 of 4,000 bytes | .NET, Native AOT | 5467.40 | 7639.61 | 8346.29 | 12,528 KB | 1,100.0 KB |

### Threads

Whole processes on 4 logical processors. The amount of work does not depend on the number of threads. 20 runs each after one that is not counted.

| Work, threads | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| a sum in parts, 1 | SafeSharp | 172.99 | 377.28 | 481.20 | 7,700 KB | 119.0 KB |
| a sum in parts, 1 | Rust | 447.75 | 911.83 | 930.83 | 7,832 KB | 181.0 KB |
| a sum in parts, 1 | .NET | 503.01 | 973.55 | 1071.11 | 26,184 KB | 6.0 KB |
| a sum in parts, 1 | .NET, Native AOT | 419.46 | 849.13 | 884.94 | 12,004 KB | 968.0 KB |
| a sum in parts, 2 | SafeSharp | 133.53 | 240.93 | 245.28 | 7,716 KB | 119.0 KB |
| a sum in parts, 2 | Rust | 294.98 | 419.66 | 524.89 | 7,840 KB | 181.0 KB |
| a sum in parts, 2 | .NET | 396.15 | 597.07 | 637.90 | 26,192 KB | 6.0 KB |
| a sum in parts, 2 | .NET, Native AOT | 312.31 | 433.39 | 544.97 | 12,004 KB | 968.0 KB |
| a sum in parts, 4 | SafeSharp | 85.85 | 122.36 | 153.49 | 7,752 KB | 119.0 KB |
| a sum in parts, 4 | Rust | 191.85 | 243.44 | 328.90 | 7,872 KB | 181.0 KB |
| a sum in parts, 4 | .NET | 261.73 | 453.89 | 500.47 | 26,184 KB | 6.0 KB |
| a sum in parts, 4 | .NET, Native AOT | 183.61 | 265.95 | 416.06 | 12,028 KB | 968.0 KB |
| a sum in parts, 8 | SafeSharp | 101.79 | 257.53 | 343.43 | 7,816 KB | 119.0 KB |
| a sum in parts, 8 | Rust | 239.69 | 557.25 | 624.85 | 7,936 KB | 181.0 KB |
| a sum in parts, 8 | .NET | 306.27 | 609.16 | 645.62 | 26,220 KB | 6.0 KB |
| a sum in parts, 8 | .NET, Native AOT | 241.31 | 457.74 | 588.52 | 12,076 KB | 968.0 KB |
| a sum in parts, 16 | SafeSharp | 133.56 | 201.82 | 223.07 | 7,956 KB | 119.0 KB |
| a sum in parts, 16 | Rust | 306.90 | 468.08 | 472.70 | 8,100 KB | 181.0 KB |
| a sum in parts, 16 | .NET | 465.32 | 681.34 | 757.32 | 26,288 KB | 6.0 KB |
| a sum in parts, 16 | .NET, Native AOT | 299.49 | 479.00 | 519.45 | 12,224 KB | 968.0 KB |
| 20,000,000 objects and arrays, 1 | SafeSharp | 946.48 | 1627.49 | 1634.93 | 8,568 KB | 119.0 KB |
| 20,000,000 objects and arrays, 1 | Rust | 927.00 | 1419.05 | 1898.13 | 8,720 KB | 181.0 KB |
| 20,000,000 objects and arrays, 1 | .NET | 194.25 | 305.84 | 398.42 | 48,608 KB | 6.0 KB |
| 20,000,000 objects and arrays, 1 | .NET, Native AOT | 157.02 | 355.37 | 388.60 | 32,920 KB | 968.0 KB |
| 20,000,000 objects and arrays, 2 | SafeSharp | 607.23 | 643.38 | 669.98 | 9,452 KB | 119.0 KB |
| 20,000,000 objects and arrays, 2 | Rust | 587.06 | 809.45 | 939.78 | 9,496 KB | 181.0 KB |
| 20,000,000 objects and arrays, 2 | .NET | 167.48 | 242.93 | 248.75 | 48,028 KB | 6.0 KB |
| 20,000,000 objects and arrays, 2 | .NET, Native AOT | 178.48 | 226.52 | 273.30 | 34,328 KB | 968.0 KB |
| 20,000,000 objects and arrays, 4 | SafeSharp | 348.48 | 500.06 | 559.19 | 10,584 KB | 119.0 KB |
| 20,000,000 objects and arrays, 4 | Rust | 344.05 | 446.09 | 475.29 | 10,596 KB | 181.0 KB |
| 20,000,000 objects and arrays, 4 | .NET | 171.46 | 280.83 | 367.41 | 52,816 KB | 6.0 KB |
| 20,000,000 objects and arrays, 4 | .NET, Native AOT | 143.56 | 240.36 | 311.54 | 37,876 KB | 968.0 KB |
| 20,000,000 objects and arrays, 8 | SafeSharp | 487.66 | 801.65 | 899.40 | 12,348 KB | 119.0 KB |
| 20,000,000 objects and arrays, 8 | Rust | 535.40 | 747.42 | 1235.98 | 12,152 KB | 181.0 KB |
| 20,000,000 objects and arrays, 8 | .NET | 355.89 | 682.54 | 853.84 | 58,892 KB | 6.0 KB |
| 20,000,000 objects and arrays, 8 | .NET, Native AOT | 298.37 | 449.41 | 1786.92 | 44,924 KB | 968.0 KB |
| 20,000,000 objects and arrays, 16 | SafeSharp | 576.18 | 807.81 | 818.04 | 14,668 KB | 119.0 KB |
| 20,000,000 objects and arrays, 16 | Rust | 668.72 | 882.34 | 889.59 | 14,288 KB | 181.0 KB |
| 20,000,000 objects and arrays, 16 | .NET | 369.74 | 552.55 | 566.36 | 69,748 KB | 6.0 KB |
| 20,000,000 objects and arrays, 16 | .NET, Native AOT | 288.87 | 373.72 | 385.01 | 53,156 KB | 968.0 KB |
| 8,000,000 times one lock, 1 | SafeSharp | 101.56 | 172.30 | 249.35 | 7,700 KB | 119.0 KB |
| 8,000,000 times one lock, 1 | Rust | 89.95 | 178.33 | 300.46 | 7,832 KB | 181.0 KB |
| 8,000,000 times one lock, 1 | .NET | 288.15 | 430.29 | 446.31 | 26,692 KB | 6.0 KB |
| 8,000,000 times one lock, 1 | .NET, Native AOT | 249.38 | 326.00 | 359.80 | 12,000 KB | 968.0 KB |
| 8,000,000 times one lock, 2 | SafeSharp | 107.66 | 136.86 | 147.67 | 7,720 KB | 119.0 KB |
| 8,000,000 times one lock, 2 | Rust | 220.49 | 317.50 | 332.31 | 7,828 KB | 181.0 KB |
| 8,000,000 times one lock, 2 | .NET | 522.57 | 604.76 | 614.20 | 28,292 KB | 6.0 KB |
| 8,000,000 times one lock, 2 | .NET, Native AOT | 314.76 | 376.17 | 455.88 | 12,040 KB | 968.0 KB |
| 8,000,000 times one lock, 4 | SafeSharp | 119.00 | 126.49 | 150.94 | 7,752 KB | 119.0 KB |
| 8,000,000 times one lock, 4 | Rust | 444.97 | 538.44 | 552.86 | 7,868 KB | 181.0 KB |
| 8,000,000 times one lock, 4 | .NET | 716.74 | 885.00 | 933.50 | 28,372 KB | 6.0 KB |
| 8,000,000 times one lock, 4 | .NET, Native AOT | 514.67 | 723.36 | 725.40 | 12,064 KB | 968.0 KB |
| 8,000,000 times one lock, 8 | SafeSharp | 122.10 | 148.00 | 157.12 | 7,816 KB | 119.0 KB |
| 8,000,000 times one lock, 8 | Rust | 450.53 | 575.47 | 606.85 | 7,932 KB | 181.0 KB |
| 8,000,000 times one lock, 8 | .NET | 803.48 | 991.06 | 1019.13 | 28,580 KB | 6.0 KB |
| 8,000,000 times one lock, 8 | .NET, Native AOT | 566.88 | 780.02 | 786.47 | 12,128 KB | 968.0 KB |
| 8,000,000 times one lock, 16 | SafeSharp | 116.62 | 125.63 | 126.63 | 7,952 KB | 119.0 KB |
| 8,000,000 times one lock, 16 | Rust | 442.08 | 546.98 | 590.99 | 8,120 KB | 181.0 KB |
| 8,000,000 times one lock, 16 | .NET | 748.05 | 893.62 | 916.95 | 28,688 KB | 6.0 KB |
| 8,000,000 times one lock, 16 | .NET, Native AOT | 533.22 | 672.17 | 706.56 | 12,260 KB | 968.0 KB |
| 2,000,000 objects through a queue, 1 | SafeSharp | 134.56 | 232.39 | 238.06 | 7,700 KB | 119.0 KB |
| 2,000,000 objects through a queue, 1 | Rust | 152.92 | 196.00 | 203.18 | 7,828 KB | 181.0 KB |
| 2,000,000 objects through a queue, 1 | .NET | 187.51 | 267.49 | 282.20 | 47,676 KB | 6.0 KB |
| 2,000,000 objects through a queue, 1 | .NET, Native AOT | 149.83 | 177.98 | 263.68 | 32,644 KB | 968.0 KB |
| 2,000,000 objects through a queue, 2 | SafeSharp | 154.90 | 359.79 | 981.21 | 7,728 KB | 119.0 KB |
| 2,000,000 objects through a queue, 2 | Rust | 275.09 | 579.73 | 1168.56 | 7,828 KB | 181.0 KB |
| 2,000,000 objects through a queue, 2 | .NET | 323.04 | 683.52 | 701.46 | 48,596 KB | 6.0 KB |
| 2,000,000 objects through a queue, 2 | .NET, Native AOT | 194.55 | 314.40 | 425.79 | 32,692 KB | 968.0 KB |
| 2,000,000 objects through a queue, 4 | SafeSharp | 189.71 | 248.89 | 489.38 | 7,752 KB | 119.0 KB |
| 2,000,000 objects through a queue, 4 | Rust | 424.72 | 521.37 | 960.42 | 7,872 KB | 181.0 KB |
| 2,000,000 objects through a queue, 4 | .NET | 493.81 | 677.37 | 872.33 | 48,648 KB | 6.0 KB |
| 2,000,000 objects through a queue, 4 | .NET, Native AOT | 275.66 | 391.80 | 482.44 | 32,696 KB | 968.0 KB |
| 2,000,000 objects through a queue, 8 | SafeSharp | 262.41 | 432.63 | 2835.98 | 7,816 KB | 119.0 KB |
| 2,000,000 objects through a queue, 8 | Rust | 628.69 | 839.94 | 1544.48 | 7,956 KB | 181.0 KB |
| 2,000,000 objects through a queue, 8 | .NET | 756.00 | 987.82 | 1208.40 | 48,864 KB | 6.0 KB |
| 2,000,000 objects through a queue, 8 | .NET, Native AOT | 409.26 | 1051.13 | 1942.35 | 32,720 KB | 968.0 KB |
| 2,000,000 objects through a queue, 16 | SafeSharp | 322.51 | 605.74 | 694.31 | 7,960 KB | 119.0 KB |
| 2,000,000 objects through a queue, 16 | Rust | 698.91 | 945.69 | 1038.93 | 8,128 KB | 181.0 KB |
| 2,000,000 objects through a queue, 16 | .NET | 901.10 | 1227.10 | 1291.64 | 49,084 KB | 6.0 KB |
| 2,000,000 objects through a queue, 16 | .NET, Native AOT | 464.43 | 783.95 | 1141.08 | 32,904 KB | 968.0 KB |
| 200,000 handovers, 1 | SafeSharp | 15.71 | 19.59 | 20.89 | 7,700 KB | 119.0 KB |
| 200,000 handovers, 1 | Rust | 16.61 | 21.31 | 22.16 | 7,828 KB | 181.0 KB |
| 200,000 handovers, 1 | .NET | 83.99 | 136.61 | 168.33 | 26,944 KB | 6.0 KB |
| 200,000 handovers, 1 | .NET, Native AOT | 26.64 | 39.07 | 39.15 | 11,992 KB | 968.0 KB |
| 200,000 handovers, 2 | SafeSharp | 105.19 | 172.79 | 174.47 | 7,720 KB | 119.0 KB |
| 200,000 handovers, 2 | Rust | 104.71 | 171.32 | 494.70 | 7,844 KB | 181.0 KB |
| 200,000 handovers, 2 | .NET | 1266.56 | 1715.90 | 2171.71 | 29,388 KB | 6.0 KB |
| 200,000 handovers, 2 | .NET, Native AOT | 1046.58 | 1647.05 | 1763.87 | 12,052 KB | 968.0 KB |
| 200,000 handovers, 4 | SafeSharp | 195.24 | 309.84 | 1805.04 | 7,752 KB | 119.0 KB |
| 200,000 handovers, 4 | Rust | 182.13 | 428.30 | 1083.80 | 7,888 KB | 181.0 KB |
| 200,000 handovers, 4 | .NET | 1400.86 | 2396.29 | 2633.69 | 28,568 KB | 6.0 KB |
| 200,000 handovers, 4 | .NET, Native AOT | 1236.27 | 1876.09 | 3342.51 | 12,060 KB | 968.0 KB |
| 200,000 handovers, 8 | SafeSharp | 1194.17 | 1599.90 | 1850.08 | 7,816 KB | 119.0 KB |
| 200,000 handovers, 8 | Rust | 596.02 | 993.93 | 997.77 | 7,960 KB | 181.0 KB |
| 200,000 handovers, 8 | .NET | 2158.00 | 2531.42 | 2540.54 | 30,756 KB | 6.0 KB |
| 200,000 handovers, 8 | .NET, Native AOT | 2128.10 | 2653.59 | 3033.78 | 12,112 KB | 968.0 KB |
| 200,000 handovers, 16 | SafeSharp | 3136.10 | 6520.35 | 9369.80 | 7,964 KB | 119.0 KB |
| 200,000 handovers, 16 | Rust | 1924.16 | 3357.64 | 4217.97 | 8,132 KB | 181.0 KB |
| 200,000 handovers, 16 | .NET | 4161.80 | 11130.63 | 16066.26 | 31,132 KB | 6.0 KB |
| 200,000 handovers, 16 | .NET, Native AOT | 3766.20 | 6440.00 | 7346.62 | 12,276 KB | 968.0 KB |

### The API of `examples/v02`

Client and server run on this computer, without a network. The servers have the logical processors 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, the client 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, on other cores. The client checks every answer. ASP.NET Core writes the same JSON with more spaces, so its answers are longer. Each server is a new process for each number of connections, and has as many threads as there are connections. With 64 connections and more, a second table has 16 that make the load, while each of the others sends a request every 2 seconds that does not count. Latencies are in milliseconds, from the time when a request should have been sent. The rates are half of what the slowest server and 70% of what the fastest one reached. 2 seconds without counting come before each measurement of at least 10 seconds.

#### GET /health, 1 connection

| Server | Most per second | At 7,300: p50 | p95 | p99 | p99.9 | Maximum | At 14,100: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 16,581 | 0.054 | 0.103 | 0.274 | 3.595 | 7.037 | 0.039 | 0.104 | 16.633 | 57.209 | 60.609 |
| Rust, standard library | 14,700 | 0.047 | 0.089 | 0.159 | 0.609 | 1.697 | 0.046 | 0.081 | 0.216 | 0.829 | 1.363 |
| .NET, same source, workstation GC | 15,790 | 0.054 | 0.088 | 0.180 | 0.710 | 1.539 | 0.048 | 0.460 | 13.228 | 16.674 | 17.445 |
| .NET, same source, server GC | 17,598 | 0.068 | 0.177 | 0.932 | 9.055 | 15.191 | 0.045 | 0.165 | 3.835 | 9.376 | 10.462 |
| .NET, Native AOT, same source | 20,228 | 0.050 | 0.105 | 0.322 | 1.966 | 3.675 | 0.043 | 0.080 | 0.158 | 0.593 | 1.467 |
| ASP.NET Core, workstation GC | 19,984 | 0.076 | 0.301 | 2.756 | 5.485 | 6.481 | 0.049 | 53.786 | 114.458 | 119.083 | 119.836 |
| ASP.NET Core, server GC | 16,864 | 0.072 | 0.130 | 0.339 | 2.034 | 3.725 | 0.046 | 0.218 | 1.236 | 11.572 | 15.635 |

#### GET /items/7, 1 connection

| Server | Most per second | At 10,500: p50 | p95 | p99 | p99.9 | Maximum | At 19,400: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 21,140 | 0.053 | 0.112 | 0.468 | 1.363 | 2.522 | 0.090 | 78.472 | 128.656 | 193.307 | 197.294 |
| Rust, standard library | 27,405 | 0.045 | 0.080 | 0.178 | 0.716 | 1.779 | 0.042 | 0.214 | 0.800 | 1.537 | 2.616 |
| .NET, same source, workstation GC | 27,849 | 0.043 | 0.079 | 0.176 | 0.644 | 2.772 | 0.043 | 12.840 | 31.042 | 33.016 | 33.587 |
| .NET, same source, server GC | 24,003 | 0.044 | 0.081 | 0.222 | 1.191 | 4.425 | 0.475 | 136.479 | 154.263 | 160.489 | 160.874 |
| .NET, Native AOT, same source | 24,771 | 0.044 | 0.082 | 0.154 | 0.521 | 1.748 | 0.043 | 0.138 | 0.422 | 0.848 | 2.825 |
| ASP.NET Core, workstation GC | 23,200 | 0.056 | 0.109 | 0.251 | 2.000 | 4.103 | 0.036 | 0.267 | 1.741 | 7.598 | 10.598 |
| ASP.NET Core, server GC | 22,532 | 0.048 | 0.111 | 0.321 | 1.905 | 3.498 | 0.039 | 0.275 | 0.921 | 2.924 | 3.892 |

#### PUT /items/8, 1 connection

| Server | Most per second | At 10,300: p50 | p95 | p99 | p99.9 | Maximum | At 18,200: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 20,794 | 0.057 | 0.108 | 0.206 | 0.559 | 1.018 | 0.073 | 0.600 | 1.145 | 1.755 | 2.012 |
| Rust, standard library | 26,016 | 0.049 | 0.087 | 0.168 | 0.502 | 1.022 | 0.045 | 0.145 | 0.490 | 1.596 | 1.900 |
| .NET, same source, workstation GC | 25,915 | 0.054 | 0.247 | 1.325 | 5.710 | 10.688 | 0.063 | 9.653 | 36.349 | 49.597 | 50.373 |
| .NET, same source, server GC | 26,112 | 0.063 | 0.401 | 1.400 | 6.405 | 10.312 | 0.056 | 1.390 | 5.959 | 9.880 | 10.494 |
| .NET, Native AOT, same source | 24,290 | 0.056 | 0.107 | 0.416 | 1.076 | 2.405 | 0.058 | 0.827 | 2.050 | 3.638 | 4.438 |
| ASP.NET Core, workstation GC | 21,896 | 0.107 | 90.777 | 213.713 | 237.167 | 239.725 | 32.518 | 180.133 | 205.787 | 211.663 | 212.066 |
| ASP.NET Core, server GC | 21,246 | 0.082 | 0.583 | 3.420 | 13.570 | 16.194 | 79.763 | 156.364 | 165.320 | 171.724 | 172.784 |

#### POST /format, 10 KB, 1 connection

| Server | Most per second | At 630: p50 | p95 | p99 | p99.9 | Maximum | At 5,400: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 1,261 | 0.763 | 1.177 | 1.369 | 2.215 | 8.500 | too slow | | | | |
| Rust, standard library | 4,778 | 0.213 | 0.398 | 0.495 | 0.865 | 3.999 | too slow | | | | |
| .NET, same source, workstation GC | 5,389 | 0.195 | 0.374 | 0.626 | 1.185 | 16.536 | too slow | | | | |
| .NET, same source, server GC | 3,806 | 0.191 | 0.624 | 3.420 | 11.135 | 27.325 | too slow | | | | |
| .NET, Native AOT, same source | 3,255 | 0.302 | 0.557 | 0.724 | 1.184 | 3.210 | too slow | | | | |
| ASP.NET Core, workstation GC | 7,835 | 0.185 | 0.270 | 0.461 | 1.217 | 4.936 | 0.159 | 0.434 | 1.414 | 6.912 | 7.522 |
| ASP.NET Core, server GC | 5,190 | 0.189 | 0.267 | 0.629 | 2.631 | 10.064 | too slow | | | | |

#### Start and memory, 1 connection

The time from creating the process to the first answer, once, and the memory of the process after all loads above.

| Request | Server | First answer | Largest working set | Working set at the end |
| --- | --- | ---: | ---: | ---: |
| GET /health | SafeSharp | 84.4 ms | 5,284 KB | 5,256 KB |
| GET /health | Rust, standard library | 73.4 ms | 5,104 KB | 5,060 KB |
| GET /health | .NET, same source, workstation GC | 148.6 ms | 44,640 KB | 44,560 KB |
| GET /health | .NET, same source, server GC | 103.9 ms | 33,464 KB | 26,432 KB |
| GET /health | .NET, Native AOT, same source | 80.4 ms | 25,696 KB | 25,008 KB |
| GET /health | ASP.NET Core, workstation GC | 434.8 ms | 71,548 KB | 60,268 KB |
| GET /health | ASP.NET Core, server GC | 1104.5 ms | 60,260 KB | 46,300 KB |
| GET /items/7 | SafeSharp | 15.1 ms | 4,788 KB | 4,756 KB |
| GET /items/7 | Rust, standard library | 17.8 ms | 4,600 KB | 4,560 KB |
| GET /items/7 | .NET, same source, workstation GC | 74.4 ms | 48,500 KB | 48,500 KB |
| GET /items/7 | .NET, same source, server GC | 72.1 ms | 34,056 KB | 34,020 KB |
| GET /items/7 | .NET, Native AOT, same source | 18.9 ms | 24,900 KB | 24,900 KB |
| GET /items/7 | ASP.NET Core, workstation GC | 263.8 ms | 71,416 KB | 64,460 KB |
| GET /items/7 | ASP.NET Core, server GC | 213.2 ms | 59,620 KB | 52,948 KB |
| PUT /items/8 | SafeSharp | 14.5 ms | 4,800 KB | 4,784 KB |
| PUT /items/8 | Rust, standard library | 12.6 ms | 4,616 KB | 4,572 KB |
| PUT /items/8 | .NET, same source, workstation GC | 58.9 ms | 44,912 KB | 41,412 KB |
| PUT /items/8 | .NET, same source, server GC | 78.6 ms | 35,360 KB | 35,324 KB |
| PUT /items/8 | .NET, Native AOT, same source | 21.6 ms | 25,228 KB | 25,228 KB |
| PUT /items/8 | ASP.NET Core, workstation GC | 254.3 ms | 72,540 KB | 65,300 KB |
| PUT /items/8 | ASP.NET Core, server GC | 208.7 ms | 60,572 KB | 53,464 KB |
| POST /format, 10 KB | SafeSharp | 17.5 ms | 5,432 KB | 5,380 KB |
| POST /format, 10 KB | Rust, standard library | 14.1 ms | 5,248 KB | 5,120 KB |
| POST /format, 10 KB | .NET, same source, workstation GC | 74.9 ms | 46,320 KB | 42,396 KB |
| POST /format, 10 KB | .NET, same source, server GC | 64.5 ms | 61,040 KB | 35,588 KB |
| POST /format, 10 KB | .NET, Native AOT, same source | 22.6 ms | 25,572 KB | 25,536 KB |
| POST /format, 10 KB | ASP.NET Core, workstation GC | 282.8 ms | 73,992 KB | 66,868 KB |
| POST /format, 10 KB | ASP.NET Core, server GC | 226.7 ms | 66,548 KB | 62,220 KB |

**Reading the API tables:** each number comes from one measurement, without rounds. At the higher rate the p99 and the maximum of several servers are 50 to 200 ms, for SafeSharp and .NET as well as for ASP.NET Core. Such pauses can come from the other programs, so these tables do not show which server has the better worst case. The first answer to `GET /health` includes loading each program for the first time.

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

## Reading the results on Linux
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
$env:DisableTransitiveFrameworkReferenceDownloads = "true"
dotnet run --project tests/SafeSharp.Benchmarks -c Release -- artifacts/benchmarks.md
dotnet run --project tests/SafeSharp.Benchmarks -c Release -- api artifacts/benchmarks-api.md
~~~

It needs `rustc` on the path, and the first run downloads the compiler of Native AOT from NuGet. Without the variable, NuGet also downloads the runtime packages of ASP.NET Core and Windows Desktop, which nothing here uses. On the laptop, with other programs open, the first command took 58 minutes and the second 34.

## Older results on Windows, 2026-12-16
**Outdated:** measured with the compiler of milestone M4 and .NET 10, on the laptop of the owner. The laptop measured again on 2026-12-24, see above, but with other programs open. These results vary less, so they stay until a measurement on the quiet laptop replaces both.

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
