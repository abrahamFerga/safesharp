# ADR-0021: Owners as type arguments

Status: proposed on 2026-12-21, under the authority that the owner delegated on 2026-12-16, and accepted as written on 2026-12-23 by [ADR-0029](ADR-0029-decisions-and-direction.md). It is WP-11 in docs/DIRECTION.md. All eight steps are implemented, on 2026-12-22 and 2026-12-23, with the differences in Implementation. One of them is the order: WP-05, by which the MIR verifier proves that a lent object stays in its place, was planned before step 3 and was done after step 8. Second part of step 3 of M7. Extends [ADR-0013](ADR-0013-generics.md), [ADR-0014](ADR-0014-nullable-owners.md), [ADR-0023](ADR-0023-library.md), [ADR-0024](ADR-0024-dictionaries-and-sets.md), [ADR-0025](ADR-0025-lifetimes.md) and [ADR-0026](ADR-0026-arrays-of-owners.md), and replaces their rules where they differ. An independent adversarial review of the first draft, on the same day, found ten problems; this version corrects all of them, see Review.

**Since 2026-12-24** strings, and structs with strings, are type arguments too, see [ADR-0033](ADR-0033-collections-of-strings.md), section 2. What this text says about their rejection is out of date.

## Context
ADR-0013 allows only type parameters with the constraint `unmanaged`, so a type argument is always a value that can be copied. `List<Person>`, `Stack<Job>`, `Dictionary<int, Account>` and a tree whose nodes have a `List<Node>` of children are rejected today (SS100). ADR-0026 gave arrays elements that are objects, and ADR-0025 lets an indexer lend an object without giving it away. Together they are what a collection of objects needs.

Six questions had to be answered:
- **Generic code:** C# copies a reference where a type argument is a class. SafeSharp must move it. Is generic code checked once, or for each type argument?
- **Storage:** the library keeps its elements in an array that has free slots. A free slot holds `null`, but `List<Person>` promises elements that are not `null`.
- **Members:** each member of .NET either moves an object in, gives it away, lends it, frees it, or would have to copy it. Which is which?
- **`T?`:** for a type parameter without constraint, C# reads `T?` as "`T` or its default": `Person?` for a class, but `int` for `int`, not `int?`.
- **Freeing:** the old object of `RemoveAt`, `Clear` and an assignment through the indexer, and structures of any depth that are held together by collections.
- **Equality:** `Contains`, `IndexOf` and keys compare objects by identity in .NET, which unique owners make useless.

Probes with `safesharp check` on branch `m7s3` (commit `b1301f3`) on 2026-12-21:
- `new List<Person>()` is SS100: "the elements of a collection must be numbers, …".
- `sealed class Box<T>` without a constraint is SS100: "type parameter 'T' without exactly the constraint 'unmanaged'".
- `public Person this[int i] => _items[i]!;` over `Person?[] _items` is SS212: a program cannot promise that an element is not `null`.
- Through an indexer of the program that lends, `t[0]!.Age = t[1]!.Age;` and `t[0]!.V += t[0]!.V;` are SS202, `t[0]!.V++;` is accepted. On an array, `a[0]!.Age = a[1]!.Age;` is accepted.
- `foreach (var p in a) { p!.V += a.Length; }` over an array of objects is SS208; a loop that only reads may read `a`.
- `out` for an owner is SS100 ("parameter 'n' of type 'Node?' in this form").
- For `List<int>`, `list.Add(ClearAndZero(ref list));` and `list[0] = ClearAndZero(ref list);`, where `ClearAndZero` calls `Clear`, are accepted; `list[0] = Replace(ref list);`, which assigns a new list, is SS202. `s.TryPop(out _)` and a loop that calls `list.Add` and then `break` are accepted.
- The official compiler warns with CS8600 at `out Node a` for `Stack<Node>.TryPop`, `TryPeek`, `Queue<Node>.TryDequeue`, `Dictionary<int, Node>.TryGetValue` and `Remove(int, out Node)`, with CS8619 when `List<Node>` and `List<Node?>` are converted into each other, and with CS8625 for `Push(null)` on a `Stack<Node>`. These are warnings, not errors.

## Decision
### 1. Type parameters and type arguments
- A type parameter of a class or method has either the constraint `unmanaged`, as before, or **no constraint at all**. Every other constraint stays SS100: `class`, `struct`, `notnull`, `new()`, a base type, an interface, `allows ref struct`.
- `unmanaged` is unchanged: values of `T` are copied (ADR-0013).
- A type parameter without constraint can stand for every type that is supported: a value, an object of a class of the program, with or without `?`, and later (step 7 below) a collection of the library or an array. Generic code treats it as an **owner that cannot be `null`**, whatever the type arguments are. This is Rust's `T` without bounds: values of `T` move, and after a move the source cannot be used (SS200, SS204), also where the program only uses `T = int`. The message of SS200 then suggests `where T : unmanaged`.
- A struct cannot contain an owner, so the type parameters of a struct of the program still need `unmanaged` (SS100). Its methods can have type parameters without constraint. The library's `KeyValuePair<TKey, TValue>` loses its constraint, as in .NET, because `Dictionary` builds pairs for any `TValue`; instead, each use is checked, and `KeyValuePair<int, Person>` stays rejected (SS100).
- `string` is not a type argument yet (SS100); it comes with part 4 of step 3. `int?` and other nullable values stay rejected.
- The keys of `Dictionary<K, V>` and the elements of `HashSet<T>` remain values (ADR-0024). An object as a key would be compared by identity, see 4.

### 2. What generic code can do with `T`
For a type parameter `T` without constraint:

| Code | Rule |
| --- | --- |
| `T x = y;`, `F(x)`, `return x;`, `_field = x;` | moves, as for an owner (ADR-0005) |
| `ref T`, `in T` | borrow, as for an owner (ADR-0006, ADR-0009); `in` protects everything behind it |
| a field `T _value` | must be assigned by every constructor (SS211); cannot be moved out (SS210, ADR-0009) |
| `T?` for a field, variable, parameter, result or element | a place that can be `null`; moving out of it leaves `null`, as in ADR-0014 |
| `T?[]`, `new T?[n]` | an array of elements that can be `null`, as in ADR-0026 |
| `T[]`, `new T[n]` | SS212, because a new array has `null` in every element; found in the placeholder, see 3 |
| `default` where `T` is expected | SS212; where `T?` is expected it is `null`, and for a value its default |
| `x == null`, `x != null`, `x is null`, `x is not null` | allowed on `T` and `T?`; for a value the result is `false` (`true` for `!=`), as in C# |
| `x!` | as in ADR-0014: it only works before a member, an index or `foreach`, which `T` does not have |
| `out T?` | see 7; `out T` is SS100 |
| members of `T`, operators, `is`, `as`, casts, `ToString()`, `Equals`, `GetHashCode` | rejected as before (SS100, SS206) |
| `switch (x)` | SS100, as for every owner: the only constant to compare it with is `null`, and `if` does that |

C# gives `T?` the meaning "`T` or its default". For `T = Person` it is `Person?`; for `T = Person?` it is `Person?` too; for `T = int` it is `int`, and a comparison with `null` is always `false`. SafeSharp keeps exactly this meaning in each instance.

