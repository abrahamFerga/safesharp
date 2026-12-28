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

## Results on Windows, 2026-12-28
Measured by the owner on their laptop, with instructions for the tag v0.1.0 to use mains and to close other programs. All tables: [benchmarks-windows-2026-12-28.md](benchmarks-windows-2026-12-28.md). **These are the numbers to use for Windows.** The medians of the five rounds of SafeSharp differ by at most 1.18 times (`Primes`), by 1.05 times or less in the others. On 2026-12-24, with other programs open, it was 1.2 to 4 times.

It is one run on one computer. A difference of a few percent says nothing.

### Where SafeSharp is slower
Times of SafeSharp divided by those of the other side, medians; for the API, requests per second of the other side divided by those of SafeSharp.

| What | Slower than | How much | Remark |
| --- | --- | ---: | --- |
| Many small objects: 20,000,000 objects and arrays, 1 to 16 threads | .NET | 4.8, 3.1, 2.7, 1.4, 1.3 times | Rust is as slow as SafeSharp (0.9 to 1.1). Probably the price of `malloc`, which both use |
| | Native AOT | 6.2, 3.7, 2.9, 1.7, 1.8 times | |
| 5,000 small files | .NET | 3.3 times | Rust and Native AOT are as slow as SafeSharp. Not investigated |
| `TextJoins` | .NET, Native AOT | 2.7 and 1.6 times | Rust is 1.1 times slower than SafeSharp |
| `POST /format`, 10 KB of JSON, 1 connection | Rust, .NET, ASP.NET Core | 1.8, 2.1 and 2.9 times | SafeSharp is the slowest of the seven servers |
| The same with 16 connections | Rust, ASP.NET Core | 2.1 and 1.8 times | 1.4 times as fast as the same source on .NET with the workstation collector, 2.2 times as fast as Native AOT |
| JSON tool, 7 MB | Rust | 2.0 times | also 1.7 times the memory. The Rust version keeps text as UTF-8, SafeSharp as UTF-16 |
| Threads that take turns, 4, 8 and 16 threads | Rust | 1.2, 1.7 and 1.4 times | equal with 2 threads |
| `TextBuilder` | .NET, Rust | 1.5 and 1.2 times | |
| `Primes` | idiomatic C# with `bool[]` | 1.4 times | the array of SafeSharp is an `int[]` in this program |
| `Arithmetic` | Rust | 1.3 times | the same in every measurement |
| `Allocations` | .NET, Native AOT | 1.3 and 1.2 times | |
| `Collections` | .NET, Rust | 1.3 and 1.2 times | the slowest 5% of the calls take 36 ms or more on .NET and 20 ms here |
| `TextCopies` | .NET | 1.2 times | equal to Rust |

### Where SafeSharp is faster
- **One lock that 2 to 16 threads want:** 2.0 to 3.8 times as fast as Rust, 4.5 to 6.4 times as fast as .NET. With one thread, Rust is 1.2 times faster.
- **Objects through a queue, 2 to 16 threads:** 1.9 to 2.4 times as fast as Rust, 2.0 to 2.9 times as fast as .NET.
- **A sum in parts:** 2.2 to 2.4 times as fast as Rust, 2.9 to 3.2 times as fast as .NET. Not investigated.
- **`Arithmetic`:** 3.7 times as fast as .NET. **`Allocations`:** 1.8 times as fast as Rust.
- **JSON tool, 7 MB:** 1.8 times as fast as .NET, 1.4 times as fast as Native AOT, as whole processes.
- **Start:** about as fast as Rust (4.6 and 4.3 ms), half of the time of Native AOT, a sixth of that of .NET.
- **Memory of the server:** 5 to 14 MB, Rust 5 to 12 MB, Native AOT 25 to 34 MB, .NET and ASP.NET Core 32 to 111 MB.

`GET /health`, `GET /items/7` and `PUT /items/8` differ little: with one connection the fastest server answers 1.1 to 1.2 times as many as the slowest. With 16 connections all are between 118,000 and 124,000 requests per second. So these requests say little about the languages; the client and the system probably set the limit.

### What follows
1. JSON is the clearest gap to Rust, about 2 times in the tool and in the server. It is the first candidate for a profile.
2. The gap to .NET for small objects and joined strings is probably the price of `malloc`; Rust has the same gap.
3. Not measured yet: 64 and 1,024 connections, which WP-24 asks for.

## Results on Windows, 2026-12-24
**Replaced by the results of 2026-12-28 above,** which come from a quiet computer.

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

**These tables are from before ADR-0042,** which made `POST /format` about three times as fast on Linux. **Reading the API tables:** each number comes from one measurement, without rounds. At the higher rate the p99 and the maximum of several servers are 50 to 200 ms, for SafeSharp and .NET as well as for ASP.NET Core. Such pauses can come from the other programs, so these tables do not show which server has the better worst case. The first answer to `GET /health` includes loading each program for the first time.

