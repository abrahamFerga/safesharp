# ADR-0030: Kinds of types, and structs and unions with strings and objects

Status: proposed on 2026-12-26, under the authority that the owner delegated on 2026-12-16 and confirmed in [ADR-0029](ADR-0029-decisions-and-direction.md), direction 3. Step 1 is implemented since 2026-12-26, without the changes to `SharedValues` that only objects need. Step 2 is implemented since 2026-12-27. Replaces section 5 of [ADR-0020](ADR-0020-csharp-15-unions.md). Extends [ADR-0012](ADR-0012-structs-and-classes.md), [ADR-0027](ADR-0027-runtime-strings.md), [ADR-0028](ADR-0028-error-handling.md) and [ADR-0039](ADR-0039-patterns.md).

## Context
A struct can contain values and strings, a union only values. So a method cannot return "an object or an error": the parser of `examples/v01` returns `JsonValue?` and keeps the error in a property, and an error cannot carry a text. Both are the first thing that a C# programmer tries with `Result<T, E>`.

Measured with the C# 15 compiler on .NET 11.0.1 (`Good` is a struct with a field `Node? Value`):

| Question | Result |
| --- | --- |
| `union R(Good, Bad)`; `if (r is Good g) { g.Set(null); }`: what does `r` have after it? | Still the object. `g` is a copy. |
| `union C(Node, int)`; `c is Node n`; `n.V = 6;` | Visible through `c`. `n` is the same object. |
| `C d = (Node?)null!;` | `d is Node` is false, `d is null` is true: an empty union. |
| A method that changes a struct in a `readonly` field or behind `in` | Changes a hidden copy. |
| `var (x, y) = t;` for a tuple with an object | The same object in both. |

So C# copies the reference in each of these places, and SafeSharp must either move it, lend it or reject the program.

## Decision
### 1. Three kinds
- **Copy:** every part is a number, `bool`, `char`, an enum, or Copy. Assignment copies bits.
- **Share:** a part is a string or Share, and none is Move. Assignment copies and counts.
- **Move:** a part is an object, an array, Move, or a type parameter without `unmanaged`. Assignment moves.

The kind is computed from the fields, at any depth. `SharedValues` in `SafeSharp.IR` becomes that one function; the frontend, the analyses, the verifier and the emitter ask it, and `MirType.IsCopy` is no longer asked for structs. The kind is not stored in the type, because a wrong mark would let the verifier accept a copy of an owner.

### 2. Structs with objects
- A field of a struct may be `Node?`, an array with `?`, a collection with `?`, or another struct that is Move. Without `?` it is SS212, as for strings: `default(S)` has `null` there.
- The struct moves as an object does: assignment, arguments by value and results take it, and the old variable cannot be used (SS200). `ref`, `in` and lending work as for a place in an object. A part can be moved out of a local variable, and the rest is freed, as for the fields of an object in its constructor.
- **Hidden copies are rejected (SS100)** where the copy could be told apart: a call of a method that changes the struct in a `readonly` field, behind `in`, or on the result of a property. A call of a `readonly` method, and reading a field, use the place itself.
- Not in arrays, collections or as type arguments in the first step.

### 3. Unions
- Case types may also be structs that are Share or Move, and sealed classes. `Node?` as a case stays rejected, because `null` makes an empty union. `string` stays rejected as a case of its own; a struct around it, such as `Err<string>`, works.
- **Representation:** as in ADR-0039, a struct with a tag and a field for each case. The fields of the cases that a union does not have are `null` or zero, also inside case structs. So dropping a union drops every field, and never asks for the tag. A wrong tag can give a wrong result, but it cannot free a wrong object or the same one twice. That answers the concern of ADR-0039, section 4, and needs nothing new in the verifier for drops.
- For that, a field for a class case, and every object in a case struct, has a type in MIR that can be `null`. Reading it after the test of the tag is a checked `!`: if the tag were wrong, the program would end with status 134.
- The kind of a union follows from section 1.

### 4. What a pattern does with an object
`r is Ok<Node> ok` and `case Node n:`
- **It lends** if nothing in the scope of the variable moves the object, or a part of it, out of the variable. The union stays usable for reading, and nothing may move or replace it before the last use of the variable (SS202, SS209). The variable itself is read-only: assigning it or changing a field of a case struct is SS100, because C# would change a copy. The object can be changed if the union can.
- **It moves** if something in the scope moves the object out: `return ok.Value;`, `list.Add(n)`. Then the union must be a local variable, a parameter by value or a temporary; for any other place it is SS210. It counts as moved from the place where the pattern matches, and stays usable where it did not match.
- The compiler decides from the source of the method alone, before the analyses, and `safesharp check` names the use that moves in the message of SS200. Rust does the same with `match r` and `match &r`, but the programmer writes which one.

### 5. `Result<T, E>` and `Option<T>`
- `Unwrap()` and `UnwrapErr()` of a result that is Move take the whole result: `parse().Unwrap()`. Only the library can declare such a method, because C# has no way to write it, so the compiler knows these two by name, as it knows `Values.IsOwner`. On a place that cannot be moved, they are SS210.
- `IsOk` and `IsErr` only read.
- `Option<Node>` is possible, but `Node?` is the usual way.

### 6. Tuples
Not now. No example needs them, and a struct with a name says more. They get the rules of a struct when one does.