### 3. How generic code is checked
- **Once, with a placeholder.** Every generic class and method of the program is lowered and analyzed once with a placeholder for each type parameter: for `unmanaged` an enum without members, and for a parameter without constraint a class without members that cannot be `null`. A program can name neither. Errors are reported at the generic code. This instance is not part of the native program. SS103 counts the combinations again for each generic method that is checked in this way, so neither the other methods nor the native program use up what it can use. ADR-0013 did this only for generic code that nothing uses; now it is done for all, so that the verdict about a generic method does not depend on its callers.
- **The placeholder does not decide comparisons with `null`.** Although it cannot be `null`, `x == null` on a value of `T` is not replaced by `false` there, and both branches are analyzed. Otherwise `if (x == null) { l.Add(x); l.Add(x); }` would pass the placeholder and fail only in an instance with `T = Person?`. No analysis may use "the placeholder cannot be `null`" to skip code.
- **And for each instance,** as before. Each combination of type arguments gets its own MIR, which is analyzed and verified. An error in an instance that the placeholder did not have is reported with its code, at the generic code, with the name of the instance, and the program is rejected. It is a bug of SafeSharp, and the tests treat it as one. The same error at the same place is reported once.
- **Why the placeholder is enough:** generic code can only move, borrow, compare with `null` and free values of `T`, never use their members. A value can be copied, so code that is correct for an owner is correct for it. For `T = Person?`, `T` and `T?` become the same type, which only removes distinctions: generic code can neither use the members of a value of `T` nor promise that it is not `null` (SS212), so `null` makes no difference to it.
- **Instances are told apart by `?`.** An instance is identified by its definition, its type arguments and, for each type argument that is an owner, whether it can be `null`, also inside other type arguments: `List<Person>`, `List<Person?>` and `List<List<Person?>>` are three instances, and count as three for SS103. The `?` of the instance itself, as in `List<Person>?`, makes no other instance. Replacing `T` in `T?` gives `Person?` for an object and the value itself for a value, and this is kept inside type arguments, as in `List<T?>`. Today neither holds: instances are found with `SymbolEqualityComparer.Default`, which ignores `?`, and `TypeArguments.Apply` constructs type arguments without their annotations. A type argument without nullable annotations (oblivious) is SS100.
- **Changing `?` in a type argument is SS212.** C# only warns (CS8619, CS8620) when a `List<Person>` becomes a `List<Person?>` or the reverse, through an assignment, `ref`, `in`, an argument, a result, a conditional expression or an inferred type argument. Otherwise `null` could get into a `List<Person>`.
- **Inferred type arguments** carry the nullable analysis of the official compiler: `F(p)` can give `T = Person` for a `p` of type `Person?` that the official compiler thinks is not `null`. SafeSharp then needs its own proof for the argument (SS212); `F<Person?>(p)` says what is meant.
- **Effects depend on the instance.** Whether a method changes its object (ADR-0009), whether a call can replace an owner that the statement has loaded (ADR-0014) and whether a method lends (ADR-0025) are inferred over the call graph. Today this is done once for each generic definition. Now it is done for each definition and each pattern of which of its type parameters stand for owners, as far as the program uses them; the placeholder is the pattern in which all do. An instance with values only gets exactly the effects of today. Otherwise `List<int>.Clear`, which assigns slots that hold objects in the placeholder, would count as replacing an owner, and `list.Add(ClearAndZero(ref list))`, accepted today, would become SS202.
- **Lending depends on the instance.** A method whose result is `T` or `T?` lends or gives as its returned expressions say (ADR-0025) if the type argument is an owner, and copies if it is a value. So `int x = list[0]` stays a copy that borrows nothing, as today.

### 4. The library for any element type
The library keeps its rule from ADR-0023: it is a SafeSharp program and passes the same checks. `List<T>`, `Stack<T>`, `Queue<T>`, `TValue` of `Dictionary<TKey, TValue>` and `KeyValuePair<TKey, TValue>` lose their constraint `unmanaged`, as in .NET. `HashSet<T>`, `TKey` and the internal `Table<T>` keep it. The validation of the generic definitions therefore accepts `T` without constraint in `T[]`; whether `T[]` is allowed is decided in the instances, see 2 and below.

How the library is written:
- Elements are stored in `T?[]`. A free slot is `null` for an object, and holds an old value for a value, which nothing reads.
- An element is moved with an internal method `static T? Take<T>(ref T? slot) { T? taken = slot; slot = default; return taken; }`, which ADR-0014 and ADR-0026 already allow. For a value it copies and leaves the default.
- **In the library, `x!` is a proof** wherever an object is needed: as a returned value, an argument or an assigned value, not only before a member. MIR checks it at run time as for every proof, and a failure ends the program with `unexpected null; this is a bug of SafeSharp`. For `T = Person`, the library keeps no `null` in a slot that holds an element, so this never happens; tests check it. For `T = Person?`, `x!` toward `T` needs no object and checks nothing, because an element can be `null`. In a program, `!` keeps its meaning from ADR-0014, because there .NET would pass `null` on without a failure.
- `Values.AreEqual`, `Hash` and `IsLess` lose their constraint `unmanaged`, so that the members that call them compile for any `T`. Only members for values call them, and the compiler replaces them only for values; for an object it would stop with an internal error (SS900). A new intrinsic `Values.IsOwner<T>()` becomes the constant `true` or `false` in each instance; only the library can call it, and it is `true` in the placeholder. `Clear` uses it to free elements only where there are objects, as .NET does with `RuntimeHelpers.IsReferenceOrContainsReferences<T>()`; for values `Clear` stays a constant-time operation.
- **Members that work only for values** are listed in one table, the one that `StandardLibrary.RejectElements` has today: `Contains`, `IndexOf`, `LastIndexOf`, `Remove(T)`, `Sort` and `ToArray` of the three collections, `TryPeek`, `TryGetValue`, and `ItemAt` of `Dictionary`, which builds the pairs of a loop. They are rejected at the call (SS100) when the elements are objects, and the library checks them with values only, so they keep `T[]`, pairs and copies. This is the `where T: Copy` of Rust on a single method, which C# cannot write on a member of a generic class. If a member for objects called one of them, its instance for objects would be an error inside the library, which the unit test below finds before any program does.
- The library never changes between programs, so its placeholder check is a unit test and not part of each compilation: every member that supports objects is analyzed with an instance for a class `C` of the test and one for `C?`, every member with `int`.

### 5. Members
"Moves in" means that the argument is given to the collection, and the caller cannot use it afterwards (SS200). "Gives" means that the caller becomes the owner. "Lends" means ADR-0025: the result keeps the collection borrowed while it is used, exclusively if the caller changes it. "Frees" means that the collection frees the object before the member returns. Members not listed are rejected as before (SS206). The signatures are those of .NET 10.

`List<T>`:

| Member | Elements that are objects |
| --- | --- |
| `public List()`, `public List(int capacity)` | as for values |
| `public int Count { get; }`, `public int Capacity { get; set; }` | as for values; setting `Capacity` moves the elements into a new array |
| `public T this[int index] { get; set; }` | `get` lends the element; `set` moves `value` in and frees the old element |
| `public void Add(T item)`, `public void Insert(int index, T item)` | move in |
| `public void RemoveAt(int index)`, `public void RemoveRange(int index, int count)`, `public void Clear()` | free the elements that they remove |
| `public void Reverse()`, `public int EnsureCapacity(int capacity)`, `public void TrimExcess()` | move elements inside the list |
| `foreach`, collection initializers | `foreach` lends each element for one round; an initializer calls `Add`, which moves in |
| `public bool Contains(T item)`, `public int IndexOf(T item)`, `public int LastIndexOf(T item)`, `public bool Remove(T item)` | SS100: .NET compares objects by identity, and an object that the program can pass by value is never in the list |
| `public void Sort()` | SS100: .NET throws `InvalidOperationException` for two or more objects without an order |
| `public T[] ToArray()` | SS100: it would copy every object |

`Stack<T>` and `Queue<T>`:

| Member | Elements that are objects |
| --- | --- |
| `public Stack()`, `Stack(int capacity)`, `public Queue()`, `Queue(int capacity)`, `Count` | as for values |
| `public void Push(T item)`, `public void Enqueue(T item)` | move in |
| `public T Pop()`, `public T Dequeue()` | give the element away |
| `public T Peek()` | lends the element |
| `public bool TryPop([MaybeNullWhen(false)] out T result)`, `public bool TryDequeue([MaybeNullWhen(false)] out T result)` | give the element through `out`, see 7; `out _` frees it |
| `public bool TryPeek([MaybeNullWhen(false)] out T result)` | SS100: it would have to lend through `out`; `Count` and `Peek()` do it |
| `public void Clear()` | frees all elements |
| `public T[] ToArray()`, `public bool Contains(T item)` | SS100, as for `List<T>` |
| `foreach` | lends each element; a stack gives the last one first |

