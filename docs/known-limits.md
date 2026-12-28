# Known limits

What v0.1 does not do, does differently from .NET, or rejects although it would be right. [The specification](01-language-spec.md) says what the language is, and [diagnostics.md](diagnostics.md) explains each error code.

**What the tests show.** They are evidence and not a proof. Nobody claims that SafeSharp is sound, ready for production or fast. Roslyn, LLVM, the C runtime, the linker and the runtime functions of SafeSharp are trusted. No sanitizer builds exist; the checked heap of the tests covers the heap, not the stack.

## Different from .NET
- **Failures:** where .NET throws an exception (wrong index, division by zero, overflow in `checked`, `null` behind `!`, out of memory, an error of reading or writing), a native program writes a message and ends with status 134. Nothing is freed or closed first; the system does that. With `--opt 3`, an array that the program does not need may not be allocated at all, so a program can go on where .NET runs out of memory. After an input or output error, the bytes written before it can differ ([ADR-0019](decisions/ADR-0019-errors-of-reading-and-writing.md)).
- **Endless recursion** can run for ever with `--opt 3`, because LLVM may turn it into a loop. Otherwise it ends with `0xC00000FD` on Windows and SIGSEGV on Linux, without a message. In two of twelve early CI runs on Windows it was `0xC0000005`; a cause is corrected, and 100 later runs passed. A failure in the last few KB of the stack can end with one of these codes instead of 134 ([ADR-0010](decisions/ADR-0010-recursion.md)).
- **Text is UTF-8,** whatever the system says. A Windows console with another code page shows characters outside ASCII wrongly until `chcp 65001` ([ADR-0031](decisions/ADR-0031-environment-contract.md)).
- **Input typed into a terminal** and ended with Ctrl-D in the middle of a line can give other lines than on .NET ([ADR-0033](decisions/ADR-0033-collections-of-strings.md)).
- **`throw`** ends the program with a message and status 134; nothing can catch an exception, and no object of one exists. .NET writes a stack trace, SafeSharp only the line of the `throw` ([ADR-0046](decisions/ADR-0046-failures.md)).
- **Environment variables** whose name starts with `=`, which Windows has for the current folder of a drive, are never found ([ADR-0045](decisions/ADR-0045-program-and-surroundings.md)).
- **`Environment.ProcessorCount`** counts the processors that the process may use. .NET also looks at the limits of a container.
- **Exit statuses** have 8 bits on Linux, for every program.

## Valid programs that are rejected
A variable or a second method helps in most cases.
- **A moved variable stays moved,** also if a comparison shows that it was `null`.
- **Proofs about `null`** are local to a method and follow only direct comparisons, not a `bool` that holds the result, and not an assignment inside of a comparison: instead of `while ((line = Console.ReadLine()) != null)`, write `while (true)` with `string? line = Console.ReadLine(); if (line == null) break;`. A call between the parts of an interpolated string ends them if it can change the object. Elements need `a[i]!`, because each access evaluates the index again (SS212).
- **Calls that may replace an object while it is in use** (SS202): `Last = Pop();` if `Pop` can replace an object inside of its own; `a[0]!.Next = Take(ref a[1]);`, because the compiler does not compare indexes; `list.Add(ClearAndNew(ref list))`; and a method that fills a collection of its own and gets an object of the same type.
- **References:** a loan of a part that was named through a reference lasts as long as that reference. A variable with a lent object moves on only through a field, so `n = n.Following()` is rejected. A `ref` variable that walks a list and reads `n.Items.Length` or a property makes the method exclusive (SS209). See "Differences from Rust" in [ADR-0025](decisions/ADR-0025-lifetimes.md).
- **Structs with objects** move as a whole: after `var b = a;`, not even a number of `a` can be read. A method that is not `readonly` cannot be called on a `readonly` field with such a struct, even if it changes only the object. `public S Current => _s;` is SS210; use `ref readonly`. An operator takes its operands, so `a == b` moves them; so do the operators of a class. Write a method with `in` parameters instead. After a move only a new value for the whole struct helps, not one for each field; so an `out` variable that a loop declares and moves must get its next value as a whole. A method on a property needs arguments that change nothing, not even a local variable. They cannot be elements of arrays or collections, or type arguments ([ADR-0030](decisions/ADR-0030-kinds.md)).
- **Objects behind an interface** ([ADR-0051](decisions/ADR-0051-objects-behind-interfaces.md)): a loop cannot walk down a tree with a variable (`e = add.L;`); use recursion. The variable of a pattern does not take an object out of a field without `?` (SS210). `foreach (IShape s in squares)` with a `List<Square>` and a `switch` expression that gives objects are rejected. Code and compile time grow with the number of classes behind an interface times its methods.
- **Generic code without a constraint** treats a `T` as an object: `T b = a;` moves `a`. `where T : unmanaged` helps.
- **`var x = o.Part;`** would take the object out of `o`, so it is an error (SS210). Use `o.Part` in place, or pass a field with `in o.Part`; C# itself does not allow `in` for a property `{ get; }`.

