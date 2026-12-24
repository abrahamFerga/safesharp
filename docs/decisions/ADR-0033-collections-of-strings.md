# ADR-0033: `Console.ReadLine`, and collections of strings

Status: decided and implemented on 2026-12-24, under the authority that the owner delegated on 2026-12-16: section 1 first, section 2 later that day. It is WP-13 in docs/DIRECTION.md. Extends [ADR-0011](ADR-0011-text-and-console.md), [ADR-0023](ADR-0023-library.md) and [ADR-0027](ADR-0027-runtime-strings.md).

## Context
WP-13 has two parts: the members that the flagship of v0.1 uses, and strings as type arguments and keys. A search of `examples/v01` on 2026-12-24 found only one member that is missing, `Console.ReadLine()`. The flagship uses `Length`, `Substring` and the indexer of `string`, which exist, and no collection of strings. So `ReadLine` comes first and alone.

## 1. `Console.ReadLine()`
Measured with .NET 11.0.101 on Linux, input from a pipe or a file:

| Input | Calls | Results |
| --- | --- | --- |
| nothing | `ReadLine`, `ReadLine`, `Read` | `null`, `null`, -1 |
| `a` | `ReadLine`, `ReadLine` | `"a"`, `null` |
| `a\n` | `ReadLine`, `ReadLine` | `"a"`, `null` |
| `a\r\nb`, `a\rb`, `a\nb` | `ReadLine`, `ReadLine`, `ReadLine` | `"a"`, `"b"`, `null` |
| `\r\r\n\n` | four times `ReadLine` | `""`, `""`, `""`, `null` |
| `a\r\nb` | `ReadLine`, `Read` | `"a"`, `b` |
| `a\r\nb` | `Read`, `Read`, `ReadLine`, `ReadLine` | `a`, `\r`, `""`, `"b"` |
| `x\r`, a pause, `\ny` | `ReadLine`, `Read` | `"x"`, `y`; `ReadLine` returns only after the pause |
| `a\0b`, form feed, vertical tab, U+001A | `ReadLine` | part of the line |

Decision:
- `static string? ReadLine()` is supported. A line ends with `\n`, `\r` or `\r\n`, on every host. `null` means that the input was at its end before the call.
- After `\r`, the next byte is looked at and taken only if it is `\n`. This can wait for the next piece of a pipe, as on .NET.
- The result is `string?`, so a program has to prove that it is not `null` (ADR-0027, section 3).
- A character outside ASCII that is read ends the program, as in `Console.Read` (ADR-0011), until ADR-0031 decides about the encoding (since 2026-12-24: input is UTF-8, and nothing ends the program). One that is only looked at after `\r` does not.
- `ReadLine` counts as a method that can replace a `char[]` of its caller, as every method that fills a collection of its own (ADR-0014). `a[0] = ReadLine()...` with a `char[]` that the statement has loaded can therefore be SS202, although it is safe.
- The line has no limit but the memory and the longest string.

Representation: `ReadLine` is a method of the library in the subset, on `StringBuilder`. MIR's `ReadInput` has a second form that leaves the byte where it is, which only the library can use. In the runtime, filling the buffer is a function of its own, `fill_input`, for each host; `read_input` and `peek_input` are the same for both. A program that uses only the other supported members of `Console` does not load the library.

**A terminal as the input differs in rare cases.** The independent review measured it on Linux: typed lines and Ctrl-D on an empty line are the same. After text without Enter, Ctrl-D gives .NET the end of the line (`ab`, Ctrl-D, `cd`, Enter: `"ab"`, `"cd"`), and the native program goes on in the same line (`"abcd"`). .NET reads a terminal with a reader of its own (`StdInReader`). `Console.Read` already differed in the same way. This is a known limit; a console of Windows was not tried.

### Test coverage
- A differential fixture with every form of line end, empty lines, control characters, `Read` and `ReadLine` mixed, and a last line without an end; lines longer than the buffer of 4,096 bytes, with the line end on each side of its border.
- A pipe whose writer pauses between `\r` and `\n`.
- The line end without a proof of the result is SS212.
- The text of the runtime functions, and the functions of Windows on Linux, with a line end before the end of the input.

### Reading all lines
`for (string? line = Console.ReadLine(); line != null; line = Console.ReadLine())` is accepted. The common `while ((line = Console.ReadLine()) != null)` is SS212 at the first use of `line`, because an assignment inside a comparison proves nothing (ADR-0014).

## 2. Strings as type arguments and keys
ADR-0027, "What part 4 needs", has the requirements.

Measured with .NET 11.0.101 on Linux:
- `HashSet<string?>` accepts `null` once. `Dictionary<string, V>` throws `ArgumentNullException` for a `null` key.
- `default(KeyValuePair<string, int>).Key` is `null`.
- `Dictionary` and `HashSet` compare the UTF-16 units: `"\u00e9"` and `"e\u0301"` are different keys.
- The order of a loop does not depend on the hashes, as ADR-0024 found.