## Results on Linux, 2026-12-26
Measured with the compiler of 1740a15, on a cloud VM on which nothing else ran. **The computer under the VM is shared,** so this is not the quiet computer that ADR-0035 asks for. The five medians of each program show how much it varied. These results replace those of 2026-12-24 (af1884c), which had no files, threads or API and were from before ADR-0042.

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
| SafeSharp | 11.86 | 11.95 | 12.04 | 11.81 | 12.70 | 11.86, 11.86, 11.85, 11.86, 11.86 | 0 |
| Rust | 12.03 | 12.17 | 12.69 | 11.98 | 12.87 | 12.03, 12.03, 12.03, 12.03, 12.01 | 0 |
| .NET, same source | 34.92 | 35.42 | 35.74 | 34.71 | 37.38 | 34.93, 34.94, 35.02, 34.89, 34.89 | 0 bytes |
| .NET, Native AOT | 36.91 | 37.18 | 37.75 | 36.80 | 39.71 | 36.93, 36.92, 36.90, 36.90, 36.92 | 0 bytes |

### Allocations

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 7.38 | 7.80 | 8.29 | 7.33 | 8.88 | 7.40, 7.37, 7.37, 7.36, 7.41 | 200000 |
| Rust | 7.64 | 7.86 | 8.34 | 7.46 | 8.66 | 7.61, 7.67, 7.64, 7.63, 7.68 | 400000 |
| .NET, same source | 13.27 | 14.23 | 14.66 | 12.77 | 14.79 | 12.97, 13.21, 13.66, 13.31, 13.30 | 36,000,000 bytes |
| .NET, Native AOT | 12.69 | 13.20 | 13.46 | 12.40 | 13.61 | 12.69, 12.59, 12.66, 12.88, 12.71 | 36,000,000 bytes |

### Primes

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 3.38 | 3.59 | 3.82 | 3.24 | 4.25 | 3.33, 3.42, 3.31, 3.48, 3.31 | 1 |
| Rust | 3.43 | 3.55 | 3.64 | 3.24 | 3.75 | 3.35, 3.51, 3.40, 3.47, 3.42 | 1 |
| .NET, same source | 5.29 | 5.97 | 6.05 | 5.05 | 6.72 | 5.28, 5.32, 5.86, 5.17, 5.21 | 4,000,024 bytes |
| .NET, Native AOT | 5.36 | 5.53 | 5.58 | 5.11 | 5.83 | 5.47, 5.33, 5.35, 5.37, 5.28 | 4,000,024 bytes |
| .NET, idiomatic | 1.75 | 1.91 | 2.10 | 1.68 | 2.30 | 1.78, 1.75, 1.74, 1.74, 1.74 | 1,000,024 bytes |
| .NET, Native AOT, idiomatic | 1.74 | 1.86 | 2.01 | 1.68 | 2.42 | 1.74, 1.74, 1.75, 1.73, 1.74 | 1,000,024 bytes |

### Entities

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 5.77 | 5.82 | 5.88 | 5.73 | 6.01 | 5.77, 5.76, 5.76, 5.77, 5.77 | 2 |
| Rust | 4.09 | 4.20 | 4.29 | 4.07 | 4.69 | 4.08, 4.09, 4.08, 4.10, 4.09 | 2 |
| .NET, same source | 4.79 | 5.40 | 9.49 | 4.74 | 9.58 | 4.80, 4.79, 4.78, 4.79, 4.77 | 80,048 bytes |
| .NET, Native AOT | 4.86 | 4.91 | 5.04 | 4.80 | 5.31 | 4.85, 4.86, 4.86, 4.86, 4.86 | 80,048 bytes |
| .NET, idiomatic | 5.12 | 5.19 | 5.34 | 5.05 | 7.34 | 5.12, 5.12, 5.12, 5.13, 5.12 | 80,024 bytes |
| .NET, Native AOT, idiomatic | 8.34 | 8.42 | 8.85 | 8.30 | 15.25 | 8.34, 8.33, 8.34, 8.34, 8.34 | 80,024 bytes |

### Collections

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 30.28 | 32.06 | 32.89 | 29.13 | 34.89 | 30.35, 31.41, 30.57, 29.60, 29.91 | 313389 |
| Rust | 25.39 | 26.38 | 26.85 | 24.26 | 28.80 | 24.97, 25.72, 25.32, 25.41, 25.78 | 273341 |
| .NET, same source | 14.69 | 17.84 | 28.27 | 9.69 | 32.23 | 14.17, 13.70, 14.56, 14.89, 14.55 | 13,052,469 bytes |
| .NET, Native AOT | 15.97 | 20.83 | 31.69 | 10.83 | 34.05 | 16.22, 16.02, 15.44, 15.14, 15.90 | 13,052,520 bytes |

### TextJoins

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 121.65 | 122.20 | 122.89 | 121.17 | 128.47 | 121.77, 121.53, 121.69, 121.71, 121.56 | 3003001 |
| Rust | 110.92 | 112.46 | 113.65 | 109.47 | 125.30 | 111.48, 111.04, 110.27, 110.55, 111.05 | 3003753 |
| .NET, same source | 75.54 | 77.06 | 78.07 | 73.91 | 80.57 | 75.19, 75.49, 75.42, 75.39, 76.42 | 307,257,640 bytes |
| .NET, Native AOT | 90.54 | 93.02 | 93.61 | 86.99 | 95.15 | 91.53, 92.12, 88.73, 89.25, 90.91 | 307,257,640 bytes |

