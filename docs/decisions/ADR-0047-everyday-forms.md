# ADR-0047: Everyday forms of C# that need nothing new natively

Status: accepted under the owner's delegated authority of 2026-12-28; the owner can reverse it. Package L5 of [the plan for v0.2](../plan-v0.2.md). Extends [ADR-0009](ADR-0009-nested-and-borrowed-owners.md), [ADR-0034](ADR-0034-interfaces.md) and [ADR-0039](ADR-0039-patterns.md).

## Context
Some forms of C# were rejected although each of them is only another way to write something that SafeSharp has. A C# or Rust programmer misses them within minutes: local functions, extension methods, `when`, patterns that look at fields, `a[^1]`, `[1, 2, 3]`, tables of constants, `?.`. The question for each is not how to compile it, but who owns what, and whether .NET does the same in the same order. The facts about .NET below were checked with small programs on .NET 11.

**MIR does not change.** The frontend writes each form with instructions that exist, so no verifier, analysis, file format or port of the middle end changes.

## Decision
### 1. Local functions
A local function, `static` or not, is a method that only the code around it can call. It uses nothing of that code: no variable, parameter or `this`, and no type parameter (SS100, with the name). It can use constants, and can have type parameters of its own. Captured variables belong to the package for closures.

### 2. Extension methods
- **An object is borrowed like `this`.** `list.Total()` must not consume the list, and C# allows neither `in` nor `ref` for the `this` parameter of a class. So a class, array or collection as the receiver has the rules of an instance method: the compiler infers whether the method changes it (ADR-0009), and the method can lend parts of it but not give it away (SS210). The same holds for the call `Extensions.Total(list)`, because it is the same method.
- The parameter itself cannot be assigned or passed with `ref`, because the caller would not see it (SS100). Its type cannot have `?`.
- **A value or struct** is an ordinary argument: copied, or moved if it has an object. `this in` and `this ref` work as in C#. A receiver of a type parameter (`this T value`) is an ordinary argument too, so an object moves into it.
- The `extension` block of C# 14 is not supported. It says nothing that the parameter does not.

### 3. Patterns that look inside, and `when`
- Property patterns work on classes, structs, arrays, strings, collections and the cases of a union, also nested (`{ Next: { Value: 1 } }`, `{ Next.Value: 1 }`), with `var` and constants. List patterns work on arrays and strings, with `..` but no pattern after it. A floating-point number can have relations and variables: `double and > 1.5`, `not > 0`, `var x`. NaN matches no relation, so it matches the `not` of each, as in .NET. Not supported: constants of floating-point numbers, which would find NaN and are no `==`, and `[…]` on collections.
- **Positions:** `(0, > 1)` looks at the elements of a tuple, the positional members of a record struct, the key and value of a `KeyValuePair`, or what the `Deconstruct` of a type of the program gives. C# leaves open how often it calls that method, so it may only calculate, and it gives no strings or objects (SS100). `switch ((a, b))` builds the tuple, so an object in it moves.
- **Nullable values:** every pattern except `null` and `var x` asks whether there is a value and then looks at it. All patterns mean the same in `is`, `switch` statements, `switch` expressions and `case … when`: one method of the compiler lowers them.
- **`var x` also matches null.** Its variable for an object, array or collection can be null where the tested place can be, and what is known about that place holds for the variable.
- **They only look.** No part moves. A variable for a number, a string or a struct of values gets a copy. Behind `and`, a pattern looks at what its left side found: the value of an `int?`, or the content of a union, as in `thing is int and > 3`. A variable for an object must stand for the whole value or the case of a union (`node is { Value: 1 } found`); then the rules of ADR-0030 say whether it lends or takes. This also gives `next is { } found` and `next is Node found`.
- An object behind an interface can be tested for its class and its parts together: `shape is Square { Side: 2 }`, `case Square s when s.Side > 9`.
- **How often a property is read is not specified by C#**; .NET reads each at most once. A property in a pattern must therefore be a field, an automatic property, one of the library, or have a body that only calculates (SS100). If it has a body, its type can neither be nor have a string, because each test would create a new one.
- **`when` is evaluated in the order of the source.** .NET does not read a part again after a condition: with `{ Value: 1 } when Change(node)`, the next pattern still sees 1. SafeSharp holds a shared loan of the value while a condition with calls runs, if patterns follow. A condition that changes the value is an error (SS202), as in Rust, so there is no difference to see.
- A variable that takes its object cannot have a condition (SS100): if the condition is false, the object is already out of its place. Rust had the same rule for years.
- For a `switch` expression with such a pattern or a condition, the official compiler decides whether it covers every value: SS213 where it warns (CS8509, CS8524, CS8655, CS8846). A rule of our own could ask for an arm that C# rejects because nothing reaches it (CS8510). If no arm matches after all, the program ends as in .NET.

### 4. `^1` and ranges
- `x[^n]` for arrays, strings and collections with an indexer. As in .NET, first `x`, then `n`, then the length; for an array the length comes before `n`, so null fails first. An index outside fails as before.
- `text[a..b]` is `text.Substring(a, b - a)`, with every form of the range. As in .NET, `a` and `b` come before the length.
- `array[a..b]` copies in C#. A span does not, and is what a Rust programmer means, so this is left to the package for spans (SS100). `Index` and `Range` are no types of values.

