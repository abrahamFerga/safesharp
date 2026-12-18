# SafeSharp

An experimental compiler that turns a strict subset of standard C# into native executables without a CLR or garbage collector. Every accepted source file is also an ordinary C# program with the same behavior under .NET.

> **Experimental.** The current milestone (M5) can compile realistic programs of one file, such as those in [examples/m5](examples/m5). Nothing here is a claim of production readiness, memory safety or performance.

## What works today
- **Values:** all integer types, `float`, `double`, `bool`, `char`, enums, structs and strings.
- **Objects:** sealed classes and arrays. Each object has exactly one owner.
- **Members:** constructors, methods, properties, indexers, operators, and generic classes, structs and methods over types without references (`where T : unmanaged`).
- **Control flow:** every loop, `switch`, recursion and all operators.
- **References:** `ref`, `in`, `out`, `ref` and `ref readonly` locals.
- **Console:** reading characters, and writing text, numbers and interpolated strings.

Everything else is rejected with a diagnostic. The [specification](docs/01-language-spec.md) has the complete list.

Not supported yet: `null`, arrays of objects, strings that are created at run time, inheritance and interfaces, exceptions, delegates, threads, and most of the .NET library. Without `null` there are no linked lists or trees; programs use indexes into arrays instead.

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

### Failures
Every index, division and array length is checked. Where .NET would throw an exception, the native program writes a message such as `safesharp: index out of range` and ends with exit status 134.

## Requirements
- Windows x64
- .NET SDK 10.0.4xx
- Visual Studio or Build Tools with the C++ x64 tools, and a Windows 10/11 SDK
- LLVM 19.1.0 `opt.exe` and `llc.exe`. Found automatically if a .NET mobile workload installed them; otherwise set `SAFESHARP_LLVM_BIN`. See [ADR-0002](docs/decisions/ADR-0002-toolchain.md).

## Build and test
~~~powershell
dotnet build SafeSharp.slnx
dotnet test SafeSharp.slnx
~~~

The tests also need `rustc` 1.92.0 on the path, as an independent judge of ownership and borrowing, and so do the benchmarks. The compiler itself does not use it.

To run more random programs, set `SAFESHARP_FUZZ_SEED` and `SAFESHARP_FUZZ_COUNT` before `dotnet test`.

## Use
~~~powershell
$safesharp = "src/SafeSharp.Cli/bin/Debug/net10.0/safesharp.exe"
& $safesharp check examples/m1/Sum.cs
& $safesharp emit-mir examples/m1/Sum.cs -o artifacts/sum.mir
& $safesharp emit-llvm examples/m1/Sum.cs -o artifacts/sum.ll
& $safesharp build examples/m1/Sum.cs -o artifacts/sum.exe --opt 3
& artifacts/sum.exe; $LASTEXITCODE   # 55
& $safesharp build examples/m5/Calculator.cs -o artifacts/calculator.exe --opt 3
"1 + 2 * 3" | & artifacts/calculator.exe
~~~

The output directory must exist.

## Benchmarks
[docs/benchmarks.md](docs/benchmarks.md) has preliminary measurements against .NET and Rust, with their limits. To repeat them on an otherwise idle machine:

~~~powershell
dotnet run --project tests/SafeSharp.Benchmarks -c Release -- artifacts/benchmarks.md
~~~

## How it works
Roslyn parses and type-checks the source. Two allowlists, one over syntax and one over bound operations, reject anything unsupported. The program is lowered to a small typed MIR. Ownership analysis reports uses of moved objects and inserts every free. Borrow analysis reports conflicting references. A separate verifier checks the result, which is then translated to LLVM IR, and the LLVM verifier checks that before optimization and linking.

| Project | Responsibility |
| --- | --- |
| `SafeSharp.IR` | MIR, its printer and verifier, diagnostics |
| `SafeSharp.Analysis` | Move and borrow checking, insertion of frees |
| `SafeSharp.Frontend.Roslyn` | C# compilation, allowlists, lowering |
| `SafeSharp.Backend.LLVM` | LLVM IR emission, toolchain discovery and execution |
| `SafeSharp.Cli` | Command line |

## Documentation
[Status](docs/STATUS.md) · [Language](docs/01-language-spec.md) · [Architecture](docs/02-architecture.md) · [Verification](docs/03-verification.md) · [Roadmap](docs/04-roadmap.md) · [Diagnostics](docs/diagnostics.md) · [Benchmarks](docs/benchmarks.md) · [Decisions](docs/decisions/README.md) · [Third-party components](THIRD_PARTY_NOTICES.md)

## License
[MIT](LICENSE). Third-party components keep their own licenses; see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