### TextCopies

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 74.44 | 75.15 | 78.57 | 73.80 | 132.76 | 74.21, 74.51, 74.24, 74.48, 74.68 | 2002 |
| Rust | 76.41 | 80.00 | 80.46 | 74.95 | 81.24 | 76.55, 76.96, 79.74, 75.97, 75.50 | 8002 |
| .NET, same source | 58.94 | 63.77 | 64.98 | 57.78 | 66.46 | 58.96, 58.72, 63.55, 58.97, 58.55 | 140,768 bytes |
| .NET, Native AOT | 84.51 | 87.91 | 88.66 | 82.70 | 128.81 | 84.06, 87.17, 83.87, 83.60, 87.47 | 140,768 bytes |

### TextBuilder

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 22.04 | 22.32 | 23.03 | 21.31 | 53.08 | 22.01, 22.07, 21.95, 22.10, 22.05 | 20008 |
| Rust | 17.32 | 17.66 | 17.96 | 17.12 | 21.96 | 17.17, 17.55, 17.56, 17.27, 17.28 | 20007 |
| .NET, same source | 18.35 | 18.82 | 19.08 | 17.97 | 19.82 | 18.57, 18.40, 18.22, 18.19, 18.34 | 36,024,024 bytes |
| .NET, Native AOT | 29.00 | 30.39 | 30.68 | 28.49 | 31.39 | 28.85, 28.82, 28.79, 30.00, 28.91 | 36,024,024 bytes |

### Whole processes

Milliseconds from creating the process to its end, 100 runs each after one that is not counted, implementations alternating, and the largest peak working set. The .NET sizes exclude the shared runtime.

| Program | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Startup | SafeSharp | 0.90 | 0.95 | 0.99 | 1,732 KB | 16.0 KB |
| Startup | Rust | 0.98 | 1.03 | 1.06 | 2,248 KB | 346.1 KB |
| Startup | .NET | 12.12 | 12.74 | 12.89 | 21,180 KB | 2.0 KB |
| Startup | .NET, Native AOT | 1.46 | 1.53 | 1.53 | 3,344 KB | 863.3 KB |
| Allocations | SafeSharp | 8.38 | 8.54 | 8.58 | 1,548 KB | 16.1 KB |
| Allocations | Rust | 8.65 | 8.77 | 8.81 | 2,268 KB | 346.9 KB |
| Allocations | .NET | 40.48 | 41.31 | 41.62 | 56,796 KB | 2.5 KB |
| Allocations | .NET, Native AOT | 24.61 | 25.65 | 25.88 | 38,544 KB | 863.3 KB |
| Primes | SafeSharp | 5.01 | 5.29 | 5.50 | 5,388 KB | 16.1 KB |
| Primes | Rust | 5.37 | 5.68 | 5.78 | 5,864 KB | 346.7 KB |
| Primes | .NET | 19.65 | 20.66 | 21.03 | 25,364 KB | 2.5 KB |
| Primes | .NET, Native AOT | 7.09 | 7.53 | 8.03 | 7,184 KB | 863.3 KB |
| Entities | SafeSharp | 6.77 | 6.87 | 6.97 | 1,548 KB | 16.1 KB |
| Entities | Rust | 5.15 | 5.26 | 5.35 | 2,268 KB | 347.0 KB |
| Entities | .NET | 21.46 | 22.11 | 22.77 | 21,768 KB | 3.0 KB |
| Entities | .NET, Native AOT | 6.43 | 6.58 | 6.69 | 3,344 KB | 863.3 KB |
| Collections | SafeSharp | 26.87 | 29.72 | 32.06 | 12,304 KB | 20.2 KB |
| Collections | Rust | 22.30 | 24.24 | 25.70 | 12,380 KB | 362.3 KB |
| Collections | .NET | 42.68 | 44.32 | 45.24 | 36,592 KB | 3.0 KB |
| Collections | .NET, Native AOT | 17.62 | 18.79 | 19.18 | 15,760 KB | 867.4 KB |

### The JSON tool of `examples/v01`

Whole processes that read JSON from the standard input, build a tree and write it formatted. 20 runs each after one that is not counted. Every output is compared.

| Input | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 10 records, 1 KB | SafeSharp | 0.99 | 1.04 | 1.08 | 1,624 KB | 33.5 KB |
| 10 records, 1 KB | Rust | 1.03 | 1.05 | 1.05 | 2,288 KB | 375.1 KB |
| 10 records, 1 KB | .NET | 19.00 | 19.87 | 20.14 | 23,548 KB | 11.5 KB |
| 10 records, 1 KB | .NET, Native AOT | 1.70 | 1.79 | 1.81 | 3,792 KB | 1,237.5 KB |
| 50,000 records, 7,110 KB | SafeSharp | 348.68 | 357.35 | 368.31 | 146,844 KB | 33.5 KB |
| 50,000 records, 7,110 KB | Rust | 129.90 | 134.00 | 136.23 | 90,564 KB | 375.1 KB |
| 50,000 records, 7,110 KB | .NET | 502.07 | 527.95 | 575.03 | 252,704 KB | 11.5 KB |
| 50,000 records, 7,110 KB | .NET, Native AOT | 232.74 | 241.28 | 242.13 | 229,968 KB | 1,237.5 KB |

