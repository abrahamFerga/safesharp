# ADR-0030: Kinds of types, and structs and unions with strings and objects

Status: proposed on 2026-12-26, under the authority that the owner delegated on 2026-12-16 and confirmed in [ADR-0029](ADR-0029-decisions-and-direction.md), direction 3. Step 1 is implemented since 2026-12-26, without the changes to `SharedValues` that only objects need. Steps 2 to 4 are implemented since 2026-12-27. Replaces section 5 of [ADR-0020](ADR-0020-csharp-15-unions.md). Extends [ADR-0012](ADR-0012-structs-and-classes.md), [ADR-0027](ADR-0027-runtime-strings.md), [ADR-0028](ADR-0028-error-handling.md) and [ADR-0039](ADR-0039-patterns.md).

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
The exact rules are in section 8. Where it differs from this section, it counts.

- Case types may also be structs that are Share or Move, and sealed classes. `Node?` as a case stays rejected, because `null` makes an empty union. `string` stays rejected as a case of its own; a struct around it, such as `Err<string>`, works.
- **Representation:** as in ADR-0039, a struct with a tag and a field for each case. The fields of the cases that a union does not have are `null` or zero, also inside case structs. So dropping a union drops every field, and never asks for the tag. A wrong tag can give a wrong result, but it cannot free a wrong object or the same one twice. That answers the concern of ADR-0039, section 4, and needs nothing new in the verifier for drops.
- For that, a field for a class case, and every object in a case struct, has a type in MIR that can be `null`. Reading it after the test of the tag is a checked `!`: if the tag were wrong, the program would end with status 134.
- The kind of a union follows from section 1.

### 4. What a pattern does with an object
The first plan. Section 8 has the rules, and differs in some of them.

`r is Ok<Node> ok` and `case Node n:`
- **It lends** if nothing in the scope of the variable moves the object, or a part of it, out of the variable. The union stays usable for reading, and nothing may move or replace it before the last use of the variable (SS202, SS209). The variable itself is read-only: assigning it or changing a field of a case struct is SS100, because C# would change a copy. The object can be changed if the union can.
- **It moves** if something in the scope moves the object out: `return ok.Value;`, `list.Add(n)`. Then the union must be a local variable, a parameter by value or a temporary; for any other place it is SS210. It counts as moved from the place where the pattern matches, and stays usable where it did not match.
- The compiler decides from the source of the method alone, before the analyses, and `safesharp check` names the use that moves in the message of SS200. Rust does the same with `match r` and `match &r`, but the programmer writes which one.

### 5. `Result<T, E>` and `Option<T>`
The first plan. Section 9 has the rules, and differs in one of them.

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

### 8. The rules for unions with objects (step 3)
Names: *union* here means a union that moves. *Tested value* is what stands before `is` or `switch`. *Variable* is the one that a pattern declares, for a case that moves.

**Types**
1. **Case types** can also be structs that move, and sealed classes of the program without `?`, also generic ones. All others stay SS100: `Node?`, arrays, collections, resources, locks, `string`, another union.
2. **The kind** follows from the cases: a union moves if a case is a class or a struct that moves. Otherwise it is Share or Copy, as today. A union that moves is a moved struct in every rule of section 7: assignment, arguments, results, conversions, `Take`, `Replace`, dropping, hidden copies, `out`, order of evaluation.
3. **In MIR** it is the struct of ADR-0039: the tag, then one field for each case. A class case has the type `Nullable(Owner)`. Every other field is zero. **MIR gets nothing new.** `SharedValues.IsMovedStruct` is already right, because it looks at the fields.
4. **A wrong tag** can give a wrong result or status 134, never a wrong or double free: dropping looks at all fields and not at the tag, and each read of a class case is a `!` that is marked as trusted and is checked at run time.

