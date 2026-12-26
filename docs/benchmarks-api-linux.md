# The API on Linux, all measurements of 2026-12-26
Measured with the compiler of 1740a15 on a shared cloud VM, not on a quiet computer. The versions, the method and what the numbers mean are in [benchmarks.md](benchmarks.md).

### The API of `examples/v02`

Client and server run on this computer, without a network. The servers have the logical processors 0, 1, the client 2, 3, on other cores. The client checks every answer. ASP.NET Core writes the same JSON with more spaces, so its answers are longer. Each server is a new process for each number of connections, and has as many threads as there are connections. With 64 connections and more, a second table has 16 that make the load, while each of the others sends a request every 2 seconds that does not count. Latencies are in milliseconds, from the time when a request should have been sent. The rates are half of what the slowest server and 70% of what the fastest one reached. 2 seconds without counting come before each measurement of at least 5 seconds.

#### GET /health, 1 connection

| Server | Most per second | At 16,900: p50 | p95 | p99 | p99.9 | Maximum | At 41,200: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 57,043 | 0.018 | 0.025 | 0.036 | 0.052 | 0.590 | 0.017 | 0.032 | 0.039 | 0.181 | 0.413 |
| Rust, standard library | 58,868 | 0.017 | 0.024 | 0.035 | 0.050 | 0.285 | 0.017 | 0.031 | 0.037 | 0.089 | 0.335 |
| .NET, same source, workstation GC | 38,134 | 0.057 | 0.124 | 0.184 | 1.255 | 3.487 | too slow | | | | |
| .NET, same source, server GC | 35,240 | 0.032 | 0.094 | 0.324 | 1.212 | 2.054 | too slow | | | | |
| .NET, Native AOT, same source | 35,651 | 0.031 | 0.081 | 0.104 | 0.446 | 1.128 | too slow | | | | |
| ASP.NET Core, workstation GC | 36,923 | 0.033 | 0.051 | 0.065 | 0.137 | 1.389 | too slow | | | | |
| ASP.NET Core, server GC | 33,878 | 0.034 | 0.051 | 0.065 | 3.348 | 5.940 | too slow | | | | |

#### GET /items/7, 1 connection

| Server | Most per second | At 16,300: p50 | p95 | p99 | p99.9 | Maximum | At 38,000: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 52,873 | 0.018 | 0.025 | 0.037 | 0.059 | 0.278 | 0.018 | 0.031 | 0.045 | 0.218 | 0.563 |
| Rust, standard library | 54,363 | 0.018 | 0.025 | 0.038 | 0.086 | 0.355 | 0.017 | 0.031 | 0.045 | 0.205 | 0.630 |
| .NET, same source, workstation GC | 34,542 | 0.035 | 0.215 | 0.553 | 5.071 | 5.780 | too slow | | | | |
| .NET, same source, server GC | 34,014 | 0.057 | 0.180 | 0.493 | 1.185 | 1.861 | too slow | | | | |
| .NET, Native AOT, same source | 35,938 | 0.032 | 0.088 | 0.163 | 0.607 | 1.193 | too slow | | | | |
| ASP.NET Core, workstation GC | 34,387 | 0.035 | 0.052 | 0.068 | 0.137 | 0.475 | too slow | | | | |
| ASP.NET Core, server GC | 32,710 | 0.034 | 0.063 | 0.085 | 0.339 | 0.651 | too slow | | | | |

#### PUT /items/8, 1 connection

| Server | Most per second | At 13,900: p50 | p95 | p99 | p99.9 | Maximum | At 32,200: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 40,362 | 0.023 | 0.031 | 0.042 | 0.134 | 3.103 | 0.023 | 0.037 | 0.045 | 0.120 | 0.336 |
| Rust, standard library | 46,065 | 0.020 | 0.027 | 0.037 | 0.049 | 0.290 | 0.020 | 0.029 | 0.038 | 0.062 | 0.328 |
| .NET, same source, workstation GC | 31,887 | 0.035 | 0.091 | 0.119 | 2.435 | 4.266 | too slow | | | | |
| .NET, same source, server GC | 27,934 | 0.035 | 0.096 | 0.203 | 0.303 | 0.438 | too slow | | | | |
| .NET, Native AOT, same source | 29,492 | 0.036 | 0.065 | 0.096 | 1.691 | 2.821 | too slow | | | | |
| ASP.NET Core, workstation GC | 27,884 | 0.040 | 0.066 | 0.093 | 0.610 | 3.429 | too slow | | | | |
| ASP.NET Core, server GC | 28,911 | 0.040 | 0.069 | 0.107 | 0.624 | 3.889 | too slow | | | | |

#### POST /format, 10 KB, 1 connection

| Server | Most per second | At 1,500: p50 | p95 | p99 | p99.9 | Maximum | At 4,500: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 3,006 | 0.340 | 0.427 | 0.511 | 0.625 | 1.964 | too slow | | | | |
| Rust, standard library | 6,494 | 0.190 | 0.210 | 0.243 | 0.350 | 2.544 | 0.153 | 0.184 | 0.204 | 1.706 | 4.529 |
| .NET, same source, workstation GC | 4,930 | 0.218 | 0.299 | 0.367 | 1.629 | 40.342 | 0.191 | 0.229 | 0.752 | 1.028 | 3.212 |
| .NET, same source, server GC | 5,350 | 0.191 | 0.373 | 0.453 | 0.561 | 2.212 | 0.171 | 0.291 | 0.360 | 24.485 | 27.219 |
| .NET, Native AOT, same source | 3,513 | 0.283 | 0.400 | 0.518 | 30.391 | 69.663 | too slow | | | | |
| ASP.NET Core, workstation GC | 6,559 | 0.145 | 0.243 | 0.307 | 0.544 | 8.219 | 0.122 | 0.151 | 0.174 | 0.378 | 0.759 |
| ASP.NET Core, server GC | 6,530 | 0.153 | 0.254 | 0.455 | 0.819 | 3.007 | 0.122 | 0.168 | 0.513 | 0.642 | 1.140 |

#### Start and memory, 1 connection

The time from creating the process to the first answer, once, and the memory of the process after all loads above.

