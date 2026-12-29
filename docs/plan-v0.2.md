# Plan for v0.2: closing the distance to Rust

Written on 2026-12-28, after v0.1.0 was published. The owner asked for it: "Rust is the base line, are we missing anything that rust has that SafeSharp doesn't has yet? If so implement it, you have full autonomy!" This replaces the rule of [DIRECTION.md](DIRECTION.md) that a feature waits until an example asks for it. All other rules stay: fail closed, an ADR and tests before the code, no new syntax, the same behaviour as .NET, independent review of analyses, verifier, emitter and runtime.

## How the gap was measured
[v0.2-probes.txt](v0.2-probes.txt) has 110 small C# programs, one feature each, most of them the C# form of something every Rust programmer uses. v0.1.0 accepts 12 of them. (`tests` will hold the ones that are implemented.)

## What Rust has and SafeSharp lacks

| Rust | C# form | Package | ADR |
| --- | --- | --- | --- |
| `str` methods, `char` tests, `parse()`, `count_ones`, `Ord::cmp` | `StartsWith`, `IndexOf`, `Trim`, `Split`, `char.IsAsciiDigit`, `int.TryParse`, `BitOperations`, `CompareTo` | L1 | 0043 |
| `Display` and `parse` of `f32`/`f64` | `double.ToString()`, `Console.WriteLine(double)`, `double.TryParse` | L2 | 0044 |
| `env::args`, `exit`, `eprintln!`, `Instant` | `Main(string[] args)`, `Environment.Exit`, `Console.Error`, `Environment.TickCount64`, `Stopwatch` | L3 | 0045 |
| overflow that panics, `checked_add`; panics with file and line | `checked`, and `file:line` in failure messages | L4 | 0046 |
| nested functions, methods on foreign types, guards, slice and struct patterns, `const`/`static` tables, inclusive syntax | local functions, extension methods, `when`, property and list patterns, `static readonly`, `^1`, collection expressions, `?.`, `params`, primary constructors, raw strings | L5 | 0047 |
| tuples, `Option<i32>` in place, `derive(Clone, Copy)` data | tuples and deconstruction, `int?`, `record struct`, `with` | L6 | 0048 |
| closures: `Fn`, `FnMut`, `FnOnce` | delegates and lambdas | L7 | 0049 |
| slices `&[T]`, `&mut [T]`, `&str` | `ReadOnlySpan<T>`, `Span<T>` | L8 | 0050 |
| trait objects `Box<dyn Trait>`, `&dyn Trait` | variables, parameters and elements of an interface type | L9 | 0051 |
| `Ord`, `Eq`, `Hash` for own types; sorting with a key; `BTreeMap`, `BinaryHeap` | `IComparable<T>`, `IEquatable<T>`, `Sort(Comparison)`, `SortedDictionary`, `PriorityQueue` | L10 | 0052 |
| `Iterator`, `for` over own types | the `foreach` pattern, `IEnumerable<T>` with `yield` | L11 | 0053 |
| `Rc<T>`, `Arc<T>`, `Weak<T>` | shared objects that nothing can change, behind a type of `SafeSharp.Core` | L12 | 0054 |
| enums anywhere: `Vec<Option<T>>`, fields of structs | unions in structs, arrays and collections | L13 | 0055 |
| `thread::spawn`, channels, atomics | threads that live longer than a call, a channel, `Interlocked` | L14 | 0056 |
| `TcpStream::connect`, any address | outgoing connections | L15 | 0057 |
| `Drop` for own types | `IDisposable` of the program with `using` | L16 | 0058 |

Later, after a decision of its own: `async`, foreign functions (`extern "C"`), `i128`, ARM and macOS, SIMD, a package manager. `cargo test`, `cargo doc` and `cargo fmt` need nothing: the same source is a .NET project and uses its tools.

Not planned: `unsafe`, macros, inheritance of classes, reflection. Exceptions stay out as well: `Result<T, E>` and failures that end the program are what Rust has.

## Order
1. L1, L2, L3 with L4, L5, L7 and L9 at the same time, each on a branch of its own in its own work tree.
2. L6, L8, L10, L16.
3. L11, L12, L13, L14, L15.

A package is done when its probes are accepted, its programs give the same output on .NET and natively without and with optimization, wrong programs are rejected for the intended reason, a reviewer who did not write it found nothing that is open, and CI is green on both hosts.

## State
- Merged on the branch: L1, L2, L3, L4, L9 and L10 with L16. 50 of the 110 probes are accepted.
- Finished on branches of their own, each to be merged when the findings of its review are corrected: L5, L6, L7 without closures that own what they use, L12 with L14, and L15. L8 is in review. L11, L13, the owning closures and the order of tuples have not started.
- Reviews: L1, L2 and L9 done and corrected. L3 with L4, L5, L6, L7, L12 with L14 and L15 done, corrections in progress. L8 and L10 with L16 in progress.
- After the features: a profile of the JSON tool and of `POST /format`, which take about twice as long as in Rust ([benchmarks.md](benchmarks.md#results-on-windows-2026-12-28)).