**Making and storing**
5. **A conversion** from a case to the union, `new U(x)` and `(U)x` move `x`. C# still has the object in `x`; using `x` afterwards is SS200. The operand is lowered with the type **without** `?` and then wrapped, so null never gets in: SS212 for `n!`, for `Node?` and for `null`.
6. **A field or automatic property** of a class can have such a union without an initializer. Each constructor must then assign it before it reads it, or SS211, as for an object without `?`. The local of the field therefore gets **no** zero at the start. Unions that are copied or shared keep the rule of ADR-0039.
7. **Never empty.** `default(U)`, `new U()`, a union in a struct, an array, a collection or a type argument stay SS100. Zero (tag 0) exists only in a union that was moved, before an `out` argument is assigned, and in the variable of a pattern that did not match. Rules 8 and 11 of section 7 and C#'s definite assignment keep every read away from it.

**What a pattern does**
8. **A test alone reads the tag:** `r is Good`, `Good _`, `not`, `or`, `IsOk`. It moves and lends nothing. A variable of a case that is copied or shared gets a copy, as today, also if the union moves.
9. **A variable lends or owns.** It *owns* if one of these holds, and *lends* otherwise. The source of the one method decides, before the analyses:
   - a. The tested value has no name: the result of a method or of a computed property, `new`, a conditional expression, or a part of such a value. Nobody can see the union afterwards.
   - b. Some use moves the variable or a part of it, at any depth: `Node m = n;`, `list.Add(n)`, `Node? x = g.Value;`, `x = n.Next;`, `r = new U(n)`.
   - c. Some use changes the variable itself: `g = …`, `g.Count++`, `g.Value = …`, `ref g`, `out g`, a call that changes the struct (rule 10). In C# this changes a copy. An object behind it is not the variable: `g.Value!.N = 1` and `n.V = 1` lend.
   - d. The source assigns the tested place between the pattern and a use of the variable (not before the pattern, as an earlier section of a `switch` can): `if (_s is Waiting w) { _s = new Done(); return w.Job; }`. "The same place" means the same local, parameter or `this` with the same fields.
   - e. The variable or a part of it is returned, and the union belongs to the method: a local variable or a parameter by value. Also with `r is Node n ? n : null`. Otherwise the method lends the object, like `return _field;` (rule 12 of section 7).
10. **Which methods change a struct must be known before rule 9 is applied.** `MethodEffects.IsExclusive` is not: it depends on rule 9. So there is a smallest set of its own: a method of a struct is in it if it assigns, moves out of (except by `return`), or passes with `ref` or `out` a place inside `this` that no object is in between of, or calls a method of the set on such a place. Without this, `if (r is Good g) g.Bump();` changed the union natively (3) and not on .NET (2). A missing `readonly` says nothing, because many programs forget it. A `readonly` method is never in the set, and a `readonly` field or a property without a setter is not such a place outside of a constructor: C# changes only a copy there.
11. **To lend** is a reference to the field of the case: `borrow` of `u.tag_field`, for a class `borrow lent` of `u.tag_field!trusted`. It is exclusive if something is changed through the variable, by the existing `ExclusiveLentLocals`, otherwise shared. The loan lasts until the last use of the variable. The union can be read during a shared loan; replacing, moving or changing it is SS202, SS208 or SS201.
12. **To own** is, on the way out where the pattern matches and nowhere else: take the **whole** union out of its place into a temporary, take the case out of that, end the temporary. So the union is moved as a whole, and afterwards also its tag and numbers cannot be read (SS200, or SS204 where only some ways matched). Taking only the case and leaving the tag would be wrong: `r is Good` would still be true and the next `g` would be null, while .NET has the object twice.
13. **From where it can be taken** is what `S t = place;` allows for a moved struct, with the same codes: locals and parameters by value; a field, `ref` or `this` only if a new union is assigned on every way before the reference ends (SS210); never through `in`, `ref readonly` or in a `readonly` method (SS209), nor from an element of an array or an object in one (SS210).
14. **Where the pattern does not match** the union stays as it was. With `not`, the other way out is the one that lends or takes. In `r is Good g && g.K > 3`, the union is taken before `g.K > 3` is looked at, so it is gone also if that is false.
15. **A value on every way.** A reference and an object without `?` have no zero, so such a variable starts without a value. MIR must then know every way on which C# knows that the pattern matched. For that, a condition `c ? a : b` branches like `&&` (new in `LowerCondition`), so `(r is Node n ? true : false) && n.V == 1` works. If some use can still be reached without the pattern, it is SS100 and never SS900. `if ((r is Node n) is true)` is such a program. An owning variable for a struct starts as zero, like other pattern variables.
16. **Scope.** A struct variable that owns lives until the method returns, as today. The other two belong to the current scope. In a loop, each round assigns again, which drops what the round before left.
17. **Temporaries of the tested value** (such as `MakeH().Self()!.F is Node n`): on the way on which a variable lends, those that own something live until the end of the scope and not only until the test is done. Guards always end at once.

