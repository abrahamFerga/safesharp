# ADR-0038: Threads, locks and waiting

Status: proposed on 2026-12-24, under the authority that the owner delegated on 2026-12-16, in the terms of [ADR-0035](ADR-0035-apis-and-benchmarks.md), section 5. The design is reviewed before its code. Extends [ADR-0034](ADR-0034-interfaces.md) and [ADR-0036](ADR-0036-resources-and-files.md).

## Context
Each object has one owner, an `in` parameter allows no change behind it, and nothing can hold a reference beyond a call. So two threads that only get `in` parameters, and that end before the call that started them returns, cannot change anything that the other one sees. What is missing is a way to start them, and a place that they can change one after the other.

## Decision
### 1. Three types of `SafeSharp.Core`
~~~csharp
public interface IWork<TShared> { [Pure] void Run(int thread, in TShared shared); }
public static class Threads
{
    public static void Run<TWork, TShared>(int count, in TWork work, in TShared shared) where TWork : IWork<TShared>;
}

public interface IChange<T> { void Change(ref T value); }
public interface IAttempt<T> { bool TryChange(ref T value); }
public sealed class Locked<T>
{
    public Locked(T value);                                                       // Owns the content from now on.
    public void Change<TChange>(ref TChange change) where TChange : IChange<T>;   // Can be called through `in`.
    public void WaitFor<TAttempt>(ref TAttempt attempt) where TAttempt : IAttempt<T>;
}
~~~

- `Threads.Run` calls `work.Run(i, in shared)` for each `i` from 0 to `count - 1`, each on a thread of its own, and returns when all have ended. A negative `count` is an error of the program (`argument out of range`).
- `Locked<T>.Change` waits until no other thread has the content, and lends it to `change.Change`. What the caller wants to know afterwards, `change` keeps in its fields.
- `WaitFor` does the same with `TryChange`. If that gives `false`, it lets go of the lock, sleeps until another thread has changed the content, and tries again. A queue between threads is a `Locked<Queue<T>>` with an attempt that takes an element. So there is no type for queues.
- An error on any thread ends the program with the status of that error, as an unhandled exception does on .NET.
- Not supported: a thread that outlives the call, `async`, `lock`, `volatile`, `Interlocked`, `Monitor`, time limits for a lock, and names, priorities or numbers of threads.

### 2. What threads can share
- `TWork` and `TShared` are lent with `in`, and `[Pure]` on `Run` means that `Run` does not change `work` (SS209).
- Behind `in`, a program can change nothing, except the content of a `Locked<T>`, through its two methods. The compiler knows them; no class of a program can do the same.
- Objects can be shared and sent without a list of kinds: an object owns everything that it leads to, and strings are counted atomically (section 5). **The exceptions are resources.** A `FileReader`, `FileWriter` or `Connection` works through `in`, but .NET does not promise what happens when two threads use one at once. So of all resources only `Listener` can be `TShared`, and it is a type argument only of `IWork<...>`, `Threads.Run` and of the interfaces and methods that this needs. The error is SS100. `TWork` cannot be a resource, and resources are never fields, so nothing else can bring one along.
- `T` of a `Locked<T>` is any type that can be a field, except a resource. A `Locked<T>` can itself be a field, an element, or the content of another one.

### 3. Why there is no data race
1. While the threads run, the thread that called `Threads.Run` waits. All that the others got from it is behind `in`.
2. A location that is reached through `in` is never written, except: the counts of strings, which are atomic; the lock; and the content of a `Locked<T>`, which is only reached with the lock.
3. The content is only lent as `ref T` during the call of `Change` or `TryChange`. No reference can be kept: not in a field, not in the result, which is `void` or `bool`.
4. What a thread allocates, it owns alone, until it moves it into the content of a lock. Whoever takes it out later has taken the same lock, so it sees all that was written before.
5. When `Threads.Run` returns, all threads have ended, and joining them makes all that they wrote visible.

**No lock is taken twice by one thread.** `change` can only own objects, so it cannot refer to the lock whose content it gets, and the content cannot contain its own lock, because ownership has no cycles. Locks inside a content are always taken after the one around them. So `Change` alone cannot deadlock either. `WaitFor` can sleep for ever, if nobody makes the attempt succeed. That is not a memory error, and the compiler does not report it.