| Request | Server | First answer | Largest working set | Working set at the end |
| --- | --- | ---: | ---: | ---: |
| GET /health | SafeSharp | 2.6 ms | 1,780 KB | 1,780 KB |
| GET /health | Rust, standard library | 1.3 ms | 2,348 KB | 2,348 KB |
| GET /health | .NET, same source, workstation GC | 25.2 ms | 281,612 KB | 281,228 KB |
| GET /health | .NET, same source, server GC | 25.1 ms | 38,836 KB | 38,436 KB |
| GET /health | .NET, Native AOT, same source | 2.2 ms | 250,772 KB | 250,772 KB |
| GET /health | ASP.NET Core, workstation GC | 174.3 ms | 156,460 KB | 156,460 KB |
| GET /health | ASP.NET Core, server GC | 155.9 ms | 79,452 KB | 79,452 KB |
| GET /items/7 | SafeSharp | 1.3 ms | 1,788 KB | 1,788 KB |
| GET /items/7 | Rust, standard library | 1.3 ms | 2,396 KB | 2,396 KB |
| GET /items/7 | .NET, same source, workstation GC | 25.9 ms | 284,072 KB | 280,880 KB |
| GET /items/7 | .NET, same source, server GC | 26.1 ms | 40,548 KB | 38,144 KB |
| GET /items/7 | .NET, Native AOT, same source | 2.3 ms | 250,700 KB | 250,700 KB |
| GET /items/7 | ASP.NET Core, workstation GC | 197.2 ms | 242,568 KB | 242,568 KB |
| GET /items/7 | ASP.NET Core, server GC | 181.5 ms | 78,464 KB | 78,464 KB |
| PUT /items/8 | SafeSharp | 1.2 ms | 1,800 KB | 1,800 KB |
| PUT /items/8 | Rust, standard library | 1.3 ms | 2,364 KB | 2,364 KB |
| PUT /items/8 | .NET, same source, workstation GC | 25.2 ms | 281,800 KB | 281,436 KB |
| PUT /items/8 | .NET, same source, server GC | 24.8 ms | 40,564 KB | 38,872 KB |
| PUT /items/8 | .NET, Native AOT, same source | 2.1 ms | 250,804 KB | 250,804 KB |
| PUT /items/8 | ASP.NET Core, workstation GC | 171.1 ms | 322,332 KB | 322,332 KB |
| PUT /items/8 | ASP.NET Core, server GC | 175.5 ms | 81,708 KB | 81,708 KB |
| POST /format, 10 KB | SafeSharp | 1.3 ms | 2,080 KB | 2,080 KB |
| POST /format, 10 KB | Rust, standard library | 1.3 ms | 2,540 KB | 2,540 KB |
| POST /format, 10 KB | .NET, same source, workstation GC | 25.3 ms | 284,276 KB | 284,152 KB |
| POST /format, 10 KB | .NET, same source, server GC | 25.2 ms | 41,852 KB | 40,696 KB |
| POST /format, 10 KB | .NET, Native AOT, same source | 2.2 ms | 251,472 KB | 251,472 KB |
| POST /format, 10 KB | ASP.NET Core, workstation GC | 172.0 ms | 325,040 KB | 325,040 KB |
| POST /format, 10 KB | ASP.NET Core, server GC | 176.6 ms | 94,416 KB | 90,908 KB |

#### GET /health, 16 connections

| Server | Most per second | At 61,600: p50 | p95 | p99 | p99.9 | Maximum | At 256,400: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 366,309 | 0.018 | 0.025 | 0.034 | 0.187 | 2.195 | 0.030 | 0.070 | 0.158 | 2.021 | 4.126 |
| Rust, standard library | 327,969 | 0.018 | 0.028 | 0.044 | 0.268 | 2.514 | 0.030 | 0.081 | 0.826 | 2.365 | 4.499 |
| .NET, same source, workstation GC | 123,336 | 0.045 | 0.104 | 0.628 | 3.815 | 9.064 | too slow | | | | |
| .NET, same source, server GC | 125,133 | 0.056 | 0.146 | 0.686 | 2.483 | 5.278 | too slow | | | | |
| .NET, Native AOT, same source | 137,794 | 0.045 | 0.095 | 0.611 | 4.024 | 19.238 | too slow | | | | |
| ASP.NET Core, workstation GC | 140,090 | 0.025 | 0.115 | 0.468 | 3.811 | 7.651 | too slow | | | | |
| ASP.NET Core, server GC | 135,410 | 0.025 | 0.147 | 2.435 | 8.750 | 15.091 | too slow | | | | |

#### GET /items/7, 16 connections

| Server | Most per second | At 59,100: p50 | p95 | p99 | p99.9 | Maximum | At 240,500: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 314,073 | 0.019 | 0.026 | 0.036 | 0.148 | 2.488 | 0.032 | 223.213 | 267.962 | 277.906 | 281.622 |
| Rust, standard library | 343,653 | 0.018 | 0.027 | 0.035 | 0.153 | 2.264 | 0.024 | 0.067 | 0.160 | 2.064 | 3.298 |
| .NET, same source, workstation GC | 122,207 | 0.047 | 0.097 | 0.419 | 3.105 | 13.755 | too slow | | | | |
| .NET, same source, server GC | 118,281 | 0.051 | 0.269 | 0.898 | 2.248 | 8.521 | too slow | | | | |
| .NET, Native AOT, same source | 135,920 | 0.043 | 0.094 | 0.385 | 6.896 | 24.259 | too slow | | | | |
| ASP.NET Core, workstation GC | 143,957 | 0.025 | 0.098 | 0.548 | 3.185 | 9.735 | too slow | | | | |
| ASP.NET Core, server GC | 132,649 | 0.025 | 0.130 | 1.270 | 8.238 | 16.044 | too slow | | | | |

#### PUT /items/8, 16 connections

| Server | Most per second | At 39,100: p50 | p95 | p99 | p99.9 | Maximum | At 184,400: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 132,952 | 0.034 | 0.049 | 0.063 | 0.110 | 2.080 | too slow | | | | |
| Rust, standard library | 263,497 | 0.022 | 0.032 | 0.041 | 0.083 | 2.196 | 0.022 | 0.042 | 0.076 | 2.094 | 3.428 |
| .NET, same source, workstation GC | 110,770 | 0.043 | 0.087 | 0.362 | 2.057 | 5.997 | too slow | | | | |
| .NET, same source, server GC | 100,571 | 0.045 | 0.315 | 0.884 | 2.203 | 5.268 | too slow | | | | |
| .NET, Native AOT, same source | 114,884 | 0.044 | 0.110 | 0.678 | 1.769 | 3.778 | too slow | | | | |
| ASP.NET Core, workstation GC | 84,931 | 0.038 | 0.136 | 0.436 | 1.912 | 3.921 | too slow | | | | |
| ASP.NET Core, server GC | 78,307 | 0.037 | 0.216 | 0.570 | 1.747 | 3.476 | too slow | | | | |

