# 01 — Language specification (for v0.1)

## 1. Product vision and contract
SafeSharp is a systems programming language written using valid C# syntax, not a replacement for .NET. A developer can use ordinary C# IDEs, build/run/test identical accepted sources on .NET, and compile them independently to native machine code. Native runtime has no CLR, JIT, tracing GC, managed object system or dynamic assembly loader. Compiler itself runs on .NET and is written in C#.

Intent: accepted(SafeSharp) ⊆ valid(C# at pinned language version + supplied reference SDK). For supported programs and inputs preserve observable semantics (results, side effects, ordering and supported errors); storage representations, reclamation timing without observable effects, performance, process memory and allocation failure are excluded. Define environment contract (target ABI, locale, architecture, OS, overflow flags). No preprocessor/source rewriting to execute different application logic on each target. A restricted API may have managed/native implementations if contracts match. Never claim arbitrary C# or arbitrary .NET assemblies are supported. Native target does not need full BCL compatibility.

Official C# compiler is syntax and basic type-checking oracle. SafeSharp adds restrictions; valid C# can fail SafeSharp check. An optional Roslyn analyzer can surface errors in IDE/managed build; stock dotnet does not enforce ownership. No safety guarantee for arbitrary managed callers of a verified library.

Priority: 1) soundness of supported subset, 2) semantics/compatibility, 3) debuggability/diagnostics, 4) performance, 5) scope and ergonomics. Simplicity is a feature.

## 2. Profiles / maturity
- M1 Scalar: single-threaded static computations; no heap, no references.
- M2 Ownership: restricted sealed heap classes, integer fields, affine ownership, deterministic internal memory cleanup.
- M3 Borrowing: scoped exclusive mutable/shared read-only loans to primitive places; lexical lifetimes initially.
- M4 Arrays: owned one-dimensional int arrays, indexing, length, bounds. Slices came later, see "Spans".
- M5 Realistic programs: all numeric types and operators, control flow, structs, enums, members of classes, nested and borrowed owners, generics over copyable types, strings, the console and recursion.
- M6 Nullable owners: classes that contain themselves, lists and trees, moves out of fields, references that move on.
- M8 Lifetimes: loans that end at the last use of their reference, references that methods return, objects that methods and indexers lend.
- M7 Library: collections, strings created at run time, unions of values, programs of several files.
- After M8: interfaces as constraints, files, sockets and threads (ADR-0034 to ADR-0038), and everyday forms of C# (ADR-0047).
- v0.2: objects behind an interface (ADR-0051).
- No undefined behaviour should be reachable from supported well-defined programs through compiler/runtime defects; this is a design goal, not established guarantee. All of it is experimental.

The sections for M1 to M4 describe what each milestone started with. Where the sections for M5 to M8 say something else, they apply.

## 3. Initial language surface (whitelist, expand only with tests)
Use fixed C# language version (C# 15 since ADR-0020; C# 12 before), nullable enabled and overflow options explicitly pinned. Prefer supported stable LTS SDK; pin exact SDK after inspecting VM. Exception (ADR-0020): .NET 11, an STS release, because C# 15 unions need it. The syntax of C# 13 to 15 is valid C# but outside the subset (SS100) until an ADR admits it. Avoid floating latest/preview settings. Explicit Program.Main entrypoint. M1 single-file single static class; later multi-file. C# keywords retain meaning.

### M1 scalars
- int (signed 32-bit), bool, void; literals, expressions and assignments; locals, var, primitive parameters, return.
- int literals representable in C# int; +, -, *, unary -, comparisons, bool !, &&, ||, if/else, while; later break/continue. Short-circuit and left-to-right evaluation MUST match C#.
- ordinary invocation of supported statically bound methods; no optional args, params, method groups or dynamic/virtual dispatch. Initially restrict signatures; recursion only after stack/resource behaviour documented/tested.
- Default unchecked 32-bit wraparound for +,-,*; never mark signed overflow as impossible. checked, division/remainder, shifts, casts, floating point initially rejected until exact semantics implemented. For shifts mask count as C# does; guard division zero and int.MinValue/-1 per spec/runtime rather than invoke LLVM UB.
- int Main() yields exit status. On Linux compare only 0..255 if using process exit status; do NOT test arbitrary int values via exit status alone. Add a recognized output/harness facility later (Console.WriteLine(int) with invariant culture contract or pure-function test harness). Do not silently implement arbitrary Console/BCL.

