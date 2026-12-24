# SafeSharp

An experimental compiler that turns a strict subset of standard C# into native executables without a CLR or garbage collector. Every accepted source file is also an ordinary C# program with the same behavior under .NET.

> **Experimental.** It can compile realistic programs, such as the JSON formatter in [examples/v01](examples/v01), the small HTTP server in [examples/v02](examples/v02) and those in [examples/m5](examples/m5), [examples/m6](examples/m6), [examples/m7](examples/m7) and [examples/m8](examples/m8). Nothing here is a claim of production readiness, memory safety or performance.

## What works today
- **Values:** all integer types, `float`, `double`, `bool`, `char`, enums, structs and strings.
- **Objects:** sealed classes and arrays, also arrays of objects such as `Node?[]` ([ADR-0026](docs/decisions/ADR-0026-arrays-of-owners.md)). Each object has exactly one owner.
- **Lists and trees:** fields, variables and results that can be `null`, such as `Node?`. SafeSharp proves that there is an object before every use.
- **Members:** constructors, methods, properties, indexers, operators, and generic classes and methods for any type, and generic structs for types without references (`where T : unmanaged`).
- **Control flow:** every loop, `switch` as a statement and as an expression, patterns such as `c is >= '0' and <= '9'`, recursion and all operators.
- **Unions** of C# 15 with values: `union Pet(Cat, Dog);` ([ADR-0039](docs/decisions/ADR-0039-patterns.md)).
- **Errors as values:** `Result<T, E>` and `Option<T>` for values, in `SafeSharp.Core` ([ADR-0028](docs/decisions/ADR-0028-error-handling.md)).
- **References:** `ref`, `in`, `out`, `ref` and `ref readonly` locals. A loan ends at the last use of its reference, methods can return references, and methods, properties and indexers can lend an object without giving it away, such as `people[0]` ([ADR-0025](docs/decisions/ADR-0025-lifetimes.md)).
- **Console:** reading characters and lines, and writing text, numbers and interpolated strings, as UTF-8 ([ADR-0031](docs/decisions/ADR-0031-environment-contract.md)).
- **Library:** `List<T>`, `Stack<T>`, `Queue<T>`, `Dictionary<K, V>` and `HashSet<T>` for numbers and structs, the first four also for objects, arrays and other collections, such as `List<Person>` ([ADR-0021](docs/decisions/ADR-0021-owners-as-type-arguments.md)), and parts of `Math`, with the results and failures of .NET.
- **Interfaces** of the program as constraints of generic code, without boxing ([ADR-0034](docs/decisions/ADR-0034-interfaces.md)).
- **Files and sockets,** in `SafeSharp.Core`. The compiler rejects a program that forgets to close one ([ADR-0036](docs/decisions/ADR-0036-resources-and-files.md), [ADR-0037](docs/decisions/ADR-0037-sockets.md)).
- **Threads** that share objects for reading, and change what is in a `Locked<T>`. The ownership rules also exclude data races ([ADR-0038](docs/decisions/ADR-0038-threads.md)).

Everything else is rejected with a diagnostic. The [specification](docs/01-language-spec.md) has the complete list.

Not supported yet: floating-point numbers as text, inheritance, interfaces except as constraints of generic code, exceptions, delegates, `async`, and most of the .NET library. Objects always form trees. Parent pointers, doubly linked lists and graphs need indexes into arrays instead.

### Ownership
Assigning, passing or returning an object moves it, and the old variable can no longer be used. The native program frees each object when its owner goes away or gets another object.

~~~csharp
sealed class Buffer
{
    private int[] _items = new int[4];
    public int Count { get; private set; }

    public void Add(int item)
    {
        if (Count == _items.Length)
        {
            var larger = new int[Count * 2];
            for (int i = 0; i < Count; i++) larger[i] = _items[i];
            _items = larger;             // moves the new array in and frees the old one
        }

        _items[Count++] = item;
    }
}