**Members, order, the rest**
18. **Members of a union** follow section 7: `this is Good g` in a method lends from `this`; `this = …` replaces it; a returned object is lent. Hidden copies are SS100: `h.K.Reset()` on a `readonly` field, `h.P.Reset()` on a property.
19. **Effects.** A tested value is moved exactly if one of its variables owns; `is` with a type alone, `switch` and `switch` expressions never move by themselves (today `MethodEffects.IsMoved` says that `switch` does). A lent variable is a part of the tested place for `IsPartOfThis`, `Classify` and `IsChangedThrough`, so a method that changes an object through it is exclusive. `CanContain` looks through the cases, or `n.V = Replace(ref r)` would escape the guard (H1 of step 2).
20. **`switch` expressions** can test such a union, but not give one: SS100, as for all that moves.
21. **Not offered by C# or rejected as today:** `==`, `Equals`, `.Value`, `ToString`, a union in an interpolated string, `is null`, `when`, property patterns.

What C# does, measured on .NET 11.0.1, and the rule that follows:

| Program | .NET | Rule |
| --- | --- | --- |
| `g.Count = 11; g.Bump(); g.Name = "y"; g.Value!.V = 2;` | the union has the old numbers and text, and the changed object | 9c, 11 |
| `g.Set(null)` | the union still has the object | 9c |
| `r = new Bad(3);` then `g.Count` | `g` keeps the old case | 9d |
| `n = new Node(8, null)` for a class case | the union keeps its object | 9c |
| `R r = node; node.V = 21;` | visible through `r` | 5: `node` is moved |
| `h.F is Good g`, `h.Reset()`, `g.Count` | old value | 11: SS202 |
| `h.K.Reset()`, `h.P.Reset()` | nothing changes | 18: SS100 |
| `r9 is Good g && g.Count > 3` is false, then `r9` | complete | 14: complete if `g` lends; SS204 if it owns |
| `Two(g.Count, ResetRef(ref r)) + g.Count` | old `g` twice | 11: SS202 |
| the same object taken twice from one union | the same object | 12: SS200 |
| `C e = nn!` with null | empty; a `switch` expression throws | 5: SS212 |
| `n.V = ResetRef(ref r)` | stores into the old object | 11, 19: SS202 |
| `(b ? r : s) is Node n` | both unions stay | 9a: moves the chosen one; later use SS204 |

Decided with these rules, against sections 3 and 4 as they were first written: changing the variable of a pattern takes the union instead of being SS100 (9c); a field or reference can be taken from if it is assigned again, as for a struct (13); a field of such a union needs no initializer, because otherwise each node of a tree would create children that it throws away (6); a message names the use that makes a pattern take the union, instead of a code of its own.

Known limits of step 3:
- 14: `if (r is Good g && g.K > 3) return g.Value;` and then `r` is SS204. Way out: test with one pattern and take with a second one inside.
- `n.Next` taken out and assigned again: `n` owns, so the union is gone, although the object is complete again. A method of its class that does both works (`n.TakeNext()`). Moving the variable back, `r = n;`, works.
- 9d looks at the order in the source, not at the ways through the program. In a loop this can choose the wrong side, which only rejects more.
- `Node m = n;` always takes, also if `m` is only read.
- A conditional expression cannot lend, as without a pattern: `return _f is Node n ? n : null;` is SS100. Way out: `if (_f is Node n) return n; return null;`.
- `(b ? r : s) is Good` moves the chosen union, although it only looks.
- An object of a class case cannot be changed through `in`, as everywhere (ADR-0009).
- An owning struct variable is dropped when the method returns, not at the end of its block. Not visible in output.
- `readonly U _k; if (_k is Node n) return a new owner of n` cannot work: SS210.

