# SafeSharp

An experimental compiler that turns a strict subset of standard C# into native executables without a CLR or garbage collector. Every accepted source file is also an ordinary C# program and is meant to behave the same under .NET.

> **Experimental.** It can compile realistic programs, such as the JSON formatter in [examples/v01](examples/v01), the small HTTP server in [examples/v02](examples/v02) and those in [examples/m5](examples/m5), [examples/m6](examples/m6), [examples/m7](examples/m7) and [examples/m8](examples/m8). Nothing here is a claim of production readiness, memory safety or performance.

## What works today
- **Values:** the integer types from `sbyte` to `ulong`, `float`, `double`, `bool`, `char`, enums, structs and strings.
- **Objects:** sealed classes and arrays, also arrays of objects such as `Node?[]` ([ADR-0026](docs/decisions/ADR-0026-arrays-of-owners.md)). Each object has exactly one owner, unless it is in a `Shared<T>`, which can have any number of them ([ADR-0054](docs/decisions/ADR-0054-shared-objects.md), [examples/m9/Symbols.cs](examples/m9/Symbols.cs)).
- **Lists and trees:** fields, variables and results that can be `null`, such as `Node?`. SafeSharp proves that there is an object before every use.
- **Members:** constructors, methods, properties, indexers, operators, and generic classes and methods for any type, and generic structs for types without references (`where T : unmanaged`).
- **Control flow:** every loop, `switch` as a statement and as an expression, patterns such as `c is >= '0' and <= '9'`, recursion and the operators on numbers and `bool`.
- **Unions** of C# 15 with numbers, enums, structs and classes: `union Pet(Cat, Dog);`. A string needs a struct around it ([ADR-0039](docs/decisions/ADR-0039-patterns.md)).
- **Errors as values:** `Result<T, E>` and `Option<T>` in `SafeSharp.Core`, for values, strings, objects and collections, such as `Result<JsonValue, JsonError>` in [examples/m8/Settings.cs](examples/m8/Settings.cs) ([ADR-0028](docs/decisions/ADR-0028-error-handling.md), [ADR-0030](docs/decisions/ADR-0030-kinds.md)).
- **References:** `ref`, `in`, `out`, `ref` and `ref readonly` locals. A loan ends at the last use of its reference, methods can return references, and methods, properties and indexers can lend an object without giving it away, such as `people[0]` ([ADR-0025](docs/decisions/ADR-0025-lifetimes.md)).
- **Console:** reading characters and lines, and writing text, numbers and interpolated strings, as UTF-8 ([ADR-0031](docs/decisions/ADR-0031-environment-contract.md)).
- **The program and its surroundings:** `Main(string[] args)`, `Environment.Exit`, environment variables, `Console.Error`, `Stopwatch` ([ADR-0045](docs/decisions/ADR-0045-program-and-surroundings.md)).
- **Library:** `List<T>`, `Stack<T>`, `Queue<T>`, `Dictionary<K, V>` and `HashSet<T>` for values and strings, the first four also for objects, arrays and other collections, such as `List<Person>` ([ADR-0021](docs/decisions/ADR-0021-owners-as-type-arguments.md)), `StringBuilder` and parts of `Math`, with the results and failures of .NET. Keys and elements of a set cannot be `float` or `double`. [The library](docs/library.md) lists every member.
- **Tuples,** also with objects, deconstruction and swaps, nullable values such as `int?`, `record struct` and `with` ([ADR-0048](docs/decisions/ADR-0048-tuples-and-small-data-types.md)).
- **Interfaces** of the program as constraints of generic code, without boxing ([ADR-0034](docs/decisions/ADR-0034-interfaces.md)).
- **Delegates and lambdas** as arguments and in local variables. A lambda borrows what it captures ([ADR-0049](docs/decisions/ADR-0049-closures.md)).
- **Objects behind an interface**, as `Box<dyn Trait>` and `&dyn Trait` of Rust: variables, fields and collections of an interface type, and patterns that ask for the class ([ADR-0051](docs/decisions/ADR-0051-objects-behind-interfaces.md)). [Formulas.cs](examples/m9/Formulas.cs) is a tree of expressions.
- **Files and sockets,** in `SafeSharp.Core`. The compiler rejects a program that forgets to close one ([ADR-0036](docs/decisions/ADR-0036-resources-and-files.md), [ADR-0037](docs/decisions/ADR-0037-sockets.md)).
- **Threads** that share objects for reading, and change what is in a `Locked<T>`. The ownership rules are designed to exclude data races; the locks themselves are trusted code ([ADR-0038](docs/decisions/ADR-0038-threads.md)).

