# Windows, all measurements of 2026-12-28
Measured by the owner on their laptop, with instructions for the tag v0.1.0 to use mains and to close other programs. The versions, the method and what the numbers mean are in [benchmarks.md](benchmarks.md#results-on-windows-2026-12-28). The report does not record the commit.

- Processor: AMD Ryzen 9 9955HX 16-Core Processor, 32 logical processors, Microsoft Windows 10.0.26300; all processes on logical processors 2 to 5, priority above normal
- .NET: .NET 11.0.1, Release, default settings (tiered compilation with PGO, concurrent workstation GC), 200 warmup calls
- Native AOT: the compiler package of `tools/native-aot`, Release, default settings (optimized for a balance of speed and size, concurrent workstation GC), 10 warmup calls
- SafeSharp: LLVM 19.1.0, `--opt 3`, 10 warmup calls
- Rust: rustc 1.92.0 (ded5c06cf 2025-12-08) (LLVM version: 21.1.3), `-C opt-level=3 -C strip=symbols`, 10 warmup calls
- 500 calls per program and implementation: 5 rounds of 100 calls, a new process per round, implementations alternating

### Arithmetic

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 7.39 | 7.55 | 7.65 | 7.32 | 8.38 | 7.42, 7.41, 7.36, 7.37, 7.38 | 0 |
| Rust | 5.65 | 5.72 | 5.81 | 5.61 | 7.39 | 5.66, 5.66, 5.62, 5.64, 5.64 | 0 |
| .NET, same source | 27.28 | 27.83 | 28.88 | 27.15 | 29.57 | 27.31, 27.27, 27.28, 27.28, 27.29 | 0 bytes |
| .NET, Native AOT | 27.68 | 28.35 | 28.74 | 27.27 | 30.57 | 27.63, 27.68, 27.71, 27.78, 27.68 | 0 bytes |

### Allocations

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 4.52 | 4.80 | 5.42 | 4.44 | 8.76 | 4.56, 4.53, 4.47, 4.46, 4.52 | 200000 |
| Rust | 8.13 | 8.46 | 9.03 | 8.06 | 9.86 | 8.30, 8.18, 8.09, 8.09, 8.14 | 400000 |
| .NET, same source | 3.46 | 4.02 | 4.32 | 3.20 | 4.76 | 3.28, 3.36, 3.28, 3.77, 3.59 | 36,000,000 bytes |
| .NET, Native AOT | 3.65 | 4.25 | 4.85 | 3.52 | 7.82 | 3.65, 3.75, 3.65, 3.62, 3.68 | 36,000,000 bytes |

### Primes

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 1.32 | 1.42 | 1.74 | 1.08 | 2.12 | 1.14, 1.17, 1.34, 1.34, 1.32 | 1 |
| Rust | 1.32 | 1.58 | 1.76 | 1.08 | 2.17 | 1.14, 1.28, 1.34, 1.33, 1.30 | 1 |
| .NET, same source | 1.91 | 2.12 | 2.35 | 1.72 | 2.78 | 1.85, 1.93, 1.91, 1.90, 1.90 | 4,000,024 bytes |
| .NET, Native AOT | 1.90 | 2.39 | 2.68 | 1.76 | 3.06 | 2.19, 1.92, 1.89, 1.89, 1.89 | 4,000,024 bytes |
| .NET, idiomatic | 0.96 | 1.24 | 1.64 | 0.87 | 3.37 | 0.89, 0.96, 0.99, 0.94, 0.95 | 1,000,024 bytes |
| .NET, Native AOT, idiomatic | 0.95 | 1.12 | 1.28 | 0.87 | 1.51 | 0.91, 0.95, 0.95, 0.95, 0.95 | 1,000,024 bytes |

### Entities

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 3.94 | 4.18 | 4.62 | 3.87 | 7.88 | 3.91, 3.90, 3.95, 3.95, 3.98 | 2 |
| Rust | 3.95 | 4.15 | 4.41 | 3.91 | 5.40 | 3.96, 3.93, 3.97, 3.95, 3.96 | 2 |
| .NET, same source | 3.96 | 4.20 | 4.45 | 3.33 | 6.79 | 3.38, 3.35, 4.09, 3.98, 3.96 | 80,048 bytes |
| .NET, Native AOT | 4.22 | 5.13 | 5.56 | 3.93 | 5.83 | 4.12, 4.14, 4.34, 4.21, 4.21 | 80,048 bytes |
| .NET, idiomatic | 3.98 | 4.12 | 4.41 | 3.94 | 4.66 | 3.96, 4.00, 3.99, 4.00, 3.95 | 80,024 bytes |
| .NET, Native AOT, idiomatic | 9.64 | 10.23 | 11.34 | 9.53 | 12.56 | 9.59, 9.65, 9.68, 9.69, 9.61 | 80,024 bytes |

### Collections

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 17.97 | 20.07 | 22.54 | 16.97 | 32.18 | 18.61, 17.83, 17.77, 17.71, 18.22 | 313389 |
| Rust | 14.52 | 16.69 | 18.98 | 13.52 | 21.62 | 15.09, 14.33, 14.25, 14.53, 14.50 | 273341 |
| .NET, same source | 13.61 | 36.05 | 37.47 | 4.23 | 41.99 | 13.75, 13.30, 13.59, 13.30, 13.49 | 13,052,469 bytes |
| .NET, Native AOT | 17.89 | 32.61 | 34.41 | 5.47 | 38.32 | 16.93, 18.25, 17.89, 18.06, 18.50 | 13,052,544 bytes |

### TextJoins

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 95.72 | 98.67 | 103.35 | 93.44 | 113.90 | 96.04, 95.78, 93.79, 94.81, 97.54 | 3003001 |
| Rust | 109.38 | 112.58 | 121.31 | 107.19 | 131.15 | 109.46, 109.09, 108.17, 108.89, 110.95 | 3003753 |
| .NET, same source | 36.10 | 38.65 | 42.53 | 35.30 | 47.33 | 36.18, 35.58, 35.84, 36.74, 36.15 | 307,257,640 bytes |
| .NET, Native AOT | 60.33 | 62.78 | 67.25 | 59.13 | 75.60 | 60.31, 59.58, 60.06, 60.87, 60.28 | 307,257,640 bytes |

### TextCopies

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 57.55 | 58.82 | 63.13 | 56.59 | 67.76 | 57.35, 58.22, 58.06, 56.99, 57.32 | 2002 |
| Rust | 56.20 | 57.89 | 60.66 | 55.19 | 73.18 | 55.88, 56.87, 56.49, 55.81, 55.97 | 8002 |
| .NET, same source | 46.54 | 47.29 | 50.43 | 44.82 | 54.70 | 46.68, 46.96, 46.33, 46.52, 46.11 | 140,768 bytes |
| .NET, Native AOT | 57.59 | 59.02 | 62.05 | 56.74 | 74.04 | 58.31, 58.05, 56.90, 57.12, 57.54 | 140,768 bytes |

### TextBuilder

Milliseconds per call.

| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| SafeSharp | 15.58 | 15.95 | 16.70 | 15.00 | 20.51 | 15.67, 15.58, 15.61, 15.52, 15.49 | 20008 |
| Rust | 12.59 | 12.91 | 12.99 | 12.51 | 13.34 | 12.71, 12.88, 12.58, 12.54, 12.55 | 20007 |
| .NET, same source | 10.26 | 11.57 | 15.33 | 10.00 | 17.04 | 10.26, 10.33, 10.23, 10.42, 10.13 | 36,024,024 bytes |
| .NET, Native AOT | 17.74 | 19.84 | 20.96 | 17.25 | 23.41 | 17.75, 17.94, 17.64, 17.93, 17.48 | 36,024,024 bytes |

### Whole processes

Milliseconds from creating the process to its end, 100 runs each after one that is not counted, implementations alternating, and the largest peak working set. The .NET sizes exclude the shared runtime.

| Program | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Startup | SafeSharp | 4.57 | 5.41 | 5.68 | 3,824 KB | 105.0 KB |
| Startup | Rust | 4.28 | 4.95 | 5.24 | 3,828 KB | 117.5 KB |
| Startup | .NET | 28.59 | 30.96 | 33.65 | 20,404 KB | 2.0 KB |
| Startup | .NET, Native AOT | 8.99 | 10.60 | 10.91 | 7,896 KB | 838.5 KB |
| Allocations | SafeSharp | 11.01 | 12.18 | 12.73 | 3,872 KB | 106.0 KB |
| Allocations | Rust | 13.57 | 14.79 | 15.07 | 3,872 KB | 118.5 KB |
| Allocations | .NET | 40.61 | 43.85 | 45.20 | 37,044 KB | 2.5 KB |
| Allocations | .NET, Native AOT | 19.43 | 21.18 | 21.47 | 24,456 KB | 839.0 KB |
| Primes | SafeSharp | 5.90 | 7.14 | 7.41 | 7,284 KB | 105.5 KB |
| Primes | Rust | 5.63 | 6.39 | 6.73 | 7,636 KB | 118.5 KB |
| Primes | .NET | 31.63 | 33.47 | 35.37 | 24,560 KB | 2.5 KB |
| Primes | .NET, Native AOT | 11.11 | 12.38 | 12.78 | 11,824 KB | 839.0 KB |
| Entities | SafeSharp | 8.72 | 9.65 | 10.28 | 3,812 KB | 106.0 KB |
| Entities | Rust | 7.63 | 8.86 | 9.00 | 3,912 KB | 119.0 KB |
| Entities | .NET | 35.32 | 37.27 | 39.75 | 20,916 KB | 3.0 KB |
| Entities | .NET, Native AOT | 14.02 | 16.31 | 17.07 | 7,996 KB | 839.5 KB |
| Collections | SafeSharp | 24.93 | 27.93 | 30.24 | 12,280 KB | 110.0 KB |
| Collections | Rust | 21.41 | 24.70 | 27.16 | 12,384 KB | 125.0 KB |
| Collections | .NET | 44.80 | 48.77 | 53.95 | 35,392 KB | 3.0 KB |
| Collections | .NET, Native AOT | 19.96 | 22.71 | 24.07 | 20,400 KB | 845.5 KB |

### The JSON tool of `examples/v01`

Whole processes that read JSON from the standard input, build a tree and write it formatted. 20 runs each after one that is not counted. Every output is compared.

| Input | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 10 records, 1 KB | SafeSharp | 4.48 | 5.21 | 15.29 | 3,892 KB | 127.0 KB |
| 10 records, 1 KB | Rust | 4.42 | 5.43 | 5.77 | 3,924 KB | 154.5 KB |
| 10 records, 1 KB | .NET | 34.52 | 36.27 | 36.83 | 21,500 KB | 11.5 KB |
| 10 records, 1 KB | .NET, Native AOT | 9.52 | 10.45 | 11.00 | 8,060 KB | 930.5 KB |
| 50,000 records, 7,110 KB | SafeSharp | 278.83 | 306.59 | 313.35 | 152,160 KB | 127.0 KB |
| 50,000 records, 7,110 KB | Rust | 142.60 | 164.26 | 165.26 | 89,612 KB | 154.5 KB |
| 50,000 records, 7,110 KB | .NET | 515.78 | 547.89 | 558.06 | 169,552 KB | 11.5 KB |
| 50,000 records, 7,110 KB | .NET, Native AOT | 379.46 | 400.02 | 410.34 | 153,948 KB | 930.5 KB |

### Files

Whole processes that write files in parts of at most 64 KB, and read them again. The system keeps the files in memory. 20 runs each after one that is not counted.

| Files | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| one of 512 MB | SafeSharp | 226.37 | 257.43 | 349.68 | 4,560 KB | 116.5 KB |
| one of 512 MB | Rust | 214.63 | 294.72 | 339.94 | 4,104 KB | 149.0 KB |
| one of 512 MB | .NET | 267.84 | 283.71 | 339.58 | 25,428 KB | 3.5 KB |
| one of 512 MB | .NET, Native AOT | 237.18 | 267.65 | 303.10 | 8,356 KB | 1,100.0 KB |
| 5,000 of 4,000 bytes | SafeSharp | 2577.64 | 2676.47 | 2678.02 | 4,560 KB | 116.5 KB |
| 5,000 of 4,000 bytes | Rust | 2591.98 | 2757.43 | 2778.53 | 4,108 KB | 149.0 KB |
| 5,000 of 4,000 bytes | .NET | 786.98 | 861.81 | 881.67 | 30,856 KB | 3.5 KB |
| 5,000 of 4,000 bytes | .NET, Native AOT | 2629.08 | 2716.26 | 2719.50 | 12,420 KB | 1,100.0 KB |

### Threads

Whole processes on 4 logical processors. The amount of work does not depend on the number of threads. 20 runs each after one that is not counted.

| Work, threads | Implementation | p50 | p95 | p99 | Peak working set | File size |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| a sum in parts, 1 | SafeSharp | 113.38 | 115.99 | 118.88 | 7,700 KB | 119.0 KB |
| a sum in parts, 1 | Rust | 273.04 | 277.98 | 278.29 | 7,828 KB | 181.0 KB |
| a sum in parts, 1 | .NET | 332.51 | 338.62 | 341.11 | 26,272 KB | 6.0 KB |
| a sum in parts, 1 | .NET, Native AOT | 270.55 | 278.51 | 288.83 | 11,988 KB | 968.0 KB |
| a sum in parts, 2 | SafeSharp | 60.97 | 64.66 | 69.07 | 7,724 KB | 119.0 KB |
| a sum in parts, 2 | Rust | 139.25 | 144.24 | 144.39 | 7,832 KB | 181.0 KB |
| a sum in parts, 2 | .NET | 186.53 | 196.35 | 204.94 | 26,120 KB | 6.0 KB |
| a sum in parts, 2 | .NET, Native AOT | 141.76 | 145.18 | 148.13 | 12,000 KB | 968.0 KB |
| a sum in parts, 4 | SafeSharp | 60.49 | 61.57 | 61.91 | 7,756 KB | 119.0 KB |
| a sum in parts, 4 | Rust | 132.35 | 135.00 | 135.70 | 7,872 KB | 181.0 KB |
| a sum in parts, 4 | .NET | 188.42 | 195.92 | 202.70 | 26,104 KB | 6.0 KB |
| a sum in parts, 4 | .NET, Native AOT | 149.68 | 157.53 | 158.49 | 12,020 KB | 968.0 KB |
| a sum in parts, 8 | SafeSharp | 60.82 | 62.99 | 65.08 | 7,824 KB | 119.0 KB |
| a sum in parts, 8 | Rust | 131.91 | 142.88 | 143.01 | 7,944 KB | 181.0 KB |
| a sum in parts, 8 | .NET | 193.28 | 199.83 | 213.42 | 26,280 KB | 6.0 KB |
| a sum in parts, 8 | .NET, Native AOT | 155.74 | 172.81 | 172.92 | 12,064 KB | 968.0 KB |
| a sum in parts, 16 | SafeSharp | 60.32 | 62.34 | 62.94 | 7,956 KB | 119.0 KB |
| a sum in parts, 16 | Rust | 131.98 | 134.99 | 135.10 | 8,084 KB | 181.0 KB |
| a sum in parts, 16 | .NET | 190.50 | 204.32 | 204.43 | 26,168 KB | 6.0 KB |
| a sum in parts, 16 | .NET, Native AOT | 152.52 | 162.85 | 169.26 | 12,136 KB | 968.0 KB |
| 20,000,000 objects and arrays, 1 | SafeSharp | 538.43 | 556.37 | 557.82 | 8,568 KB | 119.0 KB |
| 20,000,000 objects and arrays, 1 | Rust | 512.63 | 519.41 | 529.44 | 8,356 KB | 181.0 KB |
| 20,000,000 objects and arrays, 1 | .NET | 111.43 | 113.73 | 116.30 | 48,644 KB | 6.0 KB |
| 20,000,000 objects and arrays, 1 | .NET, Native AOT | 86.74 | 88.46 | 90.42 | 33,360 KB | 968.0 KB |
| 20,000,000 objects and arrays, 2 | SafeSharp | 306.69 | 352.62 | 374.20 | 9,488 KB | 119.0 KB |
| 20,000,000 objects and arrays, 2 | Rust | 302.47 | 325.78 | 334.95 | 9,588 KB | 181.0 KB |
| 20,000,000 objects and arrays, 2 | .NET | 97.59 | 108.13 | 125.01 | 49,352 KB | 6.0 KB |
| 20,000,000 objects and arrays, 2 | .NET, Native AOT | 82.08 | 107.67 | 124.88 | 35,180 KB | 968.0 KB |
| 20,000,000 objects and arrays, 4 | SafeSharp | 276.57 | 286.60 | 296.61 | 10,488 KB | 119.0 KB |
| 20,000,000 objects and arrays, 4 | Rust | 259.82 | 272.87 | 277.30 | 10,768 KB | 181.0 KB |
| 20,000,000 objects and arrays, 4 | .NET | 101.49 | 109.48 | 125.85 | 49,756 KB | 6.0 KB |
| 20,000,000 objects and arrays, 4 | .NET, Native AOT | 96.38 | 104.47 | 108.63 | 41,056 KB | 968.0 KB |
| 20,000,000 objects and arrays, 8 | SafeSharp | 273.65 | 289.03 | 292.42 | 12,312 KB | 119.0 KB |
| 20,000,000 objects and arrays, 8 | Rust | 271.93 | 280.35 | 280.62 | 12,512 KB | 181.0 KB |
| 20,000,000 objects and arrays, 8 | .NET | 195.36 | 204.72 | 212.30 | 58,276 KB | 6.0 KB |
| 20,000,000 objects and arrays, 8 | .NET, Native AOT | 158.61 | 172.56 | 172.97 | 43,824 KB | 968.0 KB |
| 20,000,000 objects and arrays, 16 | SafeSharp | 327.85 | 387.43 | 407.31 | 14,268 KB | 119.0 KB |
| 20,000,000 objects and arrays, 16 | Rust | 347.45 | 439.88 | 442.34 | 14,448 KB | 181.0 KB |
| 20,000,000 objects and arrays, 16 | .NET | 257.36 | 323.03 | 330.56 | 72,380 KB | 6.0 KB |
| 20,000,000 objects and arrays, 16 | .NET, Native AOT | 177.39 | 217.53 | 221.09 | 50,724 KB | 968.0 KB |
| 8,000,000 times one lock, 1 | SafeSharp | 77.81 | 79.42 | 83.22 | 7,700 KB | 119.0 KB |
| 8,000,000 times one lock, 1 | Rust | 67.07 | 68.11 | 68.19 | 7,828 KB | 181.0 KB |
| 8,000,000 times one lock, 1 | .NET | 199.97 | 201.49 | 201.57 | 26,568 KB | 6.0 KB |
| 8,000,000 times one lock, 1 | .NET, Native AOT | 166.47 | 168.01 | 169.40 | 11,992 KB | 968.0 KB |
| 8,000,000 times one lock, 2 | SafeSharp | 95.75 | 100.90 | 105.69 | 7,720 KB | 119.0 KB |
| 8,000,000 times one lock, 2 | Rust | 189.32 | 299.96 | 304.88 | 7,828 KB | 181.0 KB |
| 8,000,000 times one lock, 2 | .NET | 432.31 | 478.16 | 517.43 | 28,340 KB | 6.0 KB |
| 8,000,000 times one lock, 2 | .NET, Native AOT | 281.18 | 290.17 | 290.24 | 12,056 KB | 968.0 KB |
| 8,000,000 times one lock, 4 | SafeSharp | 104.83 | 107.76 | 108.05 | 7,756 KB | 119.0 KB |
| 8,000,000 times one lock, 4 | Rust | 398.07 | 471.45 | 481.12 | 7,860 KB | 181.0 KB |
| 8,000,000 times one lock, 4 | .NET | 625.12 | 678.58 | 811.03 | 28,404 KB | 6.0 KB |
| 8,000,000 times one lock, 4 | .NET, Native AOT | 440.65 | 451.31 | 655.05 | 12,068 KB | 968.0 KB |
| 8,000,000 times one lock, 8 | SafeSharp | 106.96 | 108.20 | 108.66 | 7,832 KB | 119.0 KB |
| 8,000,000 times one lock, 8 | Rust | 392.58 | 478.26 | 479.79 | 7,952 KB | 181.0 KB |
| 8,000,000 times one lock, 8 | .NET | 677.97 | 730.56 | 738.94 | 28,460 KB | 6.0 KB |
| 8,000,000 times one lock, 8 | .NET, Native AOT | 485.91 | 703.03 | 710.26 | 12,112 KB | 968.0 KB |
| 8,000,000 times one lock, 16 | SafeSharp | 105.28 | 107.17 | 108.03 | 7,964 KB | 119.0 KB |
| 8,000,000 times one lock, 16 | Rust | 395.36 | 470.06 | 477.37 | 8,136 KB | 181.0 KB |
| 8,000,000 times one lock, 16 | .NET | 673.52 | 718.84 | 838.70 | 28,752 KB | 6.0 KB |
| 8,000,000 times one lock, 16 | .NET, Native AOT | 483.66 | 703.07 | 703.84 | 12,272 KB | 968.0 KB |
| 2,000,000 objects through a queue, 1 | SafeSharp | 108.71 | 110.17 | 112.07 | 7,700 KB | 119.0 KB |
| 2,000,000 objects through a queue, 1 | Rust | 124.14 | 126.90 | 129.94 | 7,828 KB | 181.0 KB |
| 2,000,000 objects through a queue, 1 | .NET | 145.89 | 149.28 | 151.47 | 47,644 KB | 6.0 KB |
| 2,000,000 objects through a queue, 1 | .NET, Native AOT | 115.11 | 116.80 | 119.51 | 32,632 KB | 968.0 KB |
| 2,000,000 objects through a queue, 2 | SafeSharp | 115.59 | 130.29 | 148.34 | 7,716 KB | 119.0 KB |
| 2,000,000 objects through a queue, 2 | Rust | 221.45 | 289.26 | 292.18 | 7,840 KB | 181.0 KB |
| 2,000,000 objects through a queue, 2 | .NET | 231.63 | 240.09 | 240.25 | 48,428 KB | 6.0 KB |
| 2,000,000 objects through a queue, 2 | .NET, Native AOT | 154.61 | 158.77 | 159.94 | 32,684 KB | 968.0 KB |
| 2,000,000 objects through a queue, 4 | SafeSharp | 149.91 | 153.72 | 156.87 | 7,756 KB | 119.0 KB |
| 2,000,000 objects through a queue, 4 | Rust | 347.14 | 364.61 | 365.66 | 7,864 KB | 181.0 KB |
| 2,000,000 objects through a queue, 4 | .NET | 387.37 | 413.68 | 478.78 | 48,776 KB | 6.0 KB |
| 2,000,000 objects through a queue, 4 | .NET, Native AOT | 228.52 | 232.65 | 328.02 | 32,700 KB | 968.0 KB |
| 2,000,000 objects through a queue, 8 | SafeSharp | 151.26 | 157.99 | 158.18 | 7,820 KB | 119.0 KB |
| 2,000,000 objects through a queue, 8 | Rust | 361.03 | 386.57 | 389.19 | 7,960 KB | 181.0 KB |
| 2,000,000 objects through a queue, 8 | .NET | 434.14 | 489.57 | 495.84 | 48,628 KB | 6.0 KB |
| 2,000,000 objects through a queue, 8 | .NET, Native AOT | 227.78 | 230.89 | 305.32 | 32,720 KB | 968.0 KB |
| 2,000,000 objects through a queue, 16 | SafeSharp | 155.43 | 161.09 | 167.76 | 7,952 KB | 119.0 KB |
| 2,000,000 objects through a queue, 16 | Rust | 376.11 | 388.25 | 388.49 | 8,152 KB | 181.0 KB |
| 2,000,000 objects through a queue, 16 | .NET | 426.15 | 465.18 | 498.32 | 48,684 KB | 6.0 KB |
| 2,000,000 objects through a queue, 16 | .NET, Native AOT | 229.34 | 242.73 | 311.24 | 32,864 KB | 968.0 KB |
| 200,000 handovers, 1 | SafeSharp | 7.66 | 8.71 | 8.99 | 7,700 KB | 119.0 KB |
| 200,000 handovers, 1 | Rust | 8.47 | 9.19 | 9.28 | 7,828 KB | 181.0 KB |
| 200,000 handovers, 1 | .NET | 41.46 | 44.00 | 46.49 | 26,940 KB | 6.0 KB |
| 200,000 handovers, 1 | .NET, Native AOT | 14.58 | 15.81 | 16.36 | 11,988 KB | 968.0 KB |
| 200,000 handovers, 2 | SafeSharp | 73.55 | 74.89 | 76.00 | 7,724 KB | 119.0 KB |
| 200,000 handovers, 2 | Rust | 73.06 | 76.79 | 79.46 | 7,852 KB | 181.0 KB |
| 200,000 handovers, 2 | .NET | 521.14 | 616.78 | 618.86 | 28,440 KB | 6.0 KB |
| 200,000 handovers, 2 | .NET, Native AOT | 492.60 | 595.49 | 658.48 | 12,044 KB | 968.0 KB |
| 200,000 handovers, 4 | SafeSharp | 100.77 | 132.27 | 154.66 | 7,756 KB | 119.0 KB |
| 200,000 handovers, 4 | Rust | 83.92 | 91.28 | 99.90 | 7,892 KB | 181.0 KB |
| 200,000 handovers, 4 | .NET | 948.28 | 969.20 | 992.98 | 28,584 KB | 6.0 KB |
| 200,000 handovers, 4 | .NET, Native AOT | 890.36 | 909.06 | 909.69 | 12,068 KB | 968.0 KB |
| 200,000 handovers, 8 | SafeSharp | 659.88 | 696.57 | 721.27 | 7,820 KB | 119.0 KB |
| 200,000 handovers, 8 | Rust | 378.35 | 388.47 | 418.14 | 7,960 KB | 181.0 KB |
| 200,000 handovers, 8 | .NET | 1411.37 | 1463.26 | 1465.57 | 28,660 KB | 6.0 KB |
| 200,000 handovers, 8 | .NET, Native AOT | 1396.71 | 1493.60 | 1578.56 | 12,108 KB | 968.0 KB |
| 200,000 handovers, 16 | SafeSharp | 2310.09 | 2359.67 | 2372.13 | 7,956 KB | 119.0 KB |
| 200,000 handovers, 16 | Rust | 1683.10 | 1707.34 | 1716.48 | 8,120 KB | 181.0 KB |
| 200,000 handovers, 16 | .NET | 3144.53 | 3170.99 | 3211.40 | 29,868 KB | 6.0 KB |
| 200,000 handovers, 16 | .NET, Native AOT | 3141.94 | 3195.48 | 3212.75 | 12,300 KB | 968.0 KB |

### The API of `examples/v02`

Client and server run on this computer, without a network. The servers have the logical processors 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, the client 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, on other cores. The client checks every answer. ASP.NET Core writes the same JSON with more spaces, so its answers are longer. Each server is a new process for each number of connections, and has as many threads as there are connections. With 64 connections and more, a second table has 16 that make the load, while each of the others sends a request every 2 seconds that does not count. Latencies are in milliseconds, from the time when a request should have been sent. The rates are half of what the slowest server and 70% of what the fastest one reached. 2 seconds without counting come before each measurement of at least 10 seconds.

#### GET /health, 1 connection

| Server | Most per second | At 19,000: p50 | p95 | p99 | p99.9 | Maximum | At 31,200: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 42,846 | 0.022 | 0.049 | 0.087 | 1.425 | 3.146 | 0.022 | 0.094 | 0.259 | 4.819 | 5.328 |
| Rust, standard library | 43,756 | 0.022 | 0.045 | 0.079 | 0.119 | 0.376 | 0.022 | 0.087 | 0.260 | 3.234 | 4.140 |
| .NET, same source, workstation GC | 43,923 | 0.022 | 0.047 | 0.082 | 1.129 | 4.246 | 0.022 | 0.180 | 9.657 | 13.349 | 13.522 |
| .NET, same source, server GC | 44,626 | 0.022 | 0.044 | 0.083 | 0.304 | 3.136 | 0.022 | 0.094 | 0.549 | 3.125 | 3.600 |
| .NET, Native AOT, same source | 42,879 | 0.023 | 0.047 | 0.086 | 0.202 | 3.370 | 0.022 | 0.096 | 0.431 | 2.661 | 3.027 |
| ASP.NET Core, workstation GC | 40,380 | 0.026 | 0.057 | 0.160 | 12.816 | 17.291 | 0.024 | 0.139 | 5.077 | 13.739 | 15.378 |
| ASP.NET Core, server GC | 38,021 | 0.025 | 0.050 | 0.119 | 0.407 | 1.291 | 0.024 | 0.084 | 1.501 | 5.956 | 6.611 |

#### GET /items/7, 1 connection

| Server | Most per second | At 19,500: p50 | p95 | p99 | p99.9 | Maximum | At 30,600: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 42,749 | 0.022 | 0.045 | 0.083 | 0.137 | 2.470 | 0.022 | 0.100 | 0.903 | 3.964 | 4.508 |
| Rust, standard library | 43,141 | 0.022 | 0.043 | 0.080 | 0.117 | 0.469 | 0.021 | 0.085 | 0.303 | 1.386 | 3.283 |
| .NET, same source, workstation GC | 43,757 | 0.022 | 0.045 | 0.085 | 0.573 | 3.086 | 0.022 | 0.086 | 0.229 | 2.602 | 3.004 |
| .NET, same source, server GC | 43,257 | 0.022 | 0.045 | 0.087 | 0.256 | 0.683 | 0.022 | 0.099 | 0.418 | 2.695 | 3.635 |
| .NET, Native AOT, same source | 41,490 | 0.023 | 0.051 | 0.091 | 2.935 | 4.306 | 0.023 | 0.159 | 1.583 | 4.459 | 4.736 |
| ASP.NET Core, workstation GC | 39,288 | 0.025 | 0.052 | 0.125 | 0.352 | 1.559 | 0.024 | 0.101 | 5.048 | 9.699 | 10.223 |
| ASP.NET Core, server GC | 39,110 | 0.025 | 0.052 | 0.129 | 0.547 | 1.338 | 0.024 | 3.274 | 40.114 | 46.271 | 46.914 |

#### PUT /items/8, 1 connection

| Server | Most per second | At 17,700: p50 | p95 | p99 | p99.9 | Maximum | At 28,200: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 36,806 | 0.026 | 0.064 | 0.108 | 0.177 | 1.132 | 0.025 | 0.268 | 8.037 | 13.975 | 14.186 |
| Rust, standard library | 39,453 | 0.024 | 0.059 | 0.104 | 1.367 | 3.372 | 0.024 | 0.117 | 0.473 | 2.363 | 2.533 |
| .NET, same source, workstation GC | 40,146 | 0.023 | 0.053 | 0.099 | 0.495 | 2.697 | 0.023 | 0.123 | 1.046 | 2.373 | 3.016 |
| .NET, same source, server GC | 40,402 | 0.023 | 0.069 | 0.174 | 1.109 | 3.328 | 0.024 | 2.485 | 18.635 | 21.991 | 22.208 |
| .NET, Native AOT, same source | 36,546 | 0.025 | 0.062 | 0.109 | 0.214 | 0.706 | 0.025 | 0.256 | 6.133 | 9.173 | 9.625 |
| ASP.NET Core, workstation GC | 36,508 | 0.027 | 0.072 | 0.159 | 1.304 | 1.927 | 0.025 | 0.095 | 0.766 | 2.203 | 3.303 |
| ASP.NET Core, server GC | 35,435 | 0.028 | 0.088 | 0.317 | 2.528 | 3.568 | 0.026 | 0.230 | 1.484 | 3.796 | 4.505 |

#### POST /format, 10 KB, 1 connection

| Server | Most per second | At 1,900: p50 | p95 | p99 | p99.9 | Maximum | At 7,900: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 3,898 | 0.245 | 0.669 | 0.790 | 0.952 | 3.264 | too slow | | | | |
| Rust, standard library | 7,060 | 0.147 | 0.370 | 0.413 | 0.477 | 2.142 | too slow | | | | |
| .NET, same source, workstation GC | 8,204 | 0.126 | 0.325 | 0.520 | 0.897 | 3.336 | 6.940 | 44.376 | 52.013 | 53.926 | 54.993 |
| .NET, same source, server GC | 6,288 | 0.141 | 2.227 | 31.875 | 49.266 | 60.308 | too slow | | | | |
| .NET, Native AOT, same source | 4,697 | 0.205 | 0.532 | 0.669 | 1.042 | 3.706 | too slow | | | | |
| ASP.NET Core, workstation GC | 11,325 | 0.111 | 0.248 | 0.304 | 0.915 | 3.340 | 0.078 | 0.274 | 0.441 | 1.402 | 2.110 |
| ASP.NET Core, server GC | 9,916 | 0.111 | 0.277 | 0.509 | 0.909 | 3.131 | 0.082 | 0.388 | 0.766 | 2.508 | 3.657 |

#### Start and memory, 1 connection

The time from creating the process to the first answer, once, and the memory of the process after all loads above.

| Request | Server | First answer | Largest working set | Working set at the end |
| --- | --- | ---: | ---: | ---: |
| GET /health | SafeSharp | 36.7 ms | 5,288 KB | 5,248 KB |
| GET /health | Rust, standard library | 34.0 ms | 5,100 KB | 5,052 KB |
| GET /health | .NET, same source, workstation GC | 57.0 ms | 45,108 KB | 44,992 KB |
| GET /health | .NET, same source, server GC | 64.1 ms | 31,912 KB | 31,868 KB |
| GET /health | .NET, Native AOT, same source | 36.5 ms | 25,648 KB | 25,648 KB |
| GET /health | ASP.NET Core, workstation GC | 148.9 ms | 71,652 KB | 64,204 KB |
| GET /health | ASP.NET Core, server GC | 142.7 ms | 59,820 KB | 52,892 KB |
| GET /items/7 | SafeSharp | 8.3 ms | 4,788 KB | 4,760 KB |
| GET /items/7 | Rust, standard library | 6.6 ms | 4,604 KB | 4,560 KB |
| GET /items/7 | .NET, same source, workstation GC | 38.3 ms | 44,668 KB | 44,616 KB |
| GET /items/7 | .NET, same source, server GC | 41.7 ms | 31,860 KB | 31,816 KB |
| GET /items/7 | .NET, Native AOT, same source | 10.0 ms | 24,956 KB | 24,956 KB |
| GET /items/7 | ASP.NET Core, workstation GC | 128.9 ms | 71,292 KB | 64,512 KB |
| GET /items/7 | ASP.NET Core, server GC | 126.2 ms | 59,300 KB | 52,772 KB |
| PUT /items/8 | SafeSharp | 7.3 ms | 4,812 KB | 4,780 KB |
| PUT /items/8 | Rust, standard library | 6.2 ms | 4,608 KB | 4,564 KB |
| PUT /items/8 | .NET, same source, workstation GC | 38.4 ms | 45,024 KB | 44,220 KB |
| PUT /items/8 | .NET, same source, server GC | 39.7 ms | 33,028 KB | 32,984 KB |
| PUT /items/8 | .NET, Native AOT, same source | 11.8 ms | 25,164 KB | 25,164 KB |
| PUT /items/8 | ASP.NET Core, workstation GC | 126.1 ms | 72,616 KB | 65,780 KB |
| PUT /items/8 | ASP.NET Core, server GC | 136.9 ms | 60,708 KB | 54,092 KB |
| POST /format, 10 KB | SafeSharp | 7.9 ms | 5,420 KB | 5,368 KB |
| POST /format, 10 KB | Rust, standard library | 6.5 ms | 5,268 KB | 5,128 KB |
| POST /format, 10 KB | .NET, same source, workstation GC | 39.8 ms | 46,268 KB | 42,744 KB |
| POST /format, 10 KB | .NET, same source, server GC | 40.2 ms | 60,528 KB | 50,888 KB |
| POST /format, 10 KB | .NET, Native AOT, same source | 11.0 ms | 25,532 KB | 25,532 KB |
| POST /format, 10 KB | ASP.NET Core, workstation GC | 127.2 ms | 73,712 KB | 69,284 KB |
| POST /format, 10 KB | ASP.NET Core, server GC | 130.5 ms | 69,308 KB | 58,304 KB |

#### GET /health, 16 connections

| Server | Most per second | At 59,000: p50 | p95 | p99 | p99.9 | Maximum | At 85,700: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 119,157 | 0.024 | 0.051 | 0.066 | 0.407 | 3.859 | 0.024 | 0.044 | 0.089 | 1.424 | 4.590 |
| Rust, standard library | 118,119 | 0.024 | 0.050 | 0.065 | 0.292 | 3.481 | 0.024 | 0.045 | 0.160 | 1.248 | 3.258 |
| .NET, same source, workstation GC | 119,480 | 0.024 | 0.051 | 0.084 | 0.344 | 2.576 | 0.024 | 0.045 | 0.098 | 0.745 | 1.765 |
| .NET, same source, server GC | 118,423 | 0.024 | 0.051 | 0.100 | 0.485 | 3.203 | 0.023 | 0.046 | 0.275 | 1.189 | 3.324 |
| .NET, Native AOT, same source | 119,902 | 0.024 | 0.052 | 0.086 | 0.722 | 3.319 | 0.024 | 0.045 | 0.095 | 1.046 | 3.499 |
| ASP.NET Core, workstation GC | 122,476 | 0.028 | 0.051 | 0.062 | 1.405 | 3.796 | 0.041 | 0.045 | 0.199 | 1.442 | 2.063 |
| ASP.NET Core, server GC | 122,509 | 0.027 | 0.051 | 0.069 | 1.382 | 3.517 | 0.041 | 0.067 | 0.782 | 2.545 | 3.442 |

#### GET /items/7, 16 connections

| Server | Most per second | At 59,600: p50 | p95 | p99 | p99.9 | Maximum | At 85,200: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 121,150 | 0.024 | 0.052 | 0.085 | 0.769 | 3.042 | 0.024 | 0.044 | 0.090 | 1.602 | 3.807 |
| Rust, standard library | 120,742 | 0.024 | 0.051 | 0.065 | 0.291 | 2.183 | 0.024 | 0.044 | 0.089 | 0.845 | 2.730 |
| .NET, same source, workstation GC | 119,929 | 0.024 | 0.051 | 0.083 | 0.518 | 3.534 | 0.024 | 0.045 | 0.093 | 2.457 | 10.419 |
| .NET, same source, server GC | 119,345 | 0.024 | 0.052 | 0.186 | 0.517 | 3.438 | 0.024 | 0.064 | 0.348 | 2.372 | 5.623 |
| .NET, Native AOT, same source | 120,558 | 0.025 | 0.051 | 0.084 | 0.224 | 1.510 | 0.038 | 0.045 | 0.090 | 0.631 | 3.364 |
| ASP.NET Core, workstation GC | 121,759 | 0.028 | 0.051 | 0.060 | 0.965 | 1.864 | 0.041 | 0.046 | 0.276 | 2.009 | 3.875 |
| ASP.NET Core, server GC | 121,698 | 0.028 | 0.051 | 0.246 | 1.595 | 4.977 | 0.042 | 0.066 | 0.488 | 2.150 | 4.562 |

#### PUT /items/8, 16 connections

| Server | Most per second | At 59,900: p50 | p95 | p99 | p99.9 | Maximum | At 86,900: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 124,251 | 0.029 | 0.053 | 0.086 | 0.155 | 2.056 | 0.041 | 0.065 | 0.170 | 1.312 | 3.610 |
| Rust, standard library | 122,058 | 0.026 | 0.051 | 0.066 | 0.163 | 1.289 | 0.040 | 0.045 | 0.091 | 1.399 | 4.774 |
| .NET, same source, workstation GC | 121,425 | 0.026 | 0.052 | 0.095 | 0.564 | 3.440 | 0.038 | 0.060 | 0.184 | 0.949 | 2.825 |
| .NET, same source, server GC | 119,864 | 0.025 | 0.066 | 0.394 | 1.242 | 3.840 | 0.039 | 0.238 | 0.494 | 1.780 | 16.017 |
| .NET, Native AOT, same source | 120,635 | 0.027 | 0.053 | 0.099 | 0.886 | 4.185 | 0.040 | 0.063 | 0.159 | 1.382 | 3.244 |
| ASP.NET Core, workstation GC | 121,927 | 0.029 | 0.051 | 0.084 | 1.285 | 3.370 | 0.041 | 0.067 | 0.538 | 2.061 | 3.608 |
| ASP.NET Core, server GC | 121,293 | 0.029 | 0.052 | 0.257 | 1.325 | 3.916 | 0.041 | 0.218 | 0.513 | 1.573 | 3.674 |

#### POST /format, 10 KB, 16 connections

| Server | Most per second | At 7,900: p50 | p95 | p99 | p99.9 | Maximum | At 50,500: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 34,710 | 0.255 | 0.651 | 0.847 | 1.172 | 4.924 | too slow | | | | |
| Rust, standard library | 72,256 | 0.141 | 0.353 | 0.453 | 0.588 | 4.049 | 0.179 | 0.391 | 0.565 | 1.073 | 2.112 |
| .NET, same source, workstation GC | 25,286 | 0.123 | 0.564 | 0.909 | 1.597 | 6.043 | too slow | | | | |
| .NET, same source, server GC | 42,308 | 0.114 | 1.094 | 36.550 | 49.440 | 55.102 | too slow | | | | |
| .NET, Native AOT, same source | 15,933 | 0.204 | 0.865 | 1.157 | 1.728 | 2.528 | too slow | | | | |
| ASP.NET Core, workstation GC | 61,999 | 0.091 | 0.169 | 0.332 | 0.949 | 3.907 | 0.105 | 0.635 | 5.572 | 9.739 | 12.353 |
| ASP.NET Core, server GC | 52,811 | 0.093 | 0.243 | 20.731 | 50.387 | 58.775 | 0.103 | 17.810 | 38.853 | 48.806 | 51.815 |

#### Start and memory, 16 connections

The time from creating the process to the first answer, once, and the memory of the process after all loads above.

| Request | Server | First answer | Largest working set | Working set at the end |
| --- | --- | ---: | ---: | ---: |
| GET /health | SafeSharp | 6.5 ms | 5,360 KB | 5,220 KB |
| GET /health | Rust, standard library | 5.7 ms | 5,120 KB | 4,968 KB |
| GET /health | .NET, same source, workstation GC | 37.5 ms | 50,852 KB | 47,184 KB |
| GET /health | .NET, same source, server GC | 41.4 ms | 34,876 KB | 31,284 KB |
| GET /health | .NET, Native AOT, same source | 11.0 ms | 30,440 KB | 30,440 KB |
| GET /health | ASP.NET Core, workstation GC | 129.0 ms | 73,684 KB | 67,028 KB |
| GET /health | ASP.NET Core, server GC | 135.0 ms | 61,120 KB | 55,280 KB |
| GET /items/7 | SafeSharp | 7.8 ms | 5,368 KB | 5,232 KB |
| GET /items/7 | Rust, standard library | 6.9 ms | 5,172 KB | 5,032 KB |
| GET /items/7 | .NET, same source, workstation GC | 45.9 ms | 51,360 KB | 47,748 KB |
| GET /items/7 | .NET, same source, server GC | 70.1 ms | 35,020 KB | 32,236 KB |
| GET /items/7 | .NET, Native AOT, same source | 12.5 ms | 30,736 KB | 30,736 KB |
| GET /items/7 | ASP.NET Core, workstation GC | 149.2 ms | 73,840 KB | 67,412 KB |
| GET /items/7 | ASP.NET Core, server GC | 130.7 ms | 60,908 KB | 55,624 KB |
| PUT /items/8 | SafeSharp | 7.4 ms | 5,708 KB | 5,708 KB |
| PUT /items/8 | Rust, standard library | 5.4 ms | 5,508 KB | 5,508 KB |
| PUT /items/8 | .NET, same source, workstation GC | 39.6 ms | 52,260 KB | 48,648 KB |
| PUT /items/8 | .NET, same source, server GC | 40.2 ms | 40,888 KB | 36,504 KB |
| PUT /items/8 | .NET, Native AOT, same source | 10.4 ms | 31,208 KB | 31,208 KB |
| PUT /items/8 | ASP.NET Core, workstation GC | 131.3 ms | 74,432 KB | 68,744 KB |
| PUT /items/8 | ASP.NET Core, server GC | 131.4 ms | 62,108 KB | 56,820 KB |
| POST /format, 10 KB | SafeSharp | 8.8 ms | 14,356 KB | 10,212 KB |
| POST /format, 10 KB | Rust, standard library | 6.8 ms | 11,680 KB | 6,616 KB |
| POST /format, 10 KB | .NET, same source, workstation GC | 42.0 ms | 55,816 KB | 52,512 KB |
| POST /format, 10 KB | .NET, same source, server GC | 43.6 ms | 69,660 KB | 65,944 KB |
| POST /format, 10 KB | .NET, Native AOT, same source | 11.8 ms | 34,136 KB | 33,980 KB |
| POST /format, 10 KB | ASP.NET Core, workstation GC | 125.3 ms | 82,336 KB | 76,544 KB |
| POST /format, 10 KB | ASP.NET Core, server GC | 159.8 ms | 110,776 KB | 97,460 KB |