`Dictionary<TKey, TValue>`, with objects as values only:

| Member | Values that are objects |
| --- | --- |
| `public Dictionary()`, `Dictionary(int capacity)`, `Count`, `public bool ContainsKey(TKey key)` | as for values |
| `public TValue this[TKey key] { get; set; }` | `get` lends the value; `set` moves `value` in and frees the old value if the key exists |
| `public void Add(TKey key, TValue value)`, collection initializers | move in; a key that exists ends the program with `invalid argument` |
| `public bool TryAdd(TKey key, TValue value)` | moves in; if the key exists, it frees `value` and returns `false` |
| `public bool Remove(TKey key)` | frees the value |
| `public bool Remove(TKey key, [MaybeNullWhen(false)] out TValue value)` | gives the value through `out`, see 7; `out _` frees it |
| `public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value)` | SS100: it would have to lend through `out`; `ContainsKey` and the indexer do it |
| `public void Clear()` | frees all values |
| `foreach (var (key, value) in map)`, `foreach (var value in map.Values)` | lend each value; the key is copied |
| `foreach (var key in map.Keys)` | as for values |
| `foreach (var pair in map)`, `foreach (KeyValuePair<…> pair in map)` | SS100: the pair would be a struct that contains the object |

`TryAdd` with a key that exists: on .NET the caller still has its object; here it was moved in and is freed. No accepted program can tell, because the caller cannot use a moved variable. Rust's `try_insert` would give it back; C# has no such member.

### 6. Reading an element lends it
- The getter of the indexer of `List<T>` returns `_items[index]!`, a place behind `this`. By ADR-0025, it lends. So do `Peek()`, the getter of the indexer of `Dictionary`, and the internal `ItemAt` and `ValueAt` that loops call. Nothing new is needed in the lending analysis; each such member gets the two versions of ADR-0025, one that lends exclusively and one that shares.
- `list[i]` is a lent object. The program can use its members, compare it with `null`, store it in a new local variable, lend it on and, through a variable, pass it with `in`. Giving it away is SS210: passing it by value, as in `other.Add(list[0])`, assigning it to a field, an element, `list[1] = list[0]`, or a variable that owns an object, and returning it from a method that gives.
- The lent object holds a loan of the place where the collection is (ADR-0025): a variable, a field behind `this`, or an element of another collection. While the object is used, the collection cannot be changed, moved or freed (SS202, SS208). This is what keeps the element in its slot: `Add` could move it into a larger array, and `RemoveAt`, `Clear` and the setter could free it.
- The loan is exclusive if the program changes the object (`list[0].Age++`) and shared if it only reads (`int a = list[0].Age`), as inferred in ADR-0025. Several shared ones can be used at once; an exclusive one excludes every other use of the collection. A collection behind `in` lends only for reading (SS209 if the object is changed).
- `var p = list[0];` declares a variable with a lent object. It can only move on to parts of it (ADR-0025).
- For `List<Person?>`, the element can be `null`. A proof is needed before using it (SS212), and each `list[0]` is a new call, so the proof must be on a variable: `var p = list[0]; if (p != null) p.Age++;`. `list[0]!.Age` needs none and ends the program with `null reference` where .NET throws a `NullReferenceException`. A lent object can be widened to `Person?`, so `foreach (Person? p in people)` is allowed; `foreach (Person p in maybePeople)` is SS212.
- **Different from arrays:** an element of an array is a place, so `a[0]!.Age = a[1]!.Age;` holds the object of `a[0]` and reads `a[1]` (ADR-0014). `list[0]` is a call that C# makes before it evaluates the right side, and its exclusive loan conflicts with `list[1]` (SS202). `list[0].Age++`, `list[0].Age += a` and `int a = list[1].Age; list[0].Age = a;` work; `list[0].Age += list[0].Age` does not. See the open questions.
- A method of the program that returns `list[i]` lends it, as in ADR-0025, if the list is behind `this` or a reference. From a list in a local variable or a parameter by value, it is SS203.

### 7. `out` for objects
`TryPop`, `TryDequeue` and `Remove(key, out value)` are the only members that give an element away through `out`, and the only way out of a `Dictionary`. ADR-0014 allows `out` only for values and strings. This ADR extends it, for the library and for programs:
- A parameter `out C?` or `out T?` is allowed. `out C` and `out T` stay SS100, because .NET declares the members above with `[MaybeNullWhen(false)]`. The library declares `out T? result`; the documentation comment identifier is the same as for `out T`.
- In the method, the parameter is a reference to a place that counts as moved when the method starts: it cannot be read before it is assigned, and it must be assigned on every path before the method returns. C# requires both (CS0269, CS0177). If the method moves the object out of it again, it must assign it again before it returns (SS210, the rule of ADR-0014 for places behind references).
- **The argument** is one of these:
  - `out var item`. The variable can be `null`: its type is that of the parameter of the implementation, `Person?`. ADR-0014's rule for `var` would give `Person`, from the signature of .NET, which C# itself does not trust here.
  - `out Person? item`, or a local variable of a type with `?` that exists, also one that holds an object.
  - `out _`. The object is freed right after the call, as `let _ = s.pop();` does in Rust.
  - Not: a field, an element or a reference (SS100), a variable of type `Person` without `?` (SS212), or a variable with a lent object (SS210, ADR-0025).
- **The variable is borrowed exclusively from its argument on,** as for `ref`. A later argument of the same call cannot use it, and an earlier `in` or `ref` to it conflicts (SS202): `M(out p, p!.Value)` is rejected, although C# reads the old object there. Its old object is freed when the call starts, after all arguments, as for `=`. No program can observe this.
- **A `true` result is a proof.** When `TryPop`, `TryDequeue` or `Remove(key, out value)` returns `true`, the variable has an object if the type argument has no `?`. .NET says the same with `[MaybeNullWhen(false)]`, and the official compiler uses it in the same way. The proof counts where a comparison with `null` would count (ADR-0014): the call is the condition of `if`, `while`, `for` or `?:`, or an operand of `!`, `&&` or `||` in one. So `while (jobs.TryDequeue(out var job)) job.Run();` is accepted. Only these three members have the rule, not methods of the program. MIR checks the proof at run time like every proof: a wrong library ends with `unexpected null`, not with a use of `null`.
- `TryPeek` and `TryGetValue` stay rejected: their `out` would have to lend, and C# has no way to say so.

### 8. Freeing
What a collection no longer holds is freed by the member that removes it, before the member returns: the old element in the setter after the range check, the elements of `RemoveAt`, `RemoveRange` and `Clear`, the value of `Remove(key)`, the old value of `map[key] = value`, and the argument of `TryAdd` that was not added. A member that fails ends the program, and what it freed before does not matter: `Add` with a key that exists frees its argument in `TryAdd` and then fails. `Pop`, `Dequeue`, `TryPop`, `TryDequeue` and `Remove(key, out value)` free nothing; the caller becomes the owner, or with `out _` frees the object at once. Growing, `Capacity`, `EnsureCapacity`, `TrimExcess`, `Insert` and `Reverse` move elements and free only the old, empty array.

C# programs cannot observe when an object is freed, and .NET collects it later. The library frees at once anyway, as .NET clears the slot, so that the memory of a program that runs for a long time is bounded by what it still holds.

A collection that is freed frees its arrays, and the arrays free their elements, in the order of the indices (ADR-0026). This needs no stack when the classes form a cycle through collections, such as a `Node` with a `List<Node>` of children, a `Dictionary<int, Node>` in a `Node`, or a `Queue<Job>` in a `Job`: each instance of a library class is an ordinary MIR class, so `ClassGroups` puts the element class and the instance of the collection into one group, through the array in the field of the collection. The objects of the group, now also those of the library, get the additional field of ADR-0014, and they are freed in the loop of ADR-0014 and ADR-0026. A kind of collection holds objects only from the step on that frees such cycles without recursion, see the order of implementation.

