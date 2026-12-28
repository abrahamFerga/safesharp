# ADR-0049: Delegates and lambdas that do not escape

Status: accepted on 2026-12-28 under the owner's delegated authority of 2026-12-28; the owner can reverse it. Package L7 of [the plan for v0.2](../plan-v0.2.md). It extends [ADR-0013](ADR-0013-generics.md), [ADR-0021](ADR-0021-owners-as-type-arguments.md), [ADR-0025](ADR-0025-lifetimes.md) and [ADR-0034](ADR-0034-interfaces.md).

## Context
Rust passes code to a method as `Fn`, `FnMut` or `FnOnce`. C# has delegates and lambdas. SafeSharp had neither, so no program could give `List<T>.Sort` an order.

A C# lambda shares its captured variables with the code around it: both see each other's changes. In .NET these variables move to an object on the heap, and any number of delegates can refer to it. That is aliasing without an owner. Rust allows it only as a borrow, for as long as the closure lives.

## Decision
### 1. Where a delegate can be
A delegate is an argument for a parameter of a method or constructor, or the first and only value of a local variable. It can be called, as `f(x)` or `f.Invoke(x)`, and passed on. Everything else is SS100: a delegate in a field, array, collection, property, result, type argument or `ref` parameter, a delegate that is null, compared, combined (`+=`), assigned later or chosen by `?:`, and one for a thread. So no delegate outlives a variable that it captures.