### Files

Whole processes that write files in parts of at most 64 KB, and read them again. The system keeps the files in memory. 20 runs each after one that is not counted.

| Files | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| one of 512 MB | SafeSharp | 323.49 | 873.76 | 879.31 | 1,556 KB | 20.9 KB |
| one of 512 MB | Rust | 318.93 | 878.88 | 888.03 | 2,280 KB | 364.1 KB |
| one of 512 MB | .NET | 345.31 | 884.63 | 887.26 | 28,500 KB | 3.5 KB |
| one of 512 MB | .NET, Native AOT | 318.35 | 868.20 | 876.19 | 3,756 KB | 1,277.6 KB |
| 5,000 of 4,000 bytes | SafeSharp | 569.30 | 572.56 | 576.56 | 1,556 KB | 20.9 KB |
| 5,000 of 4,000 bytes | Rust | 564.47 | 569.35 | 574.62 | 2,280 KB | 364.1 KB |
| 5,000 of 4,000 bytes | .NET | 578.52 | 584.31 | 602.79 | 33,144 KB | 3.5 KB |
| 5,000 of 4,000 bytes | .NET, Native AOT | 562.08 | 566.45 | 630.25 | 6,908 KB | 1,277.6 KB |

### Threads

Whole processes on 3 logical processors. The amount of work does not depend on the number of threads. 20 runs each after one that is not counted.

