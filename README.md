# SafeSharp

An experimental compiler that turns a strict subset of standard C# into native executables without a CLR or garbage collector. Every accepted source file is also an ordinary C# program with the same behavior under .NET.

> **Experimental.** The current milestone (M3) supports `int`, `bool`, static methods, heap objects with a single owner, and references that last until the end of a block or call. Arrays do not exist yet. Nothing here is a claim of production readiness, memory safety or performance.

## What works today
One file with a `static class Program`, a `static int Main()` and other non-recursive static methods, using `int` and `bool` locals and parameters, `+ - *`, comparisons, `! && ||`, assignment, `if`/`else`, `while`, `return` and calls. Everything else is rejected with a diagnostic.

The file can also declare sealed classes with `int` and `bool` fields. Each object has exactly one owner. Assigning, passing or returning it moves it, and the old variable can no longer be used. The native program frees each object when its owner goes away, without a garbage collector.

~~~csharp
sealed class Box
{
    public int Value;
}

static class Program
{
    static int Take(Box box) { return box.Value; }   // frees the object

    static int Main()
    {
        var a = new Box();
        a.Value = 42;
        var b = a;          // moves
        return Take(b);     // using a or b after this is an error
    }
}
~~~

`ref` and `in` borrow an `int` or `bool` variable or field. While a `ref` to a variable exists, nothing else can use that variable. Any number of `in` references can exist together, but the variable cannot change meanwhile. C# allows both; SafeSharp rejects them.

~~~csharp
static void Add(scoped ref int a, scoped ref int b) { a = a + b; }

Add(ref x, ref y);   // fine
Add(ref x, ref x);   // error SS202: both references would reach x
~~~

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

The tests also need `rustc` 1.92.0 on the path, as an independent judge of ownership and borrowing. The compiler itself does not use it.

To run more random programs, set `SAFESHARP_FUZZ_SEED` and `SAFESHARP_FUZZ_COUNT` before `dotnet test`.

## Use
~~~powershell
$safesharp = "src/SafeSharp.Cli/bin/Debug/net10.0/safesharp.exe"
& $safesharp check examples/m1/Sum.cs
& $safesharp emit-mir examples/m1/Sum.cs -o artifacts/sum.mir
& $safesharp emit-llvm examples/m1/Sum.cs -o artifacts/sum.ll
& $safesharp build examples/m1/Sum.cs -o artifacts/sum.exe --opt 3
& artifacts/sum.exe; $LASTEXITCODE   # 55
~~~

The output directory must exist.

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
[Status](docs/STATUS.md) · [Language](docs/01-language-spec.md) · [Architecture](docs/02-architecture.md) · [Verification](docs/03-verification.md) · [Roadmap](docs/04-roadmap.md) · [Diagnostics](docs/diagnostics.md) · [Decisions](docs/decisions/README.md) · [Third-party components](THIRD_PARTY_NOTICES.md)
