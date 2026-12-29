# ADR-0038: Threads, locks and waiting

Status: proposed on 2026-12-24, under the authority that the owner delegated on 2026-12-16, in the terms of [ADR-0035](ADR-0035-apis-and-benchmarks.md), section 5. An independent review of the design came before the code; what it changed is at the end. Extends [ADR-0034](ADR-0034-interfaces.md) and [ADR-0036](ADR-0036-resources-and-files.md).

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
public interface IAttempt<T> { [Pure] bool CanChange(in T value); void Change(ref T value); }
public sealed class Locked<T>
{
    public Locked(T value);                                                       // Owns the content from now on.
    public void Change<TChange>(ref TChange change) where TChange : IChange<T>;   // Can be called through `in`.
    public void WaitFor<TAttempt>(ref TAttempt attempt) where TAttempt : IAttempt<T>;
}
~~~

- `Threads.Run` calls `work.Run(i, in shared)` for each `i` from 0 to `count - 1`, each on a thread of its own, and returns when all have ended. A negative `count` is an error of the program (`argument out of range`).
- `Locked<T>.Change` waits until no other thread has the content, and lends it to `change.Change`. What the caller wants to know afterwards, `change` keeps in its fields.
- `WaitFor` asks `attempt.CanChange` first. If that gives `false`, it lets go of the lock and sleeps until another thread has changed the content, then asks again. As soon as it gives `true`, `attempt.Change` gets the content, without another thread in between. The test can change neither the content nor the attempt. With one method that does both, an attempt could change the content and then say that it had not; nobody would be woken.
- A queue between threads is a `Locked<Queue<T>>` with an attempt that takes an element. So there is no type for queues.
- An error on any thread ends the program with the status of that error, as an unhandled exception does on .NET. No other thread sees a content that is only half changed: the lock stays taken until the process ends.
- A thread that outlives the call exists since [ADR-0056](ADR-0056-started-threads.md): `Threads.Start`.
- Not supported: `async`, `lock`, `volatile`, `Interlocked`, `Monitor`, time limits for a lock, and names, priorities or numbers of threads.

### 2. What threads can share
- `TWork` and `TShared` are lent with `in`, and `[Pure]` on `Run` means that `Run` does not change `work` (SS209).
- Behind `in`, a program can change nothing, except the content of a `Locked<T>`, through its two methods. The compiler knows them; no class of a program can do the same.
- Objects can be shared and sent without a list of kinds: an object owns everything that it leads to, and strings are counted atomically (section 5). **The exceptions are resources.** A `FileReader`, `FileWriter` or `Connection` works through `in`, but .NET does not promise what happens when two threads use one at once. So of all resources only `Listener` can be shared. It is a type argument only of `IWork<Listener>` and of `Threads.Run`, not of generic code of a program (SS100). `TWork` cannot be a resource, and resources are never fields, so nothing else can bring one along. The verifier checks the same for each call that starts threads.
- `T` of a `Locked<T>` is any type that can be a type argument, except a resource. A `Locked<T>` can itself be a field, an element, or the content of another one.

### 3. Why there is no data race
1. While the threads of `Threads.Run` run, the thread that called it waits. All that the others got from it is behind `in`. A thread of `Threads.Start` ([ADR-0056](ADR-0056-started-threads.md)) runs beside its caller. It gets one object, which moves to it and in which nothing can refer to something of the caller. What both can reach is only what is behind a `Shared<T>` in that object, and nothing but `in` leads there.
2. A location that is reached through `in` or through a `Shared<T>` is never written, except: the counts of strings and of shared objects ([ADR-0054](ADR-0054-shared-objects.md)), which are atomic in every program with threads; the lock; and the content of a `Locked<T>`, which is only reached with the lock.
3. The content is only lent as `ref T` during the call of `Change`, and as `in T` during `CanChange`. No reference can be kept: not in a field, not in the result, which is `void` or `bool`.
4. What a thread allocates, it owns alone, until it moves it into the content of a lock. Whoever takes it out later has taken the same lock, so it sees all that was written before.
5. The last one who gives up a share frees the object. It has then seen the end of every other use, because the count goes down with `release`, and the last one takes an `acquire` fence before it frees.
6. When `Threads.Run` returns, or the block of a `Worker` ends, the threads have ended, and joining them makes all that they wrote visible.