Everything else is rejected with a diagnostic. The [specification](docs/01-language-spec.md) says what the language has, and [the library](docs/library.md) which members of .NET.

Not supported yet: top-level statements, inheritance, interfaces of .NET, `catch` and `finally`, delegates in fields and results, local functions, LINQ, `async`, record classes, `?.`, extension methods, static fields and properties (`const` works), arrays with several dimensions, collection expressions, enums as text, and most of the .NET library, such as `Random` and `DateTime`. [Known limits](docs/known-limits.md) lists what is different from .NET, and valid programs that are rejected. Objects always form trees. Parent pointers, doubly linked lists and graphs need indexes into arrays instead.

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
`ref` and `in` borrow a variable, field or element for one call, or until the last use of the reference. While a `ref` to something exists, nothing else can use it. Any number of `in` references can exist together, but nothing can change behind them. C# allows more; SafeSharp rejects it.

~~~csharp
static void Move(ref int from, ref int to, int amount) { from -= amount; to += amount; }
static int Size(in Buffer buffer) => buffer.Count;      // buffer.Add(1) would be error SS209

Move(ref account.Savings, ref account.Checking, 10);    // fine: different fields
Move(ref x, ref x, 10);                                 // error SS202: both references would reach x
~~~

Three patterns that you will need early:

~~~csharp
int last = items.Length - 1;                            // before the call: 'items' is borrowed during it (SS208)
Sort(ref items, 0, last);

ref readonly Node? node = ref _first;                   // walks a list without taking it apart; 'var node = _first' would move it (SS210)
while (node != null) node = ref node.Next;

static Person? Take(ref Person? place)                  // takes an object out of an array: 'Take(ref people[i])' leaves null there
{
    var person = place;
    place = null;
    return person;
}
~~~

### Null
`Node?` can be `null`, `Node` cannot. The official compiler only warns about a possible `null`. SafeSharp needs a proof, or a `!` directly before a member or an index, as in `list!.Value`, which says that the program should fail in that case. An object can leave such a field, if the field gets a new value before anything else can see it.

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

### Errors
A method that can fail returns a `Result<T, E>`. The value and the error can be objects. Looking at a result leaves it as it is, and `Unwrap()` moves the object out of it.

~~~csharp
static Result<Node, string> Parse(string text)
{
    if (text.Length == 0) return new Err<string>("nothing there");
    return new Ok<Node>(new Node { Value = text.Length });
}

var parsed = Parse(text);
if (parsed is Ok<Node> ok) Console.WriteLine(ok.Value.Value);   // only looks
if (parsed.IsErr) return new Err<string>(parsed.UnwrapErr());   // passes the error on
Node node = parsed.Unwrap();                                    // parsed.IsOk after this: error SS200
~~~

[examples/m8/Settings.cs](examples/m8/Settings.cs) is a whole program that handles errors like this.

### Failures
Every index, division and array length is checked, and so is every `!`. Where .NET would throw an exception, the native program writes a message such as `safesharp: Program.cs:12: index out of range` and ends with exit status 134. In `checked`, an overflow is such a failure, and `throw new InvalidOperationException("...")` makes one with a text of your own. Nothing can catch it ([ADR-0046](docs/decisions/ADR-0046-failures.md)).

## Requirements
On Windows x64:
- PowerShell 7
- .NET SDK 11.0.101 (`global.json`; ADR-0020). `pwsh tools/windows/bootstrap.ps1 sdk` downloads it into `artifacts/`, checks it and prints its folder. Each new window needs the variables again, also for programs outside of this repository:
  ~~~powershell
  $sdk = pwsh tools/windows/bootstrap.ps1 sdk
  $env:DOTNET_ROOT = $sdk; $env:PATH = "$sdk;$env:PATH"
  ~~~
- Visual Studio or Build Tools with the C++ x64 tools, and a Windows 10/11 SDK
- LLVM 19.1.0 `opt.exe` and `llc.exe` of the Mono cross-compiler pack 10.0.12. `pwsh tools/windows/bootstrap.ps1` gets that pack from NuGet, checks it against `docs/toolchain-lock.json` and copies the tools into `artifacts/`. A compiler that was built in this repository finds them there; for any other, set `SAFESHARP_LLVM_BIN` to the folder that the script prints. No other place is searched. See [ADR-0002](docs/decisions/ADR-0002-toolchain.md).