### 9. Loops
- `foreach (var p in list)` lends each element to `p` for one round, as `foreach` over an array of objects does (ADR-0026). The collection is borrowed until the loop ends, exclusively if the loop changes an object through `p`. After `break` or `return` the loan ends (ADR-0025).
- **Changing the collection in its own loop** stays SS202 or SS208 wherever the loop can go on afterwards: `Add`, `Insert`, `RemoveAt`, `Clear`, the setter, `Push`, `Pop`, `Enqueue`, `Dequeue`, `Remove`, `TryAdd`, moving or replacing the collection. .NET throws an `InvalidOperationException` at the next round for most of these, and allows `Remove` and assigning an existing key of a dictionary (ADR-0024). A change followed by `break` or `return` is accepted, because the loan has ended, and .NET does not throw there either, because the loop asks for no further element.
- **Changing an element in its own loop** through the variable, `foreach (var p in list) p.Age++;`, is allowed, as in .NET and in Rust (`for p in &mut v`).
- Using the collection otherwise while the loop changes elements is rejected (SS202, SS208): `list.Count` or `list[0]` inside `foreach (var p in list) { p.Age += …; }`, and two nested loops over the same list where one changes elements. .NET allows these. Rust rejects them as well. A loop that only reads can read the collection inside.

### Diagnostics
No new code. The existing codes get these cases:

| Code | New cases |
| --- | --- |
| SS100 | a type parameter with a constraint other than `unmanaged`; a type parameter of a struct of the program without `unmanaged`; an object as a key, as an element of a `HashSet`, or in a `KeyValuePair`; `string` as a type argument; a type argument without nullable annotations; a member that works only for values, called for objects (`Contains`, `IndexOf`, `LastIndexOf`, `Remove(T)`, `Sort`, `ToArray`, `TryPeek`, `TryGetValue`); `foreach` with a pair over a dictionary of objects; `out C` or `out T` without `?`; an `out` argument for an object that is a field, an element or a reference |
| SS200, SS204 | a variable used after it was moved into a collection; a value of `T` used after a move in generic code, with the suggestion `where T : unmanaged` |
| SS202, SS208 | a collection changed, moved or freed while one of its elements is lent; changed in its own loop; used while a loop or another lent element has it exclusively; an `out` variable used by a later argument of the same call |
| SS203 | an element of a collection that ends with the method is returned as lent |
| SS209 | an element changed through a collection that is lent only for reading |
| SS210 | a lent element given away, also as an `out` argument; a value of `T` moved out of a field of type `T` or a reference to `T`; an object moved out of an `out` parameter and not assigned again before the method returns |
| SS211 | a field of type `T` not assigned by a constructor |
| SS212 | `T[]` or `new T[n]` for a `T` without `unmanaged`; `default` where `T` is expected; `null` passed to a collection whose type argument has no `?` (`Add`, `Insert`, `Push`, `Enqueue`, a setter, `TryAdd`, an initializer); a type argument whose `?` changes in a conversion; an element of a `List<C?>` used without a proof; an `out` variable without `?` |

The message of SS210 for a lent element names what works: for a stack or queue `Pop` or `Dequeue`, for a dictionary `Remove(key, out value)`. A `List<T>` has no member that gives an element away, see the open questions.

### Representation
- MIR still has no type parameters. The key of an instance is described in 3.
- The placeholder is a MIR class without fields, with a name that C# cannot write. Its instances are lowered and analyzed, then dropped before the backend.
- `MethodEffects` and the lending analysis work on generic definitions today, keyed by `OriginalDefinition`. They are computed again for each pattern of type parameters that stand for owners, see 3.
- In the library, `x!` where an object is needed is lowered to `NonNull` or `Unwrap` without the mark `IsAsserted`, so a failure is reported as `unexpected null` (`CheckProven` in `LlvmRuntime`). The proof of a `true` result in 7 is lowered in the same way, on the edge where the condition is true.
- An `out` parameter for an object is `ref Nullable(Owner C)` in MIR, whose place counts as moved at the start of the method. The caller borrows its variable exclusively at the argument, and when the call starts replaces its old object with `null`. For `out _`, the caller passes a temporary variable and frees it after the call.
- No new trusted code in the compiler or in native programs, except the constant of `Values.IsOwner<T>()`. If it were wrong, `Clear` would leave objects in free slots, which the next assignment to the slot or the end of the array frees; nothing could be freed twice. The marker that the checked heap answers in the tests is test infrastructure.

## Equivalent Rust programs
rustc judges the verdicts, as in ADR-0014, ADR-0025 and ADR-0026. The Rust program keeps the order of evaluation of C#: each call and assignment is written with temporaries, first the receiver (`let r = &mut l;` or `&l`), then the arguments in their order, then the call or the store. `l[i] = x` is `let r = &mut l; let v = x; r[i] = v;`, because Rust would evaluate `x` first in `l[i] = x;`.

| C# | Rust |
| --- | --- |
| `sealed class Item` | `struct Item`, always in a `Box<Item>` |
| `List<Item>`, `List<Item?>` | `Vec<Box<Item>>`, `Vec<Option<Box<Item>>>` |
| `Stack<Item>`, `Queue<Item>` | `Vec<Box<Item>>`, `VecDeque<Box<Item>>` |
| `Dictionary<int, Item>` | `HashMap<i32, Box<Item>>`; the order of loops is not compared |
| `l.Add(x)`, `l.Insert(i, x)`, `s.Push(x)`, `q.Enqueue(x)` | `push`, `insert`, `push`, `push_back`, with the receiver borrowed first |
| `l[i]` used for reading, for changing | `&l[i]`, `&mut l[i]` |
| `var p = l[i];` | `let p = &l[i];` or `let p = &mut l[i];`, as inferred |
| `l[i] = x`, `l.RemoveAt(i)`, `l.Clear()` | `r[i] = v;` as above, `drop(l.remove(i));`, `l.clear();` |
| `s.Pop()`, `s.Peek()`, `q.Dequeue()` | `s.pop().unwrap()`, `s.last().unwrap()`, `q.pop_front().unwrap()` |
| `s.TryPop(out var p)`, `m.Remove(k, out var v)`, `s.TryPop(out _)` | `let p = s.pop();`, `let v = m.remove(&k);`, `let _ = s.pop();` |
| `m[k]`, `m[k] = x`, `m.Remove(k)` | `&m[&k]` or `m.get_mut(&k).unwrap()`, `m.insert(k, x);`, `m.remove(&k).is_some()` |
| `m.Add(k, x)`, `m.TryAdd(k, x)` | `if m.contains_key(&k) { panic!() } m.insert(k, x);`, `if m.contains_key(&k) { drop(x); false } else { m.insert(k, x); true }` |
| `foreach (var p in l)` | `for p in &l` or `for p in &mut l` |
| `sealed class Box<T>`, `T?` | `struct Box<T>` without bounds, `Option<T>` |
| `where T : unmanaged` | `T: Copy` |

Differences:
- `l[0].Age = l[1].Age;` is rejected. Rust evaluates the right side of an assignment first and accepts `v[0].age = v[1].age;`. In the order of C#, `let a = &mut v[0]; a.age = v[1].age;`, rustc rejects it too. The fixture is marked as conservative.
- `list.Add(ClearAndZero(ref list));` is accepted, also today for `List<int>`. In the order of C#, `let r = &mut l; let v = clear_and_zero(&mut l); r.push(v);`, rustc rejects it (E0499). SafeSharp only keeps the loaded object of the list in its place (the hold of ADR-0014), because that is all that C# loads early; `Add` reads the contents of the list when it runs, after `Clear`. The fixture is marked as more permissive than Rust, with this reason.
- A `List<T>` cannot give an element away; `Vec::remove` can. This is a missing member, not a different verdict.
- `Contains`, `IndexOf`, `Remove(T)` and `Sort` are rejected for objects; Rust has them for `T: PartialEq` and `T: Ord`. .NET compares objects by identity, which has no Rust equivalent for unique owners.
- Two elements of one collection cannot be used at once if one of them is changed: `var a = l[0]; var b = l[1]; a.Age = b.Age;` is SS202. rustc rejects the same; Rust has `split_at_mut`, C# has nothing that the compiler could recognize.
- Generic code that compares a value of `T` with `null` has no Rust equivalent; such fixtures say so.