## Library
- Keys, and elements of a `HashSet`, are integers, `bool`, `char`, strings, enums, structs of these, and types of the program with `IEquatable<T>` and `GetHashCode()`. `Sort` has no overload with a comparison. `ToArray`, `TryPeek` and `TryGetValue` need values or strings. [library.md](library.md) lists every member.
- **A failure inside `CompareTo` during `Sort` or `BinarySearch`** ends the program with its own reason. .NET puts it into an `InvalidOperationException`.
- If different keys have the same hash, `Dictionary` and `HashSet` can call `Equals` for them in another order than .NET after keys were removed. Only an `Equals` with an output of its own, or one that lies, shows this ([ADR-0052](decisions/ADR-0052-own-comparisons.md)).
- **After a failure, also a `throw`, `Dispose` of the program does not run.** .NET writes the message of an unhandled exception and then still disposed what was open when we measured it ([ADR-0058](decisions/ADR-0058-own-disposables.md)).
- A class with `IDisposable` cannot be in a field or collection or behind an interface, and cannot own a file.
- `Math.Pow`, `Sin`, `Exp`, `Log` and the like are missing: .NET takes them from the C runtime of the host, so their last bits differ between systems. Except for `Array.Sort`, the methods of `Array`, `string.Join` and `string.Concat` work with values and strings, not with objects ([ADR-0043](decisions/ADR-0043-text-numbers-and-bits.md)).
- No member takes an object out of a `List<T>` at an index, because .NET has none. `Stack`, `Queue` and `Dictionary` give objects out.
- The text of a `double` or `float` has the notation of the pinned .NET 11 (`1E+17`, but `10000000000000000`), and `F` rounds an exact middle to the even digit. Older versions of .NET do both differently. Formats other than `F`, `G` and `R` are rejected ([ADR-0044](decisions/ADR-0044-floating-point-text.md)).
- Changing a collection inside its own loop is always rejected; .NET throws only for some changes.
- Each `Console.Write` is one system call, as on .NET. A program that writes much should build its text first.
- Servers listen only on 127.0.0.1, and a program cannot connect to others ([ADR-0037](decisions/ADR-0037-sockets.md)).
- Threads can wait for each other for ever. The rules of the compiler are designed to exclude data races and a `Change` that waits for itself, not deadlocks; the locks are trusted code ([ADR-0038](decisions/ADR-0038-threads.md)).
- Results, options and other unions cannot be in structs, arrays or collections, also not with values only; a field of a class can have one, and generic code cannot have a `Result<T, E>` whose `T` can be an object ([ADR-0030](decisions/ADR-0030-kinds.md), section 9). Unions hold objects of classes and structs with objects, but no arrays, collections or other unions as such. `if (u is Good g && g.K > 3) return g.Value;` takes the union also if the second test fails: test with one pattern and take with a second one inside ([ADR-0030](decisions/ADR-0030-kinds.md), section 8).
- Checking a `switch` over a union with 200 cases takes up to a minute. The C# compiler alone takes a third of that.

## Compiler
- **Targets:** Windows x64, and Debian or Ubuntu on x64 with glibc 2.34 or later. Other hosts are refused (SS300).
- **Time and memory:** `build --opt 3` takes minutes for a method that creates more than about a thousand strings, and ends with SS300 for several thousand. Many early returns while many owners live make large code ([ADR-0005](decisions/ADR-0005-ownership.md)). Types that grow without end can use up the memory of the compiler ([ADR-0021](decisions/ADR-0021-owners-as-type-arguments.md)). A method that lends is compiled twice. Hundreds of classes that can all contain each other make code that grows with the square of their number ([ADR-0014](decisions/ADR-0014-nullable-owners.md)), and `--opt 3` ends with SS300 at about 800.
- **The output path** (`-o`) must be a regular file or not exist. The compiler trusts the person who runs it: a path that someone else changes at the same moment is not detected, some special files of Windows are not recognized, and a link to a file is replaced by the output.
- **Input:** a FIFO whose name ends in `.cs` makes the compiler wait.

## Speed
[benchmarks.md](benchmarks.md) has the numbers. Slower than .NET in the measurements: many small objects and strings on one thread, and with them the JSON tool against Native AOT and `POST /format` of the API. No measurement on a quiet computer exists yet.
