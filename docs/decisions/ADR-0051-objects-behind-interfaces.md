# ADR-0051: Objects behind an interface

Status: accepted on 2026-12-28 under the owner's delegated authority of 2026-12-28. Package L9 of [the plan for v0.2](../plan-v0.2.md). It replaces the last rule of section 1 of [ADR-0034](ADR-0034-interfaces.md) ("an interface is no type of a value"); everything else there stays.

## Context
An interface could only be a constraint of generic code. So a program could not have a list of different shapes or a tree of different nodes, for which Rust has `Box<dyn Trait>` and `&dyn Trait`. A union (ADR-0020, ADR-0030) covers a fixed set of cases, but each use needs a `switch`.

Facts of .NET 11, checked with small programs:
- `F(square)` for a parameter `in IShape` compiles and passes a temporary with the converted reference. `F(in square)` does not compile (CS1503), because `in` needs the same type.
- `x is Box<string>` is true for a `Box<string?>`: `?` does not exist at run time.
- A class that implements `IMaker<Person?>` converts to `IMaker<Person>` with a warning only.
- `is` and `case` of a class are false for null.

## Decision
### 1. Where an interface is a type
An interface of the program is the type of an object, wherever a class of the program can be: variables, parameters, results, fields, elements of arrays (`IShape?[]`), type arguments (`List<IShape>`, `Option<IShape>`, `Locked<IShape>`), also for a parameter with this interface as its constraint. `IShape?` can be null. A case of a union is still a sealed class, not an interface. All rules for owners hold: it moves, it is lent, and it is freed once.

Only **sealed classes of the program** get behind one. A struct would be copied into a box, so its conversion stays an error (SS100), like that of a type parameter. Interfaces of .NET and of `SafeSharp.Core` stay constraints. Abstract classes, inheritance, interfaces that extend others, `==` between two objects, `ToString`, `object`, casts to a class and `as` stay errors (SS100); `is` replaces the last two.

### 2. The conversion
- `IShape s = new Square();` and every other place that takes a value **moves** the object. The class is no longer the owner.
- Where the class would be lent, the interface is lent as well: the variable of `IShape s = this;` or `IShape s = squares[0];`, and the result of a method that lends (ADR-0025).
- `F(square)` for a parameter `in IShape` **lends** the object for the call. It is the only `in` argument without the keyword, because C# has no other way to write it. In C#, the method sees a copy of the reference. The loan makes sure that nothing can tell the difference.
- A parameter `ref IShape` needs a variable of type `IShape`, as in C#.
- The class must implement the interface with the same `?` in the type arguments (SS212).

### 3. Calls
A call has the effects that the interface declares (ADR-0034, section 3), never those of one implementation: it needs exclusive access unless the method has `[Pure]`, it can replace every object that its caller can see, and it gives away what it returns.

An object behind an interface can be of any class and contain anything. So wherever the compiler asks whether a call can replace an object that is in use (ADR-0014), the answer for an interface is yes.

### 4. Which class it is
`s is Square`, `s is Square q`, `is not`, `is null`, `or`, and `switch` as a statement or expression look at the class. The type must be a class of the program that implements the interface. `q` follows section 8 of ADR-0030: it lends the object, or takes it out of `s` if a use needs that. In C# both are the same object, so changes through `q` are visible in `s`, as they are here. [ADR-0047](ADR-0047-everyday-forms.md) adds patterns that look inside the object, and `when`.

A `switch` expression needs an arm `_` (SS213), because the official compiler wants one too. A pattern whose class differs from one that the program puts behind the interface only in the `?` of a type argument is an error (SS212): .NET would match it.

### 5. Representation: a number in the object
An owner of an interface type is the address of the object, like an owner of a class. Every class that gets behind some interface has a 32-bit number in front of its fields: its number in MIR. The whole program is known, so for each interface the compiler knows the classes that can be behind it: those that some code converts to it or looks for in a pattern. A call goes to a generated MIR method that compares the number with that of each class and then calls the method of the class directly.

| | Number and direct calls (chosen) | Table of functions, as in Rust and .NET | Union of the classes |
| --- | --- | --- | --- |
| Trusted part | Four small operations, checked at run time | Tables, indirect calls and their types | None |
| Size of an owner | 8 bytes | 8 or 16 bytes | Grows with the number of classes |
| Conversion | Nothing to do | Nothing, or a second word | Copies, and needs a class around it for recursion |
| Many classes | One comparison for each; LLVM makes a jump table of them | Constant | As here |
| Inlining | Possible | Rare | Possible |

Code and compile time grow with classes times methods, which a program that is compiled as a whole can afford. If one with hundreds of classes suffers from it, a table can replace the generated method without a change of the language.

### 6. MIR
No existing instruction can express that the class of an owner is only known at run time, so MIR gets:
- `MirClass.Implementers`: a class with this list is an interface. It has no fields and nothing can construct it.
- The step `As(class)` from an interface to the object of one class, like `NonNull` from an owner that can be null: every use compares the number, so no MIR can express an unchecked access.
- `IsClass(place, class)`, which is false for null, `Upcast(local, interface)` and `Downcast(local, class)`. The last is checked at run time.
- `Borrow` with an interface: the reference sees the object as one of the interface. Only shared or lent references can, because an exclusive one could store an object of another class.

The verifier accepts these only for a class in the list. It allows no write to, take from or ordinary exclusive reference to a place that ends with `As`, so an owner of an interface is only replaced as a whole. The generated methods are ordinary MIR and need no trust. A wrong number ends the program ("unexpected class; this is a bug of SafeSharp").

### 7. Freeing
The drop function of an interface looks at the number and frees the object as its class says. Recursion is the normal case: `sealed class Add : IExpr { public IExpr L; public IExpr R; }`. An interface stands between classes like a struct (ADR-0030): it is a node of the graph of owners and never a member of a group. Where it leads back to the group, a function puts the object into the list of its class. So a tree of any depth is freed without recursion and without memory, as in ADR-0014.

### 8. Generic code and threads
`Box<T> : IShape` and `IMaker<T>` work for each set of type arguments. Which classes are behind an interface is counted for each interface with its type arguments. Generic code that is only checked (ADR-0021) has a list of its own and adds nothing to the native program.

Several threads can share an interface as far as they can share a class (ADR-0038): no class of a program can contain what they cannot share, and only `[Pure]` methods can be called on a shared object.

## Consequences
- An object of a class that is never behind an interface is as large as before.
- The code of a drop function for a recursive group grows with its classes, and all classes behind a recursive interface are one group.
- A loop cannot walk down a chain of interfaces with a lent object (`e = add.L;`), because such a variable only moves on to a part of itself. Recursion does it. A variable that owns the object can walk, and takes the tree apart.
- A method that changes an object through a parameter of an interface type needs `ref IShape`.

A rough measurement on a noisy machine that ten other jobs shared (processor time, three runs each, best): 60 evaluations of a tree of depth 20 took 0.26 s, `Box<dyn Trait>` of Rust 0.20 s, .NET 0.27 s with its start. Building and freeing 40 trees of depth 17 took 0.13 s, Rust 0.07 s, .NET 0.07 s. Rust allocates nothing for the node without fields there; how much of the difference that is, and how much the freeing without recursion, was not measured.

## Test coverage
The fixtures `dyn_*`, `InterfaceObjectTests` for MIR written by hand (wrong class, wrong conversion, two owners), `MiddleEndInterfaceTests` for damaged programs and random classes, `StackTests` for freeing long chains, and the example `examples/m9/Formulas.cs`.