#### POST /format, 10 KB, 16 connections

| Server | Most per second | At 3,100: p50 | p95 | p99 | p99.9 | Maximum | At 10,100: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 6,258 | 0.519 | 0.569 | 0.779 | 2.143 | 7.010 | too slow | | | | |
| Rust, standard library | 14,431 | 0.204 | 0.231 | 0.270 | 0.549 | 2.470 | 0.157 | 0.325 | 0.441 | 2.021 | 4.315 |
| .NET, same source, workstation GC | 8,097 | 0.312 | 0.490 | 0.859 | 2.542 | 25.549 | too slow | | | | |
| .NET, same source, server GC | 6,534 | 0.275 | 0.944 | 1.458 | 2.859 | 6.814 | too slow | | | | |
| .NET, Native AOT, same source | 6,727 | 0.360 | 0.555 | 1.440 | 56.048 | 75.246 | too slow | | | | |
| ASP.NET Core, workstation GC | 8,495 | 0.188 | 0.237 | 0.298 | 1.490 | 4.217 | too slow | | | | |
| ASP.NET Core, server GC | 6,410 | 0.187 | 0.256 | 0.837 | 1.643 | 6.115 | too slow | | | | |

#### Start and memory, 16 connections

The time from creating the process to the first answer, once, and the memory of the process after all loads above.

| Request | Server | First answer | Largest working set | Working set at the end |
| --- | --- | ---: | ---: | ---: |
| GET /health | SafeSharp | 1.4 ms | 2,220 KB | 2,220 KB |
| GET /health | Rust, standard library | 1.3 ms | 2,716 KB | 2,716 KB |
| GET /health | .NET, same source, workstation GC | 25.7 ms | 289,924 KB | 289,924 KB |
| GET /health | .NET, same source, server GC | 26.1 ms | 41,764 KB | 40,332 KB |
| GET /health | .NET, Native AOT, same source | 2.0 ms | 255,544 KB | 255,544 KB |
| GET /health | ASP.NET Core, workstation GC | 163.9 ms | 324,776 KB | 324,776 KB |
| GET /health | ASP.NET Core, server GC | 178.9 ms | 82,252 KB | 82,252 KB |
| GET /items/7 | SafeSharp | 1.7 ms | 2,220 KB | 2,220 KB |
| GET /items/7 | Rust, standard library | 1.5 ms | 2,768 KB | 2,768 KB |
| GET /items/7 | .NET, same source, workstation GC | 27.5 ms | 290,120 KB | 290,120 KB |
| GET /items/7 | .NET, same source, server GC | 26.6 ms | 40,828 KB | 40,828 KB |
| GET /items/7 | .NET, Native AOT, same source | 2.1 ms | 255,464 KB | 255,464 KB |
| GET /items/7 | ASP.NET Core, workstation GC | 177.8 ms | 329,756 KB | 329,756 KB |
| GET /items/7 | ASP.NET Core, server GC | 171.0 ms | 82,636 KB | 82,636 KB |
| PUT /items/8 | SafeSharp | 1.6 ms | 2,616 KB | 2,616 KB |
| PUT /items/8 | Rust, standard library | 1.6 ms | 3,016 KB | 3,016 KB |
| PUT /items/8 | .NET, same source, workstation GC | 29.2 ms | 290,328 KB | 290,328 KB |
| PUT /items/8 | .NET, same source, server GC | 30.1 ms | 43,308 KB | 42,964 KB |
| PUT /items/8 | .NET, Native AOT, same source | 2.4 ms | 255,972 KB | 255,972 KB |
| PUT /items/8 | ASP.NET Core, workstation GC | 201.0 ms | 324,412 KB | 324,412 KB |
| PUT /items/8 | ASP.NET Core, server GC | 186.1 ms | 82,228 KB | 82,212 KB |
| POST /format, 10 KB | SafeSharp | 1.5 ms | 7,060 KB | 7,060 KB |
| POST /format, 10 KB | Rust, standard library | 1.4 ms | 5,640 KB | 5,640 KB |
| POST /format, 10 KB | .NET, same source, workstation GC | 26.8 ms | 290,896 KB | 290,896 KB |
| POST /format, 10 KB | .NET, same source, server GC | 25.9 ms | 77,292 KB | 51,000 KB |
| POST /format, 10 KB | .NET, Native AOT, same source | 2.3 ms | 257,336 KB | 257,336 KB |
| POST /format, 10 KB | ASP.NET Core, workstation GC | 180.0 ms | 334,296 KB | 333,092 KB |
| POST /format, 10 KB | ASP.NET Core, server GC | 150.9 ms | 103,336 KB | 103,336 KB |

#### GET /health, 64 connections

| Server | Most per second | At 63,600: p50 | p95 | p99 | p99.9 | Maximum | At 258,700: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 369,634 | 0.020 | 0.031 | 3.148 | 38.774 | 43.095 | 0.035 | 0.115 | 9.985 | 18.987 | 20.493 |
| Rust, standard library | 340,209 | 0.019 | 0.028 | 0.044 | 0.304 | 1.962 | 0.039 | 0.134 | 8.536 | 15.886 | 17.271 |
| .NET, same source, workstation GC | 127,301 | 0.048 | 0.104 | 0.432 | 2.226 | 6.393 | too slow | | | | |
| .NET, same source, server GC | 128,263 | 0.051 | 0.126 | 0.780 | 2.399 | 6.000 | too slow | | | | |
| .NET, Native AOT, same source | 150,999 | 0.043 | 0.101 | 0.344 | 2.699 | 9.897 | too slow | | | | |
| ASP.NET Core, workstation GC | 152,444 | 0.027 | 0.113 | 1.468 | 4.541 | 11.120 | too slow | | | | |
| ASP.NET Core, server GC | 143,674 | 0.027 | 0.238 | 3.017 | 6.609 | 10.504 | too slow | | | | |

#### GET /items/7, 64 connections

