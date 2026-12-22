# ADR-0023: The basic .NET library

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16. Implements the first step of M7. Extends [ADR-0011](ADR-0011-text-and-console.md).

## Context
Every program contains its own list. docs/04 asks for `List<T>`, `Stack<T>` and `Queue<T>` under their .NET names, for numbers and structs, and for more of `Math`. Four questions had to be answered:
- **Source:** where does the native code of the library come from, and who checks it?
- **Names:** how does SafeSharp replace `List<int>` of .NET without changing what the program means?
- **Equality of behavior:** which members have exactly the results, effects and failures of .NET?
- **Iteration:** `foreach` over a list uses an enumerator, a struct that refers to the list. SafeSharp has no such structs.

## Decision
### The library is a SafeSharp program
- The library is C# source in `src/SafeSharp.Library`, one file for each type, embedded into the compiler. It passes the same checks and analyses as the code of a user. Nothing in it is trusted.
- It can do one thing that programs cannot: call the methods of its own class `Failure`, which end the program with a message. In MIR this is the terminator `fail`. It ends the block, so no analysis has to assume that a call does not return.
- The compiler loads the library only if a program names one of its types, and applies the checks of SafeSharp then. If the library itself were invalid, the compilation would fail (SS900). The errors and warnings of the official compiler for this text, which never changes, are checked in the tests.

### One compilation of the program
- The program is compiled as before: alone, against the reference assemblies of .NET. So the official rules choose every overload and every conversion.
- For each type, constructor, property and method of .NET that the program uses, SafeSharp looks for an implementation **with exactly the same signature**: the documentation comment identifier, which contains the namespace, the type and the types of all parameters. The type must also come from the assemblies of .NET; a program can declare a `Stack<T>` of its own. A type or method of the program with the full name of one of the library, such as `System.Math`, is another one; MIR gives both a number after the name.
- What has no implementation is rejected: SS206 for members, SS100 for types.
- Lowering replaces the symbol of .NET with the implementation. From there on, it is an ordinary method of an ordinary generic class. A program contains only the methods that it can reach, once for each element type.
- Unit tests compare every public member of the library with .NET: types, names and modifiers of the parameters, result, accessors and accessibility.

### Members
| Type | Members |
| --- | --- |
| `List<T>` | `List()`, `List(int)`, `Count`, `Capacity`, the indexer, `Add`, `Insert`, `RemoveAt`, `RemoveRange`, `Clear`, `Reverse()`, `ToArray`, `EnsureCapacity`, `TrimExcess`, `foreach`, collection initializers |
| `Stack<T>` | `Stack()`, `Stack(int)`, `Count`, `Push`, `Pop`, `Peek`, `TryPop`, `TryPeek`, `Clear`, `ToArray`, `foreach` |
| `Queue<T>` | `Queue()`, `Queue(int)`, `Count`, `Enqueue`, `Dequeue`, `Peek`, `TryDequeue`, `TryPeek`, `Clear`, `ToArray`, `foreach` |
| `Math` | `Abs`, `Sign`, `Min`, `Max` and `Clamp` for the numeric types of SafeSharp, `Floor`, `Ceiling`, `Truncate`, `Round(double)`, and `Sqrt` from ADR-0011 |

- `T` is a number, `bool`, `char`, an enum, a struct of the program, or `KeyValuePair<K, V>` of such types (ADR-0016): the same rule as for the elements of arrays.
- The capacity is observable, so it grows exactly as in .NET: 4, then twice the last one.
- A member that compares elements, such as `Contains`, needs the equality of .NET for every type. Step 2 of M7 added them ([ADR-0016](ADR-0016-dictionaries-and-sets.md)), because `Dictionary` and `HashSet` need the same.
- `Math.Pow`, `Math.Sin` and similar functions are not exactly specified. They depend on the C runtime and stay rejected.

### Ownership
- A collection is an owner. It can be a variable, a field, a property, a parameter or a result, also as `List<int>?`.
- A member needs the collection exclusively if its code changes it. This is inferred, as for every class (ADR-0009).
- Elements are values. The indexer returns a copy, and `list[0].X = 1` is an error in C# too.

### Loops
- `foreach` borrows the collection until the loop ends. Changing it in the loop is an error (SS202, SS208). .NET throws an exception there, if the loop continues.
- The loop compares a position with `Count` before each round and reads the element in this position, with an internal method of the library. A stack gives its last element first. No enumerator exists, and `GetEnumerator` is rejected.

### Failures
| Message | .NET |
| --- | --- |
| `argument out of range` | `ArgumentOutOfRangeException` |
| `invalid argument` | `ArgumentException` |
| `empty collection` | `InvalidOperationException` |
| `arithmetic overflow` | `OverflowException` |
| `not a number` | `ArithmeticException` |

## Alternatives
- **Two compilations**, the second one with the types of the library in place of those of .NET. This was the first draft. Both compilations would have to be compared expression by expression, because C# could choose other overloads in the second one.
- **The source of .NET.** It uses unsafe code, interfaces, exceptions and reflection, which SafeSharp does not have. The library was written for SafeSharp from the documented behavior of .NET and from tests against it.
- **Collections as built-in types of the compiler**, like arrays. Every member would be trusted code.
- **Enumerators.** They need a struct that refers to the collection, and so the lifetimes of M8.

## Consequences
- Loading the library costs time in every compilation that uses it. docs/STATUS.md has the measurements.
- Upgrading the reference assemblies can add overloads that a program then binds to. Such a program is rejected with SS206 until the library has them.
- The behavior of the library is tested, not proven: a fixture for every member, random sequences of operations, and a comparison of all `Math` functions for all pairs of interesting values.
- A loop with a condition, `for (int i = 0; i < list.Count; i++)`, may change the list, as in C#.