## Implementation
Implemented on 2026-12-22 and 2026-12-23, in the order below. What differs from the decision above, or was not decided there:

- **Effects say which types a method can replace,** and not only whether it replaces an owner. `h.Ints.Add(NewItems(ref h))`, where `NewItems` replaces another list in the same object, is accepted; `h.Ints.Add(NewInts(ref h))` is SS202. A type parameter in these types means what the call gives it. In generic code, and after more than 100 types, the answer is "anything". Values gain from this as well: more programs are accepted than before. Every fixture, example and random test for values kept its verdict, except for the fixtures at the end of this list.
- **Freeing an object counts as replacing everything that its type can contain.** With `sealed class Item { public List<Item> Kids = …; }`, `list.Add(ClearAndNew(ref list))` is SS202, although `Clear` leaves the list itself in place: as far as the types say, the list that is loaded could be the `Kids` of an `Item` that `Clear` frees. The same goes for `RemoveAt` in the argument. Without such a cycle through the type of the collection it is accepted. Assign the argument to a variable first.
- **Generic code is careful about every type that a type parameter can stand for.** In a class `C<T>` that has loaded a `Node<T>`, an argument that replaces a `Node<int>` is SS202, because `T` can be `int`. The same goes for `List<T>` and `List<char>` where `T` is `unmanaged`. The error does not depend on what the program uses `C<T>` with.
- **The variable of an `out` argument gets `null` at the argument,** and not when the call starts, after the later arguments. Its old object is freed there. A later argument cannot use the variable, so no program can tell. The caller assigns `null` in MIR, so the parameter of the method is an ordinary exclusive reference to a place that can be `null`. That it is assigned before the method returns, and not read before, is only checked by the official compiler (CS0177, CS0269); if it were wrong, the place would contain `null`, and nothing unsafe would follow.
- **A `ref` variable that walks in generic code walks in every instance.** ADR-0025 lets a variable that only walks to what a method lends borrow in the way in which the method lends. For an `int`, such a method of generic code returns a copy and lends nothing, so its instance needed exclusive access where the generic code did not. The variable now walks there in the same way.
- **An `out` parameter cannot be passed on** as an `out` argument, because it is a reference. A local variable in between works.
- **One error for an `out` argument.** Such an argument both assigns and borrows its variable, so a conflict gave SS202 and SS208 at the same place. The frontend reports only SS202.
- **`Slot.Take` skips the default for values,** with `Values.IsOwner<T>()`. Writing it made `Insert` and `RemoveAt` for `List<int>` a third slower, more than the gate of 10 % allows. A free slot of a list of values thus keeps its old value, which nothing reads.
- **An assignment through the indexer whose right side clears the list** (`list[0] = ClearAndZero(ref list);`) is accepted, as before, but fails with `argument out of range`, as on .NET. It is a failing fixture and not a differential one.
- **More permissive than Rust:** a fixture with `"permissive": true` must be accepted by SafeSharp and rejected by rustc, with E0499 and no other error. Only programs that change a collection in an argument of its own call have it.
- **Random tests:** programs with objects come from a class of their own, `ObjectCollectionGenerator`, and not from `LibraryProgramGenerator`. It covers `out` and collections of collections from the start.
- **MIR tests that members free what they remove** are tests of the native program instead: `ObjectLifetimeTests` counts the live objects before and after each member, on the checked heap.
- Fixtures that rejected what is valid now were removed or became positive ones: `syntax_generic_over_owner`, `class_generic`, `unsupported_generic`, `struct_generic` (now `owner_type_argument_struct_parameter`) and `list_of_objects`. `array_of_arrays` and `syntax_jagged_array` are now rejected with SS212 instead of SS100, because `int[][]` lacks a `?`.

## Alternatives
- **Check each instance only,** as C++ does with templates. Generic code with `T` that is only used with `int` could copy. But adding a call with `T = Person` would make the generic code invalid, with errors in a place that the change did not touch, and the library would only be checked for objects in programs that use them.
- **Effects for each generic definition only,** as today. Simpler, but programs with values would change their verdicts, see 3.
- **A constraint for owners,** `where T : class`. `List<T>` has none in .NET, so the library would need it for objects and `unmanaged` for values, in one class. Generic code of a program could not serve both.
- **Only `List<Person?>`,** so that a free slot fits the element type. Every read would need a check, and C# programs write `List<Person>`.
- **An array whose free slots have no value,** instead of `null`. MIR would need elements that are not initialized, which every analysis would have to follow. `T?[]` and the checked `!` need nothing new.
- **`!` as a proof in programs too.** .NET passes `null` on without a failure, so a program would end where .NET continues.
- **`out var` with the type of .NET** (`Person`), as ADR-0014 would give. Every `TryPop` would be SS212, while C# itself treats the variable as possibly `null`.
- **`TryGetValue` and `TryPeek` that lend through `out`.** C# writes them like `TryPop`, so the compiler would have to infer it, and a lent `out` variable would need rules of its own.
- **`Contains` by identity.** It would always return `false` and free the argument, which is correct and useless.
- **A member of the library that takes an element out of a list,** `TakeAt(i)`. .NET has none, so the program would not compile with `dotnet` (ADR-0026 made the same choice).
- **One instance for `List<Person>` and `List<Person?>`.** The checks of `!` in the library would then also run for the list that can contain `null`.

## Consequences
- Generic code without `unmanaged` is written for objects, also where a program only uses it with values. `where T : unmanaged` keeps the old rules.
- The library changes for every element type. Moving an element writes the default into its old slot, also for values. Programs with values must keep their verdicts and output, and their speed is measured, see the gate.
- A `List<T>` of objects cannot give an element back, and cannot exchange two elements: the program can only replace, free or change them. Stacks, queues and dictionaries can give elements back.
- `list[0].Age = list[1].Age;` needs a local variable.
- Objects of classes that form a cycle through a collection are 8 bytes larger, and so are the instances of the collection.
- Each element type gets its own copy of the library, as today, and `List<C>` and `List<C?>` get two.
- Trees with `List<Node>` children, queues of jobs and dictionaries of accounts are possible without an array and a count of their own.
- Valid C# that is rejected, beyond ADR-0014 and ADR-0023 to ADR-0026: generic code that uses a value of `T` after moving it, without `unmanaged`; `null` in a collection whose type argument has no `?`; using a collection while a loop or a variable changes one of its elements; an `out` variable used by a later argument; `Contains`, `Sort`, `ToArray`, `TryPeek`, `TryGetValue` and loops over pairs, for objects. Where .NET throws at run time, because a collection changes in its own loop and the loop goes on, SafeSharp rejects the program. Accepted programs have the output, the failures and the capacities of .NET.

## Invariants
- Everything that ADR-0014, ADR-0025 and ADR-0026 guarantee.
- Every object in a collection is owned by exactly one slot of one array of that collection. For a type argument without `?`, a slot that holds no element holds `null`, and a slot that holds an element holds an object.
- While an element is lent, nothing changes, moves or frees its collection, except through that loan.
- Memory safety does not depend on the correctness of the library. It passes the same checks as a program, and its `!` and the proofs of 7 are checked at run time. A bug in it can give another result than .NET, end the program with `unexpected null; this is a bug of SafeSharp`, or free an object late, but not free it twice or use it after it is freed.
- Every instance passes the checks that its placeholder passed.
- A program that only uses values in collections and generic code has the same verdict and output as before this ADR.

## Test coverage
Written with the implementation, in the order below. Every accepted fixture also runs on the checked heap.

