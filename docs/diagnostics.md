# Diagnostics

Codes are stable. Messages may improve. Errors and warnings of the official C# compiler keep their own `CSxxxx` code.

| Code | Meaning | Exit code |
| --- | --- | --- |
| CSxxxx | Reported by the official C# compiler. Errors reject the program; warnings do not. | 1 (errors) |
| SS001 | A source file cannot be read. A folder has no source file, or has a link to a folder in it, see [ADR-0032](decisions/ADR-0032-several-files.md). | 3 |
| SS002 | A source file is not valid UTF-8, or UTF-16 with a byte order mark. | 1 |
| SS100 | Valid C# that is outside the supported subset. | 1 |
| SS101 | The entry point is not `static int Main()` or `static void Main()`, both also with the parameter `string[] args`, in a class named `Program`. | 1 |
| SS103 | The program exceeds a size limit: 250 nested syntax levels, 5 arrays inside each other in one type that the source writes, 1,024 fields in a type including those of structs inside it, 1,024 parameters per method, 1,000 combinations of type arguments in the native program, in one generic method that is checked on its own or in the keys of a collection, 1,000 operations in the value of a `static readonly` field, 1,000 types inside the type arguments of one type or method, 1,000 variables that one delegate captures, 1,000 copies for lambdas around themselves, 20,000 copies of methods for all lambdas and sequences, 200,000 instructions in those copies except the first of each method, or in one method 1,000 copies of iterators or of the bodies of loops over them, 15,000 instructions in all these copies, or 6,000 levels of statements inside each other in iterators ([ADR-0053](decisions/ADR-0053-iterators.md)). | 1 |
| SS104 | A warning, at most one for each compilation: the program uses something that depends on the culture on .NET, such as `CompareTo`, `ToUpper()`, sorting strings or the text of a `double`, and its project file does not set `InvariantGlobalization` to `true`. A native program always has the invariant culture. The compiler looks for the nearest `.csproj` at or above the file with `Main` and for a `Directory.Build.props` above it. It only reads their XML, without conditions and other imports; if it finds no project or cannot read it, there is no warning. See [ADR-0043](decisions/ADR-0043-text-numbers-and-bits.md). | 0 |
| SS200 | An owner is used after it was moved, or an object from which a part was moved. In generic code, a value of a type parameter without a constraint is an owner. | 1 |
| SS201 | An owner is moved while it is borrowed. | 1 |
| SS202 | A new reference conflicts with an existing one to the same place, or could replace an object that the statement still uses. | 1 |
| SS203 | A returned reference or lent object can refer to something that ends with the method or that the caller lends only for the call (`scoped`), or a span is used after the block that has its array or string. See [ADR-0025](decisions/ADR-0025-lifetimes.md) and [ADR-0050](decisions/ADR-0050-spans.md). | 1 |
| SS204 | Like SS200, but the owner or part was only moved on some path to this point. | 1 |
| SS206 | Use of a method, constructor or property that is neither declared in the program nor listed in [library.md](library.md). | 1 |
| SS208 | A variable is read or assigned while a reference to it forbids that: a reference that is used later, or the result of a method that can refer to it. A loan ends with the last use of its reference, see [ADR-0025](decisions/ADR-0025-lifetimes.md). | 1 |
| SS209 | Something is changed through a shared reference (`in` or `ref readonly`), or through an object that a method lends only for reading, or something in a `Shared<T>`. Share a `Locked<T>` to change its content. | 1 |
| SS210 | An owner is moved out of a field or a reference that cannot be `null`, or it is not assigned again before the last use of the reference. An element of an array of objects, or a part of the object in one, is moved out. A lent object is given away, a variable with one is assigned something other than a part of it or passed by `ref`, or a method gives an object on one path and lends one on another. | 1 |
| SS211 | A constructor does not give a value to a field that has no default value, or uses it before. Or a lambda would be the first to assign a variable with an object. | 1 |
| SS212 | `null`, or a value that can be `null`, is used where an object or a string is needed. A field of a struct is a `string`, object, array or collection without `?`, or an array of `string` is created without its elements. The element type of an array of objects or arrays lacks `?`. A type argument has a `?` where another type is needed that lacks it, or the reverse. | 1 |
| SS213 | A `switch` expression has no arm for some value. The official compiler only warns, and .NET throws an exception. An enum always needs `_`, because it can have values without a name. See [ADR-0039](decisions/ADR-0039-patterns.md). | 1 |
| SS214 | A resource, such as an open file or an object of a class with `IDisposable`, is not closed on every path. Only `using` closes one, and .NET would leave it open until the garbage collector finds it. Declare a variable for it with `using var`, or return it. See [ADR-0036](decisions/ADR-0036-resources-and-files.md) and [ADR-0058](decisions/ADR-0058-own-disposables.md). | 1 |
| SS300 | The native toolchain is missing, has the wrong version or failed, or the output cannot be written, also the standard output with `-o -`. Also: the output path names the source, on Linux, or an existing file that is not a regular file, such as a device, a named pipe, a FIFO, a socket or a folder, or the output path cannot be checked ([ADR-0015](decisions/ADR-0015-linux-x64-target.md)). Also: the program needs a runtime function that the host's target does not have ([ADR-0015](decisions/ADR-0015-linux-x64-target.md)); since step 4, every function that a program can use exists on both targets. | 3 |
| SS900 | Internal compiler error. Always a SafeSharp bug. | 3 |