### M2 ownership
- sealed classes with no inheritance (other than implicit object), interfaces/virtual methods, static mutable fields, finalizers, reflection, identity hash or weak refs. Instances only scalar fields, simple parameterless constructors or explicitly supported trivial constructors; zero-initialize as C# does.
- Class references owning values unless later explicit verified borrowing signature applies. Non-null; only allocated objects and proven valid moves/parameters. No null literal, nullable reference, default(class), nullable suppression, arrays of owners, owner fields, nested ownership, owner equality, object conversion, boxing, or copying an owner to another usable alias.
- Every initialized live owner owns exactly one allocation. Assignment A to B is a move IN VERIFIER; stock C# copies reference. Accepted programs cannot observe old source until independently reinitialized, so behavior equivalent.
- Move on by-value owning argument, returning owner, initializing owner from another owner or assignment. No implicit sharing through calls, heap storage or external functions. Lambdas borrow what they capture ([below](#delegates-and-lambdas)). Call consumes owner argument; callee owns it. Call/return must not double-drop.
- Scalar assignments copy; later restrict structs to recursively Copy fields before ordinary value copies. Never assign move semantics indiscriminately to reference-containing structs.
- Conservatively reject overwriting live owner, self-move, partial moves, conditional initialization/complex control-flow ownership if not yet checked. Allow reinitialization of definitely moved/uninitialized owner when safe. Later implement overwrite evaluation order and dropping old value exactly once.
- No finalizers or observable implicit destructors. Internal native Drop only frees memory (invisible to supported C# programs). Do not call user Dispose implicitly unless equivalent to explicit using semantics (future).
- Native layout internal; no CLR headers needed. Preserve field reads/writes. Checked allocation-size arithmetic, null/OOM guard; OOM behavior outside equivalence domain but fail safely.

### M3 borrowing
- Shared/mutable loans of initialized primitive places: local int/bool or primitive field of live owner. Place = local root + supported projections; later indexing.
- C# ref T values/parameters express exclusive mutable borrows; ref readonly T / in T shared borrows, with explicit in arguments restricted to addressable places (no implicit temporaries). Ref parameters cannot be reassigned to alias another place; ref reassignment/return excluded. scoped ref and scoped in useful syntax; they alone do NOT imply exclusivity.
- Reject refs to class handle slots, borrowing whole reference types by in/ref readonly, arbitrary ref structs/external spans, ref returns, and reference storage in heap/static fields. in on class is not deep immutability. Ref locals cannot be copied, reborrowed, returned, captured or passed further until explicitly implemented. Call loans last entire call; argument eval order and overlap matter.
- Mutable loan: exactly one exclusive loan to overlapping place; owner cannot be read/mutated/moved/dropped via overlapping paths during loan, except access through reference itself. Shared loans: multiple allowed; no mutation/move/drop or exclusive loan to overlapping places. Shared refs cannot write. Whole owner overlaps fields; initially conservatively treat all projections of one root as overlapping (later prove disjoint).
- Lexical loans end at scope of ref local; call loans end after call unless future contract permits escape. Loan never outlives referent. At control-flow joins treat possible active loans conservatively. Reborrowing, path sensitivity, signature lifetimes, NLL and ref returns require separate milestones.
- Callee with scoped ref/int or scoped in/int parameters uses parameter respecting contract, no escape. Owner argument must not overlap borrow in same call. Check ALL argument access contracts simultaneously, not only independently. Reject unknown callees.

### M4 arrays
- one-dimensional zero-based int[] owners, new int[n] where n int; length/index access. Copies are moves in verifier; no covariance, multidimensional/jagged arrays, owner elements or CLR array methods.
- Preserve zero init, negative length / allocation overflow handling, signed bounds checks, evaluate index exactly once, correct ordering relative to effects. Do not access before check. Unknown indices overlap; prove disjointness later.
- Native header pointer + length is valid if length/values/effects match .NET; no reliance on managed array layout.
- Span<T> and ReadOnlySpan<T> are references to a part of an array or string, see "Spans" below.

### M5 realistic programs
The decisions have the reasons and details: [ADR-0008](decisions/ADR-0008-values-and-control-flow.md) to [ADR-0013](decisions/ADR-0013-generics.md). Everything that this section does not list is rejected.

Program:
- One file, since M7 also several, with namespaces, `using` directives, static classes, sealed classes, structs and enums. The entry point is `static int Main()` or `static void Main()` in a class named `Program`; since v0.2 it can have the parameter `string[] args` ([ADR-0045](decisions/ADR-0045-program-and-surroundings.md)). The program cannot call an entry point with that parameter itself.

Types:

| Kind | Types | Assignment |
| --- | --- | --- |
| Values | `bool`, `char`, all integers from `sbyte` to `ulong`, `float`, `double`, enums, structs, type parameters with the constraint `unmanaged` | copies |
| Text | `string`; in M5 only from literals, since M7 also created at run time | copies |
| Structs with an owner | structs with an object, array or collection in a field, also in the field of a struct inside | moves |
| Owners | sealed classes, `T[]` with values as elements, `C?[]` with objects of a class of the program as elements; since M7 collections, arrays of arrays and collections, and type parameters without a constraint | moves |

- Struct fields are values, and strings, objects, arrays and collections that can be `null`. So are the arguments of a type parameter with `unmanaged`. Elements of arrays are values, or objects, arrays and collections that can be null (M7). Fields of classes can have any of these types.
- Nothing can be `null`, except for the types that M6 adds. A field of type `string`, class or array gets its value from its initializer or from every constructor (SS211).

Members:
- Static and instance methods, constructors, fields, constants, properties, indexers and operators.
- Parameters by value, `ref`, `in` or `out` (`out` for values, strings and, since M7, objects that can be null); optional parameters and named arguments. `ref`, `in` and `out` are written at the argument.
- Type parameters of classes, structs and methods, with the constraint `unmanaged`. Since M7, those of classes and methods can have no constraint instead.

Statements and expressions:
- `if`, `while`, `do`, `for`, `foreach` over arrays, strings and types of the program ([below](#iterators-and-foreach-over-own-types)), `switch` with constants on integers, `char`, `bool`, enums and strings, `break`, `continue`, `return`.
- All operators on numbers and `bool`, comparisons and `& | ^ ~` on enums (not `+` or `++`), conversions between them, `?:`, assignments and increments as expressions, object and array initializers, `default`, and interpolated strings as an argument of `Console.Write` and `Console.WriteLine` (since M7, wherever a string can stand).
- Conversions behave like on the pinned .NET, also where C# leaves the result unspecified (ADR-0008, ADR-0029). At run time, an unchecked conversion of a `float` or `double` to an integer type rounds toward zero; a result outside the type becomes its smallest or largest value, and NaN becomes 0. This holds for every integer type from `sbyte` to `ulong` and for `char`. .NET 10 and older gave other values for types smaller than `int`. A conversion of a constant is folded by the official compiler, and SafeSharp takes the folded value: out of range, it is error CS0221, and inside `unchecked` it gives 0 (Roslyn 5.12.0, measured).
- Since v0.2 `checked` and `unchecked`, as expressions and as statements, for integers, also in nullable values and in casts of tuples ([ADR-0046](decisions/ADR-0046-failures.md)). As in C#, the nearest one in the same method decides, and without one a result wraps around. In `checked`, `+`, `-`, `*`, the unary `-`, `++`, `--`, compound assignments and conversions to integers fail where .NET throws an `OverflowException`.
- Since v0.2 `throw new X("message")`, as a statement and as an expression, for the exceptions in [library.md](library.md). It ends the program at once, so an open `using` block does not call `Dispose`. An exception is not a value, and nothing catches one ([ADR-0046](decisions/ADR-0046-failures.md)).
- Recursion. Running out of stack is outside of the equivalence contract, like running out of memory.

Ownership:
- Assigning to a place that has an owner frees the old object (SS207 no longer exists).
- An owner can be moved out of a variable, but not out of a field or a reference (SS210).
- `ref`, `in` and `ref readonly` can borrow owners, and places behind other references. Nothing behind a shared reference can change (SS209). This is stricter than C#, where `in` only protects the variable.
- Loans cover one place. Different fields do not overlap. All elements of an array do.
- A method call borrows its object for the duration of the call, exclusively if the method can change it.

Methods of .NET: `Console.Write`, `Console.WriteLine`, `Console.Read` and `Math.Sqrt`, with the signatures in [ADR-0011](decisions/ADR-0011-text-and-console.md). Since M7 also `Console.ReadLine()`, which gives `string?` ([ADR-0033](decisions/ADR-0033-collections-of-strings.md)).

Size limits (SS103): 250 nested syntax levels, 5 arrays inside each other in one type that the source writes, 1,024 fields in a type including those of structs inside it, 1,024 parameters, 1,000 combinations of type arguments, and 1,000 types inside the type arguments of one type or method. The combinations are counted for the native program, and again for each generic method, which is also checked on its own.

### M6 owners that can be null
[ADR-0014](decisions/ADR-0014-nullable-owners.md) has the reasons and details. Everything from M5 still applies to types without `?`.

Types and values:
- `C?` for a class of the program, and `T[]?`, for fields, locals, parameters and results. A field of such a type starts as `null`, so a class can contain itself.
- `null`, `default`, `== null`, `!= null`, `is null`, `is not null`.

Using an object:
- Every use needs a proof that there is an object: a comparison, an assigned value or an earlier use (SS212). Changing the place ends the proof.
- `x!` followed by a member, an index or a `foreach` loop needs no proof. If `x` is `null`, the program fails with `null reference`.

Moving:
- An owner can leave a field or a reference of such a type. Until the place is assigned again, or a comparison shows that nothing was moved, neither the place nor an object that contains it can be used as a whole (SS200, SS204).
- Behind a reference, also `this`, the place must be assigned again on every path before the reference ends (SS210).

References:
- `node = ref node.Next;` lets a `ref` or `ref readonly` local, or a `ref` or `in` parameter, go on to a part of what it refers to.
- `in C?` also accepts a `C`. `ref C?` does not.

Freeing a structure of any size and shape needs no stack.

### M7 the basic .NET library
[ADR-0023](decisions/ADR-0023-library.md) and [ADR-0024](decisions/ADR-0024-dictionaries-and-sets.md) have the lists of members, the reasons and details.

- `List<T>`, `Stack<T>` and `Queue<T>` of `System.Collections.Generic`, where `T` is a number, `bool`, `char`, an enum, a struct of the program, or a `KeyValuePair<K, V>` of these. More functions of `System.Math`.
- Every member has the results, effects and failures of .NET, also the capacity of a list. All other members are rejected (SS206).
- A collection is an owner, like an object of a class of the program: assigning it moves it, and it can be `null` only as `List<T>?`.
- `Dictionary<K, V>`, `HashSet<T>` and `KeyValuePair<K, V>`. A key is an integer, a `bool`, a `char`, an enum, a string, a struct of these, or a type with its own equality (see "Order and equality of own types"). Elements are equal if `EqualityComparer<T>.Default` of .NET says so: NaN is equal to itself.
- A loop over a dictionary or set has the order of the pinned .NET (the same on .NET 10 and 11): a new key takes the position that was freed last. `var (key, value)`, `map.Keys` and `map.Values` are supported only in the head of a `foreach`.
- `foreach` over a collection borrows it until the loop ends. Changing it in the loop is rejected, where .NET throws an exception.

### Structs, unions and results with objects
[ADR-0030](decisions/ADR-0030-kinds.md), sections 7 to 9, has the rules and the reasons.

- A field of a struct can be a `C?`, `T[]?` or collection with `?`. Without `?` it is SS212, because a struct can exist without its constructor having run.
- Such a struct moves as a whole, also its numbers and strings: where C# copies it, the source cannot be used any more (SS200, SS204). Only a new value for the whole struct makes it usable again. A part that moved out alone can be assigned again by itself.
- It can be a local, field, parameter, result, `out` argument or `default(S)`. It cannot be an element of an array or collection, a type argument, or the content of a `Locked<T>` (SS100). A class with one in a field can.
- Where C# would call a method on a hidden copy that the method changes, the call is SS100: on a `readonly` field, behind `in` or `ref readonly`, and on the result of a property. An assignment of such a struct cannot be used as a value (SS100).
- Methods and properties of a struct can lend its objects, as those of a class do.
- A case of a union can be a sealed class of the program, or a struct with objects. The union then moves as such a struct does. It can never have `null` for a class (SS212).
- `u is Good` only looks. The variable of `u is Good g` lends what is in the union, unless the method changes the variable, gives a part of it away, or assigns another union to the same place while it still uses the variable. Then the pattern takes the whole union, because C# has a copy there, and later uses of the union are SS200 or SS204. The message names the use that is the reason.
- A field of a class with such a union needs no initializer if every constructor assigns it first (SS211).
- The value and the error of `Result<T, E>` and `Option<T>` can also be objects, arrays, collections, structs with objects, unions and other results: `Result<JsonValue, JsonError>`. They follow the rules of unions. Files, sockets, locks and interfaces of .NET and `SafeSharp.Core` are SS100 there, and so is a `T` of a generic method that can be an object.
- `Unwrap()` and `UnwrapErr()` take the whole result if what they return moves, because on .NET the result still has the object. Using the result afterwards is SS200. If it does not move, such as the error of a `Result<Node, string>`, they only read. `is Ok<Node> ok` looks without taking.

### M7 patterns, `switch` expressions and unions
[ADR-0039](decisions/ADR-0039-patterns.md) has the rules and the reasons, and [ADR-0020](decisions/ADR-0020-csharp-15-unions.md) the ones about unions.

- `is`, `case` and the arms of a `switch` expression take constants, `<` `<=` `>` `>=`, `not`, `and`, `or` and `_` for integers, `char`, `bool` and enums; constants, `null`, `not`, `and` and `or` for strings; and case types, also with a new variable (`Cat c`), for unions. A variable can only be declared by a whole pattern, or a whole pattern after `not`. ADR-0047 adds `when` and patterns that look inside, see [below](#everyday-forms).
- The arms of a `switch` expression give values that are copied, and must cover every value (SS213). C# only warns there. An enum always needs `_`.
- `union Pet(Cat, Dog);`, generic or not, with methods, properties with bodies, indexers and operators. The case types are numbers, `bool`, `char`, enums structs, and [classes](#structs-unions-and-results-with-objects). A string needs a struct around it ([ADR-0030](decisions/ADR-0030-kinds.md)).
- A union of values is a value; one with objects [moves](#structs-unions-and-results-with-objects). It can be a variable, a parameter, a result, or a field or automatic property of a class with an initializer. It cannot be in a struct, an array or a collection, or be a type argument.
- No union is empty: `default` and `new Pet()` are rejected. For `Result<T, E>` and `Option<T>`, C# only warns about a variable or an `out` parameter without a value (CS8880 to CS8887, from warning level 5); here these are errors.
- `Value`, `ToString` and `Equals` of a union are rejected, because they show an `object`.
- `using SafeSharp;` gives `Result<T, E>` with the cases `Ok<T>` and `Err<E>`, and `Option<T>` with `Some<T>` and `None`, for values, strings and [objects](#structs-unions-and-results-with-objects), such as `Result<int, string>` ([ADR-0028](decisions/ADR-0028-error-handling.md)). They have `IsOk`, `IsErr`, `Unwrap()` and `UnwrapErr()`, and `IsSome`, `IsNone` and `Unwrap()`. On .NET, the program references `SafeSharp.Core.dll`.

### Everyday forms
[ADR-0047](decisions/ADR-0047-everyday-forms.md) has the rules and the reasons. None of these needs anything new natively.

- **Local functions,** `static` or not, that use nothing of the code around them: no variable, parameter, `this` or type parameter (SS100).
- **Extension methods.** An object, array or collection is borrowed like `this`, so the method cannot give it away (SS210), and the parameter itself cannot be assigned. Values, structs and a `this T` are ordinary arguments. `this in` and `this ref` work for structs. No `extension` blocks.
- **Patterns that look inside:** `{ Kind: 1, Next: { Value: > 2 } }`, `{ Next.Value: 1 }`, `(0, > 1)`, `var x`, and `[1, .., 3]` for arrays and strings. Positions are for tuples, record structs, `KeyValuePair` and types with a `Deconstruct` that only calculates numbers and other values without a string. Floating-point numbers can have relations (`> 1.5`) and variables, but no constants. All patterns work in `is`, `switch` and `when`, also for nullable values and tuples. They never move a part. A property in one must be a field, automatic, of the library, or only calculate. A variable for an object must stand for the whole tested value.
- **`when`** in `switch` statements and expressions, evaluated in the order of the source. A condition can neither change the tested value (SS202) nor belong to a pattern whose variable takes the object (SS100). With these forms, SS213 is where the official compiler warns that a value is not covered.
- **`x[^1]`** for arrays, strings and collections with an index, and **`text[1..^1]`**, which is `Substring`. Ranges of arrays and variables of type `Index` or `Range` are rejected.
- **`[1, 2, 3]`** creates an array or a `List<T>`. Objects move in. No `..`.
- **`static readonly`** fields of numbers, `bool`, `char`, enums, strings and structs of these, with a value that only calculates from constants and fields declared before. Each use calculates the value; the native program has no global variables. Arrays, objects and `static` fields that can change are rejected.
- **`a?.B`** as a statement, for a string, a new object or a value, which gives a nullable value such as `int?`; `a ??= b;` as a statement for strings and objects.
- **`nameof`**, a constant that uses nothing.
- **`params T[]`**, raw string literals, `$@"…"`, `using` aliases and `using static`.
- **Primary constructors.** A parameter gives fields their values, or the methods of a class use it, and then it is a part of the object like a field. Not both, and in a struct only the first (SS100).
- **`goto label`** forwards to a label in a block around it. It ends variables on the way like `break`.

### Interfaces as constraints
[ADR-0034](decisions/ADR-0034-interfaces.md) has the rules and the reasons.
- `interface IShape { [Pure] double Area(); void Scale(double factor); }`: methods, at the top level. The interface can have type parameters. Properties, generic methods, `ref` results and interfaces that extend others are rejected.
- A method can have a body, `int Twice() => Area() * 2;`, for the types that do not write it themselves. Its `this` can only call methods of the interface. A struct cannot use such a body if it changes the struct (SS100), because .NET calls it on a copy. `static abstract T Zero();` is called as `T.Zero()` ([ADR-0047](decisions/ADR-0047-everyday-forms.md)).
- Sealed classes and structs implement interfaces of the program with public methods. Of .NET, they can implement `IComparable<T>` and `IEquatable<T>` for the type itself, and sealed classes `IDisposable`. They can also implement `IEnumerable<T>` and `IEnumerator<T>` ([below](#iterators-and-foreach-over-own-types)), a struct only the first one, because `IEnumerator<T>` includes `IDisposable`.
- `where T : IShape`, also several, also after `unmanaged`. `t.Area()` calls the method of the type directly.
- **The interface says what its methods do,** because generic code cannot see them: a call borrows the object exclusively, or shared if the method has `[Pure]` of `System.Diagnostics.Contracts`. The caller owns what is returned. A method that does more than its interface says is rejected: it changes the object despite `[Pure]` (SS209), lends its result (SS210) or differs in what can be null (SS212).
- The compiler assumes that such a call can replace any object that its caller can see (SS202).

### Delegates and lambdas
[ADR-0049](decisions/ADR-0049-closures.md) has the reasons.
- A delegate is the argument for a parameter of a method or constructor, or the first and only value of a local variable. It can be called (`f(x)`, `f.Invoke(x)`) and passed on. In a field, array, collection, property, result, type argument or `ref` parameter, for a thread, compared, combined, assigned later or chosen by `?:`, it is SS100. A delegate is never null.
- Its value is a lambda, or the name of a static method or of a method of an object of a class. `static`, nested and generic lambdas work, and those with `ref`, `in` and `out` parameters. `async` lambdas, default values of their parameters, `delegate { }`, expression trees, and the names of methods of structs, interfaces and the runtime (`Console.WriteLine`) are rejected.
- Types: `Func`, `Action`, `Comparison`, `Predicate`, and delegates that the program declares outside of other types. No parameter or result of a delegate is a delegate.
- From the lambda to the last use of the delegate, each captured variable is borrowed: exclusively if the lambda changes it or something in it, otherwise shared. A lambda that uses only fields of `this` borrows each of them on its own, otherwise the whole object. The object of a method that is named is borrowed as well. The rules and errors are those of other loans.
- A lambda can use and change a captured object, but not move it out of its variable (SS210), because it can be called again. A null test outside of the lambda does not count inside (SS212).
- A parameter by value takes its object, except those of `Comparison<T>` and `Predicate<T>`: they lend it, shared. They still take a struct that contains an object. The result belongs to the caller.
- In the method that has the parameter, a delegate can change everything that it borrows. Passing the same one twice in one call is SS202.
- A method is compiled once for each lambda that it gets. A lambda that uses a delegate made by the same lambda, in a method that calls itself, is SS103 after 1,000 copies. All lambdas and sequences together can need 20,000 copies, with 200,000 instructions of MIR.
- A lambda cannot capture a variable that walks along objects (`n = n.Next`), a variable of a pattern that is an object in a union, or use `this` in a constructor for more than its fields.

### Iterators, and `foreach` over own types
[ADR-0053](decisions/ADR-0053-iterators.md) has the reasons.
- `foreach` goes through an object or struct of the program with a public `GetEnumerator()` whose result, a class or struct of the program, has a public `bool MoveNext()` and a readable `Current`. `Current` can return a value, lend an object, or return with `ref` or `ref readonly`. An enumerator of a class with `IDisposable` is closed on every way out of the loop. A `GetEnumerator()` that changes its struct is rejected.
- An **iterator** is a method or property with `yield return` or `yield break` that returns `IEnumerable<T>`, or a `GetEnumerator()` that returns `IEnumerator<T>`. Its code runs exactly when it runs in .NET: nothing before the first round, then in turns with the loop, from the beginning for each loop. Every way out of the loop closes the `using` variables of the iterator. It can be an extension method or a local function, but no member of an interface.
- A **sequence** (`IEnumerable<T>`) is what a `foreach` goes through, the argument for a parameter of a method, or the first and only value of a local variable. It is the call of an iterator, an array, a string, a collection of the library (also `map.Keys` and `map.Values`) or an object of the program that `foreach` accepts, with exactly this element type. As a field, result of a method without `yield`, type argument, `null`, chosen by `?:`, assigned later, or with `GetEnumerator()` called by hand, it is SS100 or SS206. `x!` as a sequence is SS212, because .NET would only fail when the loop starts.
- An iterator keeps copies of its values and strings. **Its parameters that are objects are borrowed, shared**, from its call to the last use of the sequence; so is `this`, exclusively if the iterator changes the object. `this` of a struct is copied, as in C#. Changing or moving any of these in the meantime is SS201, SS202 or SS208.
- Elements that are objects are lent, shared, for one round (SS209, SS210). A new object that an iterator yields is freed at the end of the round.
- An iterator whose loop would contain itself is rejected (SS100): one that goes through its own result, also through another iterator.
- The compiler puts the code of the iterator into the method with the loop, and one copy of the body of the loop for each `yield return`. The number and size of the copies in one method and the nesting are limited (SS103, [diagnostics.md](diagnostics.md)).
- What the body of a loop may do does not depend on the code of the iterator. It is checked as if there were any number of rounds, also none: it can move an object of its surroundings only if every way after that leaves the loop or gives the variable a new object (SS204), and a span of an element cannot be used after its round (SS203).

### Objects behind an interface
[ADR-0051](decisions/ADR-0051-objects-behind-interfaces.md) has the rules and the reasons.
- `IShape`, also with `?`, is a type of variables, parameters, results, fields, elements of arrays and collections and type arguments, wherever a class of the program is, except as a case of a union. An object of a **sealed class of the program** that implements the interface can be there: `IShape s = new Square();`. It is owned, moved, lent and freed like any object.
- The conversion of a variable of a class moves its object: `IShape s = square;` ends `square` (SS200). For a parameter `in IShape`, `F(square)` lends it; C# allows no `in` before this argument. A parameter `ref IShape` needs a variable of type `IShape`.
- A call `s.Area()` runs the method of the class, or the one in the interface if the class has none. For the caller, only what the interface declares counts: without `[Pure]`, the call changes the object (SS209 behind `in`).
- `s is Square`, `s is Square q`, `is not`, `or`, `null` and `switch` look at the class, and `q` lends the object or takes it out of `s`, as for a [union](#structs-unions-and-results-with-objects). A `switch` expression needs an arm `_` (SS213).
- Rejected (SS100): structs behind an interface, which C# would copy into an object; objects with `IDisposable`, which nobody would dispose; casts from an interface to a class, `as`, conversions between interfaces and from a type parameter; `==` between two objects; `ToString` and `object`.

### Order and equality of own types
[ADR-0052](decisions/ADR-0052-own-comparisons.md) has the rules and the reasons.
- A class or struct implements `IComparable<T>` and `IEquatable<T>` for itself. `CompareTo` and `Equals` borrow both objects and can change neither of them (SS209) nor keep the other one (SS210). An object that is only compared or looked for is lent, so `list.Contains(person)` does not move `person`. It must not be `null` if the elements cannot be (SS212).
- `Equals(object)` can be overridden next to `IEquatable<T>`, because C# programmers write it there. Nothing can call it, so it is not checked further. `GetHashCode()` can be overridden there too, and makes the type a key.
- Both interfaces are constraints. Numbers, `bool`, `char` and strings satisfy them as in .NET; enums do not (CS0315). Those types also have `CompareTo`, `Equals` and, except floating-point numbers, `GetHashCode` themselves.
- If an interface of the program declares `CompareTo` or `Equals` with an object as the argument, its method takes the object. A class cannot use one method for it and for the interface of .NET (SS100).
- Collections compare with the methods of the program, with the same calls in the same order as .NET. `Sort` puts equal elements where .NET puts them. Strings are ordered by their UTF-16 code units, as .NET does with `InvariantGlobalization`; `StringComparer.Ordinal` says this explicitly and is the only comparer.
- A comparison or hash that lies gives wrong results, but never an invalid access.

### Resources and files
[ADR-0036](decisions/ADR-0036-resources-and-files.md) has the rules and the reasons.
- `FileReader.Open(path, out var error)` and `FileWriter.Create(path, out var error)` of `SafeSharp.Core` give a file, or `null` and the reason as an `IoError`. `Read` and `Write` pass bytes between the file and a part of an array.
- A file is a **resource**. Only `using var file = ...;` and `using (var file = ...) { }` close it, at the end of the block of the variable, on every way out. `Dispose()` cannot be called (SS206).
- The compiler never frees a resource by itself: where a variable, a result or an assignment would leave one open, there is an error (SS214). A method can return a resource that it opened.
- `Listener.Open(port, timeout, out var error)` and its `Accept(out var error)` give connections of this computer, which `Read` and `Write` like files ([ADR-0037](decisions/ADR-0037-sockets.md)). `Listener.Open(address, port, timeout, out var error)` listens on another IPv4 address, and `Connection.Open(address, port, timeout, out var error)` connects to a program ([ADR-0057](decisions/ADR-0057-connections.md)). `Connection.Open`, `Accept`, `Read` and `Write` wait at most `timeout` milliseconds each.
- A resource is never a field, an element, a type argument (except a `Listener` for threads), a part of a union, or a parameter without `in` or `ref` (SS100).
- **A sealed class of the program with `IDisposable` is a resource too** ([ADR-0058](decisions/ADR-0058-own-disposables.md)). `using` calls its `Dispose` where .NET does, in the reverse order of the declarations, also for `return`, `break` and `continue`, and not for `null`. All rules above hold for it, so forgetting it is SS214, and `Dispose()` cannot be called (SS100). After a failure, no `Dispose` runs.

### Shared objects
[ADR-0054](decisions/ADR-0054-shared-objects.md) has the rules and the reasons.
- `new Shared<T>(value)` moves an object, collection or value into an object with any number of owners. Every copy of the `Shared<T>` is another owner. A native program frees the content with the last one.
- `Value` lends the content for reading: it cannot be changed (SS209), moved out or stored (SS203, SS210). Share a `Locked<T>` to change the content.
- `==` and `!=` compare which object it is. It cannot be a key or be searched in a list (SS100). `ReferenceEquals` and `WeakReference<T>` are rejected (SS206).
- `Shared<T>?` can be null. `?.`, `??`, `??=` and patterns work as for strings: `settings?.Value.Port ?? 80`, `node is { Value.Left: null }`. A variable of a pattern can be another share, but not the content. A field of a struct, an element of an array and an `out` parameter need the `?`. A struct can have a share of something that has the same struct, as in `struct Node { public Shared<Node>? Next; }`.
- `T` can be an interface of the program; through `Value`, only its methods with `[Pure]` can be called (SS209). `T` cannot be a resource, and a `Shared<T>` cannot be a case type of a union.
- A native program never frees a circle of shared objects. .NET does.

### Threads
[ADR-0038](decisions/ADR-0038-threads.md) has the rules and the reasons.
- `Threads.Run(count, in work, in shared)` calls `work.Run(thread, in shared)` on that many threads and returns when all have ended. `work` is a class or struct with `IWork<TShared>`. Its `Run` can change neither `work` nor `shared` (SS209).
- `Locked<T>` has a content that several threads can change, one after the other: `Change(ref change)` calls `change.Change(ref content)` of an `IChange<T>`. `WaitFor(ref attempt)` sleeps until `attempt.CanChange(in content)` of an `IAttempt<T>` gives `true`, and then calls `attempt.Change(ref content)`. Both methods work through `in`.
- Everything that can be a type argument can be shared, except resources other than `Listener`. A union cannot be one yet, but a class or struct with a union in a field can. The content of a `Locked<T>` cannot be a resource.
- An error on any thread ends the program. `Console` writes each text or line whole. In which order threads write, take locks and wake up is not specified; it can differ between targets and from run to run.
- `Threads.Start(job)` moves a job with `IJob` to a thread of its own and gives a `Worker`, a resource: `using` waits for the thread at the end of the block, and a program that forgets it is rejected (SS214). What both sides need is a `Shared<T>` in the job. After an error in that block, a native program ends at once, while .NET writes the message and then still waits for the thread ([ADR-0056](decisions/ADR-0056-started-threads.md)).
- `Channel<T>` moves items between threads. `Send` waits for room and `Receive` for an item. After `Complete()`, `Send` gives `false`, and `Receive` too when nothing is left. `AtomicLong` is a number that several threads can change at once.
- `lock`, `volatile`, `Interlocked`, `async` and every other type of `System.Threading` are rejected.

### Tuples, nullable values and record structs
[ADR-0048](decisions/ADR-0048-tuples-and-small-data-types.md) has the rules and the reasons. All of them are structs.
- **Tuples** have two to seven elements, with or without names. The names make no other type. A tuple of values and `string?` can be used like every struct of these. One with a `string` has no value to start with: there is no `default`, no new array without all its elements, no field of a struct, no type argument except for a collection or a `Shared<T>`, and no member that can give it without a value, such as `TryGetValue`. Declaring the string as `string?` helps. A `Shared<T>` in a tuple follows the same rules, but a tuple with one cannot be compared or be a key.
- A tuple with an object, an array or a collection is moved as a whole, like a struct with one. `var node = pair.Item1;` and a deconstruction take the parts out. It can be a variable, a parameter or a result, and a field if every object in it has a `?`. It is no element of an array or collection.
- **Deconstruction** is a statement: `(a, b) = F();`, `var (a, _) = pair;`, `(int a, var (b, c)) = value;`, also in `foreach` and in the parts of a `for`. As in C#, everything that the targets need comes first, then the value, then the assignments. So `(a, b) = (b, a);` exchanges two variables, also with objects. `(a[i], a[j]) = (a[j], a[i]);` exchanges two objects of an array or a `List<T>`, if nothing in it but the exchange has an effect. A positional record struct, a `KeyValuePair` and a type of the program with an instance method `Deconstruct` that gives values can be deconstructed.
- `==` and `!=` for tuples of numbers, `bool`, `char`, enums, strings, nullable values and tuples of these.
- **Nullable values**, such as `int?`, `Color?`, `Point?` and `(int, string)?`: `null`, `HasValue`, `Value`, `GetValueOrDefault`, `??`, `??=`, comparison with `null`, all lifted operators of C# for numbers and `bool`, conversions, and [patterns](#everyday-forms). In an interpolated string, `null` is an empty text. `Value` of `null` ends the program. A nullable union or struct with an object, and operators of the program on nullable values are rejected.
- **`record struct`** and `readonly record struct`, with their constructor, properties, `==`, `Equals` and deconstruction. A `string` or an object in one needs a `?`. `==` needs values and strings only. `ToString` and `GetHashCode` are rejected, and so is a member that replaces a generated one.
- **`with`** works for every struct and tuple. One with an object is moved.
- Record classes, and the text of a tuple or a record struct, are rejected.

### M7 owners as type arguments
[ADR-0021](decisions/ADR-0021-owners-as-type-arguments.md) has the rules, the members and the reasons.

Generic code:
- A type parameter of a class or method without a constraint stands for any value, object, array or collection, with or without `?`. Strings and structs with strings are possible since [ADR-0033](decisions/ADR-0033-collections-of-strings.md). Type parameters of structs without `unmanaged` are not supported. Interfaces of the program, `IComparable<T>` and `IEquatable<T>` are the only other constraints (see "Interfaces as constraints"); all others are rejected (SS100).
- Generic code is checked once, for a `T` that can be anything: assigning a value of `T` moves it (SS200), and `T` can contain `null` only as `T?`. For a value, `T?` is `T`, as in C#. A new array needs `T?` as its element type (SS212).
- `List<C>` and `List<C?>` are different types, and neither becomes the other (SS212), also inside other type arguments. C# only warns there.

Collections of objects, arrays and collections:
- The elements of `List<T>`, `Stack<T>` and `Queue<T>`, and the values of `Dictionary<K, V>`, can be objects, arrays and other collections, as in `List<Person>`, `List<Person?>`, `Dictionary<int, List<Item>>` and `List<int[]>`. Keys, and the elements of a `HashSet<T>`, are values or objects with their own equality and hash.
- Adding or assigning an element moves it into the collection, and removing or replacing one frees it. `Pop`, `Dequeue`, `TryPop`, `TryDequeue` and `Remove(key, out var value)` give it to the caller.
- `list[i]`, `Peek()`, `map[key]` and the variable of a loop lend an element (M8). While it is used, the collection cannot change (SS202, SS208). A loop that changes its elements has the collection exclusively, so its body cannot even read the collection.
- `Contains`, `IndexOf`, `LastIndexOf` and `Remove(item)` need a class with `IEquatable<T>`, and `Sort` and `BinarySearch` one with `IComparable<T>`. Members that would copy objects are rejected (SS100): `ToArray`, `TryPeek`, `TryGetValue`, and a loop over pairs with one variable. `foreach (var (key, value) in map)` works.
- An element type of an array that is an object, an array or a collection needs `?`, as in `int[]?[]` and `List<int>?[]` (SS212).

`out` for objects:
- The parameter needs a type with `?`: `bool TryFind(int id, out Item? item)`. The argument is a variable, a new variable or `_`, but no field, element or reference (SS100). An object that the variable had is freed at the call.
- If `TryPop`, `TryDequeue` or `Remove(key, out value)` returns `true`, the variable has an object, unless the elements can be `null`, as in `Stack<Item?>`. For other methods, compare it with `null`.

### M8 lifetimes
[ADR-0025](decisions/ADR-0025-lifetimes.md) has the rules, the reasons and the differences from Rust. Where it says something else than the sections above, it applies.

- A loan ends after the last use of its reference on every path, not at the end of the block. A `foreach` loop uses its collection until the next iteration, so a `break` or `return` ends that loan.
- A method, property or indexer can return `ref T` or `ref readonly T`. The caller treats the result as a loan of the object of the method, if it is a class, and of every argument for a `ref` or `in` parameter that is not `scoped`. A returned reference must refer to one of these (SS203).
- A method, property without `set` or indexer that returns an object or array of a class either gives it away or lends it. The returned expressions decide: `this`, a place behind `this` or a reference, a variable with a lent object or the result of a method that lends make it lend. All paths must agree (SS210). An automatic property (`{ get; }`) is like its field: reading it moves the object, and it lends only where it is used in place, as in `node.Items.Count`. A program that wants to pass such an object on uses a `readonly` field with `in`, or a property `=> _items`.
- A lent object stays with its owner. The caller can use its members, compare it with `null`, pass it with `in`, store it in a local variable and lend it on. It cannot give it away (SS210). Whether the loan is exclusive is inferred from what the caller does with the object, as for the object of a method (ADR-0009). Through `in` or `ref readonly`, a method only lends for reading (SS209). A `ref` variable that only walks to the object that the method lends borrows as the caller needs.
- A local variable with a lent object can only move on to a part of that object, as in `n = n.Next` (SS210), and cannot be passed by `ref` or `out`.
- Not supported: references in fields, in type arguments or in `ref struct` types of the program; conditional references, except for spans; a conditional expression that lends an object.

### M7 arrays of objects
[ADR-0026](decisions/ADR-0026-arrays-of-owners.md) has the rules and the reasons.

- `C?[]` holds objects of a class `C` of the program. The element type needs `?`, because a new array has `null` in every element (SS212). An initializer moves its values in.
- An element stays in its array. It can be used in place, compared with `null`, borrowed with `ref` or `in`, and read into a variable, which then has a lent object (M8). `foreach` lends each element. A method that lends can return an element.
- Assigning an element frees the object that was there. Moving an element out, or a part of the object in one, is rejected (SS210); a method with a `ref` parameter that takes the object and assigns `null` does it.
- C# loads the object in an element before it evaluates the rest of an assignment, the arguments of a call on the object, or an index into an array in it. Nothing there may replace an element of the same array, whatever the index (SS202).
- A discard `_ = a[i];`, and a call whose result is not used, only load the object, which stays where it is. This holds for every owner in a place, and for each value of a discarded conditional expression, such as `_ = c ? a[0] : a[1];`. A method with such a discard does not change its object.
- A reference of a type without `?` to an element is rejected (SS212), because C# does not check for `null` there and a comparison proves nothing about an element. `ref C? r = ref a[i];` works.
- Freeing the array frees its elements. The methods of `Array` for such arrays are not supported.

### Spans
[ADR-0050](decisions/ADR-0050-spans.md) has the rules and the reasons.

- `ReadOnlySpan<T>` and `Span<T>` are the slices of Rust, `&[T]` and `&mut [T]`: a shared and an exclusive reference to elements that lie one after the other in an array, a string or another span. `T` is a value or a `string`; in generic code it needs `where T : unmanaged`. A span can be a local, a parameter and a result.
- A span is a loan like that of a `ref` variable and ends with its last use. While it is used, the array cannot be moved, replaced or freed, nor changed in another way; through a `Span`, it cannot be read in another way either (SS201, SS202, SS208). Two `Span`s that are both used cannot show the same array, also if their bounds do not overlap. `Spans.Split(span, position, out var first, out var second)` of `SafeSharp.Core` gives two that can be used together, like `split_at_mut` of Rust.
- `AsSpan` of an array and `Slice` of a `Span` give a `Span`. If that becomes a `ReadOnlySpan` at once, as in `ReadOnlySpan<int> s = a.AsSpan(1);`, or is only read, as in `a.AsSpan(1).ToArray()`, the loan is shared. `c ? a : b` lends both arrays.
- Passing or assigning a `Span` borrows from it: the first one can be used again after the last use of the second one. `s = s.Slice(1)` works, also in a loop and for a parameter.
- Whoever owns the array must live as long as the span (SS203). A method can return a span of what it gets as a span or with `in` or `ref`, and an object can return one of what it has. Not possible are a span of a `string` or array that the method gets by value, and one that a method of a struct makes of `this`, because C# lends a struct to its methods only for the call; a static method that takes the struct with `in` or `ref` can return it. An array that is created for a span, as in `Span<int> s = new int[n];`, lives until the end of the block.
- `stackalloc T[n]` needs a constant `n` of at most 16,384. The memory comes from the heap.
- `"text"u8`, a constant string, and a list of constants such as `[1, 2, 3]` are data of the program when they become a `ReadOnlySpan`. So a method, or a static property such as `static ReadOnlySpan<int> Table => [1, 2, 3];`, can return them. Static properties of other types are still rejected (SS100).
- C# loads the string or array before it evaluates the bounds of `AsSpan(start, length)`. If a bound can change the string, the span is one of the old string, which ends with the statement, so a method cannot return it (SS203).
- Slices and indexes are checked, as in .NET. A start or length outside of the span ends the program with `argument out of range`, an index with `index out of range`.
- An array or string that can be `null` needs a comparison before it becomes a span (SS212). .NET gives an empty span, and so does SafeSharp for a constant `null` or `default` as one way of `c ? array : default`.
- `foreach` over a span borrows it until the loop ends, so the elements cannot be changed in another way. `foreach (ref T x in span)` changes them, and `foreach (var (a, b) in span)` copies the parts of tuples and record structs.
- Not supported (SS100): spans of objects or arrays, delegates that take or give a span, `ref`, `in`, `out` and `params` spans, spans in `ref struct` types, ranges such as `s[1..]`, `==` for spans, a spread `..`, and `Memory<T>`.

### M7 programs of several files
[ADR-0032](decisions/ADR-0032-several-files.md) has the rules and the reasons.

- All files, and all folders with their files, that a command names are one program. A folder stands for the files that `dotnet build` compiles in it with default settings.
- The order in which the files are named makes no difference. `using` directives belong to their file. `global using`, `partial` and `file` types are rejected (SS100).

### M7 strings that are created at run time
[ADR-0027](decisions/ADR-0027-runtime-strings.md) has the rules, the reasons and the exact signatures of all members.

- A string is still a value: assigning, passing and storing it copies it, and the source stays usable. The native program counts the places that hold a string that it created, and frees it with the last one. Literals are not counted. Nothing in the program can observe this. All other owners still have exactly one owner.
- `string` never holds `null`; `string?` can. Using a `string?` needs a proof or `!`, as for an object (SS212). `a ?? b` works if `a` is a `string?`; for an object, only `a ?? throw …` works (v0.2). `string.IsNullOrEmpty(s)` and `string.IsNullOrWhiteSpace(s)` prove that `s` is a string where they are `false`.
- A string can be in a local, parameter, result, property, and in a field of a class. An array created with all its elements, or by a member of the library such as `Split`, can be a `string[]`; all others are `string?[]`. A field of a struct must be a `string?`, because a struct can exist without its constructor having run (SS212).
- Strings, and structs that contain them, are type arguments, elements and keys of collections ([ADR-0033](decisions/ADR-0033-collections-of-strings.md)), as in `List<string>`, `Dictionary<string, int>` and `List<string?>`. Keys are compared by their characters. Not supported (SS100): `string?` as a key, a `KeyValuePair` with a `string` or `string?` as an element, a field or without its two arguments, and strings in unions.
- `+`, `+=` and interpolated strings take strings, `char`, `bool` and numbers; `null` is an empty text. Enums are rejected (SS100). Integers, `float` and `double` can have a constant format, and everything an alignment ([ADR-0043](decisions/ADR-0043-text-numbers-and-bits.md), [ADR-0044](decisions/ADR-0044-floating-point-text.md)).
- [library.md](library.md) lists the members of strings, `char`, numbers and arrays. Members that use the culture mean what .NET does without globalization: they compare UTF-16 units. Those with a `CultureInfo` or `IFormatProvider` are rejected (SS206). Negative numbers have `-`.
- A method of `System.Array`, `string.Join` or `string.Concat` that gets an array or a list only borrows it, although its parameter has no `in` or `ref`. Methods that change the array need it exclusively, as an argument with `ref` does (SS202, SS209). Elements are values or strings.
- Text is UTF-16 in the program and UTF-8 in its input and output, whatever the environment says. Bytes that are not UTF-8 are read as U+FFFD, and half of a surrogate pair is written as U+FFFD. The reference is .NET in globalization-invariant mode with UTF-8 as the encoding of the console ([ADR-0031](decisions/ADR-0031-environment-contract.md)).
- Each `Console.Write` and `WriteLine` writes its whole text before the program goes on, as .NET does ([ADR-0040](decisions/ADR-0040-output-buffer.md)).
- `StringBuilder` of `System.Text` is an owner, like a collection. Its methods that return it lend it, so chains work, but `sb.Append(1).Append(sb.Length)` is SS202 and `sb = sb.Append(1)` is SS210. `Append` with an interpolated string appends part by part, so a hole sees what was appended before it, as in C#. `Capacity` and the overloads for other types are rejected (SS206).

## 4. Illustrative code (valid only after corresponding features pass)

M1 accepted:
~~~csharp
static class Program
{
    static int Sum(int n)
    {
        int x = 0;
        while (n > 0) { x = x + n; n = n - 1; }
        return x;
    }
    static int Main() { return Sum(10); }
}
~~~
Expected exit status 55.

M2 accepted:
~~~csharp
sealed class Box { public int Value; }
static class Program
{
    static int Main()
    {
        var a = new Box();
        a.Value = 41;
        var b = a;
        b.Value = b.Value + 1;
        return b.Value;
    }
}
~~~
Expected 42 both targets. Reject if a.Value subsequently read/written before reinitialization. Branch that might move a prevents later use at join.

M3 accepted:
~~~csharp
static class Program
{
    static void Increment(scoped ref int value) { value = value + 1; }
    static int Read(scoped in int value) { return value; }
    static int Main()
    {
        int x = 41;
        Increment(ref x);
        return Read(in x);
    }
}
~~~
M3 rejected despite C# accepting:
~~~csharp
static class Program
{
    static void Add(scoped ref int a, scoped ref int b) { a = a + b; }
    static int Main()
    {
        int x = 21;
        Add(ref x, ref x); // conflicting exclusive loans
        return x;
    }
}
~~~
M3 accepted:
~~~csharp
static class Program
{
    static int Main()
    {
        int x = 40;
        {
            ref int loan = ref x;
            loan = loan + 2;
        }
        return x;
    }
}
~~~
Reject reading/writing x directly within inner scope during mutable loan. Reject mutable borrow during shared ref readonly local lifetime even if future NLL would permit after last use.

M5 accepted:
~~~csharp
using System;

sealed class Samples<T> where T : unmanaged
{
    private T[] _items = new T[2];
    public int Count { get; private set; }
    public T this[int index] => _items[index];

    public void Add(T item)
    {
        if (Count == _items.Length)
        {
            var larger = new T[Count * 2];
            for (int i = 0; i < Count; i++) larger[i] = _items[i];
            _items = larger; // Frees the old array.
        }

        _items[Count++] = item;
    }
}

static class Program
{
    static long Sum(in Samples<int> samples)
    {
        long sum = 0;
        for (int i = 0; i < samples.Count; i++) sum += samples[i];
        return sum;
    }

    static void Main()
    {
        var samples = new Samples<int>();
        for (int i = 1; i <= 10; i++) samples.Add(i * i);
        Console.WriteLine($"{samples.Count} samples, sum {Sum(in samples)}");
    }
}
~~~
Writes `10 samples, sum 385`. If `Sum` called `samples.Add(0)`, SafeSharp would reject it, because `samples` is a shared reference. C# accepts that.

M6 accepted:
~~~csharp
using System;

sealed class Node
{
    public int Value;
    public Node? Next;
}

static class Program
{
    static void AddSorted(ref Node? list, int value)
    {
        ref Node? place = ref list;
        while (place != null && place.Value < value) place = ref place.Next;
        place = new Node { Value = value, Next = place }; // Moves the rest of the list into the new node.
    }

    static void Main()
    {
        Node? list = null;
        AddSorted(ref list, 3);
        AddSorted(ref list, 1);
        AddSorted(ref list, 2);
        while (list != null)
        {
            Console.Write(list.Value);
            list = list.Next; // Frees the first node.
        }
    }
}
~~~
Writes `123`. Without `place != null`, SafeSharp would reject `place.Value`, where the official compiler only warns.

Longer programs are in [examples/m5](../examples/m5) and [examples/m6](../examples/m6).

## 5. Errors, exceptions and observability
Memory safety requires bounds, null/proven initialization, arithmetic/allocation overflow and ABI checks. The only exception construct is `throw` of a new exception, which nothing can catch ([ADR-0046](decisions/ADR-0046-failures.md)), so no operation is recoverable. A failed check ends the native program with a message and status 134, while managed execution throws ([ADR-0007](decisions/ADR-0007-arrays.md)). What the program wrote before that is the same on both targets. This is a documented prototype limitation, not full equivalence for failing programs. Test positive-domain equivalence and negative failures separately. Later decide precise supported error/unwind semantics or constrain to proven non-trapping operations / explicit Result APIs. No catch, finally, async cancellation or unwinding until designed. `Debug.Assert` is left out of the program with its arguments, because the managed half is compiled without the symbol `DEBUG`. `using` closes files and sockets on every way out of a block, but not after a failure. Abrupt process termination may rely on OS reclamation; no claim drops execute on termination. Normal scope exits/return must clean up.

## 6. Deferred features and rationale
Not required for usefulness: inheritance, full polymorphism, reflection, dynamic, boxing, GC APIs, finalizers, weak refs, full BCL, LINQ providers, UI frameworks, JIT, dynamic loading. Initially reject unsafe pointers, P/Invoke, arbitrary external assemblies, mutable globals, tasks, async, exceptions, delegates that outlive a method, events, anonymous types, sequences that outlive a method, destructors, patterns other than those of ADR-0039, ADR-0047 and ADR-0048 and all unimplemented operations. No implicit escape to unverified code; no suppression bypass.

Future expressive surface (not commitments): other generic constraints, an explicit UTF-8 byte API (never pretend C# string is UTF-8), arenas, FFI through verified/trusted boundary, effect contracts (NoAlloc/NoEscape), async only if justified. Reassess each for C# semantics, analysis and native cost.

Application domains: standalone CLI, parsing/serialization, numerical kernels, networking/data engines, game simulation, embedded/low latency. Do not optimize for ASP.NET/EF/NuGet compatibility. Demonstrate adoption with separately compiled supported computation; interop contracts need verification.
