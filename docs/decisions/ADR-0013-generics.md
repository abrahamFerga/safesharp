# ADR-0013: Generics

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16. Implements M5. Extended by [ADR-0021](ADR-0021-owners-as-type-arguments.md): a type parameter of a class or method can also have no constraint, and the limit of SS103 is counted again for each generic method that is checked on its own.

## Context
Without generics, every collection must be written once for each element type.

## Decision
- Classes, structs and methods can have type parameters. Every type parameter must have exactly the constraint `unmanaged`.
- `unmanaged` is what C# calls a type without references: numbers, `bool`, `char`, enums and structs of these. Such values can be copied and have a default value, so generic code needs no rules of its own for ownership.
- Generic code can copy and store values of type `T`, create arrays of them, use `default`, and pass them by `ref`, `in` and `out`. C# allows no operators on `T`, not even `==`.
- Each combination of type arguments gets its own copy of the MIR and native code. Analysis and verification run on every copy.
- A program can have at most 1,000 combinations (SS103). A method can call itself with ever larger types, such as `F<Pair<T>>`, which .NET only notices at run time.
- Generic code that nothing uses is checked once, with a placeholder type.

## Alternatives
- Constraints such as `class` or no constraint: `T` could then be an owner. Generic code would have to move values of type `T` instead of copying them, while C# copies the reference. Deferred until arrays of owners exist.
- One shared copy of the code, as .NET does for reference types: needs type information at run time.

## Consequences
- Generic code cannot compare, add or order values of type `T`. The caller must do that, or the code must be written for a type.
- The size of the program grows with the number of combinations.

## Invariants
- MIR contains no type parameters.

## Test coverage
Fixtures `generic_*` in `tests/fixtures/{differential,failing,negative}/m5`, and `examples/m5/WordCount.cs`.

## Open questions
Looked at again on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), section 3): owners as type arguments are ADR-0021; `IComparable<T>` and other interfaces come with ADR-0034.

- Owners as type arguments.
- `IComparable<T>` and numeric interfaces as constraints.