### 7. The rules for structs with objects in MIR (step 2)
A struct is **moved** if a field is an owner or a moved struct (`SharedValues.IsMovedStruct`). A value of it is released or passed on exactly once, like an owner.
1. **Fields** of structs can also be `Nullable` of an object, array or collection, and moved structs. Never an owner without `?`, a resource or a type parameter of a checked generic method. A moved struct can be a local, a parameter, a result, and a field of a class or struct; not the element of an array, and not the content of a lock, a collection or a type argument.
2. **Zero** (`ConstZero`) is a value of it. Every owner in it is null, and dropping it does nothing.
3. **A local** is moved with `MirOperand.Move`, in assignments, arguments, results and `Construct`. `Copy` and `Share` of a moved struct are invalid. Its parts are ordinary places: `Copy` of a number, `Share` of a string or a struct with strings, `Borrow`, `Hold`, `IsNull` and `Check` of an owner.
4. **`Take`** also takes a moved struct out of a place that is not a local, and leaves zero there. The conditions are those of `Take` for an owner that can be null: the place can be written, is no lent object, and has no loan. No index is on the way, except inside the library.
5. **`Take` of an owner** in a struct in a local (`_1.0`) is valid if the local is live. The local stays live, and dropping it releases what is left.
6. **`Replace`** stores into a place that is not a local, `Assign` into a local that is not live, as for owners.
7. **Dropping** a moved struct releases each of its fields. A class can contain itself through a struct (`class Node { S Next; }`, `struct S { Node? Value; }`), so the groups of recursive classes look through structs, and no drop may need stack in proportion to the length of a list.
8. **The analysis of moves** treats a part of a moved struct as a part of an object (ADR-0014): using the part, or anything that contains it, after it was moved is SS200, because C# would still see the object there. Dropping the rest is not a use. A moved struct that was taken as a whole is usable again only after an assignment of the whole: C# still has its numbers and strings there, not only the object, so neither assigning a part nor finding `null` in one is enough.
9. **Hidden copies of C#:** a call that changes the struct is SS100 on a `readonly` field, behind `in`, and on the result of a property without `ref`, also on a field of a struct behind one of these. A temporary, such as the result of a method, is no copy of anything, so it can be changed. A method that changes nothing gets the place itself; on a property only if no argument can change anything, because C# copies the property before it evaluates the arguments.
10. **Order of evaluation:** `s.Value!.N = Replace(ref s);` stores into the old object in C#. A moved struct counts as an owner for the check that rejects this (SS202), and an assignment of one is no value of an expression (SS100).
11. **`out`:** the variable gets zero before each call, which releases what it had.
12. **Members that return an object of the struct** lend it, as those of a class do.

Known limits of step 2: `readonly S _s; _s.Inc();` is SS100 also if `Inc` only changes the object. `public S Current => _s;` is SS210, and `ref readonly` is the way out. An operator takes both operands by value, so `a == b` moves them. A struct of the program with a type parameter for objects is not possible; only the library has them.

The rules were attacked before anything was built, by a reviewer who measured each case on .NET. That gave rules 9 to 12 and the last sentence of rule 8.

## Order of work
Each step has its own gate and is useful without the next one.
1. **Strings in unions** (done): case structs that are Share; `Result<int, string>` and `Option<string>`. The union is Share, so nothing moves. The library's `Ok<T>`, `Err<E>` and `Some<T>` can have a `string` without `?`, as `KeyValuePair` can (ADR-0033), and for the same reason no program can make an empty one. `unmanaged` went away in their declarations, so SafeSharp itself now rejects objects there (SS100).
2. **Structs with objects** (done; sections 2 and 7).
3. **Unions with objects** (sections 3 and 4).
4. **`Result<Node, E>`** (section 5), and an example whose parser returns `Result<JsonValue, JsonError>`. The flagship stays as it is.

ADR-0029 puts steps 2 to 4 after v0.1. They are built after its candidate, 30c6950, which does not contain them. Step 1 changes nothing about ownership.

## Alternatives
- **A union as a type of its own in MIR, with a drop that asks for the tag.** Smaller values, but the tag becomes part of memory safety: the verifier would have to prove it for each read and drop. Fields that are always valid cost some bytes instead.
- **A pattern always moves.** Simple, but `if (shape is Circle c)` would destroy a shape that the program only wants to look at.
- **A pattern never moves.** Then nothing gets out of a `Result`.
- **An attribute that says which.** Annotations are for bodies that the compiler cannot see (ADR-0029, direction 4).

## Test coverage
Step 2: the fixtures `moved_struct_*`, differential and negative, many with a Rust program that `rustc` judges alike; `MovedStructTests` (random programs against .NET on the checked heap, and lists of a million nodes); `MovedStructDropTests` (how such structs are freed); `MovedStructVerifierTests` and `MovedStructAnalysisTests` (MIR by hand, and random MIR that runs in a model of the heap); `MovedStructFrontendTests`.

Planned for all steps: differential fixtures and random programs for each step, against .NET at -O0 and -O3; the checked heap for each new way to drop; MIR by hand in which a Move struct is copied, shared or dropped twice, which the verifier must reject; negative fixtures with the codes above; the same programs with `enum`, `Box` and `match` in Rust for steps 2 to 4. An independent review of each step.

## Open questions
- Whether SS200 for a union that a pattern moved is clear enough, or needs a code of its own. Decided with the first examples.
- Structs with objects as elements of arrays and collections. The rule would be that of objects; no example needs it yet.