**No lock is taken twice by one thread.** (Since [ADR-0054](ADR-0054-shared-objects.md) that is no longer true: a `Shared<T>` can lead back to the lock, and then the program ends with an error on both targets.) `change` can only own objects, so it cannot refer to the lock whose content it gets, and the content cannot contain its own lock, because ownership has no cycles. Locks inside a content are always taken after the one around them. So `Change` alone cannot deadlock either. `WaitFor` can sleep for ever, if nobody makes the attempt possible. That includes a `WaitFor` on a lock inside a content: it lets go only of its own lock, and the one around it stays taken. That is not a memory error, and the compiler does not report it.

### 4. MIR
- No new statements. Three kinds of methods have a **trusted body** instead of blocks that say what they do: `parallel: f` calls `f` on threads, `locked: f` calls `f` with the content of a lock, and `locked: f, waits for g` asks `g` before. All else sees an ordinary method with a signature.
- The verifier compares the signatures of the method and of what it calls, reference by reference: the shared object is shared on both sides, the function of a thread gets nothing exclusive, a lock is only read by its caller, the content is exclusive for the change and shared for the test. The blocks of such a method consist of one failure, so that no analysis takes them for the truth.
- `MirClass.IsLock` marks the class. It has exactly one field, the content. The verifier refuses every place that goes through a lock into its content, also for the only owner of the lock: a loan of the content would not stop a change through a shared reference to the lock. So only the constructor, freeing, and the runtime reach it.
- The compiler reads what to call from the code of `Threads` and `Locked<T>` in the library, which does the same without threads. It accepts only that form.
- For the analyses, `Threads.Run` reads its three arguments and replaces no object that the caller can see. `Change` and `WaitFor` borrow the change exclusively and the lock shared. They can replace any object that the caller sees through `change`, as every call through an interface does.

### 5. Runtime
- **Only programs that start threads pay for them.** The emitter knows the whole program. In others the counts of strings are as they were, there is one heap, and the console has no locks. The locks of `Locked<T>` are real in every program; so there is one form of them to test, and a `WaitFor` that nobody can help sleeps as on .NET.
- **Strings:** `atomicrmw add` (monotonic) for one more share. For one less, `atomicrmw sub` (release) and, for the last one, `fence acquire` before freeing. The test for a literal is an atomic load. Atomic accesses must name their alignment, so here the runtime says `align 8`, which is true for each address that `calloc` gives and for the seed.
- **The lock** lies in the object, behind the content and, in a class that contains itself, behind the link that freeing uses: `pthread_mutex_t` and `pthread_cond_t` on Linux, `SRWLOCK` and `CONDITION_VARIABLE` on Windows. All four are valid when their bytes are zero, and need no function to end them on these systems. Objects never move.
- After each change all waiting threads are woken.
- **Starting:** `pthread_create` with 16 MiB of stack and the guard of ADR-0015; `_beginthreadex` with the same size as a reserve, which also prepares the C runtime for the thread. Each thread on Windows keeps the part of its stack that reporting an overflow needs (ADR-0010). If a thread cannot start, the program ends with status 134 and a message, as with `OutOfMemoryException` on .NET. The handles are waited for and closed one after the other, so there is no limit of 64.
- **The heap:** a program with threads does not limit glibc to one arena. So it needs the address space that ADR-0015 saved.
- **An error:** the first thread that ends the program writes its message. Others that fail at the same moment wait for the end.
- LLVM IR gets no new assumptions. The calls that lock are unknown functions to LLVM, so no access moves across them.

What the runtime shares between threads, all of it:

| State | Protected by |
| --- | --- |
| The buffer of the output, its length, the open half of a surrogate pair, and the test of the handle on Windows | The output lock: from the first part of a `Write` or `WriteLine` to its last, with the write to the system |
| The buffer of the input, its positions, the open half of a pair, and the test of the handle | The input lock: one `Read()`, or a whole `ReadLine()` |
| The seed of the hashes | Set once by compare-and-exchange; whoever loses takes the value of the winner |
| Whether a thread already ends the program | An atomic exchange |