**Differential fixtures**, in `tests/fixtures/differential/m7`, on .NET, natively at O0 and O3, and on the checked heap with no leak:
- `object_list_members`, `object_stack_members`, `object_queue_members` (also a queue that continues at the start of its array), `object_dictionary_members` (also collection initializers, and the order of a loop after `Remove`, `TryAdd` and replacing a value): every member in 5 for objects, with an `Id` in each object that the output shows.
- `object_list_nullable_elements` (`List<Item?>`), `object_list_changed_in_place` (`list[0].Value++`, loops that change elements), `object_list_loop_with_break_then_change`, `object_collections_move_between` (`Pop` into `Add`, `TryDequeue` into `Push`), `object_queue_try_dequeue_loop` (`while (q.TryDequeue(out var job))`), `object_stack_try_pop_discard` (`out _`), `object_list_cleared_by_argument_of_add`, `object_list_tree_of_children`.
- `owner_type_argument_box`, `owner_type_argument_generic_method`, `owner_type_argument_with_values` (the same generic code with `int` and with objects), `owner_type_argument_nullable_field`, `owner_type_argument_nested_nullable` (a generic `List<T?>` with `T = Item` that holds `null`).
- `list_cleared_by_argument_of_add` and `list_cleared_by_argument_of_setter`, for `List<int>`: accepted today, and must stay accepted after step 2.
- Every existing fixture with collections of values and with generic code, unchanged.

**Failing fixtures**, in `tests/fixtures/failing/m7`, with output before the failure: the indexer, `RemoveAt`, `Insert` and `RemoveRange` out of range, `Capacity` below `Count`, `Pop` and `Peek` on an empty stack, `Dequeue` and `Peek` on an empty queue, a missing key, `Add` with an existing key, `list[0]!.Value` on a `List<Item?>` with `null`, a failure inside a loop that lends, and an assignment through the setter with an index out of range, whose right side writes output first.

**Negative fixtures**, in `tests/fixtures/negative/m7`, with code, line and a Rust equivalent where there is one:
- SS200: `object_list_element_used_after_add`, `owner_type_argument_used_after_move` (only used with `int`).
- SS202, SS208: `object_list_changed_while_element_lent`, `object_list_cleared_while_element_lent`, `object_list_replaced_while_element_lent`, `object_list_moved_while_element_lent`, `object_list_changed_in_its_loop`, `object_stack_changed_in_its_loop`, `object_queue_changed_in_its_loop`, `object_list_count_in_changing_loop`, `object_list_nested_loops_one_changes`, `object_list_two_elements_one_changed`, `object_list_assignment_reads_another_element` (conservative), `object_stack_popped_while_peeked`, `object_queue_dequeued_while_peeked`, `object_dictionary_value_replaced_while_lent`, `object_dictionary_removed_in_value_loop`, `object_out_variable_used_by_later_argument`, `object_out_variable_borrowed_by_earlier_argument`, `list_replaced_by_argument_of_setter` (as today for `List<int>`).
- SS203: `object_list_element_of_local_list_returned`. SS209: `object_list_changed_through_in`.
- SS210: `object_list_element_given_away`, `object_list_element_assigned_to_another`, `object_lent_variable_as_out_argument`, `owner_type_argument_moved_out_of_field`, `object_out_parameter_moved_out`.
- SS211: `owner_type_argument_field_not_assigned`.
- SS212: `object_list_null_added`, and one for `Insert`, `Push`, `Enqueue`, a setter of a list and of a dictionary, `TryAdd` and an initializer; `object_list_nullable_element_without_check`, `object_list_nullable_loop_variable_without_question_mark`, `owner_type_argument_array_without_question_mark`, `owner_type_argument_default`, `owner_type_argument_inferred_without_proof`, `object_stack_out_variable_not_nullable`, and `object_list_nullability_changed` through an assignment, `ref`, an argument, a result, a conditional expression and an inferred type argument.
- SS100: one for each member in 5 that is rejected for objects; `owner_type_argument_string`; one for each other constraint (`class`, `struct`, `notnull`, `new()`, a base type, an interface); `owner_type_argument_struct_parameter`; `object_dictionary_object_keys`; `object_hash_set`; `object_dictionary_pair_loop`; `object_out_parameter_not_nullable`; `object_out_argument_field`, `_element` and `_reference`.
- After step 7: `object_nested_element_lent_while_outer_cleared` (`outer[0][0]` while `outer` is cleared).

**Rust:** a `.rs` twin for every fixture about ownership, in the forms and the order of evaluation described above, judged by rustc 1.92.0 as today. A difference in either direction is allowed only where the fixture says why.

**Unit tests:**
- The library: the official compiler accepts it with the same two kinds of warnings; every public member still has the signature of .NET; the placeholder check of every member for objects, with `C` and with `C?`, and of every member with `int`; the members that work only for values are exactly those in 4.
- `OwnerTypeArgumentTests`: the placeholder check, both branches of a comparison with `null` in the placeholder, instances that differ only in `?` and in a nested `?`, effects and lending for each pattern, and `List<int>` programs that borrow nothing when they read an element.
- MIR verifier tests with hand-built MIR: lending an element through `NonNull` and `Take` of an element (rejected). Not an `out` place that is not assigned before the return: MIR has no such place, see Implementation.
- MIR tests that the setters, `RemoveAt`, `RemoveRange`, `Remove(key)`, `TryAdd` with an existing key, and `Clear` of a list, a stack, a dictionary and a queue that continues at the start of its array free what they remove.

**Random tests:**
- `LibraryProgramGenerator` gets programs with objects: `List<Item>`, `List<Item?>`, `Stack<Item>`, `Queue<Item>` and `Dictionary<int, Item>`, moved in, given out and passed between collections, changed where they are, replaced, removed and cleared, with loops that read and loops that change, and with arguments that change the collection of their own call. Each new object gets a new `Id`; the output after each step shows the `Id` and value of every element, so a wrong move shows. Same output and failure on .NET, at O0, at O3 and on the checked heap, which must report as many frees as allocations. 40 programs in each run of the suite, 1,000 outside it. Step 6 adds `out`, and step 7 collections of collections.
- **Objects that a collection keeps too long:** the programs write a marker character after each step, and the checked heap answers it with the number of live objects. The generator knows how many objects the program holds, and the two must be equal. This finds a member that forgets to free. The marker is ASCII, so .NET writes it too, and the harness removes it before comparing.
- `CollectionOwnerGenerator`, for `RandomOwnershipTests`: functions that lend elements, keep them in variables, loop, move objects in and out, pass the collection by `ref` in an argument of its own call, and use generic methods, with mutants that use an object after `Add`, change a collection while an element is lent or in its own loop, give a lent element away, use two lent elements of which one changes, or change an element through `in`. rustc judges each function. 60 programs in each run of the suite, 1,000 outside it.
- The checked heap allows 200,000 objects, so these programs stay smaller. `StackTests` free a million nodes and more on the plain heap: a chain of `Node`s with a `List<Node>` of one child, a `Dictionary<int, Node>` in each node, and a `Queue<Job>` in each job, at O0 and O3, without stack use that grows with their size.

**Injected faults,** as for M6 to M8, one at a time: a setter or `RemoveAt` that does not free; a `Clear` without its loop; `TryAdd` that keeps its argument; `Take` that does not set the slot to `null`; an indexer that gives instead of lending; lending that is not limited to objects; effects of the placeholder used for instances with values; instances without `?` in their key, or without the nested `?`; the placeholder deciding a comparison with `null`; `!` as a proof in a program; a placeholder that is a value; `IsOwner` with the wrong constant; an `out` caller that does not free the old object; `ClassGroups` that ignores instances of the library; a library bug that leaves `null` in a slot with an element, which must end with `unexpected null` and not with a crash. The report says which ones the tests notice.

**Behaviour of .NET to confirm,** with the fixtures above or with unit tests that read the reference assemblies, never with `dotnet run file.cs`:
- that the five `out` members have `[MaybeNullWhen(false)]` on their parameter: a unit test reads the attributes from the reference assemblies. The CS8600 warnings of the probe above already show it.
- that the signature test ignores the difference between `out T` and `out T?`; if it does not, it compares type parameters without their `?`.
- that replacing an element in a `foreach` loop over a `List<T>` throws at the next round, and that changing an element through the loop variable does not: a fixture that .NET runs.
- that `TryAdd` with an existing key keeps the old value and its position, and that replacing a value keeps the order of a loop: `object_dictionary_members`.
- that the setter checks the index after its right side is evaluated: the failing fixture above.