Not needed yet, so still SS100: arrays, collections, `string` and unions as cases; unions in structs, arrays, collections, type arguments and locks; `switch` expressions that give such a union or an object; programs' own unions with a type parameter for objects; `Result<Node, E>`, `Option<Node>` and `Unwrap()` (step 4); `when` and property patterns; moving at the use instead of at the pattern; fields without an initializer for unions that are copied or shared.
`List<Shape>` is the first of these that a user will miss. It needs moved structs in collections in general, so it is not a part of this step.

A prototype of the frontend and 77 programs tested these rules before anything was built. That gave rule 10: without it, `if (r is Good g) g.Bump();` changed the union natively, but not on .NET.

### 9. The rules for `Result` and `Option` with objects (step 4)
Nothing changes in MIR, the verifier, the analyses, the emitter or `SafeSharp.Core`.

Names: *case struct* = `Ok<T>`, `Err<E>`, `Some<T>` of the library. *Content* = its value: `ok.Value`, `err.Error`, `some.Value`. *Moves* as in sections 7 and 8.

**Types**
1. **Type arguments** of `Result` and `Option`, on either side: what is allowed today, and also
   - classes of the program, also generic ones, arrays and collections, each with or without `?`;
   - structs that move, and all unions: of the program, and other results and options.

   Still SS100: resources (`FileReader`), locks, interfaces, `Ok<T>` itself, and type parameters of the program without `unmanaged` (rule 20).
2. **The kind** follows from the arguments. A result moves if `T` or `E` is or contains an object. A case struct moves if its own content does: in a `Result<Node, string>`, `Ok<Node>` moves and `Err<string>` is shared.
3. **In MIR** nothing is new. The library declares `private readonly T? _value;`, so the field of `Ok<Node>` is `Nullable(Owner)` already, as in every moved struct, and zero is a valid value. A result is the struct of section 8: tag, `Ok<Node>`, `Err<E>`. No program sees the `?`: `Value` has the type `T`.
4. **Null never gets into `Ok<Node>`.** The argument of its constructor has the type without `?`: SS212 for `null`, `null!`, `n!` and a `Node?`. `Ok<Node?>` can have null. The two types do not convert into each other, not even with `!` (SS212, as today), and a pattern `Ok<Node>` on a `Result<Node?, E>` is SS212 too.
5. **Zero is never visible.** A case struct that moves has no default, like one with a string. All of these are SS100:

   | Way | .NET | Here |
   | --- | --- | --- |
   | `Ok<Node> o = default;`, `new Ok<Node>()` | an object that is null | SS100 |
   | field `public Ok<Node> O;` of a class or struct | the same | SS100 |
   | `new Ok<Node>[2]`, `List<Ok<Node>>`, `Locked<…>` | the same | SS100 |
   | `union K(Ok<Node>, Late)` | fine | SS100, not needed |
   | `default(Result<Node, E>)`, `new()`, in a struct, array or collection | an empty union | SS100, section 8, rule 7 |
   | `out Result<…>`, `out Ok<Node>` | C# demands a value | allowed |

   What is left are moved values and variables of patterns that did not match. The ownership analysis keeps reads away from the first, C# from the second. If both failed, the trusted `!` ends the program; it is never undefined.
6. **Where they can be.** A case struct that moves: local, parameter (by value, `in`, `ref`, `out`), result. A result or option that moves: also a field or automatic property of a class, without an initializer if the constructor assigns it (SS211 otherwise).

**The content**
7. **`ok.Value` is the place of the field** and not a call of the getter, for reading, lending, changing and moving. If the content is an object without `?`, a trusted `!` is on the place. So all rules for `g.Value` of a struct in sections 7 and 8 hold for it without a word of their own:
   - `ok.Value.X = 1`, `ok.Value.Inc()`, `ref ok.Value.X`: change the object, visible in the result. `ok` lends (9a to 9e).
   - `Node n = ok.Value;`, `list.Add(ok.Value)`, `new Ok<Tree>(new Tree(ok.Value))`: `ok` owns, the whole result is taken (rule 12 of section 8).
   - `return ok.Value;`: owns if the result is a local or a by-value parameter, otherwise lends. Mixing both in one method is SS210.
   - `ok.Value is Add a`: a pattern inside, for a content that is a union. The same rules again.
   - `ok = new Ok<Node>(…)` owns and changes the variable only.