A value is a lambda (also `static`, nested, or with `ref`, `in` and `out` parameters), or a method by its name: a static one, or one of an object of a class. Not supported: `async` lambdas, `delegate { }`, expression trees, the name of a method of a struct (C# boxes a copy), of an interface, or one that the runtime implements, such as `Console.WriteLine`. A lambda that calls it works.

The types are `Func`, `Action`, `Comparison`, `Predicate` and the delegates that the program declares at the top level, if every parameter and the result could be those of a method. No parameter or result can be a delegate itself.

### 2. A captured variable is borrowed
From the lambda to the last use of the delegate, each captured variable is borrowed: exclusively if the lambda changes it, shared if it only reads it. A lambda that uses only fields of `this` borrows each of these fields on its own, as in Rust 2021, so `_items.RemoveAll(i => i.Age < _limit)` works. If it calls a method of `this`, it borrows the whole object. These are Rust's rules for `Fn` and `FnMut`, and the errors are those of every other borrow (SS201, SS202, SS208).

An object can be used and changed through the lambda, but not moved out of its variable (SS210), because the delegate can be called again. That would be `FnOnce`. A variable that can be null follows the rule of a `ref` parameter. So a test before the lambda says nothing about the variable inside, because something can assign it before the lambda runs: test in the lambda, or use `h!.Value`.

Not supported (SS100), because a borrow would not mean what C# means: capturing a variable that moves on to other objects (`n = n.Next`), since C# would see the new object; an object that a pattern found in a union; and a method of `this` in a constructor, where the object is not complete. Its fields can be captured.

C# itself forbids to capture `ref`, `in` and `out` parameters, `ref` locals, and `this` of a struct.

### 3. Representation: one copy for each lambda, and no new MIR
The compiler always knows which lambda a delegate is, because of section 1. So a delegate is no value in MIR:
- A lambda is a method of its own. Its first parameters are references to the captured variables, scoped, so that no result can refer to them. Then come its own parameters.
- A delegate variable is one local reference for each captured variable.
- A method with a delegate parameter is compiled once for each lambda that it gets, like generic code for each type (ADR-0013). The parameter becomes the references of that lambda. A call of the delegate is a direct call.

**Nothing new is trusted.** The analyses, the MIR verifier, the emitter, the MIR file (ADR-0041) and its port see references, borrows and calls that they know already, and check the captured variables with the rules that exist.

As an argument, a lambda or delegate variable starts its loan after the other arguments, because creating or passing it has no effect. So `F(f, f(1))` works, and `F(() => n, n = 5)` calls the lambda with 5, as in C#. The name of a method takes its object at once, as C# does.

The code of a lambda is checked even if nothing calls it.

**Limits (SS103).** Only growth is limited closely. A source has a finite number of lambdas, so copies without end need a lambda that uses a delegate made by the same lambda, as in `Grow(() => f() + 1, n - 1)`. More than 1,000 copies for such lambdas are an error at that call. Separate lambdas count for nothing here: a program can sort in 1,000 places. Methods that pass several delegates on in every order could still need very many copies, so there are at most 20,000 in total. Measured on a shared 4-core Linux machine, with everything else running: a program that sorts a list of objects with 150, 1,000 and 2,500 different lambdas (about seven copies each) takes 12, 28 and 58 seconds to build with `--opt 0` and 14, 70 and 196 seconds with `--opt 3`, and up to 2 GB of memory. The time grows with the number of copies, so the total limit only stops what would take many minutes.

### 4. A method with a delegate parameter is checked once, on its own
As generic code (ADR-0021), it has an instance that is only checked, in which the delegate is unknown: a call of a method without code, with one exclusive reference. So the verdict about a method does not depend on its callers. It follows that a method cannot pass one delegate parameter twice in the same call (SS202), as with `FnMut` in Rust.

A call of an unknown delegate can change everything that the lambda captured exclusively. Whoever holds the captured variables has lent them, so nothing else can be affected. For the objects that C# loads early in a statement (ADR-0009), the call counts as one that can replace any object, like a call through an interface (ADR-0034).

### 5. Objects as arguments
A parameter by value takes its object, as in every method. So `Action<Person>` gets the person for good. For `Comparison<T>` and `Predicate<T>` this would make no sense: nobody could sort a list. Their contract in .NET is to look at their arguments. So **the parameters of these two only lend an object, shared**, as `in` does. This is only for objects and arrays. A struct with an object is taken, as by every parameter without `in`: C# gives the lambda a copy of it, and what a predicate does with a copy must not reach the caller. For a program's own delegate, `in` says the same: `delegate int Key(in Person p)`. A method whose name is given to one of the two must not take objects; write a lambda.

The result of a delegate always belongs to the caller. A lambda or method that lends its result is rejected.

### 6. The library
`List<T>` gets `Sort(Comparison<T>)`, `Exists`, `TrueForAll`, `Find`, `FindIndex`, `FindLastIndex`, `RemoveAll` and `ForEach`. All but `ForEach` work for objects too, and `Find` lends the object that it finds.

`Sort` is not stable in .NET, so the order of equal elements is visible. `Sort()` has the same steps for types with an order of their own ([ADR-0052](ADR-0052-own-comparisons.md)). The members of a program's type that only borrow their argument without saying so, such as `Equals(T)`, are no delegates by name; a lambda calls them. The library does the same steps as .NET 11: insertion sort for up to 16 elements, otherwise partitions around a median of three, and heap sort below a depth of 2 (log2 n + 1). Checked with a program on .NET: the same order and the same number of comparisons for 1,920 lists of up to 5,000 elements with random, equal, sorted and reversed keys, and for a comparison that chooses its answers to be as slow as possible.

If a comparison contradicts itself, .NET either gives some order or throws `ArgumentException` when it runs past the end of a part. The library checks every such step, and ends the program there. It only swaps elements, so none gets lost or is there twice.

## Alternatives
- **A code pointer with a pointer to the captured variables** (`&dyn Fn`): less code for a method with many callers, and no limit. It needs a new type, an indirect call and an untyped pointer in MIR, the verifier, the emitter and the port, all of them trusted. It stays possible for delegates in fields.
- **An object for the captured variables,** as in .NET: allocates, and needs shared ownership.
- **Rewriting the source** before the analysis: positions and names in messages would be wrong, and the library is another compilation.
- **Lending the arguments of every delegate:** then `x => list.Add(x)` could not work.

## Not in this package
Delegates that own what they capture (`Box<dyn Fn>`, `move`), which could be in fields and results. They need another representation. `Array.Sort(array, comparison)`; [ADR-0043](ADR-0043-text-numbers-and-bits.md) has a way to borrow the array that could serve it.
