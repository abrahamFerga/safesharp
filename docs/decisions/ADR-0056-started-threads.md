# ADR-0056: Threads that outlive a call, channels and atomic numbers

Status: accepted on 2026-12-28 under the owner's delegated authority of 2026-12-28; the owner can reverse it. Builds on [ADR-0038](ADR-0038-threads.md) and [ADR-0054](ADR-0054-shared-objects.md).

## Context
`Threads.Run` starts threads that all do the same and waits for them. Rust also has `thread::spawn` with a `JoinHandle`, `mpsc` channels and atomic numbers: threads that do different work, live longer than one call, and hand objects to each other. ADR-0038 left them out, because a thread that outlives a call may refer to nothing of its caller. With `Shared<T>` there is a safe way to have something in common.

## Decision
### 1. `Threads.Start` gives a job to a thread of its own
```csharp
var numbers = new Shared<Channel<int>>(new Channel<int>(8));
using var worker = Threads.Start(new Producer(numbers));
while (numbers.Value.Receive(out int number)) { ... }
```
- `Start(job)` takes an object or struct with `IJob`, whose only method is `void Run()`. **The job moves to the thread**, which is its only owner and frees it at the end. It refers to nothing of the caller, because no field in SafeSharp can hold a reference. What both sides need is a `Shared<T>` in the job.
- The result is a `Worker`, a **resource** as a file is (ADR-0036). `using` waits for the thread at the end of the block. A program that forgets it is rejected (SS214), so no thread outlives the variable, and none is cut off when `Main` returns. There is no `Detach`.
- There is no `Join()` that gives a result: only `using` closes a resource. A job reports through a `Channel<T>` or a `Shared<Locked<T>>`. To wait at a certain place, put a block around the `using`.
- Resources close in the reverse order of their variables. A worker that waits for an item needs a `Complete()` before the end of its block, or the program waits for ever. The compiler does not report that.
- An error on the thread ends the program, as in ADR-0038. The message names the line of the job ([ADR-0046](ADR-0046-failures.md)).
- **An error in the block of the `using` also ends the program, and there the targets differ.** A native program ends at once, with the message and status 134, and cuts the thread off. On .NET, the message comes first too, but then `finally` runs, and that waits for the thread: what the thread still writes appears after the message, and if it never ends, the program does not end either. Natively nothing runs after an error anywhere, neither `finally` nor `Dispose`, and this is no exception. The owner can change that.

### 2. `Channel<T>` hands objects over
- `new Channel<T>(capacity)` keeps at most that many items. `Send(item)` waits for room and moves the item. `Receive(out item)` waits for one. After `Complete()`, `Send` does nothing and gives `false`, and `Receive` gives what is left and then `false`.
- Any number of threads can send and receive. Rust's `mpsc` ends when the last sender is dropped. That cannot be the same on .NET, where nothing says when the last share is gone, so `Complete()` is a call.
- There is no channel without a limit: it hides that one side is too slow. No `Try...` and no timeout yet.
- **Nothing about it is trusted.** Natively it is ordinary code of the library, with a `Queue<T>` in a `Locked<T>`.

### 3. `AtomicLong`
`Read`, `Add`, `Exchange` and `CompareExchange` of `Interlocked` on a number that can be shared, all in one order for all threads.
- **Natively it is a number in a `Locked<long>`**, and not one instruction. The results are the same, and there is no new operation in the MIR to trust. It is slower. If a measurement shows that this matters, the inside can change without a change to any program.
- `Interlocked`, `Volatile` and `volatile` stay rejected: they work on every field, and then an ordinary access to the same field would be a data race.

### 4. What is new to trust
- One more trusted body in the MIR, `MirStartedCall`: a method that takes an object and gives a new worker. On a new thread, it calls a target that takes the same object. The verifier compares the two signatures, so exactly one side owns the object.
- `MirClass.IsThread`, for a resource whose only field is the handle of a thread. The runtime takes the handle for an address. So the verifier lets nothing else create such an object, and refuses every place that goes through it to the handle. `Close` then waits for the thread instead of closing a file.
- Two functions of the runtime, `start_thread` and `join_thread`, the same on both systems. They use what `Threads.Run` uses to create a thread and to wait for it.
- A program with `Threads.Start` is one with threads: its counts are atomic, and its console takes locks.

The port of ADR-0041 knows the same, and compares equal.

## Alternatives
- **`new Thread(() => ...)`.** A closure can capture variables of the caller, which .NET then shares without a lock. `IJob` says in its fields what the thread gets.
- **A handle that gives the job back, as `JoinHandle<T>`.** Useful, but it needs a call that ends a resource and gives its content, which C# has no form for that `using` allows as well.
- **`System.Threading.Channels`.** Its waiting calls are asynchronous.
- **Atomic instructions now.** A new operation in the MIR, both verifiers, the emitter and the port, for a speed that nobody has measured.

## Not in this package
- **A thread for each connection.** A job cannot own a `Connection`, because no object can have a resource (ADR-0036). Handing it over in the call alone, as in `Threads.Start(job, connection)`, would be sound and small, but useless: the accepting loop has to keep every `Worker` until its thread ends, and a `Worker` is a resource too, so no collection can have it. A `using` in the loop would serve one connection after the other. It needs a group of workers that one `using` closes, or resources in collections.
- Until then, a server has a fixed number of threads which all accept from one listener with `Threads.Run` (ADR-0038). A started thread can open and close connections of its own.
- **A delegate as a job, or in one.** A delegate refers to variables of a method, and the thread can outlive it ([ADR-0049](ADR-0049-closures.md)). A lambda inside `Run` is fine. A job that a lambda captures cannot be started in the lambda, which could run twice (SS210).
- Weak shares.

## Tests
- `started_*`, `channel_*` and `atomic_*` in `tests/fixtures`, against .NET, and on the checked heap, which counts what is freed.
- `StartedThreadTests` of the integration tests: producers and consumers on a small channel, 30 times at each level; an error on a started thread, for which .NET itself writes the message, so it is not a fixture.
- MIR by hand for each rule of the verifier.