| Server | Most per second | At 60,800: p50 | p95 | p99 | p99.9 | Maximum | At 245,600: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 308,175 | 0.021 | 0.028 | 0.045 | 0.482 | 2.163 | 0.033 | 0.290 | 22.333 | 30.731 | 35.850 |
| Rust, standard library | 350,881 | 0.019 | 0.027 | 0.041 | 0.411 | 2.065 | 0.034 | 0.109 | 6.787 | 16.671 | 18.440 |
| .NET, same source, workstation GC | 128,878 | 0.048 | 0.116 | 0.550 | 4.761 | 10.877 | too slow | | | | |
| .NET, same source, server GC | 121,734 | 0.053 | 0.129 | 0.907 | 2.247 | 6.243 | too slow | | | | |
| .NET, Native AOT, same source | 139,650 | 0.042 | 0.105 | 0.499 | 2.386 | 10.295 | too slow | | | | |
| ASP.NET Core, workstation GC | 147,378 | 0.026 | 0.105 | 0.740 | 4.225 | 8.073 | too slow | | | | |
| ASP.NET Core, server GC | 147,191 | 0.026 | 0.132 | 1.459 | 5.674 | 11.460 | too slow | | | | |

#### PUT /items/8, 64 connections

| Server | Most per second | At 38,700: p50 | p95 | p99 | p99.9 | Maximum | At 190,600: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 144,713 | 0.032 | 0.060 | 0.096 | 0.535 | 2.652 | too slow | | | | |
| Rust, standard library | 272,419 | 0.024 | 0.032 | 0.042 | 0.327 | 1.829 | 0.030 | 0.061 | 1.717 | 11.509 | 13.979 |
| .NET, same source, workstation GC | 92,365 | 0.052 | 0.172 | 0.954 | 1.933 | 3.430 | too slow | | | | |
| .NET, same source, server GC | 101,768 | 0.048 | 0.288 | 0.888 | 1.948 | 8.003 | too slow | | | | |
| .NET, Native AOT, same source | 118,857 | 0.044 | 0.119 | 0.679 | 2.034 | 4.486 | too slow | | | | |
| ASP.NET Core, workstation GC | 92,164 | 0.029 | 0.074 | 0.265 | 2.256 | 9.623 | too slow | | | | |
| ASP.NET Core, server GC | 77,572 | 0.029 | 0.101 | 0.632 | 1.695 | 6.869 | too slow | | | | |

#### POST /format, 10 KB, 64 connections

| Server | Most per second | At 1,700: p50 | p95 | p99 | p99.9 | Maximum | At 9,700: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 6,062 | 0.401 | 1.440 | 1.852 | 2.462 | 4.256 | too slow | | | | |
| Rust, standard library | 13,911 | 0.235 | 0.267 | 0.314 | 9.725 | 63.283 | 0.184 | 0.405 | 0.596 | 2.254 | 7.513 |
| .NET, same source, workstation GC | 5,271 | 0.334 | 0.524 | 1.414 | 5.266 | 46.720 | too slow | | | | |
| .NET, same source, server GC | 5,445 | 0.310 | 0.591 | 1.987 | 3.097 | 7.550 | too slow | | | | |
| .NET, Native AOT, same source | 6,003 | 0.434 | 0.715 | 2.946 | 41.092 | 73.530 | too slow | | | | |
| ASP.NET Core, workstation GC | 3,774 | 0.216 | 0.306 | 0.412 | 13.134 | 67.713 | too slow | | | | |
| ASP.NET Core, server GC | 3,406 | 0.210 | 0.338 | 0.946 | 1.433 | 6.226 | too slow | | | | |

#### Start and memory, 64 connections

The time from creating the process to the first answer, once, and the memory of the process after all loads above.

| Request | Server | First answer | Largest working set | Working set at the end |
| --- | --- | ---: | ---: | ---: |
| GET /health | SafeSharp | 1.3 ms | 3,264 KB | 3,264 KB |
| GET /health | Rust, standard library | 1.4 ms | 3,928 KB | 3,928 KB |
| GET /health | .NET, same source, workstation GC | 26.8 ms | 292,152 KB | 291,444 KB |
| GET /health | .NET, same source, server GC | 25.7 ms | 54,372 KB | 54,372 KB |
| GET /health | .NET, Native AOT, same source | 2.2 ms | 256,568 KB | 256,568 KB |
| GET /health | ASP.NET Core, workstation GC | 154.8 ms | 326,988 KB | 326,988 KB |
| GET /health | ASP.NET Core, server GC | 153.0 ms | 85,732 KB | 82,188 KB |
| GET /items/7 | SafeSharp | 1.3 ms | 3,384 KB | 3,384 KB |
| GET /items/7 | Rust, standard library | 1.8 ms | 3,920 KB | 3,920 KB |
| GET /items/7 | .NET, same source, workstation GC | 26.3 ms | 289,344 KB | 289,344 KB |
| GET /items/7 | .NET, same source, server GC | 26.2 ms | 52,936 KB | 51,756 KB |
| GET /items/7 | .NET, Native AOT, same source | 2.2 ms | 256,684 KB | 256,684 KB |
| GET /items/7 | ASP.NET Core, workstation GC | 154.2 ms | 327,372 KB | 327,372 KB |
| GET /items/7 | ASP.NET Core, server GC | 157.0 ms | 88,940 KB | 84,292 KB |
| PUT /items/8 | SafeSharp | 1.4 ms | 4,872 KB | 4,872 KB |
| PUT /items/8 | Rust, standard library | 1.3 ms | 4,952 KB | 4,952 KB |
| PUT /items/8 | .NET, same source, workstation GC | 25.9 ms | 291,104 KB | 291,104 KB |
| PUT /items/8 | .NET, same source, server GC | 25.6 ms | 62,028 KB | 57,380 KB |
| PUT /items/8 | .NET, Native AOT, same source | 2.3 ms | 258,904 KB | 258,904 KB |
| PUT /items/8 | ASP.NET Core, workstation GC | 152.5 ms | 326,196 KB | 326,028 KB |
| PUT /items/8 | ASP.NET Core, server GC | 159.9 ms | 93,504 KB | 84,512 KB |
| POST /format, 10 KB | SafeSharp | 1.3 ms | 15,048 KB | 14,916 KB |
| POST /format, 10 KB | Rust, standard library | 1.5 ms | 12,860 KB | 12,860 KB |
| POST /format, 10 KB | .NET, same source, workstation GC | 26.5 ms | 310,076 KB | 308,616 KB |
| POST /format, 10 KB | .NET, same source, server GC | 26.0 ms | 126,340 KB | 92,212 KB |
| POST /format, 10 KB | .NET, Native AOT, same source | 2.3 ms | 267,328 KB | 266,100 KB |
| POST /format, 10 KB | ASP.NET Core, workstation GC | 197.7 ms | 351,668 KB | 351,668 KB |
| POST /format, 10 KB | ASP.NET Core, server GC | 182.9 ms | 119,672 KB | 108,760 KB |