### 4. MIR
- `parallel <count> <function>(<work>, <shared>)`: the function takes a shared reference, an `Int32` and a shared reference, and gives nothing. The verifier demands all of that.
- `locked <lock> <function>(<change>)`, and the same with `wait`: the first argument is any reference to an object of a class that is a lock (`MirClass.IsLock`); the function takes exclusive references to the change and to the type of the content, and gives nothing, or a `Bool` for `wait`. The verifier forbids every other use of the content: only the constructor stores it, and freeing the object frees it.
- A program has no way to write either: only the two library classes use the intrinsics behind them.
- For the analyses, `parallel` reads its three operands, and `locked` reads the lock and borrows the change exclusively. Neither can replace an object that the caller can see, apart from what is behind `change`.

### 5. Runtime
- **Only programs with `parallel` pay for threads.** The emitter knows the whole program. In others the counts are as they were, there is one heap, and `Change` calls its function without a lock; `WaitFor` would then sleep for ever if the attempt fails, and does.
- **Strings:** `atomicrmw add` (monotonic) for one more share. For one less, `atomicrmw sub` (release) and, for the last one, `fence acquire` before freeing. The test for a literal is an atomic load. A literal is constant, so this load can race with nothing.
- **The lock:** Linux `pthread_mutex_t` and `pthread_cond_t`, Windows `SRWLOCK` and `CONDITION_VARIABLE`. All four are valid when their bytes are zero, need no function to end them on these systems, and lie in the object itself, which never moves. After each change the waiting threads are woken, if there are any.
- **Starting:** `pthread_create` with 16 MiB of stack and the guard of ADR-0015, `_beginthreadex` with the same reserve. If a thread cannot start, the program ends with status 134 and a message, as with `OutOfMemoryException` on .NET.
- **The heap:** a program with threads does not limit glibc to one arena. So it needs the address space that ADR-0015 saved.
- **The console:** each call of `Console` has a lock for its whole text or line, as on .NET. The seed of the hashes is set with one atomic exchange, so all threads have the same one.
- **An error:** the first thread that ends the program writes its message. Others that fail at the same moment wait.
- LLVM IR gets no new assumptions. The calls that lock are unknown functions to LLVM, so no access moves across them.

### 6. On .NET
`Threads` starts one `Thread` for each number, with 16 MiB of stack. `Locked<T>` uses `Monitor`, with `Wait` and `PulseAll`. The content is copied if it is a struct and lent if it is a field: it stays in one place, so both targets see the same.

## Tests
- Negative programs with the code for each rule, and for each a program in Rust with `thread::scope`, `Mutex` and `&T` that rustc must reject or accept in the same way. Where the two disagree, the reason is written down.
- MIR written by hand for each rule of the verifier.
- Stress on both hosts at -O0 and -O3: strings shared and released on many threads, trees moved through a queue, locks in locks, `Threads.Run` in a thread, many threads that end at once, errors on several threads. The result does not depend on the order, and is compared with .NET.
- valgrind's Helgrind or DRD on Linux for those programs. Both know pthread functions; the atomic counts are the part that they report wrongly, and those reports are listed and explained.
- The checked heap (ADR-0017) with threads.

## Alternatives
- **Counted handles, as `Arc<Mutex<T>>`.** Threads could outlive the call. It needs cycles, weak references or leaks, and hides where an object ends.
- **A guard object, as `MutexGuard` of Rust.** It would lend the content to its variable, and unlock at the end of the scope: a class that holds a reference, which SafeSharp does not have. In C# nothing would stop a program from keeping the content.
- **Kinds as `Send` and `Sync`.** With one exception, there is nothing to tell apart. Revisit when a type is added that is not safe to share.
- **A type for queues.** `WaitFor` is smaller and does more.
- **Atomic counts in every program.** Measured in WP-23; the price of programs without threads is avoided for the price of one flag in the emitter.
- **Copying strings when they are sent.** Not enough: `string n = item.Name;` under a lock is released after it.

## Invariants
- No accepted program has a data race, in the sense of LLVM's memory model.
- A program whose result does not depend on the order of its threads gives the same result on both targets.
