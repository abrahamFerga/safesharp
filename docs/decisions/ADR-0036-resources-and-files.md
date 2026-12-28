# ADR-0036: Resources and files

Status: accepted on 2026-12-24 under the authority that the owner delegated on 2026-12-16, in the terms of [ADR-0035](ADR-0035-apis-and-benchmarks.md), sections 3 and 4. It is WP-20 in docs/DIRECTION.md. Extends [ADR-0005](ADR-0005-ownership.md) (drops), [ADR-0019](ADR-0019-errors-of-reading-and-writing.md) (errors) and [ADR-0028](ADR-0028-error-handling.md), section 6 (what differs between the targets).

## Context
Freeing an object has no effect that a program can see. Closing a file or a connection has: another program can then open the file, and the other side of the connection notices. .NET closes when `Dispose` runs, or some time later when the garbage collector finds the object. If only the native program closed a file because its owner ends, the same source would behave differently on the two targets.

## Decision
### 1. Resources
- A **resource** is an object of a class of `SafeSharp.Core` that implements `IDisposable`: `FileReader` and `FileWriter` now, sockets with ADR-0037. Classes of a program cannot implement `IDisposable` (SS100). (Changed by [ADR-0058](ADR-0058-own-disposables.md): a sealed class of a program can.)
- **Only `using` closes a resource**, at the end of the block of the variable, in the reverse order of the declarations, on every way out: `using var file = ...;` and `using (var file = ...) { }`. The variable can be null, and then nothing happens, as in C#. `return file.Read(...)` reads first and closes then.
- **The compiler never frees a resource.** Wherever it would, the program has an error, SS214: the end of a variable, a value that is replaced, a result that nobody uses, a temporary object. This holds on every path, also where the variable is null: `var file = Open(); if (file == null) { return; }` needs `using` as well. A method can still create a resource and return it.
- The end of the block uses the variable. So moving a resource out of a `using` variable is SS200, and `using` for an object that the method only borrows is SS210. No reference to the resource outlives the block.
- **A resource is never a part of anything else:** no field, element, type argument or part of a union (SS100). Generic code is checked once for all types, so it could not know that it holds a resource. A parameter without `in` or `ref` cannot be one either, because nothing in the method could close it.
- `Dispose()` cannot be called (SS206). On .NET, a method that is called afterwards throws; here nothing can be called afterwards.
- `using` with an expression, with something that is not a resource, and `await using` are SS100.
- After a failure (status 134) the system closes everything that is open.

### 2. MIR
- `MirClass.IsResource` marks the class. Its first field is the handle of the system, a `long`.
- One new statement, `close _1`: closes the handle of the resource that the local owns, if any, and frees the object. The two belong together, so that no MIR can free without closing or use the object in between.
- The verifier requires for every program: `close` has a resource; `drop` and a replacement never have one; no field, element or by-value parameter does. Then no drop can reach a resource, at any depth. The structure alone shows this, so it needs none of the analyses.
- Three rvalues for the system: open a file, read into a part of an array, write a part of an array. The generated code compares the part with the length of the array each time.

### 3. Files
~~~csharp
public sealed class FileReader : IDisposable
{
    public static FileReader? Open(string path, out IoError error);
    public int Read(ref byte[] buffer, int start, int count, out IoError error);     // 0 at the end, or after an error
}

public sealed class FileWriter : IDisposable
{
    public static FileWriter? Create(string path, out IoError error);                // Removes what the file had.
    public bool Write(in byte[] buffer, int start, int count, out IoError error);    // All of it, or false.
}
~~~