static void Consume(Buffer buffer) { }   // frees the object

var a = new Buffer();
var b = a;                               // moves
Consume(b);
a.Add(1);                                // error SS200: a was moved
~~~

### Borrowing
`ref` and `in` borrow a variable, field or element for one call or until the end of the block. While a `ref` to something exists, nothing else can use it. Any number of `in` references can exist together, but nothing can change behind them. C# allows more; SafeSharp rejects it.

~~~csharp
static void Move(ref int from, ref int to, int amount) { from -= amount; to += amount; }
static int Size(in Buffer buffer) => buffer.Count;      // buffer.Add(1) would be error SS209

Move(ref account.Savings, ref account.Checking, 10);    // fine: different fields
Move(ref x, ref x, 10);                                 // error SS202: both references would reach x
~~~

### Null
`Node?` can be `null`, `Node` cannot. The official compiler only warns about a possible `null`. SafeSharp needs a proof, or a `!` that says that the program should fail in that case. An object can leave such a field, if the field gets a new value before anything else can see it.

~~~csharp
sealed class Node { public int Value; public Node? Next; }

static int Sum(in Node? list) => list == null ? 0 : list.Value + Sum(in list.Next);   // without the test: error SS212

static Node? TakeFirst(ref Node? list)
{
    var first = list;                                   // moves the whole list out
    if (first == null) return null;
    list = first.Next;                                  // puts the rest back; without this: error SS210
    first.Next = null;
    return first;
}
~~~

### Failures
Every index, division and array length is checked, and so is every `!`. Where .NET would throw an exception, the native program writes a message such as `safesharp: index out of range` and ends with exit status 134.

## Requirements
On Windows x64:
- PowerShell 7
- .NET SDK 11.0.101 (`global.json`; ADR-0020). `pwsh tools/windows/bootstrap.ps1 sdk` downloads it into `artifacts/`, checks it and prints the folder to put in front of `PATH` and into `DOTNET_ROOT`.
- Visual Studio or Build Tools with the C++ x64 tools, and a Windows 10/11 SDK
- LLVM 19.1.0 `opt.exe` and `llc.exe` of the Mono cross-compiler pack 10.0.12. `pwsh tools/windows/bootstrap.ps1` gets that pack from NuGet, checks it against `docs/toolchain-lock.json` and copies the tools into `artifacts/`. A compiler that was built in this repository finds them there; for any other, set `SAFESHARP_LLVM_BIN` to the folder that the script prints. No other place is searched. See [ADR-0002](docs/decisions/ADR-0002-toolchain.md).

Linux x64 is a second target ([ADR-0015](docs/decisions/ADR-0015-linux-x64-target.md)). With the runtime on glibc, it builds the same examples and fixtures as the Windows target. Programs run on a thread with a stack of 64 MiB, as on Windows. An error of reading or writing, other than a closed pipe, ends a program with a message and status 134, where .NET throws an exception ([ADR-0019](docs/decisions/ADR-0019-errors-of-reading-and-writing.md)). So do a `write` of 0 bytes and a `poll` that fails other than with `EINTR` on Linux, where .NET writes again, and a `_write` of fewer bytes than asked on Windows, where .NET goes on. On Windows, a program without a usable standard output drops it, and one without a standard input reads its end, as .NET does. On Linux, the checked heap of the tests uses `mmap`, so the tests that need it run there too. Exit statuses have 8 bits on Linux. It needs Debian or Ubuntu x64 with `gcc`, `libc6-dev`, `binutils` and `zlib1g` (for `libz.so.1`, which `opt` and `llc` load), and the .NET SDK. `tools/linux/bootstrap.sh` gets and checks LLVM 19.1.0 for Linux and prints the variables to export; `tools/linux/bootstrap.sh test` runs the tests with them, with a core file size limit of 1 byte that it sets through `prlimit` of util-linux, so that crashing tests leave no core dumps; it warns when `core_pattern` names a socket, for which the kernel ignores that limit. On a Claude Code cloud VM, the unit and integration tests passed on 2026-12-22 on b9574d1, the merge of M7 and M8 into `main`, apart from the 15 Windows-only tests, which were skipped ([docs/STATUS.md](docs/STATUS.md)). The merges made later that day on the owner's Windows computer, among them the hardening of ADR-0015 and the corrections of arrays of objects, had not run on Linux when this was written.