## What to write instead
For the errors that are most common at first:

| Code | Instead |
| --- | --- |
| SS200, SS204 | Pass an object with `in` to a method that only reads it, and with `ref` to one that changes it. Without them, the call takes it. If several places need the same object, put it into a `Shared<T>`. |
| SS202 | Two parts of one array that change at the same time: `Spans.Split(span, middle, out var left, out var right);`. |
| SS208 | Read what you need from a variable before the call that borrows it: `int n = a.Length; Sort(ref a, n);`. |
| SS210 | Use `o.Part` in place, or `ref readonly Node? n = ref o.Part;`. To take it, put something back at once: `var n = o.Part; o.Part = null;`. |
| SS212 | `if (x != null)` before the use, with a variable. For a field of an object that other methods can change, copy a string into a variable first, or write `x!.Member`. |

## Failures of a program
A native program that fails at run time writes one line to standard error and ends with exit status 134:

~~~text
safesharp: Program.cs:12: index out of range
~~~

The path is relative to the folder that all files of the program have in common, so it is the same on every computer. For a failure inside of the library, it is the line of the program that called the library. Some failures have no place: an output that cannot be written, and no memory for an object or for joined strings. `build --no-locations` leaves out all places, which makes the program smaller. It does not hide the names of the program: on Linux, the symbol table of the executable still has its methods, types and the name of the main file; `strip` removes them. See [ADR-0046](decisions/ADR-0046-failures.md) and [ADR-0007](decisions/ADR-0007-arrays.md). The reasons are:

| Message | Cause |
| --- | --- |
| `index out of range` | An index of an array, string or span is negative or not below the length. |
| `negative array length` | `new T[n]` with a negative `n`. |
| `out of memory` | An allocation failed or is too large, also a string of more than 1,073,741,791 characters. |
| `division by zero` | `/` or `%` of integers with a zero divisor. |
| `System.X: message` | `throw new X("message")`. Without a message it is the one of .NET, and an empty one leaves only `System.X`. See [ADR-0046](decisions/ADR-0046-failures.md). |
| `arithmetic overflow` | A result or a converted number that does not fit, inside `checked`. Everywhere, the smallest `int` or `long` divided by -1, `Math.Abs` of the smallest number of a type, or `Parse` of a number that its type cannot have. |
| `null reference` | `x!` followed by a member, an index or a `foreach` loop, and `x` is `null`. See [ADR-0014](decisions/ADR-0014-nullable-owners.md). |
| `argument out of range` | A collection, string, span or `StringBuilder` has no such element, position, length or capacity. See [ADR-0023](decisions/ADR-0023-library.md) for this and the next two. |
| `invalid argument` | A range ends after the last element of a list or array, `CopyTo` has a destination that is too short, `Replace` looks for the empty string, a `StringComparison` or `StringSplitOptions` has none of its values, the minimum of `Math.Clamp` is larger than the maximum, or `Add` gets a key that the dictionary or sorted dictionary already has. |
| `empty collection` | `Pop`, `Dequeue` or `Peek` without an element. |
| `key not found` | A dictionary has no value for this key. See [ADR-0024](decisions/ADR-0024-dictionaries-and-sets.md). |
| `unmatched value` | A `switch` expression finds a union without contents. No accepted program can have one; this is a second guard. See [ADR-0039](decisions/ADR-0039-patterns.md). |
| `result has no value`, `result has no error`, `option has no value` | `Unwrap()` or `UnwrapErr()` of a `Result`, or `Unwrap()` of an `Option`, that has the other case. For `option has no value` also `Value` of an `int?` or another nullable value that is `null`, or a cast of it. See [ADR-0028](decisions/ADR-0028-error-handling.md). |
| `not a number` | `Math.Sign` of NaN. |
| `invalid format` | `Parse` of a text that is not a number or not a `bool`. `TryParse` returns `false` instead. |
| `unexpected null; this is a bug of SafeSharp`, and the same with `unexpected class` | A proof of the compiler was wrong. |
| `cannot write the output` | The system reports an error when the program writes to standard output or standard error, other than a closed pipe; .NET throws an exception there. The same message follows a `write` of 0 bytes or a `poll` that fails other than with `EINTR` on Linux, and a `_write` of fewer bytes than asked on Windows, where .NET writes again or goes on. See [ADR-0019](decisions/ADR-0019-errors-of-reading-and-writing.md). On Windows, a program without a usable standard output drops its output instead, as .NET does. |
| `cannot read the input` | The system reports an error when the program reads standard input, other than a closed pipe; on Linux also a non-blocking input that is empty. .NET throws an exception. See ADR-0019. On Windows, a program without a standard input reads the end of the input, as .NET does. |
| `cannot get random bytes` | The system gives no random number for the hashes of strings, see [ADR-0033](decisions/ADR-0033-collections-of-strings.md). |
| `cannot start the main thread` | Linux: the thread with a stack of 64 MiB cannot be set up, for example because the address space is limited. No code of the program has run then. If waiting for that thread failed, which cannot happen for a thread that was just created, the program would end with the same message, possibly before its thread has finished. See [ADR-0015](decisions/ADR-0015-linux-x64-target.md). |

A program that runs out of stack ends without a message, with status 0xC00000FD on Windows and 139 (SIGSEGV) on Linux, see [ADR-0010](decisions/ADR-0010-recursion.md). On Windows, a program that fails for one of the reasons above when only a few KB of its stack are left writes its message, and can then still end with 0xC00000FD or 0xC0000005 instead of 134.

SS205 is reserved for escaping drops (docs/02). SS102 (recursion) and SS207 (replacing an owner) are no longer used, because M5 accepts both.

SS209 and SS210 are mostly found before ownership and loans are checked, and SS212 only after them. A program with one of these errors can have more that only appear after it is corrected.

Files with tens of thousands of nesting levels can end the compiler with a stack overflow and without a diagnostic, see [ADR-0001](decisions/ADR-0001-scope.md).

Redirected output is UTF-8 without a byte order mark.

With `-o -`, `emit-mir` and `emit-llvm` write the module to standard output, and nothing else. If the output is redirected, it gets the bytes that the output file would have; a terminal gets the text in its own encoding, and a character that it lacks is replaced. If the source is rejected or the module cannot be verified, they write nothing there. A reader that closes the pipe early is not an error. Any other error of writing is SS300, and what was written before it stays. On Windows, without a usable standard output the text is dropped and the exit code is 0, as for every .NET program ([ADR-0019](decisions/ADR-0019-errors-of-reading-and-writing.md)). `build -o -`, and `-o -` together with `--diagnostics-format json`, are invalid usage (exit code 2).

Text format, on standard error: `file(line,column): error CODE: message`.

JSON format (`--diagnostics-format json`), on standard output. Lines and columns start at 1; location fields are null when a diagnostic has no location.

~~~json
{
  "formatVersion": 1,
  "diagnostics": [
    {
      "code": "SS100",
      "severity": "error",
      "message": "not supported: C# syntax 'DivideExpression'",
      "file": "Program.cs",
      "startLine": 1,
      "startColumn": 51,
      "endLine": 1,
      "endColumn": 57
    }
  ]
}
~~~
