# ADR-0034: Interfaces as constraints, with declared contracts

Status: accepted on 2026-12-24 by the session that implements it, under the authority of [ADR-0029](ADR-0029-decisions-and-direction.md); the owner can reverse it. Not yet implemented. It is the first package after v0.1 ([ADR-0035](ADR-0035-apis-and-benchmarks.md)). It extends [ADR-0013](ADR-0013-generics.md) and [ADR-0021](ADR-0021-owners-as-type-arguments.md).

## Context
Three things need interfaces: `using`, which C# allows on a class only with `IDisposable` (ADR-0036); the code of a thread, which must be a method called through an interface (ADR-0038); and generic code that does more with a `T` than store it, such as sorting objects.

An interface has two uses in C#. As the type of a variable it hides which type is behind it: the call goes through a table, and a struct is boxed, which allocates and copies. As a constraint, `where T : IShape`, the type is known wherever the code is compiled. SafeSharp compiles generic code once for each set of type arguments (ADR-0013), so such a call is an ordinary direct call.

SafeSharp infers from a body whether a method changes its object, what it lends and which objects it can replace (ADR-0009, ADR-0025, WP-07). Generic code is checked once, for every `T`. A call of an interface method there has no body to look at. So the interface must say what its methods promise, in valid C# (ADR-0029, direction 4).

## Decision
### 1. Declarations
- `interface IName` with methods without bodies, at the top level of a file or namespace. It can have type parameters, with the rules of a class: without a constraint, `unmanaged`, or interfaces.
- Not supported (SS100): properties, indexers, events and operators in an interface, static members, default bodies, interfaces that extend others, `in` and `out` variance, generic methods in an interface.
- A sealed class or a struct can implement interfaces of the program. Each method is implemented by a public method of the type. An explicit implementation (`void IShape.Draw()`) is not supported.
- **An interface is no type of a value** (SS100): no variable, parameter, field, array, type argument or cast. So nothing is boxed, and no call needs a table.

### 2. Constraints
- `where T : IShape` and several interfaces, for classes and methods. With `unmanaged` before them, `T` stands for values only. A struct of the program can have type parameters with `unmanaged` and interfaces.
- Without `unmanaged`, `T` is treated as an object, as in ADR-0021: it moves.
- The official compiler checks that a type argument implements the interface.
- `t.Area()` calls the method of the interface. For a value it works on the place itself, so a method that changes its struct changes the variable, as in C#.

### 3. The contract of an interface method
What the declaration says, holds: `ref`, `in`, `out` and by-value parameters, and `?`. The rest:

| | Rule | Checked against each implementation |
| --- | --- | --- |
| Changes its object | Yes, unless the method has `[Pure]` (`System.Diagnostics.Contracts`). A call borrows the object exclusively, with `[Pure]` shared. | An implementation of a `[Pure]` method that changes its object is an error (SS209). |
| Result that is an object | The caller becomes its owner. An interface method never lends. | An implementation that lends its result is an error (SS208). |
| Can replace or take out | Any object that its caller can see. | Nothing to check. |

- `[Pure]` belongs to .NET, needs no library of our own, and does nothing at run time. In a program it is allowed only on an interface method. A class needs none, because the compiler sees the body.
- The last rule is the careful one: with `a.Use(b)` in the same statement, nothing that was loaded before can stay in use (SS202). A variable of its own helps. `[Pure]` does not change it, because a method that does not change its own object can still replace one behind a `ref` parameter.
- The contracts that `safesharp contracts` prints include interfaces.

### 4. `IComparable<T>` of .NET
- A class or struct of the program can implement `IComparable<T>` for itself: `sealed class Person : IComparable<Person>` with `int CompareTo(Person? other)`.
- In C# this parameter is passed by value. For an object that would move `other` into the comparison, and the list would lose it. **So a class cannot implement `IComparable<T>` usefully in SafeSharp**, and it is rejected for classes with a message that names section 5. For a struct, a comparison copies.
- `where T : unmanaged, IComparable<T>` accepts the integers, `char`, `bool` and such structs. `CompareTo` of these types gives -1, 0 or 1 or the difference, exactly as .NET does for each type. `float` and `double` order NaN first, as in .NET. `string` is not `unmanaged`, and its `CompareTo` depends on the culture.

### 5. Comparing objects
An interface of the program with `in` does what `IComparable<T>` cannot:

~~~csharp
interface IOrder<T> { [Pure] bool IsBefore(in T a, in T b); }
~~~

A sort that takes objects and such an order is a generic method of the program or a later member of `SafeSharp.Core`; `List<T>.Sort()` stays for values. .NET's `Sort` is not stable, and which of two equal objects comes first can be seen. A sort of our own is the same source on both targets, so the question does not arise.

### 6. `IDisposable`
ADR-0036 decides which classes can implement it and what `using` means. Until then it is rejected like every other interface of .NET.

## Representation
- MIR does not change. The frontend finds the method that implements the interface method when it lowers generic code for a set of type arguments, and emits a direct call.
- Generic code is checked on its own as well, with a `T` that stands for any type (ADR-0021). For this, each interface method is a method without a body that has the contract of section 3.
- The verifiers need nothing new: they see the direct calls.

## Alternatives
- **`in` receivers through extension methods,** `static double Area(this in T shape)`: needs a body, so it cannot be called on an unknown type.
- **An attribute of `SafeSharp.Core`** in place of `[Pure]`, for example `[Reads]`: free of what `[Pure]` means elsewhere. .NET documents `[Pure]` as "does not make any visible state changes", which is stronger than what is checked here: such a method can write to the console. Accepted, because no tool of .NET acts on it.
- **Checking generic code only for the types that a program uses,** as C++ templates do: then no contract would be needed. A generic class would be accepted until somebody uses it with another type, and the message would be in the wrong place.
- **Interfaces as types of variables:** needs tables, and either boxes or references to objects of unknown size. No example needs it.

## Consequences
- An interface with `[Pure]` missing makes its callers borrow exclusively, so generic code with `in T` cannot call it (SS209). The message says which attribute is missing.
- A method that returns a part of its object cannot be in an interface.

## Test coverage
Differential fixtures for each form with classes, structs and values; negative fixtures for each rejection of sections 1 to 4 and for each check of section 3; Rust versions with traits as the judge of the ownership verdicts; random programs. An independent review.