### 5. Collection expressions
`[1, 2, 3]` for arrays and `List<T>`. A list gets the capacity of its elements, as in .NET. Objects move in. Spreads (`..other`) and other types are not supported.

### 6. `static readonly`
- For numbers, `bool`, `char`, enums, strings and structs of them. **MIR has no global variables, and gets none**: a use of the field calculates its value in place, and LLVM makes a constant of it. No thread can see it half made, and there is no order at run time.
- .NET runs the initializers of a class in the order of the source, at a time that it chooses. So that neither can be seen, an initializer only calculates: constants, operators that cannot fail, other such fields, and new structs. **The constructor counts with everything it runs,** also the values in the declarations of the fields and properties of the struct and of structs inside it: all of that may only assign and calculate from its parameters and constants. It reads no static field, because a circle through it would be hidden. Calls, properties with code, operators and conversions of the program, interpolated strings, integer division and objects are SS100. It can use fields declared before it in the same class, and those of other classes. .NET gives a class its values before another class reads one, except if the two need each other, directly or through others: then it gives a zero there (SS100). Because the value is calculated at each use, it can have at most 1000 operations, counting those of the fields and constructors that it uses (SS103).
- **No arrays.** Anyone can change an element of a `static readonly int[]`. A rule against each way to do that would be large, and `static ReadOnlySpan<int> Table => [1, 2]` needs none. It belongs to the package for spans.
- `static int X` stays rejected. It is `static mut`, which is unsafe in Rust. `Locked<T>` or a parameter is the way out.

### 7. Small forms
- `a?.B`: the receiver is evaluated once. The result is nothing (a statement), a string, a new object, or a nullable value: `node?.Value` is an `int?` ([ADR-0048](ADR-0048-tuples-and-small-data-types.md)). For `node?.Value ?? 0`, no nullable value is made, unless `Value` can be null itself: then `0` is also for that. The receiver can be a nullable value itself; what follows then works on a copy, as in C#. `a ??= b` is a statement for strings and objects, and an expression for nullable values; `b` is only evaluated if `a` is null. A call behind `?.` cannot take the receiver itself, for example as an extension method of `T` (SS100). An assignment, `a?.B = 1`, is a form of C# 14 and stays rejected ([ADR-0020](ADR-0020-csharp-15-unions.md)).
- `nameof(x)` is a constant of the official compiler. Nothing evaluates what it names, so it is no use of a variable: a lambda does not capture it, and a class does not keep a parameter of its primary constructor for it.
- `params T[]`: the caller creates the array, and the method owns it. Other `params` collections are not supported.
- Raw and verbatim string literals, also interpolated (`$@"…"`), `using` aliases and `using static` mean what they are written for.
- Primary constructors of classes and structs. A parameter can give values to fields and properties. If methods of a class use it, C# keeps it in a hidden field; so does SafeSharp, as the last fields of the object, with all rules of a field: an object there is lent, not given away. A parameter that does both would be kept twice, and C# warns (CS9124); here it is SS100. A struct cannot keep one (SS100), because which structs move or have a default value is decided from their fields alone. The message shows the field to write.
- `goto label` only forwards, to a label in a block around it. It ends the scopes in between like `break`. Backwards it would be a loop that no analysis expects. `goto case` and the labels of C# 15 behind `break` and `continue` stay rejected.

### 8. Interfaces
- A method of an interface can have a body: a type that does not write the method gets it, like a provided method in Rust. It is compiled for each type like generic code with `this` of a type parameter, so nothing is boxed. A struct works on itself; .NET boxes a copy, so for a struct the body must not change it.
- The caller only knows what the interface says, so a body with `[Pure]` cannot call a method without it (SS209).
- The body is also checked on its own, with the interface as the type of `this`, whether or not a type uses it.
- **Through a value of the interface** ([ADR-0051](ADR-0051-objects-behind-interfaces.md)), C# calls the method of the class if it has one, and the body otherwise. The generated method that chooses by the class calls the one or the other.
- An extension method for the interface needs a variable of the interface (SS100): on a variable of the class, `this` would borrow the object as one of the class.
- `static abstract` methods are called through a type parameter: `T.Zero()`. Other static members, `static virtual` and operators stay rejected.

### 9. Together with lambdas
- A local function can take a delegate, and its name can be one, because it is like a static method. It cannot use a variable around it, also not inside a lambda.
- A lambda in a method of a class sees a parameter that the class keeps from its primary constructor as a field, and borrows it alone if it names nothing else of `this`. In an extension method, the object is `this`. In a method of an interface, the lambda is compiled for each type, like the method.
- An object cannot keep a delegate, so a method cannot use a delegate from the primary constructor (SS100). The values of the fields can.
- The name of an extension method that borrows an object is no delegate (SS100), because a delegate would take the object. A `static readonly` field cannot have a lambda; write a static method.

## Consequences
See [the limits](../known-limits.md) for what is rejected. The fixtures are in the folders `m10`.