| Work, threads | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| a sum in parts, 1 | SafeSharp | 198.61 | 204.59 | 210.26 | 5,448 KB | 21.5 KB |
| a sum in parts, 1 | Rust | 483.72 | 555.98 | 557.10 | 6,132 KB | 393.5 KB |
| a sum in parts, 1 | .NET | 670.02 | 685.16 | 694.75 | 28,944 KB | 6.0 KB |
| a sum in parts, 1 | .NET, Native AOT | 612.81 | 666.75 | 675.48 | 7,608 KB | 1,277.9 KB |
| a sum in parts, 2 | SafeSharp | 97.61 | 98.24 | 98.48 | 5,448 KB | 21.5 KB |
| a sum in parts, 2 | Rust | 192.15 | 196.63 | 198.40 | 6,080 KB | 393.5 KB |
| a sum in parts, 2 | .NET | 332.13 | 372.18 | 373.41 | 28,956 KB | 6.0 KB |
| a sum in parts, 2 | .NET, Native AOT | 288.19 | 292.70 | 296.69 | 7,596 KB | 1,277.9 KB |
| a sum in parts, 4 | SafeSharp | 71.12 | 75.41 | 75.64 | 5,448 KB | 21.5 KB |
| a sum in parts, 4 | Rust | 140.27 | 145.57 | 146.42 | 6,084 KB | 393.5 KB |
| a sum in parts, 4 | .NET | 254.48 | 264.03 | 266.59 | 29,048 KB | 6.0 KB |
| a sum in parts, 4 | .NET, Native AOT | 204.96 | 208.33 | 215.92 | 7,724 KB | 1,277.9 KB |
| a sum in parts, 8 | SafeSharp | 64.27 | 68.14 | 68.47 | 5,708 KB | 21.5 KB |
| a sum in parts, 8 | Rust | 126.86 | 134.56 | 134.91 | 6,328 KB | 393.5 KB |
| a sum in parts, 8 | .NET | 224.46 | 233.56 | 237.41 | 29,068 KB | 6.0 KB |
| a sum in parts, 8 | .NET, Native AOT | 188.74 | 193.04 | 193.04 | 7,740 KB | 1,277.9 KB |
| a sum in parts, 16 | SafeSharp | 62.72 | 64.91 | 66.24 | 5,708 KB | 21.5 KB |
| a sum in parts, 16 | Rust | 123.46 | 125.64 | 125.87 | 6,296 KB | 393.5 KB |
| a sum in parts, 16 | .NET | 219.12 | 220.86 | 222.40 | 29,328 KB | 6.0 KB |
| a sum in parts, 16 | .NET, Native AOT | 186.30 | 189.01 | 190.75 | 7,852 KB | 1,277.9 KB |
| 20,000,000 objects and arrays, 1 | SafeSharp | 662.88 | 665.42 | 668.53 | 5,960 KB | 21.5 KB |
| 20,000,000 objects and arrays, 1 | Rust | 640.87 | 645.11 | 646.58 | 6,468 KB | 393.5 KB |
| 20,000,000 objects and arrays, 1 | .NET | 304.85 | 318.15 | 318.58 | 281,100 KB | 6.0 KB |
| 20,000,000 objects and arrays, 1 | .NET, Native AOT | 318.38 | 326.36 | 326.46 | 259,304 KB | 1,277.9 KB |
| 20,000,000 objects and arrays, 2 | SafeSharp | 344.54 | 345.99 | 346.80 | 6,344 KB | 21.5 KB |
| 20,000,000 objects and arrays, 2 | Rust | 335.08 | 338.83 | 377.06 | 6,988 KB | 393.5 KB |
| 20,000,000 objects and arrays, 2 | .NET | 249.59 | 289.60 | 303.09 | 281,496 KB | 6.0 KB |
| 20,000,000 objects and arrays, 2 | .NET, Native AOT | 269.97 | 278.27 | 278.51 | 259,932 KB | 1,277.9 KB |
| 20,000,000 objects and arrays, 4 | SafeSharp | 265.69 | 267.90 | 271.74 | 7,372 KB | 21.5 KB |
| 20,000,000 objects and arrays, 4 | Rust | 257.99 | 261.28 | 261.57 | 7,924 KB | 393.5 KB |
| 20,000,000 objects and arrays, 4 | .NET | 245.44 | 298.66 | 299.18 | 281,736 KB | 6.0 KB |
| 20,000,000 objects and arrays, 4 | .NET, Native AOT | 263.05 | 272.07 | 283.07 | 260,136 KB | 1,277.9 KB |
| 20,000,000 objects and arrays, 8 | SafeSharp | 243.22 | 250.09 | 251.34 | 9,312 KB | 21.5 KB |
| 20,000,000 objects and arrays, 8 | Rust | 235.43 | 241.16 | 244.10 | 9,696 KB | 393.5 KB |
| 20,000,000 objects and arrays, 8 | .NET | 356.38 | 371.44 | 383.60 | 283,332 KB | 6.0 KB |
| 20,000,000 objects and arrays, 8 | .NET, Native AOT | 285.99 | 292.08 | 292.60 | 261,908 KB | 1,277.9 KB |
| 20,000,000 objects and arrays, 16 | SafeSharp | 242.31 | 246.22 | 246.26 | 12,980 KB | 21.5 KB |
| 20,000,000 objects and arrays, 16 | Rust | 234.38 | 238.14 | 239.09 | 13,104 KB | 393.5 KB |
| 20,000,000 objects and arrays, 16 | .NET | 436.92 | 448.46 | 456.65 | 285,000 KB | 6.0 KB |
| 20,000,000 objects and arrays, 16 | .NET, Native AOT | 452.53 | 473.70 | 473.93 | 266,936 KB | 1,277.9 KB |
| 8,000,000 times one lock, 1 | SafeSharp | 115.73 | 116.15 | 117.23 | 5,448 KB | 21.5 KB |
| 8,000,000 times one lock, 1 | Rust | 95.61 | 96.14 | 96.23 | 6,072 KB | 393.5 KB |
| 8,000,000 times one lock, 1 | .NET | 277.52 | 280.33 | 280.39 | 30,184 KB | 6.0 KB |
| 8,000,000 times one lock, 1 | .NET, Native AOT | 175.52 | 175.85 | 176.91 | 7,540 KB | 1,277.9 KB |
| 8,000,000 times one lock, 2 | SafeSharp | 716.21 | 786.66 | 840.13 | 5,452 KB | 21.5 KB |
| 8,000,000 times one lock, 2 | Rust | 765.92 | 919.13 | 978.33 | 6,184 KB | 393.5 KB |
| 8,000,000 times one lock, 2 | .NET | 917.15 | 970.71 | 1001.23 | 31,300 KB | 6.0 KB |
| 8,000,000 times one lock, 2 | .NET, Native AOT | 581.51 | 609.65 | 614.34 | 7,624 KB | 1,277.9 KB |
| 8,000,000 times one lock, 4 | SafeSharp | 288.19 | 334.37 | 338.70 | 5,452 KB | 21.5 KB |
| 8,000,000 times one lock, 4 | Rust | 870.32 | 924.89 | 943.18 | 6,200 KB | 393.5 KB |
| 8,000,000 times one lock, 4 | .NET | 835.23 | 984.27 | 1013.87 | 31,552 KB | 6.0 KB |
| 8,000,000 times one lock, 4 | .NET, Native AOT | 533.97 | 568.23 | 624.48 | 7,712 KB | 1,277.9 KB |
| 8,000,000 times one lock, 8 | SafeSharp | 327.23 | 347.65 | 376.61 | 5,708 KB | 21.5 KB |
| 8,000,000 times one lock, 8 | Rust | 933.99 | 1028.68 | 1029.76 | 6,320 KB | 393.5 KB |
| 8,000,000 times one lock, 8 | .NET | 840.90 | 889.91 | 933.70 | 31,760 KB | 6.0 KB |
| 8,000,000 times one lock, 8 | .NET, Native AOT | 527.68 | 561.58 | 565.18 | 7,904 KB | 1,277.9 KB |
| 8,000,000 times one lock, 16 | SafeSharp | 403.42 | 431.82 | 436.54 | 5,708 KB | 21.5 KB |
| 8,000,000 times one lock, 16 | Rust | 975.87 | 1040.35 | 1093.99 | 6,320 KB | 393.5 KB |
| 8,000,000 times one lock, 16 | .NET | 861.91 | 967.51 | 1062.32 | 31,944 KB | 6.0 KB |
| 8,000,000 times one lock, 16 | .NET, Native AOT | 552.15 | 680.99 | 700.52 | 7,980 KB | 1,277.9 KB |
| 2,000,000 objects through a queue, 1 | SafeSharp | 177.16 | 180.27 | 182.35 | 5,448 KB | 21.5 KB |
| 2,000,000 objects through a queue, 1 | Rust | 316.06 | 344.50 | 346.77 | 6,196 KB | 393.5 KB |
| 2,000,000 objects through a queue, 1 | .NET | 247.85 | 253.80 | 260.30 | 171,920 KB | 6.0 KB |
| 2,000,000 objects through a queue, 1 | .NET, Native AOT | 148.81 | 152.19 | 155.44 | 148,740 KB | 1,277.9 KB |
| 2,000,000 objects through a queue, 2 | SafeSharp | 939.67 | 1038.75 | 1054.63 | 5,452 KB | 21.5 KB |
| 2,000,000 objects through a queue, 2 | Rust | 1195.91 | 1334.32 | 1370.73 | 6,180 KB | 393.5 KB |
| 2,000,000 objects through a queue, 2 | .NET | 665.59 | 704.26 | 721.97 | 173,056 KB | 6.0 KB |
| 2,000,000 objects through a queue, 2 | .NET, Native AOT | 448.09 | 465.02 | 468.12 | 149,104 KB | 1,277.9 KB |
| 2,000,000 objects through a queue, 4 | SafeSharp | 349.82 | 361.51 | 363.90 | 5,580 KB | 21.5 KB |
| 2,000,000 objects through a queue, 4 | Rust | 944.28 | 1023.11 | 1084.62 | 6,192 KB | 393.5 KB |
| 2,000,000 objects through a queue, 4 | .NET | 446.25 | 534.77 | 552.06 | 172,816 KB | 6.0 KB |
| 2,000,000 objects through a queue, 4 | .NET, Native AOT | 227.31 | 302.97 | 305.67 | 149,024 KB | 1,277.9 KB |
| 2,000,000 objects through a queue, 8 | SafeSharp | 421.85 | 428.56 | 433.65 | 5,832 KB | 21.5 KB |
| 2,000,000 objects through a queue, 8 | Rust | 997.75 | 1046.27 | 1059.62 | 6,320 KB | 393.5 KB |
| 2,000,000 objects through a queue, 8 | .NET | 342.61 | 419.02 | 449.85 | 172,356 KB | 6.0 KB |
| 2,000,000 objects through a queue, 8 | .NET, Native AOT | 186.32 | 204.41 | 204.43 | 149,088 KB | 1,277.9 KB |
| 2,000,000 objects through a queue, 16 | SafeSharp | 646.21 | 668.21 | 672.51 | 5,832 KB | 21.5 KB |
| 2,000,000 objects through a queue, 16 | Rust | 1270.77 | 1361.75 | 1425.94 | 6,316 KB | 393.5 KB |
| 2,000,000 objects through a queue, 16 | .NET | 335.90 | 401.24 | 405.46 | 172,612 KB | 6.0 KB |
| 2,000,000 objects through a queue, 16 | .NET, Native AOT | 179.92 | 192.20 | 195.53 | 149,052 KB | 1,277.9 KB |
| 200,000 handovers, 1 | SafeSharp | 5.05 | 5.17 | 5.38 | 5,448 KB | 21.5 KB |
| 200,000 handovers, 1 | Rust | 23.85 | 24.59 | 26.85 | 6,132 KB | 393.5 KB |
| 200,000 handovers, 1 | .NET | 31.49 | 32.29 | 32.79 | 30,264 KB | 6.0 KB |
| 200,000 handovers, 1 | .NET, Native AOT | 7.51 | 7.63 | 7.84 | 7,616 KB | 1,277.9 KB |
| 200,000 handovers, 2 | SafeSharp | 2192.04 | 2238.52 | 2241.17 | 5,452 KB | 21.5 KB |
| 200,000 handovers, 2 | Rust | 2169.85 | 2200.39 | 2231.32 | 6,192 KB | 393.5 KB |
| 200,000 handovers, 2 | .NET | 2467.17 | 2520.75 | 2534.21 | 31,376 KB | 6.0 KB |
| 200,000 handovers, 2 | .NET, Native AOT | 2431.54 | 2473.94 | 2488.23 | 7,648 KB | 1,277.9 KB |
| 200,000 handovers, 4 | SafeSharp | 3662.95 | 3731.01 | 3754.29 | 5,580 KB | 21.5 KB |
| 200,000 handovers, 4 | Rust | 2643.15 | 2726.67 | 2727.79 | 6,200 KB | 393.5 KB |
| 200,000 handovers, 4 | .NET | 3780.94 | 3820.71 | 3827.06 | 33,536 KB | 6.0 KB |
| 200,000 handovers, 4 | .NET, Native AOT | 3824.64 | 3910.28 | 3913.76 | 7,776 KB | 1,277.9 KB |
| 200,000 handovers, 8 | SafeSharp | 6998.03 | 7051.16 | 7159.04 | 5,708 KB | 21.5 KB |
| 200,000 handovers, 8 | Rust | 3236.61 | 3285.10 | 3302.08 | 6,312 KB | 393.5 KB |
| 200,000 handovers, 8 | .NET | 11097.62 | 11677.37 | 11821.78 | 34,484 KB | 6.0 KB |
| 200,000 handovers, 8 | .NET, Native AOT | 12181.74 | 12868.22 | 13054.55 | 7,840 KB | 1,277.9 KB |
| 200,000 handovers, 16 | SafeSharp | 13744.89 | 13986.68 | 14114.14 | 5,708 KB | 21.5 KB |
| 200,000 handovers, 16 | Rust | 5234.08 | 5438.64 | 5602.51 | 6,312 KB | 393.5 KB |
| 200,000 handovers, 16 | .NET | 29613.89 | 30645.04 | 30959.87 | 33,820 KB | 6.0 KB |
| 200,000 handovers, 16 | .NET, Native AOT | 30433.88 | 31560.02 | 31863.88 | 7,968 KB | 1,277.9 KB |

