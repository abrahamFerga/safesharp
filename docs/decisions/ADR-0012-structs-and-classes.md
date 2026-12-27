# ADR-0012: Structs, classes and their members

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16. Implements M5. [ADR-0027](ADR-0027-runtime-strings.md) allowed strings in structs, and [ADR-0030](ADR-0030-kinds.md) objects, arrays and collections that can be `null`; a struct with one of these moves.

## Context
Classes were only containers of `int` and `bool` fields. Realistic C# uses constructors, methods, properties and value types.

## Decision
### Types
- A program is one file with any number of namespaces, static classes, sealed classes, structs and enums. The entry point is `static int Main()` or `static void Main()` in a class named `Program`.
- Structs are copied, as in C#. Their fields can be numbers, `bool`, `char`, enums and other structs, so copying one never copies an owner.
- Rejected: inheritance, interfaces, records, `ref struct`, nested and `partial` types, `abstract`, `virtual`, static fields and properties, events, finalizers, attributes and extension methods.

### Members
- Instance and static methods with by-value, `ref`, `in` and `out` parameters, optional parameters and named arguments. Arguments are evaluated in the order in which they are written.
- Constructors. They cannot call another constructor, and they can only use the fields of the new object, not `this` itself.
- Fields with initializers, and `readonly` fields.
- Properties: automatic ones with `get`, `set` and `init`, and ones with bodies. Indexers. A computed property returns a copy, so it cannot have an owner as its type; an automatic one can. Compound assignment, `++` and `--` pass the arguments of an indexer twice, so they are rejected if one of these is an owner or a reference.
- Operators that take their operands by value, also in compound assignments. Conversions, `++`, `--`, `true` and `false` cannot be defined.
- Object initializers and target-typed `new(…)`.

### Structs that C# protects
C# does not let a method change a struct in a `readonly` field, an `in` parameter or a `ref readonly` variable. It calls the method on a copy instead. SafeSharp does the same:
- Inside of constructors and `init` accessors, the `readonly` fields of the object are not protected.
- A method called on the variable of a `foreach` loop changes that variable. The fields of that variable are protected.

### `out`
- An `out` parameter is an exclusive loan, like `ref`. The caller gives the variable its default value first, which no C# program can read. `out var x` and `out _` are supported, `out` with owners is not.

### Limits
- A type has at most 1,024 fields, counting those of the structs inside and one for each struct without fields, and a method at most 1,024 parameters (SS103).

### Representation
- A struct in MIR is a class whose instances are values. LLVM passes it as a value of a structure type. A property or indexer access is a call, and a constructor is a function that returns the new object.

## Alternatives
- Owners in structs: a struct with an owner could not be copied, which C# does everywhere.
- `this` in constructors: the object would have to exist before all of its fields have a value.

## Consequences
- Large structs are copied as often as in C#. LLVM removes many of these copies at O3.

## Invariants
- A program cannot see whether a struct was copied, except where C# defines a copy.

## Test coverage
Fixtures `struct_*`, `readonly_receivers`, `struct_semantics`, `class_*` and others in `tests/fixtures/differential/m5`; `RandomProgramTests` with random structs, classes and methods.

## Open questions
Looked at again on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), section 3): interfaces as constraints are ADR-0034, after v0.1; more than one source file is ADR-0032, part of v0.1.

- Interfaces as constraints of type parameters, without boxing.
- More than one source file.
