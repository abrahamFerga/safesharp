# ADR-0058: `IDisposable` of the program

Status: accepted under the owner's delegated authority of 2026-12-28. Package L16 of [the plan for v0.2](../plan-v0.2.md). Extends [ADR-0036](ADR-0036-resources-and-files.md), whose alternative "let programs declare resources" it takes up, and replaces the line of [ADR-0034](ADR-0034-interfaces.md) that rejects `IDisposable`.

## Context
Rust runs `Drop` of a type whenever its owner ends. Programs use it for guards, timers, logs, temporary states. C# has `IDisposable` and `using`, and nothing happens if `using` is forgotten. ADR-0036 has this for files and sockets, with one rule on top: forgetting is an error.

## Measured
.NET 11.0.1 on Linux x64: `Dispose` runs at the end of the block, in the reverse order of the declarations, also for `return`, `break` and `continue`; `return f(x);` evaluates `f(x)` before. A `using` variable that is null does nothing. **After an unhandled exception, .NET still ran `Dispose` of the open blocks**, after it had written the message, and then ended with status 134.

## Decision
1. **A sealed class of the program can implement `IDisposable`** with an ordinary `public void Dispose()`. It is then a **resource with all rules of ADR-0036**:
   - `using var x = …;` or `using (var x = …) { }` calls `Dispose` once, exactly where .NET does, and then frees the object.
   - Nothing else frees it. Where a variable, a result or a temporary object of such a class would end without `using`, the program has an error (SS214). So nobody forgets, as in Rust. A method can create one and return it.
   - It is only in a variable of its class, and never a field, an element, a type argument or behind an interface (SS100). The class can implement other interfaces, also `IComparable<T>` and `IEquatable<T>`, which only borrow their argument if that is a variable, but whoever has an object only as an `IShape` of [ADR-0051](ADR-0051-objects-behind-interfaces.md) could not know that it needs `using`. It is passed on with `in` or `ref`. Moving it out of a `using` variable is SS200, `using` for a borrowed one is SS210.
   - `Dispose()` cannot be called, so it never runs twice, and nothing can use the object afterwards.
2. **A struct cannot** (SS100): C# copies it, and each copy could be disposed.
3. **`Dispose` can change its object** and call everything else. It cannot give the object away, because it only borrows it.
4. **It does not run after a failure**, which includes `throw` ([ADR-0046](ADR-0046-failures.md)). The native program ends at once, like a Rust program with `panic = "abort"`. This is a difference from what .NET did in the measurement, and is listed in the known limits.
5. **MIR.** `MirClass.IsDisposable` marks a resource whose class has code for closing instead of a handle. The lowerer calls `Dispose` with an exclusive reference, only if the variable is not null, and then emits `close _1`, which for such a class only frees the object. So all analyses of ADR-0036 hold as they are. The MIR file has one more flag for each class. It is a part of version 2 ([ADR-0041](ADR-0041-middle-end.md)), as the interfaces of ADR-0051 are. The verifier cannot see that the call came before `close`: leaving it out would lose an effect of the program, but no memory safety.

## Compared with Rust
Rust also drops fields, elements and temporaries, and runs `Drop` for a value that was assigned over. C# does none of this, so each of these places is an error here instead of a surprise. `mem::forget` has no counterpart. Rust frees the memory of the fields after `Drop`; so does SafeSharp.

## Not supported
- **A class that owns a file or socket**, or another disposable object. `Dispose` would have to close each of them on every path, and whoever opens a file has to test it for null first, which SS214 does not follow today. Until then, open the file in the method that uses it and lend it with `ref`.
- Disposable elements of collections, and generic code with them.
- `IDisposable` as a constraint, `IAsyncDisposable`, `ref struct` with a `Dispose` method.

## Alternatives
- **Treat it as an ordinary class that `using` may close:** it could be in a list, but forgetting would be silent, and C# programmers would expect the list to dispose nothing while Rust programmers expect the contrary. The strict rule can be relaxed later without breaking a program.
- **Run `Dispose` wherever the owner ends, as Rust does:** .NET does not.
- **No flag, and `close` for every class:** then the verifier could no longer require a handle for files.

## Test coverage
Fixtures `dispose_*` (order, all ways out, null, returned, nested, in loops, with parameters), negative ones for each rule, `MiddleEndTests` for the port, and rustc as a second opinion for the moves.