### The API of `examples/v02` on Linux
Measured the same day on the same VM, with 5 seconds for each measurement. The most requests per second that each server answered, with every connection sending, and with 16 of them sending while the others send one request every 2 seconds. [All tables](benchmarks-api-linux.md) have the latencies, the memory and the time to the first answer.

| Request | Server | 1 connection | 16 | 64 | 64, 16 active | 1,024 | 1,024, 16 active |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| GET /health | SafeSharp | 57,043 | 366,309 | 369,634 | 292,034 | 310,610 | 176,314 |
| GET /health | Rust, standard library | 58,868 | 327,969 | 340,209 | 271,350 | 342,357 | 175,484 |
| GET /health | .NET, same source, workstation GC | 38,134 | 123,336 | 127,301 | 122,449 | 115,070 | 107,721 |
| GET /health | .NET, same source, server GC | 35,240 | 125,133 | 128,263 | 125,123 | 113,258 | 100,437 |
| GET /health | .NET, Native AOT, same source | 35,651 | 137,794 | 150,999 | 134,551 | 129,574 | 112,292 |
| GET /health | ASP.NET Core, workstation GC | 36,923 | 140,090 | 152,444 | 136,413 | 197,085 | 131,883 |
| GET /health | ASP.NET Core, server GC | 33,878 | 135,410 | 143,674 | 132,040 | 204,095 | 141,008 |
| GET /items/7 | SafeSharp | 52,873 | 314,073 | 308,175 | 315,622 | 259,868 | 177,087 |
| GET /items/7 | Rust, standard library | 54,363 | 343,653 | 350,881 | 279,526 | 311,091 | 174,138 |
| GET /items/7 | .NET, same source, workstation GC | 34,542 | 122,207 | 128,878 | 118,701 | 95,871 | 99,309 |
| GET /items/7 | .NET, same source, server GC | 34,014 | 118,281 | 121,734 | 116,141 | 89,287 | 96,153 |
| GET /items/7 | .NET, Native AOT, same source | 35,938 | 135,920 | 139,650 | 125,366 | 107,914 | 109,356 |
| GET /items/7 | ASP.NET Core, workstation GC | 34,387 | 143,957 | 147,378 | 129,553 | 180,803 | 121,402 |
| GET /items/7 | ASP.NET Core, server GC | 32,710 | 132,649 | 147,191 | 122,776 | 157,623 | 118,993 |
| PUT /items/8 | SafeSharp | 40,362 | 132,952 | 144,713 | 142,202 | 129,245 | 175,396 |
| PUT /items/8 | Rust, standard library | 46,065 | 263,497 | 272,419 | 282,360 | 210,671 | 181,726 |
| PUT /items/8 | .NET, same source, workstation GC | 31,887 | 110,770 | 92,365 | 106,755 | 87,235 | 79,821 |
| PUT /items/8 | .NET, same source, server GC | 27,934 | 100,571 | 101,768 | 97,684 | 79,694 | 68,690 |
| PUT /items/8 | .NET, Native AOT, same source | 29,492 | 114,884 | 118,857 | 114,459 | 91,031 | 88,535 |
| PUT /items/8 | ASP.NET Core, workstation GC | 27,884 | 84,931 | 92,164 | 79,281 | 84,547 | 81,775 |
| PUT /items/8 | ASP.NET Core, server GC | 28,911 | 78,307 | 77,572 | 79,897 | 109,151 | 79,593 |
| POST /format, 10 KB | SafeSharp | 3,006 | 6,258 | 6,062 | 6,206 | 5,438 | 5,276 |
| POST /format, 10 KB | Rust, standard library | 6,494 | 14,431 | 13,911 | 13,166 | 11,592 | 13,203 |
| POST /format, 10 KB | .NET, same source, workstation GC | 4,930 | 8,097 | 5,271 | 7,360 | 3,250 | 4,614 |
| POST /format, 10 KB | .NET, same source, server GC | 5,350 | 6,534 | 5,445 | 6,853 | 2,459 | 5,850 |
| POST /format, 10 KB | .NET, Native AOT, same source | 3,513 | 6,727 | 6,003 | 6,666 | 2,911 | 4,427 |
| POST /format, 10 KB | ASP.NET Core, workstation GC | 6,559 | 8,495 | 3,774 | 7,672 | 12,096 | 9,664 |
| POST /format, 10 KB | ASP.NET Core, server GC | 6,530 | 6,410 | 3,406 | 6,996 | 12,415 | 10,866 |