The verifier does not check the input lock. MIR in which a thread reads the input without it would be accepted, and the threads would race. Only the lowering of `Read()` and the library's `ReadLine()` write these instructions, always with the lock, so they are trusted here.

The two console locks are never taken together, and no code of a program runs while one of them is taken. All other state of the runtime is on the stack of its thread, or belongs to the C library, which allows calls from several threads.

### 6. On .NET
`Threads` starts one background `Thread` for each number, with 16 MiB of stack. `Locked<T>` uses `Monitor`, with `Wait` and `PulseAll`, and without `finally`: an exception ends the process, and with `finally` another thread could go on with a content that is only half changed before that happens.

## Tests
- `thread_*` in `tests/fixtures`: the negative programs with the code for each rule, and nine of them in Rust with `thread::scope`, `Mutex` and `&T`. rustc rejects eight. It accepts `thread_shares_a_file`, because Linux and Windows allow two threads to use one file; .NET does not promise that, so SafeSharp is stricter.
- `ThreadTests` of the unit tests: MIR by hand for each rule of the verifier, and what programs without threads do not contain.
- `ThreadTests` of the integration tests: threads that wait for each other around a ring of locks inside a class that contains itself, and lines of the console, 15 times at each level against .NET; errors on several threads; a stack overflow on another thread, which ends the program as on the first one.
- `ApiTests` sends every request to the API of `examples/v02`, natively at -O0 and -O3, with one thread and with four.
- The checked heap (ADR-0017) runs the two positive fixtures. It has a lock of its own, and rounds the sizes up to 8 in programs with threads, because an atomic access needs that alignment.
- `LinuxRuntimeTests` compares the sizes, and the meaning of zero, with the headers of the system.
- By hand on Linux, not in the suite, because CI has no valgrind: DRD and Helgrind report nothing for `thread_shapes` and the ring. With the atomic counts replaced by ordinary ones, they report 84 and 26 places in the ring; with the locks removed, 62 and 29 in `thread_shapes`. So they do see such mistakes. Since [ADR-0054](ADR-0054-shared-objects.md) a lock knows its thread, and both tools report that word in `enter_lock`, `leave_lock` and `wait_for_change`. Every access to it is atomic in the LLVM IR, but on x64 that is an ordinary instruction, so these reports are false. `tools/linux/valgrind.supp` suppresses races in exactly these three functions, in programs built with `--opt 0`. With it, DRD reports nothing for `thread_shapes`, `started_threads`, `atomic_numbers` and a program with channels. Helgrind reports nothing for the first three. For the channels it calls a signal without its lock "dubious", which glibc sends inside `pthread_cond_wait`, and no race. That answers the question of ADR-0029, 2.22, for threads: DRD and Helgrind need no other build and no second LLVM, so there are still no sanitizer builds.

## Alternatives
- **Counted handles, as `Arc<Mutex<T>>`.** Threads could outlive the call. It needs cycles, weak references or leaks, and hides where an object ends.
- **A guard object, as `MutexGuard` of Rust.** It would lend the content to its variable, and unlock at the end of the scope: a class that holds a reference, which SafeSharp does not have. In C# nothing would stop a program from keeping the content.
- **Kinds as `Send` and `Sync`.** With one exception, there is nothing to tell apart. Revisit when a type is added that is not safe to share.
- **A type for queues.** `WaitFor` is smaller and does more.
- **Atomic counts in every program.** One flag in the emitter saves programs without threads that price.
- **One method `bool TryChange(ref T value)`.** Shorter, but an attempt that changes the content and gives `false` wakes nobody (section 1).
- **Copying strings when they are sent.** Not enough: `string n = item.Name;` under a lock is released after it.

## Invariants
- No accepted program has a data race, in the sense of LLVM's memory model.
- A program whose result does not depend on the order of its threads gives the same result on both targets.

## Independent review of the design
A separate agent looked for an accepted program with a data race, and found none. It found, among others:
- `TryChange` could lose a wake-up. Now the test and the change are two methods.
- `finally` on .NET would show a half changed content. Removed.
- The place of the lock in a class that contains itself, the alignment of atomic accesses in the checked heap, threads of Windows without the reserve for an overflow, and the seed: described above as they are now.
- The rule for `Listener` was not exact enough for generic code.

The review of the code is in the log of the session.