#### GET /health, 64 connections, 16 of them active

| Server | Most per second | At 61,200: p50 | p95 | p99 | p99.9 | Maximum | At 204,400: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 292,034 | 0.019 | 0.026 | 0.041 | 0.547 | 2.098 | 0.029 | 0.081 | 14.712 | 27.378 | 28.800 |
| Rust, standard library | 271,350 | 0.019 | 0.026 | 0.041 | 0.259 | 1.812 | 0.031 | 0.103 | 24.393 | 33.407 | 34.572 |
| .NET, same source, workstation GC | 122,449 | 0.049 | 0.108 | 0.566 | 2.432 | 5.824 | too slow | | | | |
| .NET, same source, server GC | 125,123 | 0.049 | 0.147 | 1.075 | 2.922 | 20.169 | too slow | | | | |
| .NET, Native AOT, same source | 134,551 | 0.047 | 0.096 | 0.684 | 6.317 | 20.860 | too slow | | | | |
| ASP.NET Core, workstation GC | 136,413 | 0.027 | 0.156 | 3.790 | 22.204 | 25.378 | too slow | | | | |
| ASP.NET Core, server GC | 132,040 | 0.028 | 1.133 | 3.713 | 7.787 | 17.967 | too slow | | | | |

#### GET /items/7, 64 connections, 16 of them active

| Server | Most per second | At 58,000: p50 | p95 | p99 | p99.9 | Maximum | At 220,900: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 315,622 | 0.020 | 0.027 | 0.045 | 0.686 | 2.498 | 0.030 | 0.083 | 20.515 | 33.244 | 34.614 |
| Rust, standard library | 279,526 | 0.019 | 0.026 | 0.036 | 0.467 | 2.142 | 0.033 | 0.106 | 17.047 | 24.837 | 25.895 |
| .NET, same source, workstation GC | 118,701 | 0.044 | 0.163 | 2.047 | 30.047 | 59.490 | too slow | | | | |
| .NET, same source, server GC | 116,141 | 0.041 | 0.223 | 1.434 | 20.754 | 52.552 | too slow | | | | |
| .NET, Native AOT, same source | 125,366 | 0.048 | 0.131 | 2.254 | 60.183 | 86.238 | too slow | | | | |
| ASP.NET Core, workstation GC | 129,553 | 0.026 | 0.101 | 1.863 | 6.821 | 12.623 | too slow | | | | |
| ASP.NET Core, server GC | 122,776 | 0.028 | 0.343 | 3.172 | 6.674 | 12.269 | too slow | | | | |

#### PUT /items/8, 64 connections, 16 of them active

| Server | Most per second | At 39,600: p50 | p95 | p99 | p99.9 | Maximum | At 197,600: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 142,202 | 0.030 | 0.045 | 0.064 | 0.354 | 2.144 | too slow | | | | |
| Rust, standard library | 282,360 | 0.024 | 0.032 | 0.042 | 0.213 | 1.402 | 0.029 | 0.268 | 34.321 | 43.917 | 45.404 |
| .NET, same source, workstation GC | 106,755 | 0.058 | 0.130 | 0.722 | 1.893 | 4.638 | too slow | | | | |
| .NET, same source, server GC | 97,684 | 0.057 | 0.291 | 1.024 | 2.918 | 6.937 | too slow | | | | |
| .NET, Native AOT, same source | 114,459 | 0.047 | 0.116 | 0.787 | 2.250 | 3.625 | too slow | | | | |
| ASP.NET Core, workstation GC | 79,281 | 0.035 | 0.128 | 0.446 | 1.631 | 4.209 | too slow | | | | |
| ASP.NET Core, server GC | 79,897 | 0.028 | 0.114 | 0.531 | 1.498 | 2.745 | too slow | | | | |

#### POST /format, 10 KB, 64 connections, 16 of them active

| Server | Most per second | At 3,100: p50 | p95 | p99 | p99.9 | Maximum | At 9,200: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 6,206 | 0.351 | 0.383 | 0.618 | 8.238 | 25.034 | too slow | | | | |
| Rust, standard library | 13,166 | 0.172 | 0.213 | 0.254 | 0.423 | 2.158 | 0.160 | 0.306 | 0.333 | 1.323 | 3.771 |
| .NET, same source, workstation GC | 7,360 | 0.293 | 0.888 | 23.908 | 49.712 | 82.211 | too slow | | | | |
| .NET, same source, server GC | 6,853 | 0.269 | 1.317 | 2.542 | 7.346 | 18.992 | too slow | | | | |
| .NET, Native AOT, same source | 6,666 | 0.353 | 3.685 | 49.705 | 70.182 | 91.776 | too slow | | | | |
| ASP.NET Core, workstation GC | 7,672 | 0.157 | 0.218 | 0.303 | 39.217 | 64.458 | too slow | | | | |
| ASP.NET Core, server GC | 6,996 | 0.165 | 0.257 | 0.882 | 1.241 | 6.035 | too slow | | | | |

#### Start and memory, 64 connections, 16 of them active

The time from creating the process to the first answer, once, and the memory of the process after all loads above.