On Linux x64 ([ADR-0015](docs/decisions/ADR-0015-linux-x64-target.md)):
- Debian or Ubuntu with glibc 2.34 or later, `gcc`, `libc6-dev`, `binutils`, `zlib1g` and ICU, which .NET needs (`libicu74` on Ubuntu 24.04)
- .NET SDK 11.0.101. From the root of this repository, this downloads it, compares it with the hash in [docs/toolchain-lock.json](docs/toolchain-lock.json) and unpacks it. Each new shell needs the last line again:
  ~~~bash
  curl -fLO https://builds.dotnet.microsoft.com/dotnet/Sdk/11.0.101/dotnet-sdk-11.0.101-linux-x64.tar.gz
  echo "$(sed -n '/"dotnetSdkCloud"/s/.*"sha512": "\([0-9a-f]*\)".*/\1/p' docs/toolchain-lock.json)  dotnet-sdk-11.0.101-linux-x64.tar.gz" | sha512sum --check &&
    mkdir -p ~/dotnet-11.0.101 && tar -xzf dotnet-sdk-11.0.101-linux-x64.tar.gz -C ~/dotnet-11.0.101
  export DOTNET_ROOT=~/dotnet-11.0.101 PATH=~/dotnet-11.0.101:$PATH
  ~~~
- LLVM 19.1.0: `tools/linux/bootstrap.sh` gets and checks it. The variables that it prints are only needed for a compiler that was not built in this repository. `tools/linux/bootstrap.sh test` runs the tests with them, without core dumps of the tests that crash on purpose.

Both targets build the same programs, and CI tests both.

## Build and test
With the .NET SDK of "Requirements" in `PATH`:

~~~powershell
git clone https://github.com/abrahamFerga/safesharp
cd safesharp
pwsh tools/windows/bootstrap.ps1   # once; on Linux tools/linux/bootstrap.sh
dotnet build SafeSharp.slnx
dotnet test SafeSharp.slnx         # optional; takes about an hour
~~~

The tests also need `rustc` 1.92.0 on the path, as an independent judge of ownership and borrowing, and so do the benchmarks. The compiler itself does not use it.

To run more random programs, set `SAFESHARP_FUZZ_SEED` and `SAFESHARP_FUZZ_COUNT` before `dotnet test`.

## Your first program
Make a folder **outside** of this repository, whose settings are not meant for programs. `<repo>` is this repository.

~~~bash
dotnet new console -o hello
dotnet add hello reference <repo>/src/SafeSharp.Core/SafeSharp.Core.csproj   # only for 'using SafeSharp;'
~~~

In `hello/hello.csproj`, add this line to the `PropertyGroup`. A native program behaves the same on every machine; without the line, .NET sorts, compares and formats as the language settings of the machine say:

~~~xml
<InvariantGlobalization>true</InvariantGlobalization>
~~~

Replace `hello/Program.cs`. The one of the template has a top-level statement, which SafeSharp does not support:

~~~csharp
using System;                       // always needed; there are no implicit usings

static class Program                // this name; every class is 'static' or 'sealed'
{
    static void Main()              // or 'int', and with 'string[] args'
    {
        while (true)
        {
            string? line = Console.ReadLine();   // not inside the condition of the loop: SS212
            if (line == null) break;
            Console.WriteLine($"Hello, {line}!");
        }
    }
}
~~~

The same file runs on .NET and natively:

~~~bash
echo you | dotnet run --project hello
dotnet <repo>/src/SafeSharp.Cli/bin/Debug/net11.0/safesharp.dll build hello -o hello.out --opt 3
echo you | ./hello.out
~~~

If the compiler rejects your program, [What to write instead](docs/diagnostics.md#what-to-write-instead) has the usual ways out.

The compiler takes the `.cs` files of the folder. Of the project file it reads only whether that line is there, for the warning SS104. If you built with `-c Release`, the path has `Release` instead of `Debug`. In PowerShell, give the output the name `hello.exe` and run `echo you | .\hello.exe`.

## Use
In PowerShell. In bash, write `safesharp=src/SafeSharp.Cli/bin/Debug/net11.0/safesharp`, then `$safesharp check ...`, and `echo $?` for the exit code.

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
$env:DisableTransitiveFrameworkReferenceDownloads = "true"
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
[Status](docs/STATUS.md) · [Direction](docs/DIRECTION.md) · [Language](docs/01-language-spec.md) · [Library](docs/library.md) · [Architecture](docs/02-architecture.md) · [Verification](docs/03-verification.md) · [Roadmap](docs/04-roadmap.md) · [Diagnostics](docs/diagnostics.md) · [Contracts](docs/contracts.md) · [Known limits](docs/known-limits.md) · [Benchmarks](docs/benchmarks.md) · [Decisions](docs/decisions/README.md) · [Third-party components](THIRD_PARTY_NOTICES.md)

## License
[MIT](LICENSE). Third-party components keep their own licenses; see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