The memory of a server that answers for ten minutes as fast as it can:

| Server | Requests | Minutes | Working set after a million | At the end | Largest |
| --- | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 80,822,388 | 10 | 2,156 KB | 3,108 KB | 3,108 KB |
| Rust, standard library | 79,222,189 | 10 | 2,616 KB | 3,248 KB | 3,248 KB |
| .NET, same source, workstation GC | 33,008,069 | 10 | 279,796 KB | 289,136 KB | 289,136 KB |

## Reading the results on Linux
- **Arithmetic and Allocations:** LLVM decides. SafeSharp and Rust use a conditional move where .NET keeps an unpredictable branch, and LLVM removes the 200,000 small objects from the SafeSharp program. Rust keeps them.
- **Primes:** the idiomatic C# with `bool[]` needs half of the time of the others. SafeSharp could use `bool[]` as well; the program is from the time when it could not.
- **Entities:** SafeSharp is the slowest of the same source: 1.2 times the time of .NET and 1.4 times that of Rust. On the laptop of 2026-12-16 it was as fast as Rust. Not investigated.
- **Collections:** .NET and Native AOT need about half of the time. They allocate by moving a pointer, and the collector rarely has to run in so short a program; SafeSharp and Rust call `calloc` or `malloc` and `free` for each object. The hash tables differ as well: that of Rust uses SipHash, the others take the number itself.
- **Strings:** SafeSharp is the slowest in `TextJoins`, with 1.6 times the time of .NET. Each new string is a call of the allocator; .NET pays with 307 MB of allocations. In `TextBuilder` it is behind Rust and .NET, and ahead of Native AOT. `TextCopies` took 127 ms on 2026-12-24 and takes 74 now, about as long as Rust.
- **JSON tool:** on a file of 7 MB, Native AOT is 1.5 times and Rust 2.7 times as fast as SafeSharp, which is 1.4 times as fast as CoreCLR with its start. For the small file only the start counts.
- **Files:** no difference that counts. The system does the work.
- **Threads:** the sum in parts needs about half of Rust's time or less, although both use LLVM; not investigated. Objects and arrays: as Rust, and slower than .NET with one or two threads. One lock and the queue: in every version, several threads are slower than one, because they only wait for each other. SafeSharp takes a third to a half of Rust's time with four threads and more, and Native AOT is the fastest with the queue. The implementations of the locks differ; not investigated.
- **Threads that take turns:** with 16 threads SafeSharp needs 2.6 times the time of Rust, and .NET twice that of SafeSharp. Every change wakes all that wait. Waking them after the lock is free, instead of before, was tried: 30% faster with 16 threads, 10% slower with 4, and slower for one lock. So it stayed as it is.
- **API, `GET`:** as Rust (0.83 to 1.13 times its rate), and 1.5 to 3 times the rate of the same source on .NET.
- **API, `PUT`:** 0.9 times the rate of Rust with one connection, and half of it with many. It is not the lock: with a lock that spins before it sleeps, the rate was the same. `PUT` also reads and writes JSON, and SafeSharp needs about 1.8 times the processor time of Rust for that outside the system.
- **API, `POST /format`:** less than half of the rate of Rust, and with one connection the slowest of all seven. ASP.NET Core is faster with 1 and with 1,024 connections. This is the same work as the JSON tool.
- **API, latency:** at the lower rate the p99 of SafeSharp is below 1 ms except for `GET /health` with 64 connections (3.1 ms) and `POST /format` with 64 and 1,024. Each number comes from one measurement of 5 seconds on a shared computer.
- **Start, memory and size:** the SafeSharp programs start as fast as Rust, use the least memory in most rows, and are 16 to 34 KB large. The API kept its 3 MB over 80 million requests.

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

It needs `rustc` on the path, and the first run downloads the compiler of Native AOT from NuGet. Without the variable, NuGet also downloads the runtime packages of ASP.NET Core and Windows Desktop, which nothing here uses. On the laptop, with other programs open, the first command took 58 minutes and the second 34. On the Linux VM the first took 80 minutes. `api <report> 5 1,16,64,1024` measures more connections, and `api-long <report> 10` the memory over ten minutes for each server.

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
