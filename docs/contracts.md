# Printed contracts

`safesharp contracts <file.cs or folder> ...` prints what the compiler inferred about each method and uses wherever something calls it: whether the method changes its object, what it lends and how, and what happens to the objects that it gets. C# has no syntax for most of this. So a change in a body can change what callers may do, although the declaration stays the same. The printed contract makes that visible ([ADR-0029](decisions/ADR-0029-decisions-and-direction.md), direction 4).

~~~text
safesharp contracts Program.cs                     # standard output
safesharp contracts Program.cs -o contracts.txt    # a file, replaced only on success
~~~

`-o -` is the same as no `-o`. JSON diagnostics go to standard output as well, so they need `-o` with a file. The program must pass every check of `safesharp check`. If it does not, the command prints the same diagnostics, ends with the same exit status and prints no contracts. Warnings do not change the contracts.

## Example
~~~text
class Warehouse.Shelf

  Warehouse.Item? Front()
    does not change its object
    lends its result from this: exclusively if the caller changes it, otherwise shared

  Warehouse.Item? Remove(int number)
    changes its object
    can replace or take out: Warehouse.Item
    gives its result away

  void Add(Warehouse.Item added)
    changes its object
    takes 'added'
    can replace or take out: Warehouse.Item
~~~

## Format
Types and members are in source order; types from several files follow the sorted paths of the files. A type without methods and properties is left out. Names are complete, with their namespace. The text has no paths, its lines end with `\n`, and it is the same on every host. It is for people and for comparing versions; it can change with the compiler.

"Object" also means an array, and a value of a type parameter that stands for one. A line is only there if it applies. A method with no line below it has nothing that its declaration does not say.

| Line | Meaning |
| --- | --- |
| `changes its object`, `does not change its object` | Whether a call borrows the object of the method exclusively or shared (ADR-0009). `its struct` for a method of a struct. Static methods and constructors have no such line. |
| `takes 'x'` | The parameter is passed by value: the object moves into the method. What the method then does with it is not a part of the contract. |
| `borrows 'x' shared` | An `in` parameter with an object, or the object that an extension method is called on if the method does not change it (ADR-0047). |
| `borrows 'x' exclusively` | A `ref` parameter with an object, or the object that an extension method is called on and changes. |
| `hands out 'x'` | An `out` parameter with an object: the caller becomes the owner. |
| `can replace or take out: A, B` | The types of the objects that the compiler assumes the method can replace in, or move out of, a place that its caller can see, directly or through calls. If the caller has already loaded such an object in the same statement, it has to stay borrowed until it is used, which can be SS202 (ADR-0009, ADR-0014). `can replace or take out any object`: there are too many types to know. |
| `gives its result away` | The caller becomes the owner of the returned object. |
| `lends its result from this or 'x': ...` | The returned object keeps its owner (ADR-0025). |
| `returns an exclusive reference from ...`, `returns a shared reference from ...` | A `ref` or `ref readonly` result, or a `Span` or `ReadOnlySpan`. |
| `is a field` | A property without accessor bodies. The compiler treats its uses like those of a field, so its accessors have no contract. |
| `is not in the source: gives the fields their values` | A constructor that the official compiler adds because fields have initial values. It is after the other members. If it has nothing to do, it is not listed. |

An iterator has the line `is an iterator`. A loop over its result does what the other lines say, and the sequence borrows the objects from the call on ([ADR-0053](decisions/ADR-0053-iterators.md)). A parameter that is a sequence has no line, like a delegate.

A parameter that is a delegate has no line. A call borrows what its lambda captured, and a method that calls it `can replace or take out any object` ([ADR-0049](decisions/ADR-0049-closures.md)). Lambdas have no contract of their own.

**From where.** `from` names everything that stays borrowed while the caller uses the result: `this` of a class and every `ref`, `in` and span parameter that is not `scoped`. This follows from the declaration. The borrow checker uses it for callers even if the body only returns a part of one of them.

**How it lends.** `exclusively if the caller changes it, otherwise shared`: the use of the result decides. `exclusively`: the method changes its object anyway. `shared`: the method can only read what it lends, because it comes from an `in` parameter or a `ref readonly` variable.

The compiler can be more careful than necessary. `can replace or take out` also has the types of what a called method replaces inside an object that belongs to the caller of that method alone, such as the array of a local `List<int>`.

## Interfaces
The methods of an interface have a contract as well. It is not inferred but follows from the declaration: `[Pure]` means `does not change its object`, and `can replace or take out any object` is always there ([ADR-0034](decisions/ADR-0034-interfaces.md)). Generic code that calls such a method has it too. For a method that implements one, the contract of its own code is printed.

## Generic code
What a method does depends on whether a type parameter stands for an object or for a value: moving an object out of a place changes that place, and copying a value does not. The compiler infers the contract once for each such combination, not once for each type, so `List<Person>` and `List<int[]>` have the same one ([ADR-0021](decisions/ADR-0021-owners-as-type-arguments.md)). The output has the same parts:

~~~text
class Box<T>

  void Set(T item)
    if T is an object:
      changes its object
      takes 'item'
      can replace or take out: T
    if T is a value:
      changes its object
~~~

- The combination in which every type parameter is an object is always there, because the compiler checks generic code on its own in this form. Any other is there if something in the program needs it. A missing one was not inferred, because nothing uses it.
- If every possible combination was inferred and all have the same contract, it is printed once, without `if`.
- A type parameter with `where T : unmanaged` only stands for values and is not in the condition.
- `if T is a value: nothing`: no line applies.
- `if T is an object: no program can use it`: only in the library, for members such as `List<T>.Sort()` that are rejected for objects, and for `Unwrap` of a result or an option: for an object, the compiler calls a method of `Contents` instead, which takes the whole result.

The command prints the methods of the program. The library is the same for every program; its contracts are in [tests/contracts/library.txt](../tests/contracts/library.txt).

## Golden files
[tests/contracts](../tests/contracts) has the contracts of every example and of the library in `src/SafeSharp.Library`. `ContractTests` compares them and shows each difference under its type and member. To write them again after an intended change, and then to compare:

~~~powershell
$env:SAFESHARP_UPDATE_CONTRACTS = "1"
dotnet test tests/SafeSharp.UnitTests --filter "FullyQualifiedName~ContractTests"
$env:SAFESHARP_UPDATE_CONTRACTS = $null
dotnet test tests/SafeSharp.UnitTests --filter "FullyQualifiedName~ContractTests"
~~~

On Linux: `SAFESHARP_UPDATE_CONTRACTS=1 dotnet test tests/SafeSharp.UnitTests --filter "FullyQualifiedName~ContractTests"`, and then the same without the variable. A run that writes a file fails on purpose. Review the changes with `git diff` before you commit them. A new example that SafeSharp accepts needs a golden file; one that it rejects cannot have one.