**Gate** for part 2: this ADR before the implementation, and an independent adversarial review after it. Every member in 5 has a differential fixture for objects, and every rejection in this ADR a negative fixture with its code and line. rustc agrees with every verdict, or the fixture says why not. The random tests agree, also in the runs of 1,000. Structures of a million objects held together by collections are freed without the stack. Every existing fixture, random test and example gives the same verdict and output. After step 2, programs with collections of values are at most 10 % slower than before, as the median of five runs of the benchmarks in docs/benchmarks.md that use collections and of a program that adds, reads, inserts and removes a million `int`s, at O3; otherwise step 2 uses `Values.IsOwner<T>()` to skip writing the default for values before step 3 starts.

## Order of implementation
1. **Generic code for any type,** in the frontend only: type parameters without constraint, `T?`, `T?[]`, the placeholder check without deciding comparisons with `null`, instance keys with nested `?`, SS212 for a changed `?`, effects and lending for each pattern. Type arguments are values and classes of the program, in classes and methods of the program. No change in the library.
2. **The library for any type, used with values only:** `T?[]`, `Take`, `!` as a proof, `Values` and `KeyValuePair` without a constraint, `Values.IsOwner<T>()`, the table of members for values only, and the placeholder unit test. Programs still cannot put objects into collections. Every existing test must pass unchanged, with the two new fixtures for `List<int>`, and the speed must pass the gate.
3. **`List<T>`, `Stack<T>` and `Queue<T>` of objects,** with and without `?`: moving in, lending, giving, freeing, loops, the rejections of this ADR, and freeing without recursion: `ClassGroups` with the instances of the library, and `StackTests`.
4. **`Dictionary<K, V>` with objects as values,** with its loops, rejections and `StackTests`.
5. **Random tests:** both generators, the marker for live objects, and the runs of 1,000.
6. **`out` for objects:** `TryPop`, `TryDequeue`, `Remove(key, out value)`, `out _`, the proof of a `true` result, and methods of programs. The generators are extended.
7. **Collections and arrays as type arguments:** `List<List<int>>`, `Dictionary<int, List<Item>>`, `List<int[]>`. This also allows arrays whose elements are arrays or collections, such as `int[]?[]` and `List<int>?[]`, which ADR-0026 leaves open. The rules of ADR-0026 and of this ADR apply to them unchanged. The generators are extended.
8. **Review and documentation:** the adversarial review, docs/01, docs/diagnostics.md, docs/STATUS.md, and an example in `examples/m7` that keeps objects in collections.

## Open questions
Decided on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md)): taking an element out of a list, and exchanging two elements, will be static helpers of the reference library `SafeSharp.Core`, added with an amendment of this ADR when an example needs them; the program is then valid C# on .NET too. Constraints such as interfaces wait for ADR-0034, and `string` as a type argument for ADR-0033. The other questions stay open.

- **Taking an element out of a `List<T>`.** .NET has no member for it. The C# way, `var p = list[i]; list.RemoveAt(i);`, keeps `p` as a copy of the reference, which SafeSharp would have to recognize as a move. `CollectionsMarshal.AsSpan(list)[i]` gives a `ref` to the element that a `Take` method could use, but needs `Span<T>` (ADR-0025 leaves it for later).
- **Two-phase loans for the target of an assignment,** as in Rust: the exclusive loan of `list[0]` in `list[0].Age = list[1].Age;` would start only at the assignment, so that the right side could read the list. It must still reject a right side that changes the list.
- **`TryGetValue` and `TryPeek` for objects,** which would lend through `out`.
- **`foreach (var pair in map)` for a dictionary of objects,** where the pair would be lent.
- **`out C` without `?`,** fields, elements and references as `out` arguments for objects, and the proof of a `true` result for methods of the program, for example from `[NotNullWhen(true)]`.
- **Other constraints,** such as `class`, `notnull` and interfaces, and `string` as a type argument (part 4).
- **Whether the placeholder check is too strict in practice,** for generic code that programs only use with values but do not mark with `unmanaged`.
- **Whether `List<C>` and `List<C?>` should share native code,** with the checks of `!` decided by the caller.

## Review
An independent reviewer that did not write this ADR attacked the first draft on 2026-12-21, with probes of the compiler on `m7s3`. Its findings and what changed:
1. Effects (`IsExclusive`, `MayReplaceOwner`) are keyed by generic definition, so making `T` an owner would have turned `list.Add(ClearAndZero(ref list))` for `List<int>` into SS202. Effects are now computed for each pattern (3), with two regression fixtures and an injected fault.
2. `Dictionary.ItemAt` builds a `KeyValuePair<TKey, TValue>`, which could not keep `unmanaged` once `TValue` loses it, and `ToArray` and `Sort` use `T[]`. `KeyValuePair` loses its constraint and is checked at each use, `ItemAt` joined the members for values only, and `T[]` is decided in the instances (1, 4).
3. `out var` would have had the type `Person` of the .NET signature, and `if (s.TryPop(out var p)) other.Push(p);` would have needed a comparison with `null`. `out var` now has the type with `?`, and a `true` result is a proof (7).
4. `out _` was not covered and could have leaked. It frees the object right after the call (7).
5. When the `out` variable is borrowed was not said. It is borrowed from its argument on (7).
6. The key of an instance lost nested `?`. The key now includes it (3), with a fixture.
7. The placeholder argument holds only if no analysis decides `x == null` from "cannot be `null`". This is now a rule (3), and placeholder instances do not count for SS103.
8. Several sentences were wrong: `!` in the library for `T = C?`, "nothing is freed before a failure", "SafeSharp rejects all changes in a loop", the missing collection initializers of `Dictionary`, the lending of `T?` results, methods of structs, and "no new trusted code" next to the marker of the checked heap. All are corrected.
9. The Rust twins did not keep the order of evaluation of C#. They now use temporaries in that order, and the differences in both directions are listed.
10. The test plan missed fixtures for many rejections and failures, faults to inject, a threshold for speed, and freeing without recursion from the first step that accepts objects in collections. All are added.

The reviewer also checked and found sound: lent elements keep loans on the place of their collection through calls; freeing the argument of `TryAdd` cannot be observed; a wrong `IsOwner` cannot free twice; the setter of `List<T>` reads its array again after its right side, so a right side that clears the list fails as on .NET; the library's `!` is memory-safe because it is checked; and the facts about .NET above.

### Review of the implementation
#### First round
Two independent reviewers that did not write the code attacked it on 2026-12-23, one the frontend and the analyses, the other the library, the backend and the tests. Neither found an accepted program that is unsafe or that behaves differently from .NET, in about 1,250 random programs of their own generators and more than 200 programs written by hand, most of them also under valgrind. What they found, and what changed:
1. **An internal compiler error** (both): in `s.TryPop(out var x) ? x : new Item(0)` the type of the whole expression was computed before the condition had declared `x`, and again after it, with another result. The MIR verifier rejected the outcome, so no wrong program was built. The type of a variable that is not declared yet now comes from its declaration. `object_out_variable_in_conditional` has the forms, and the random programs of `ObjectCollectionGenerator` now take objects in this way.
2. **Three places where the library could keep objects without a failing test:** the last places after `RemoveRange`, `Clear` of a queue that continues at the start of its array and is not full, and `Clear` of a dictionary with an empty place. The library is correct there. `ObjectLifetimeTests` now has all three; each notices its injected fault.
3. **Two misleading messages:** `List<Item[]>` was rejected with a list of types that contains "arrays of these", instead of the missing `?`, and a loop variable with other `?`s than the elements was reported as if the collection had their type.
4. **A rejection that this ADR did not mention:** the one of a type that contains its own collection, see Implementation. It stays.
5. **Unit tests that failed at random,** because the library and the programs could get different symbols for the types of .NET when several threads started at once. CI found it at the same time. The command-line compiler uses one thread, so it was not affected.
6. **Smaller points:** two fixtures no longer said why they are rejected, the printed MIR did not show which checks are trusted, and the test plan promised a verifier test that cannot exist. All are corrected. `ObjectCollectionGenerator` got `Stack<Item?>` and `Dictionary<int, Item?>`. It still has no generic classes of the program, no `Item?[]?[]`, and no class that contains its own collection; fixtures and `StackTests` cover those.