| Request | Server | First answer | Largest working set | Working set at the end |
| --- | --- | ---: | ---: | ---: |
| GET /health | SafeSharp | 1.4 ms | 3,248 KB | 3,248 KB |
| GET /health | Rust, standard library | 1.6 ms | 3,884 KB | 3,884 KB |
| GET /health | .NET, same source, workstation GC | 27.8 ms | 290,920 KB | 290,920 KB |
| GET /health | .NET, same source, server GC | 26.6 ms | 51,424 KB | 47,164 KB |
| GET /health | .NET, Native AOT, same source | 2.3 ms | 256,448 KB | 256,448 KB |
| GET /health | ASP.NET Core, workstation GC | 153.3 ms | 326,492 KB | 326,492 KB |
| GET /health | ASP.NET Core, server GC | 156.6 ms | 89,412 KB | 86,772 KB |
| GET /items/7 | SafeSharp | 1.5 ms | 3,412 KB | 3,412 KB |
| GET /items/7 | Rust, standard library | 1.9 ms | 3,904 KB | 3,904 KB |
| GET /items/7 | .NET, same source, workstation GC | 27.5 ms | 291,400 KB | 291,400 KB |
| GET /items/7 | .NET, same source, server GC | 27.3 ms | 53,304 KB | 52,664 KB |
| GET /items/7 | .NET, Native AOT, same source | 2.3 ms | 256,660 KB | 256,660 KB |
| GET /items/7 | ASP.NET Core, workstation GC | 154.7 ms | 324,164 KB | 324,164 KB |
| GET /items/7 | ASP.NET Core, server GC | 154.1 ms | 92,656 KB | 85,016 KB |
| PUT /items/8 | SafeSharp | 1.5 ms | 4,432 KB | 4,432 KB |
| PUT /items/8 | Rust, standard library | 1.4 ms | 4,436 KB | 4,436 KB |
| PUT /items/8 | .NET, same source, workstation GC | 26.7 ms | 293,140 KB | 291,692 KB |
| PUT /items/8 | .NET, same source, server GC | 26.4 ms | 59,912 KB | 58,656 KB |
| PUT /items/8 | .NET, Native AOT, same source | 2.3 ms | 256,980 KB | 256,980 KB |
| PUT /items/8 | ASP.NET Core, workstation GC | 151.1 ms | 326,340 KB | 326,340 KB |
| PUT /items/8 | ASP.NET Core, server GC | 158.5 ms | 90,912 KB | 82,600 KB |
| POST /format, 10 KB | SafeSharp | 1.3 ms | 13,684 KB | 13,684 KB |
| POST /format, 10 KB | Rust, standard library | 1.4 ms | 11,120 KB | 11,100 KB |
| POST /format, 10 KB | .NET, same source, workstation GC | 25.9 ms | 307,852 KB | 307,080 KB |
| POST /format, 10 KB | .NET, same source, server GC | 25.9 ms | 108,628 KB | 93,000 KB |
| POST /format, 10 KB | .NET, Native AOT, same source | 2.1 ms | 267,232 KB | 266,328 KB |
| POST /format, 10 KB | ASP.NET Core, workstation GC | 151.0 ms | 337,980 KB | 337,980 KB |
| POST /format, 10 KB | ASP.NET Core, server GC | 153.5 ms | 108,048 KB | 98,272 KB |

#### GET /health, 1024 connections

| Server | Most per second | At 56,600: p50 | p95 | p99 | p99.9 | Maximum | At 239,600: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 310,610 | 0.046 | 0.070 | 0.082 | 1.268 | 2.789 | 0.085 | 0.262 | 6.036 | 20.679 | 102.802 |
| Rust, standard library | 342,357 | 0.047 | 0.071 | 0.082 | 1.392 | 7.026 | 0.086 | 0.208 | 1.756 | 6.237 | 21.120 |
| .NET, same source, workstation GC | 115,070 | 0.076 | 2.971 | 78.559 | 103.967 | 163.025 | too slow | | | | |
| .NET, same source, server GC | 113,258 | 0.082 | 5.718 | 10.329 | 19.724 | 41.762 | too slow | | | | |
| .NET, Native AOT, same source | 129,574 | 0.073 | 0.713 | 25.823 | 43.178 | 54.564 | too slow | | | | |
| ASP.NET Core, workstation GC | 197,085 | 0.067 | 0.236 | 1.272 | 4.976 | 8.047 | too slow | | | | |
| ASP.NET Core, server GC | 204,095 | 0.066 | 0.214 | 1.842 | 13.964 | 22.721 | too slow | | | | |

#### GET /items/7, 1024 connections

| Server | Most per second | At 44,600: p50 | p95 | p99 | p99.9 | Maximum | At 217,700: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 259,868 | 0.046 | 0.061 | 0.085 | 2.090 | 6.576 | 0.073 | 0.140 | 1.437 | 5.444 | 15.609 |
| Rust, standard library | 311,091 | 0.045 | 0.058 | 0.079 | 0.679 | 4.122 | 0.072 | 0.147 | 0.879 | 4.354 | 13.672 |
| .NET, same source, workstation GC | 95,871 | 0.075 | 0.435 | 41.939 | 60.635 | 83.292 | too slow | | | | |
| .NET, same source, server GC | 89,287 | 0.077 | 2.792 | 7.838 | 12.456 | 26.222 | too slow | | | | |
| .NET, Native AOT, same source | 107,914 | 0.078 | 0.901 | 55.011 | 77.559 | 95.530 | too slow | | | | |
| ASP.NET Core, workstation GC | 180,803 | 0.057 | 0.171 | 1.539 | 5.219 | 12.172 | too slow | | | | |
| ASP.NET Core, server GC | 157,623 | 0.057 | 0.172 | 2.321 | 12.125 | 16.841 | too slow | | | | |

#### PUT /items/8, 1024 connections

| Server | Most per second | At 39,800: p50 | p95 | p99 | p99.9 | Maximum | At 147,400: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 129,245 | 0.052 | 0.086 | 0.135 | 1.389 | 2.547 | too slow | | | | |
| Rust, standard library | 210,671 | 0.050 | 0.081 | 0.095 | 1.372 | 5.047 | 0.070 | 0.259 | 2.380 | 11.723 | 27.793 |
| .NET, same source, workstation GC | 87,235 | 0.085 | 1.278 | 20.722 | 44.947 | 59.397 | too slow | | | | |
| .NET, same source, server GC | 79,694 | 0.101 | 6.942 | 10.250 | 16.319 | 26.623 | too slow | | | | |
| .NET, Native AOT, same source | 91,031 | 0.087 | 14.410 | 37.383 | 53.776 | 64.437 | too slow | | | | |
| ASP.NET Core, workstation GC | 84,547 | 0.062 | 2.122 | 65.337 | 83.869 | 88.572 | too slow | | | | |
| ASP.NET Core, server GC | 109,151 | 0.061 | 0.196 | 2.695 | 25.232 | 28.665 | too slow | | | | |

#### POST /format, 10 KB, 1024 connections