8. **A hidden copy** is as for every property: `ok.Value.Bump()`, where the content is a struct and `Bump` changes it, is SS100 if the struct moves. For a struct that is copied it works on a copy, as on .NET.
9. **Without a name:** `F().Value.V` with `Ok<Node> F()` works, the temporary lives until the end of the statement.

**Unwrap and UnwrapErr**
10. **It takes the whole result exactly if what it returns moves.** So `Result<Node, string>`: `Unwrap()` takes, `UnwrapErr()` only reads and can be called again. `Result<int, Node>`: the other way round.
11. **From where:** the receiver is moved like in `S t = place;`. Locals and by-value parameters: yes, afterwards SS200 (SS204 if only on some ways). A field, `ref` or `this`: only if a new result is assigned before the method returns, on every way (SS210), or before the next read (SS200). `in`, `ref readonly`, an object in one: SS209. `readonly` fields: SS210. A temporary, `Parse().Unwrap()`: always.
12. **IsOk, IsErr, IsSome, IsNone** only read the tag. `if (r.IsErr) return …; Node n = r.Unwrap();` works, and so does `r.IsOk && r.Unwrap().V == 3`, after which `r` is SS204.
13. **.NET keeps the object in `r` after `Unwrap()`.** Every program that could see this is rejected: `r.IsOk` afterwards, a second `Unwrap()`, `r.Unwrap().V = 7; r.Unwrap().V`.
14. **Order.** The receiver is moved where C# evaluates it, before the arguments that follow. `Two(h.R.Unwrap().V, h.Take().V)` and `r.Unwrap().V = Reset(ref r)` are SS200.
15. **Failure** as today: `result has no value`, `result has no error`, `option has no value`, status 134, after all output so far. On .NET it is an `InvalidOperationException` with the same text.
16. **Lowering.** `r.Unwrap()` becomes a call of a static method of the library that takes the result by value (`src/SafeSharp.Library/Contents.cs`). The instance methods in `Result.cs` and `Option.cs` stay for values and strings, and `SafeSharp.Core` does not change at all.

**Conversions and inference**
17. **From a case to the result:** implicit in `return`, assignment, argument and initializer, `(Result<Node, E>)x`, `new Result<Node, E>(x)` and `new(x)`. All move `x` (section 8, rule 5). `return b ? new Ok<Node>(n) : new Err<int>(2);` works, because C# converts each side.
18. **The variable of a pattern can be returned** as the result: `if (r is Err<E> e) return e;`, `if (r is Ok<Node> ok) { ok.Value.V++; return ok; }`. Also the result itself, `if (r.IsErr) return r;`.
19. **C# infers nothing** for `new Ok<…>`, so the type arguments are always written. Nothing to do.
20. **Generic methods and classes of the program:** a type that has `T` inside works, `Option<List<T>>` and `Option<Box<T>>`. `Result<T, E>` itself needs `where T : unmanaged`, as today. Everything else is SS100, decided below.

**Effects**
21. The receiver of a taking call counts as moved in `MethodEffects`, so a method that unwraps its parameter takes it. A getter of a content is never "a called method that lends". Methods of the library are inferred for each set of type parameters that stand for objects, and `1` now also means a struct or union that moves.

Decided with these rules, against section 5: `UnwrapErr()` of a `Result<Node, string>` only reads, because nothing leaves the result (10). All type arguments of rule 1 are possible, not only classes, because leaving some out would need more checks and not fewer. A `Result<T, E>` for a type parameter that can be an object stays SS100: it would change the verifier for something that no example needs. Results in arrays, collections and structs are not possible yet.