- Bytes only, without a buffer in between: each call is one of the system, or several until everything is written. Text is the task of the program.
- An error of the system is a value. A part outside the array is an error of the program and ends it (`argument out of range`).
- `IoError` has the cases that both systems can tell apart: `NotFound`, `AccessDenied`, `AlreadyInUse`, `Disconnected`, `Other`; `TimedOut` is for sockets.
- An error of closing is not reported, as in .NET.
- On Linux, whoever starts a program can close its standard input, output or error, and the system would give that number to the next file. The program would then write its output into the file. So a program that opens files or sockets first gives each free number below 3 a descriptor that can neither read nor write (`O_PATH`), and what the program writes there fails as before. The first version moved each new file to a number from 3 on, which left a moment in which another thread could write into it. (.NET opens pipes of its own first, see ADR-0019.)
- On Windows, the native program opens the full path (`GetFullPathNameW`), as .NET does, because the error depends on how a path is written: for a folder, Windows says "access denied" to `folder/` and "path not found" to `C:\...\folder\`. So a folder on a drive whose path ends with a separator is `NotFound` on both. The root folder of a drive is "path not found" as well, also as `\\?\C:\` or `\\.\C:\`; as in .NET, that is `AccessDenied`, like a folder without a separator at the end. Both leave a path that starts with `\\?\` or `\??\` as it is. At a pipe without a reader, .NET drops what the program writes and reports success, and a pipe without a writer is at its end. The native program does the same.
- The same path means the same file as for .NET. On Linux, .NET removes `.` and `..` from the text of a path before the system sees it, so `missing/../a` is `a` and `link/../a` does not follow the link. The library does the same. Windows does this itself, except for the short names under "Known differences".
- .NET takes an advisory lock (`flock`) on each file that it opens on Linux. So does the runtime, with the same result: a file that another program has locked for itself alone is `AlreadyInUse`, and creating it does not empty it.

### 4. Where the code is
- `FileReader` and `FileWriter` have one implementation for each target: in `SafeSharp.Core` with `FileStream`, in `SafeSharp.Library` with the three operations. A common source would need numbers for open files on .NET, with a table of them. This replaces the plan of ADR-0035, section 3, that only the primitives differ.
- The path for the system, and the meaning of its error codes, are ordinary code of the library. The runtime has one function for each operation and system.

## Errors
Measured with .NET 11 on Linux; the codes of Windows come from its documentation and the tests in CI.

| `IoError` | .NET | Linux | Windows |
| --- | --- | --- | --- |
| `NotFound` | `FileNotFoundException`, `DirectoryNotFoundException`; `ArgumentException` for an empty path or one with `\0` | `ENOENT`, `ENOTDIR` | 2, 3 |
| `AccessDenied` | `UnauthorizedAccessException`, also for a folder | `EACCES`, `EPERM`, `EBADF`, `EISDIR` | 5 |
| `AlreadyInUse` | `IOException` of a lock | `EWOULDBLOCK` | 32, 33 |
| `Disconnected` | `IOException` of a pipe without a reader | `EPIPE` | 109, 232 |
| `Other` | the rest | the rest | the rest |

## Known differences
- On Linux, relative paths start from the folder that the process has open, for .NET from the path that this folder had. So they differ if the current folder is deleted or cannot be read, or if the whole path is longer than the system allows.
- On Windows, a root behind a prefix that is not a letter with a colon can be `NotFound` where .NET says `AccessDenied` or `Other`. An example is the name of a volume, `\\?\Volume{...}\`, also if it is the one of a drive.
- On Windows, .NET replaces short names such as `DIR~1` in the text of a path by the long ones. If the long name of the folder ends with one dot, which needs a prefix such as `\\?\` to create, .NET then means the folder without the dot. The native program opens the one with the short name.
- On Windows, .NET opens paths of 260 characters and more. The native program opens them only behind `\\?\` and `\??\`, and behind `//?/` up to 1,023 characters; for others it gets `NotFound` or `Other`. The same holds for a path that is short only after `.`, `..`, and dots and spaces at the end are removed, if it has 1,024 characters or more before that, with the current folder in front.
- `DOTNET_SYSTEM_IO_DISABLEFILELOCKING` turns the locks of .NET off, but not those of a native program.

## Alternatives
- **Close when the owner ends,** as Rust does. Shorter, but .NET would keep the file open.
- **`Dispose` as an ordinary call at the end of the block.** Then the verifier would have to know that this call closed the object, and that nothing opened it again.
- **Let programs declare resources.** Useful for a class that has a file in a field. Then closing must reach the parts, and C# gives no order for that unless the program writes it. Neither the API nor the middle end needs it.
- **`File.ReadAllBytes` and `FileStream` of .NET.** `ReadAllBytes` throws for a missing file, and SafeSharp has no exceptions. `FileStream` has 60 members, most of which behave differently on each system.
- **A finalizer as a safety net.** It needs the garbage collector.

## Invariants
- The same source closes a file at the same point on both targets.
- No verified MIR frees a resource without closing it, closes it twice, or uses it afterwards. This is a statement about the object. That only this object has the number of the open file is ensured by the three classes of the library, which never copy it: a trusted place.
- No access of the system goes outside an array of the program.

## Test coverage
- Every way to forget to close, as a negative fixture; every way out of a block, with files that are opened again; hand-written MIR for each rule of the verifier.
- The same program with every kind of path and error on .NET and natively, at -O0 and -O3.
- The number of open files after many rounds.