| Server | Most per second | At 1,200: p50 | p95 | p99 | p99.9 | Maximum | At 8,600: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 5,438 | 0.465 | 0.836 | 2.462 | 4.017 | 7.507 | too slow | | | | |
| Rust, standard library | 11,592 | 0.300 | 1.825 | 2.373 | 3.574 | 5.670 | 0.280 | 0.848 | 2.488 | 5.153 | 20.387 |
| .NET, same source, workstation GC | 3,250 | 0.329 | 18.014 | 36.526 | 47.843 | 64.438 | too slow | | | | |
| .NET, same source, server GC | 2,459 | 0.321 | 7.173 | 12.618 | 19.635 | 33.701 | too slow | | | | |
| .NET, Native AOT, same source | 2,911 | 0.384 | 34.457 | 59.174 | 73.161 | 98.300 | too slow | | | | |
| ASP.NET Core, workstation GC | 12,096 | 0.185 | 0.257 | 0.349 | 4.253 | 18.781 | 0.201 | 0.285 | 3.795 | 6.506 | 11.561 |
| ASP.NET Core, server GC | 12,415 | 0.183 | 0.285 | 1.564 | 6.457 | 12.655 | 0.203 | 1.002 | 1.935 | 6.015 | 11.062 |

#### Start and memory, 1024 connections

The time from creating the process to the first answer, once, and the memory of the process after all loads above.

| Request | Server | First answer | Largest working set | Working set at the end |
| --- | --- | ---: | ---: | ---: |
| GET /health | SafeSharp | 1.2 ms | 22,360 KB | 22,360 KB |
| GET /health | Rust, standard library | 2.9 ms | 20,600 KB | 20,600 KB |
| GET /health | .NET, same source, workstation GC | 40.3 ms | 343,364 KB | 343,364 KB |
| GET /health | .NET, same source, server GC | 27.3 ms | 138,936 KB | 138,936 KB |
| GET /health | .NET, Native AOT, same source | 2.2 ms | 285,812 KB | 285,812 KB |
| GET /health | ASP.NET Core, workstation GC | 161.8 ms | 343,860 KB | 342,500 KB |
| GET /health | ASP.NET Core, server GC | 173.9 ms | 163,748 KB | 163,748 KB |
| GET /items/7 | SafeSharp | 1.2 ms | 23,880 KB | 23,880 KB |
| GET /items/7 | Rust, standard library | 1.4 ms | 22,936 KB | 22,936 KB |
| GET /items/7 | .NET, same source, workstation GC | 33.2 ms | 342,360 KB | 342,268 KB |
| GET /items/7 | .NET, same source, server GC | 26.7 ms | 137,428 KB | 137,428 KB |
| GET /items/7 | .NET, Native AOT, same source | 2.2 ms | 284,468 KB | 284,468 KB |
| GET /items/7 | ASP.NET Core, workstation GC | 164.4 ms | 346,348 KB | 346,348 KB |
| GET /items/7 | ASP.NET Core, server GC | 155.4 ms | 170,592 KB | 166,052 KB |
| PUT /items/8 | SafeSharp | 1.4 ms | 37,776 KB | 37,776 KB |
| PUT /items/8 | Rust, standard library | 6.8 ms | 36,868 KB | 36,868 KB |
| PUT /items/8 | .NET, same source, workstation GC | 36.8 ms | 346,640 KB | 346,640 KB |
| PUT /items/8 | .NET, same source, server GC | 29.3 ms | 172,796 KB | 160,548 KB |
| PUT /items/8 | .NET, Native AOT, same source | 2.3 ms | 290,452 KB | 290,124 KB |
| PUT /items/8 | ASP.NET Core, workstation GC | 176.2 ms | 360,576 KB | 354,888 KB |
| PUT /items/8 | ASP.NET Core, server GC | 187.5 ms | 187,604 KB | 186,768 KB |
| POST /format, 10 KB | SafeSharp | 1.2 ms | 64,572 KB | 63,728 KB |
| POST /format, 10 KB | Rust, standard library | 1.6 ms | 86,948 KB | 86,924 KB |
| POST /format, 10 KB | .NET, same source, workstation GC | 39.6 ms | 557,144 KB | 487,876 KB |
| POST /format, 10 KB | .NET, same source, server GC | 27.8 ms | 679,688 KB | 445,436 KB |
| POST /format, 10 KB | .NET, Native AOT, same source | 2.4 ms | 788,796 KB | 414,672 KB |
| POST /format, 10 KB | ASP.NET Core, workstation GC | 186.0 ms | 388,288 KB | 377,624 KB |
| POST /format, 10 KB | ASP.NET Core, server GC | 175.4 ms | 209,328 KB | 143,644 KB |

#### GET /health, 1024 connections, 16 of them active

| Server | Most per second | At 50,200: p50 | p95 | p99 | p99.9 | Maximum | At 123,400: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 176,314 | 0.033 | 0.045 | 0.056 | 0.595 | 4.484 | 0.044 | 0.082 | 1.741 | 9.886 | 11.352 |
| Rust, standard library | 175,484 | 0.033 | 0.045 | 0.057 | 1.391 | 4.555 | 0.045 | 0.090 | 3.200 | 11.057 | 12.423 |
| .NET, same source, workstation GC | 107,721 | 0.068 | 0.466 | 41.307 | 67.132 | 75.083 | too slow | | | | |
| .NET, same source, server GC | 100,437 | 0.061 | 0.309 | 4.559 | 8.842 | 15.218 | too slow | | | | |
| .NET, Native AOT, same source | 112,292 | 0.063 | 0.237 | 52.757 | 80.789 | 110.740 | too slow | | | | |
| ASP.NET Core, workstation GC | 131,883 | 0.037 | 0.158 | 37.646 | 64.116 | 68.051 | 0.163 | 18.547 | 42.644 | 50.225 | 52.952 |
| ASP.NET Core, server GC | 141,008 | 0.038 | 0.124 | 0.932 | 7.603 | 13.061 | 0.136 | 4.987 | 9.608 | 13.607 | 17.577 |

#### GET /items/7, 1024 connections, 16 of them active

| Server | Most per second | At 48,000: p50 | p95 | p99 | p99.9 | Maximum | At 123,900: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 177,087 | 0.033 | 0.044 | 0.053 | 0.447 | 1.827 | 0.045 | 0.092 | 2.813 | 11.300 | 12.749 |
| Rust, standard library | 174,138 | 0.033 | 0.044 | 0.054 | 1.127 | 4.422 | 0.045 | 0.091 | 3.193 | 11.180 | 12.588 |
| .NET, same source, workstation GC | 99,309 | 0.070 | 0.338 | 42.821 | 69.538 | 77.819 | too slow | | | | |
| .NET, same source, server GC | 96,153 | 0.065 | 0.319 | 4.382 | 6.486 | 8.968 | too slow | | | | |
| .NET, Native AOT, same source | 109,356 | 0.063 | 0.445 | 50.897 | 76.238 | 82.244 | too slow | | | | |
| ASP.NET Core, workstation GC | 121,402 | 0.040 | 0.198 | 56.715 | 87.548 | 90.881 | too slow | | | | |
| ASP.NET Core, server GC | 118,993 | 0.041 | 0.145 | 2.278 | 7.104 | 13.676 | too slow | | | | |