Known limits of step 4:
- `if (r is Ok<Node> ok && ok.Value.V > 5) list.Add(ok.Value);` takes `r` also if the second test is false. Way out: test first, take inside.
- In `if (a is Ok<Node> x && b is Ok<Node> y)`, `return x;` or `return y;` takes `a` also if `b` does not match, so a later `return a;` is SS204; `return new Err<…>(…)` there works.
- `Node n = ok.Value;` takes also if `n` is only read.
- `when`, property patterns, `Equals`, `.Value` of the *union*: SS100/SS206, as today.
- An error that is an object can be unwrapped once, one that is a string, a number or a struct without objects any number of times.
- A struct error with a `string` property needs `string?` for it, because a struct has a default. The example shows this (`UnexpectedEnd.Expected`).

- A call on a property with a setter counts as a change of the struct that has it, although C# calls it on a copy: `s.Q.Next()` makes `s` own. Without a setter it lends. A method that changes only such a copy also counts as one that changes its struct, so `ok.Value.A()` is SS100. Way out: copy the property into a variable first.
- A pattern on a result whose type argument C# inferred from an array of objects is SS100, with the wrong reason that the type is no case of the union: `Op(a) is Some<Box<Node?[]>> b` for a `Node?[] a`. C# does not say there whether the elements can be null. Way out: write the type argument, `Op<Node?[]>(a)`.

A prototype, 103 programs and 640 random methods tested these rules before anything was built.

## Order of work
Each step has its own gate and is useful without the next one.
1. **Strings in unions** (done): case structs that are Share; `Result<int, string>` and `Option<string>`. The union is Share, so nothing moves. The library's `Ok<T>`, `Err<E>` and `Some<T>` can have a `string` without `?`, as `KeyValuePair` can (ADR-0033), and for the same reason no program can make an empty one. `unmanaged` went away in their declarations, so SafeSharp itself now rejects objects there (SS100).
2. **Structs with objects** (done; sections 2 and 7).
3. **Unions with objects** (done; section 8).
4. **`Result<Node, E>`** (done; section 9), and an example whose parser returns `Result<JsonValue, JsonError>`. The flagship stays as it is.

ADR-0029 puts steps 2 to 4 after v0.1. They are built after its first candidate, 30c6950, and are in v0.1 since 2026-12-27, when the candidate changed (docs/DIRECTION.md). Step 1 changes nothing about ownership.

## Alternatives
- **A union as a type of its own in MIR, with a drop that asks for the tag.** Smaller values, but the tag becomes part of memory safety: the verifier would have to prove it for each read and drop. Fields that are always valid cost some bytes instead.
- **A pattern always moves.** Simple, but `if (shape is Circle c)` would destroy a shape that the program only wants to look at.
- **A pattern never moves.** Then nothing gets out of a `Result`.
- **An attribute that says which.** Annotations are for bodies that the compiler cannot see (ADR-0029, direction 4).

## Test coverage
Step 2: the fixtures `moved_struct_*`, differential and negative, many with a Rust program that `rustc` judges alike; `MovedStructTests` (random programs against .NET on the checked heap, and lists of a million nodes); `MovedStructDropTests` (how such structs are freed); `MovedStructVerifierTests` and `MovedStructAnalysisTests` (MIR by hand, and random MIR that runs in a model of the heap); `MovedStructFrontendTests`.

Step 3: the fixtures `moved_union_*`, in the same way; `MovedUnionTests` (random programs against .NET on the checked heap, programs that use a union after a pattern as if the variable were a copy, and lists of a million nodes); `MovedUnionPatternTests` and `MovedUnionTypeTests` (each rule in the frontend); `MovedUnionMirTests` and `MovedUnionDropTests` (MIR by hand, also with a wrong tag); `MiddleEndMovedUnionTests` (the self-hosted port).

Step 4: the fixtures `result_object_*` and `option_object_*`; `ResultObjectProgramTests` (random programs); `ResultObjectTests` (each rule in the frontend); `StandardLibraryTests` (every method of the library with objects, structs and unions); the example `examples/m8/Settings.cs`.

Planned for all steps: differential fixtures and random programs for each step, against .NET at -O0 and -O3; the checked heap for each new way to drop; MIR by hand in which a Move struct is copied, shared or dropped twice, which the verifier must reject; negative fixtures with the codes above; the same programs with `enum`, `Box` and `match` in Rust for steps 2 to 4. An independent review of each step.

## Open questions
- Structs with objects as elements of arrays and collections. The rule would be that of objects; no example needs it yet.