## Build and test
~~~powershell
pwsh tools/windows/bootstrap.ps1   # once; on Linux tools/linux/bootstrap.sh
dotnet build SafeSharp.slnx
dotnet test SafeSharp.slnx
~~~

The tests also need `rustc` 1.92.0 on the path, as an independent judge of ownership and borrowing, and so do the benchmarks. The compiler itself does not use it.

To run more random programs, set `SAFESHARP_FUZZ_SEED` and `SAFESHARP_FUZZ_COUNT` before `dotnet test`.

## Use
~~~powershell
$safesharp = "src/SafeSharp.Cli/bin/Debug/net11.0/safesharp.exe"
& $safesharp check examples/m1/Sum.cs
& $safesharp contracts examples/m8/Warehouse.cs   # what each method changes, takes and lends
& $safesharp emit-mir examples/m1/Sum.cs -o artifacts/sum.mir
& $safesharp emit-llvm examples/m1/Sum.cs -o artifacts/sum.ll
& $safesharp emit-mir examples/m1/Sum.cs -o -   # to standard output; also emit-llvm
& $safesharp build examples/m1/Sum.cs -o artifacts/sum.exe --opt 3
& artifacts/sum.exe; $LASTEXITCODE   # 55
& $safesharp build examples/m5/Calculator.cs -o artifacts/calculator.exe --opt 3
"1 + 2 * 3" | & artifacts/calculator.exe
& $safesharp build examples/m7/Ledger -o artifacts/ledger.exe --opt 3   # a folder: a program of several files
~~~

The output directory must exist. [docs/contracts.md](docs/contracts.md) describes the output of `contracts`.

## Benchmarks
[docs/benchmarks.md](docs/benchmarks.md) has measurements against .NET, Native AOT and Rust, with their limits. To repeat them on an otherwise idle machine with Windows or Linux:

~~~powershell
dotnet run --project tests/SafeSharp.Benchmarks -c Release -- artifacts/benchmarks.md
~~~

## How it works
Roslyn parses and type-checks the source. Two allowlists, one over syntax and one over bound operations, reject anything unsupported. The program is lowered to a small typed MIR. Ownership analysis reports uses of moved objects and inserts every free. Borrow analysis reports conflicting references. Null analysis reports uses of `null`. A separate verifier checks the result, which is then translated to LLVM IR, and the LLVM verifier checks that before optimization and linking.

| Project | Responsibility |
| --- | --- |
| `SafeSharp.IR` | MIR, its printer and verifier, diagnostics |
| `SafeSharp.Analysis` | Move, borrow and null checking, insertion of frees |
| `SafeSharp.Frontend.Roslyn` | C# compilation, allowlists, lowering |
| `SafeSharp.Backend.LLVM` | LLVM IR emission, toolchain discovery and execution |
| `SafeSharp.Cli` | Command line |

## Documentation
[Status](docs/STATUS.md) · [Direction](docs/DIRECTION.md) · [Language](docs/01-language-spec.md) · [Architecture](docs/02-architecture.md) · [Verification](docs/03-verification.md) · [Roadmap](docs/04-roadmap.md) · [Diagnostics](docs/diagnostics.md) · [Contracts](docs/contracts.md) · [Benchmarks](docs/benchmarks.md) · [Decisions](docs/decisions/README.md) · [Third-party components](THIRD_PARTY_NOTICES.md)

## License
[MIT](LICENSE). Third-party components keep their own licenses; see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