#### PUT /items/8, 1024 connections, 16 of them active

| Server | Most per second | At 34,300: p50 | p95 | p99 | p99.9 | Maximum | At 127,200: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 175,396 | 0.034 | 0.051 | 0.061 | 0.490 | 3.821 | 0.056 | 0.106 | 4.451 | 11.842 | 13.222 |
| Rust, standard library | 181,726 | 0.033 | 0.045 | 0.054 | 1.033 | 4.130 | 0.046 | 0.093 | 2.589 | 10.473 | 12.076 |
| .NET, same source, workstation GC | 79,821 | 0.068 | 0.319 | 7.638 | 13.268 | 17.117 | too slow | | | | |
| .NET, same source, server GC | 68,690 | 0.072 | 4.699 | 7.334 | 9.118 | 11.905 | too slow | | | | |
| .NET, Native AOT, same source | 88,535 | 0.065 | 0.750 | 19.057 | 24.794 | 28.401 | too slow | | | | |
| ASP.NET Core, workstation GC | 81,775 | 0.048 | 0.205 | 39.500 | 71.632 | 75.285 | too slow | | | | |
| ASP.NET Core, server GC | 79,593 | 0.048 | 0.168 | 1.890 | 14.807 | 18.192 | too slow | | | | |

#### POST /format, 10 KB, 1024 connections, 16 of them active

| Server | Most per second | At 2,200: p50 | p95 | p99 | p99.9 | Maximum | At 9,200: p50 | p95 | p99 | p99.9 | Maximum |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| SafeSharp | 5,276 | 0.396 | 0.697 | 0.916 | 3.109 | 9.863 | too slow | | | | |
| Rust, standard library | 13,203 | 0.194 | 0.258 | 0.372 | 1.962 | 6.266 | 0.181 | 0.416 | 0.855 | 4.351 | 12.314 |
| .NET, same source, workstation GC | 4,614 | 0.377 | 16.235 | 25.521 | 33.835 | 52.686 | too slow | | | | |
| .NET, same source, server GC | 5,850 | 0.331 | 6.706 | 10.082 | 16.873 | 28.954 | too slow | | | | |
| .NET, Native AOT, same source | 4,427 | 0.502 | 34.336 | 53.444 | 64.238 | 82.708 | too slow | | | | |
| ASP.NET Core, workstation GC | 9,664 | 0.175 | 0.257 | 0.524 | 4.451 | 13.015 | 0.187 | 0.421 | 1.928 | 4.609 | 9.383 |
| ASP.NET Core, server GC | 10,866 | 0.171 | 0.367 | 1.476 | 3.923 | 8.051 | 0.193 | 1.007 | 2.791 | 6.398 | 14.266 |

#### Start and memory, 1024 connections, 16 of them active

The time from creating the process to the first answer, once, and the memory of the process after all loads above.

| Request | Server | First answer | Largest working set | Working set at the end |
| --- | --- | ---: | ---: | ---: |
| GET /health | SafeSharp | 1.3 ms | 22,340 KB | 22,340 KB |
| GET /health | Rust, standard library | 1.4 ms | 20,552 KB | 20,552 KB |
| GET /health | .NET, same source, workstation GC | 43.2 ms | 337,536 KB | 337,536 KB |
| GET /health | .NET, same source, server GC | 29.3 ms | 117,196 KB | 117,196 KB |
| GET /health | .NET, Native AOT, same source | 2.1 ms | 284,204 KB | 284,204 KB |
| GET /health | ASP.NET Core, workstation GC | 187.8 ms | 327,896 KB | 327,668 KB |
| GET /health | ASP.NET Core, server GC | 167.3 ms | 176,644 KB | 176,644 KB |
| GET /items/7 | SafeSharp | 1.3 ms | 23,684 KB | 23,684 KB |
| GET /items/7 | Rust, standard library | 1.4 ms | 22,892 KB | 22,892 KB |
| GET /items/7 | .NET, same source, workstation GC | 37.0 ms | 339,780 KB | 339,780 KB |
| GET /items/7 | .NET, same source, server GC | 28.5 ms | 125,452 KB | 124,924 KB |
| GET /items/7 | .NET, Native AOT, same source | 2.2 ms | 284,268 KB | 284,268 KB |
| GET /items/7 | ASP.NET Core, workstation GC | 177.6 ms | 335,608 KB | 335,608 KB |
| GET /items/7 | ASP.NET Core, server GC | 163.8 ms | 165,900 KB | 165,900 KB |
| PUT /items/8 | SafeSharp | 1.3 ms | 36,804 KB | 36,804 KB |
| PUT /items/8 | Rust, standard library | 2.4 ms | 29,440 KB | 29,440 KB |
| PUT /items/8 | .NET, same source, workstation GC | 40.6 ms | 337,364 KB | 337,364 KB |
| PUT /items/8 | .NET, same source, server GC | 27.2 ms | 124,836 KB | 123,088 KB |
| PUT /items/8 | .NET, Native AOT, same source | 2.2 ms | 289,940 KB | 289,940 KB |
| PUT /items/8 | ASP.NET Core, workstation GC | 188.5 ms | 339,904 KB | 339,904 KB |
| PUT /items/8 | ASP.NET Core, server GC | 177.6 ms | 172,564 KB | 141,420 KB |
| POST /format, 10 KB | SafeSharp | 1.2 ms | 50,692 KB | 50,424 KB |
| POST /format, 10 KB | Rust, standard library | 2.7 ms | 60,564 KB | 54,456 KB |
| POST /format, 10 KB | .NET, same source, workstation GC | 37.9 ms | 492,556 KB | 475,200 KB |
| POST /format, 10 KB | .NET, same source, server GC | 33.4 ms | 469,732 KB | 412,736 KB |
| POST /format, 10 KB | .NET, Native AOT, same source | 2.1 ms | 435,632 KB | 415,100 KB |
| POST /format, 10 KB | ASP.NET Core, workstation GC | 165.6 ms | 367,692 KB | 357,912 KB |
| POST /format, 10 KB | ASP.NET Core, server GC | 167.2 ms | 185,364 KB | 122,708 KB |