Decision:
1. **`string` and `string?` are type arguments** of the classes and methods of a program, of the collections and of `KeyValuePair`, and so are structs with strings. `List<string>` never gives `null`; `List<string?>` can. As for objects, neither type becomes the other (SS212).
2. **Generic code needs no third kind.** With `T = string`, a method copies where the same code moves an object: reading a `T` shares the string. Generic code is still checked once, for a `T` that can be an object, so what it accepts is also right for a string. Unlike objects, strings can be used in every member that copies or compares elements: `Contains`, `IndexOf`, `LastIndexOf`, `Remove(item)`, `TryPeek`, `TryGetValue`, and a loop over pairs with one variable.
3. **`Sort()` stays rejected** for strings and for structs with them, because `Comparer<string>.Default` uses the culture.
4. **`ToArray()` of a `List<string>`, `Stack<string>` or `Queue<string>` is rejected** (SS100): it needs a `string[]` before its elements are known, and a new array has `null` in each. `ToArray()` of a `List<string?>` and of a list of structs with strings works.
5. **`KeyValuePair` with a `string`** has no default value that keeps its promise. It can be created with both arguments, come from a dictionary, be copied, passed and returned. `default`, `new KeyValuePair<string, int>()`, an array of such pairs, a field of that type and such a pair as a type argument are rejected (SS100). The same is true with `string?` in place of `string`. **Amended on 2026-12-24:** this point first said that a pair with `string?` has all of these; that was never built, and nothing in v0.1 needs it. A pair does not change the `?` of its type arguments (SS212), like a collection.
6. **Keys** can be `string`, and structs with fields of `string?`. They are compared by their characters. `string?` itself is no key: `Dictionary` throws for `null`, and one rule for both types is simpler.
7. **The hash** of a string is SipHash-1-3 over its UTF-16 units, with a key made from a random seed of 64 bits, so nobody can prepare many keys with the same hash without knowing the seed. The seed is taken from the system when the first string is hashed, and stays for the whole run: `getrandom` on Linux, repeated after `EINTR`, and `rand_s` on Windows. If the system gives none, the program ends with `cannot get random bytes` and 134. A program cannot see the seed. The hash of a struct adds the hashes of its fields, as before.
8. **Unions still cannot contain strings** (ADR-0020). The official compiler already rejects `Option<string>` and `Result<int, string>`, because the parameters of the library's types are `unmanaged`; for a generic union of the program it is SS100.

Representation:
- `Table`, `Dictionary` and `HashSet` of the library lose their constraint `unmanaged`. Their array of keys is `T?[]`, and removing a key clears its element, which releases the string.
- `Values.AreEqual` and `Hash` read their arguments where they are, without a share.
- The hash function is written in the subset, in `TextHash`. Only the seed is new in MIR (`RandomSeed`) and in the runtime (`random_seed`).
- On .NET the seed of the library is 0, but there it only runs in tests: a managed program uses the collections of .NET.

Known limits:
- The seed has 64 bits and not the 128 of SipHash's key; the second half of the key is the complement of the first. This is enough against prepared input, and is no claim about cryptography.
- A program whose first hash comes from an attacker who can also measure time is not considered.

### Test coverage
- Differential fixtures `string_collections`, `string_keys` and `string_type_arguments`: each collection with strings, `string?`, structs with strings, and strings in nested collections; hashes of 1,000 keys and of parts of keys; copies that live longer than the collection.
- Failing fixtures: a missing key, a key added twice, an index outside a list of strings.
- Negative fixtures for each form that points 1, 3, 4, 5, 6 and 8 reject.
- The random programs with collections have `string` and a struct with a `string?` as elements and as keys, on the checked and the normal heap.
- The library is checked with `string`, `string?` and a struct with a string for every type parameter.
- The hash against another implementation, which was compared with the one in CPython.
- The seed on fakes of both systems: taken once for several hashes, repeated after a signal, zero bits, and a failure.

## Alternatives
- **`ReadLine` in the runtime, in LLVM IR.** It would need a growing buffer and an allocation there: more trusted code for something that the subset can say.
- **A flag "skip the next `\n`"** in place of looking ahead. `Read` after `ReadLine` would then have to know about it, and a pause would not make the program wait. .NET waits.
- **Supporting only `\n`.** Files from Windows would then have a `\r` at the end of each line, unlike on .NET.
- **The hash of ADR-0024 for strings.** It is faster, but anybody can compute keys with the same hash, and strings usually come from outside.
- **A fixed seed.** The same problem for everybody who can read the source.
- **`null` for the elements that `ToArray()` has not reached yet.** It would work inside the library, but `T[]` for a `T` that has no default value would have to be trusted there. The elements are in the collection already.