#### The parallel implementation of step 1
Another session implemented step 1 of this ADR at the same time, on `claude/adr21-step1-generic-code-985b01-e7aluf`. Its 67 fixtures and 49 unit tests, written without knowing this code, ran against it. They found a valid program that was rejected in the instance for `int` (see Implementation, "A `ref` variable that walks"), a type argument `string` that was accepted for a static method of a generic class, which could end in an internal compiler error, and an error of generic code that was reported again with another code for the instance with `Item?`. All are corrected, and 42 of the fixtures are taken over.

#### Second round
A third independent reviewer attacked the corrections of both, with about 175 programs written by hand, 9,000 generated ones and all combinations of 44 places with 84 types as type arguments. They found no unsafe program, no difference from .NET, no internal error and no lost error, in about 260 programs run natively under valgrind. What they found, and what changed:
1. **An error that only an instance had:** the case of `Node<T>` and `Node<int>` above. Corrected.
2. **A worse message,** caused by the first corrections: a type parameter that is not supported was reported where it is used, and no longer where it is declared. Corrected.
3. **A valid program was rejected:** with an inferred type argument, C# sometimes does not say for `out var x` whether objects inside its type can be `null`. The variable itself always knows, and the compiler now asks it. All 504 combinations of the reviewer are accepted now; 114 were not.
4. **A variable that walks to a property without code,** `return node.Value;`, did not count as walking, although ADR-0025 says so. Corrected. Reading the length or an element of an array of the node, or calling a method or computed property of the node, still makes the method exclusive; ADR-0025 now says that.
5. **A misleading note,** "only found in ...", in other errors next to SS103. With too many instances, generic code is not checked on its own, so the note says nothing. Corrected.

These corrections had no review of their own. The first one makes a check more careful and nothing else: it can only turn "cannot be the same type" into "can be".

#### Third round
The session that closed the other sessions of the project reviewed what was in `main` at 7dc6761, on 2026-12-23. Six agents looked for problems, each in its own area; one of them was stopped before it reported, and the session took over its area. The session then ran every program that was reported again, on .NET, natively at O0 and O3, and on the checked heap. Nobody found an accepted program that is unsafe, leaks or behaves differently from .NET. What was found, and what changed:
1. **Internal compiler errors** (SS900), each for a program that .NET runs or that is too large:
   - A value declared by `out var` in a part of a condition that may not run, as in `b && F(out var x)`, and then passed with `out` again or assigned field by field. The variable had no value on one of the paths, which the MIR verifier rejected. For a `string` it was a false SS211. This is older than this ADR. Such a variable now gets the default of its type at the start of the method.
   - `switch` without constants on an object, an array, a collection or a `T`. It is SS100 now.
   - A method that uses a field of the type that exceeds the limit of SS103. The compiler now stops at that type.
   - Type arguments that double at each step, as in `Grow<Pair<T, T>>`, which used up the memory. SS103 has a second limit for them: 10,000 types inside the type arguments of one type or method (1,000 since the next section). In the effects of a method, a replaced type with more than 1,000 is "anything".
2. **Valid programs that were rejected:**
   - A loop `foreach (var (key, value) in map)` over a dictionary of objects counted as changing the object that has the dictionary, so a method with such a loop could not be called through `in`.
   - 1,000 combinations were not enough for programs with many generic methods, because the checks of generic code counted together, whatever the program used. The error was at `Main`. Now they count for each method, and the error is at the method.
   - A `List<int>` that generic code with an `unmanaged` parameter names was treated as a `List<T>`, because `int` was the placeholder. The placeholder is a type of its own now.
   - An optional parameter `T? x = default`, called from generic code, and one with a struct.
3. **Two messages:** SS212 for `out List<Item>? x` had the two types in the wrong order, and `T? x = c ? default : default;` was "conversion from 'T?' to 'T?'".
4. **Missing tests:** an error that only an instance has, generic code that is only checked and the limit, a `ref T` that generic code returns, and a walk through an `in Node<T>?`. The branch of the parallel implementation has tests for all of them, which this one now has in its own form.

More than 1,000 combinations in one generic method stay SS103. The author of these corrections also reviewed them, so they had no independent review. Four of them change what the frontend tells the analyses: the first value of the variable, the loop, the placeholder, and the limit for replaced types. The first adds an assignment that nothing can read, and the last can only make a check more careful. The loop and the placeholder make a check less careful, so an independent review should start there.

#### The limits for growing types
An independent review of the last corrections and their author found programs with growing types that ended in SS900, because the memory or the stack was used up, or that took minutes. Corrected on 2026-12-23:
- **A type consists of at most 1,000 types,** no longer 10,000. All instances together can have 1,000 times as many, and 10 million were too many for the memory. `ReplacedOwners` already had this limit.
- **At most 5 arrays inside each other in one type that the source writes** (SS103), counted before the official compiler looks at any type. Where it puts type arguments into such a type, it does so three times for each level: for the element type and for `IList<T>` and `IReadOnlyList<T>` of the array. No program of the repository exceeds the limit. An array of arrays that only arises from type arguments does not count.
- **Asking what a call can replace** looked at the fields of a type before anything had checked their size. It now gives up at a type that is too large, as it did at more than 1,000 types, and says that the type can contain the object. That is the careful answer: the object then stays borrowed until the statement has used it, which can only lead to one more error. SS103 follows when the program needs the type.
- **Asking whether a struct can be compared or be a key** looked at every field, of which nested generic structs have twice as many at each level. It now looks at each type once, and gives up if the type exceeds a limit of SS103. For a key, that is SS103 where the source names the collection. The first version of this correction relied on the SS103 that follows when the program needs the type, and accepted a key with a `double` in generic code that nothing calls; its review found that.
- **After a struct with more than 1,024 fields,** nothing more is lowered. Comparing two values of it would need an instruction for each field.

Measured with `check` of a Release build on Windows, .NET 11.0.1, 8 logical processors, a .NET heap of at most 1.75 GB and another job at the same time, one run each; the memory is the highest private memory of the process:

| Program | Before | After |
| --- | --- | --- |
| A call that can replace an object whose type doubles at each step | SS900 after 29 s, 1.8 GB | 0.9 s, 30 MB |
| The same, with a type that gets 100 levels deeper at each step | stack overflow after 8 s, 0.6 GB | 1.1 s, 43 MB |
| `HashSet` of a struct with two fields, nested 20 times | 5.8 s, 57 MB | 1.2 s, 43 MB |
| `Contains` of a `List` of the same struct | 5.6 s, 1.4 GB | 1.2 s, 42 MB |
| The two above, nested 40 times | did not end | 1.2 s, 54 MB |
| A method that calls itself with 8 more levels of arrays and has a local with 9 | 12 s, 1.8 GB | 0.1 s, 12 MB |
| A class with a field of itself with 10 more levels of arrays | SS900 after 7 s, 1.8 GB | 0.1 s, 12 MB |
| The same with 5 levels, which the source can still write | not measured | 1.2 s, 73 MB |

"Did not end" is what the review reported; it was not measured again. After the change, all of them end with SS103. Before the change, a class with one field of 10, 11 or 12 levels of `T?[]` needed 137, 310 or 478 MB. With 1,000 instances of a class with such a field, 6, 7 and 8 levels needed 207, 495 and 1,323 MB. The 1,063 programs of the repository keep their verdicts and errors.

What can still use up the memory or take minutes:
- Classes with many fields whose types grow, because no limit counts them together: 20 fields of `T?` in a class that gets one more level of arrays at each step need 885 MB, and class names of 900 characters 1,090 MB.
- Programs that are too much for the official compiler itself, which SafeSharp has to ask first. Structs with two different fields of growing types, 40 of them inside each other, end in SS900 after 11 s. An expression that goes through 27 fields, `c.N!.N!...`, whose types double at each step did not end in 20 s. `csc` alone did not finish either program in 25 s, and had used 1.8 GB for the first.
