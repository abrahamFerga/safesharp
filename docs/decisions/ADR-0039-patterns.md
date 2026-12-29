# ADR-0039: Patterns, `switch` expressions, and unions as implemented

Status: accepted on 2026-12-24 by the session that implements WP-14, under the authority of [ADR-0029](ADR-0029-decisions-and-direction.md). The owner was asked the same day whether the constant and relational patterns belong to WP-14 (recommended) or whether the flagship should change, and then asked for all milestones to be finished; the recommendation is taken, and the owner can reverse it. Since 2026-12-26, a case struct can have strings ([ADR-0030](ADR-0030-kinds.md), step 1). Extends section 2 of [ADR-0020](ADR-0020-csharp-15-unions.md) and replaces its section 3. Numbers 0036 to 0038 are reserved by ADR-0035.

## Context
The flagship (`examples/v01`) uses `c is >= '0' and <= '9'`, `c is 'e' or 'E'`, `word is "true" or "false"` and `switch` expressions over a `char` and an enum. ADR-0020 rejects them in phase 1, and no package had them. A union is read with the same syntax. So both are built together, on one representation.

## Decision
### 1. What a pattern can be
| Tested value | Patterns |
| --- | --- |
| Integer, `char`, `bool`, enum | constants, `<` `<=` `>` `>=`, `not`, `and`, `or`, parentheses |
| `string`, `string?` | constant strings, `null`, `not`, `and`, `or`, parentheses |
| Union | a case type, a case type with a new variable (`Cat c`) or a discard (`Cat _`), `not`, `and`, `or`, parentheses |
| Object, array | only `null` and `not null`, as before ([ADR-0014](ADR-0014-nullable-owners.md)) |

They can be used with `is`, in `case` and in the arms of a `switch` expression, where `_` matches everything. Only `is` can test an object.

A variable can only be declared by a whole pattern, or by a whole pattern after `not`, because only then is it clear on which way out it has a value. C# rejects most of the others itself.

Rejected: floating-point numbers (a constant pattern compares with `Equals`, for which NaN is NaN, and not with `==`), `var`, property, positional and list patterns, `when`, `null` for a union, and constants for the contents of a union. [ADR-0047](ADR-0047-everyday-forms.md) adds most of these, but not constants for floating-point numbers.

### 2. `switch` expressions
- The arms give values that are copied: numbers, `bool`, `char`, enums, strings, structs and unions. Objects and arrays stay outside, because a `switch` statement or `if` can give them and nothing needs more yet.
- The arms must cover every value; otherwise it is the new error SS213. The official compiler only warns (CS8509, CS8524), and .NET throws `SwitchExpressionException`. An enum always needs `_`, except for a constant, because it can have values without a name. For a union, all case types are enough.

### 3. A pattern is a set of values
Every pattern above only says which values match. The compiler calculates that set, as ranges of integers:
- a number, `char`, `bool` or enum stands for itself, with the range of its type;
- a union stands for its tag, from 0 (empty) to the number of its case types;
- for a string, `null` is 0, the constants in the patterns are 1 to n in ordinal order, and n + 1 is every other string.

`not`, `and` and `or` are the operations on sets. The code then tests the ranges, or those of the complement if there are fewer. One implementation serves `is`, `switch` statements and `switch` expressions, for all tested types. A set that contains everything, or nothing that an earlier arm left, needs no test. The value is still read, once, because reading it can fail; the independent review of 2026-12-24 found that a string in an array or a field was not. A second one found that `u is int and > 3` compared the tag of a union with 3; constants are rejected there as well now. That also decides which code cannot be reached in the way in which the official compiler does, which calculates with sets as well. If the two ever differ, the compiler reports SS100 for the end of the method and does not guess (`BuildReachableBlocks`).

The value is evaluated once. All tests come before the code of any arm or section, so nothing can change the value in between. A string in a variable is therefore read in place, and `s is null or ""` proves on the other way out that `s` is there.

### 4. Unions in MIR: a struct with a tag
ADR-0020, section 3, planned a type, an operation and a terminator of their own. Instead, the frontend makes the union an ordinary struct of MIR: an `int` with the tag, and one field per distinct case type. Making a union constructs it with the tag, the value, and zero in all other fields. A pattern reads the tag, and a variable of a pattern copies the field.
- Nothing is added to the MIR verifier, the analyses or the emitter, which are the trusted part, except for the message of `unmatched value`. All fields always have a valid value, so even a wrong tag could not become undefined behaviour, only a wrong result.
- The price is that the verifier does not know that a field belongs to a tag. For values that is a question of correctness, which the tests cover. Unions with owners (phase 2) must not use this without deciding again: there, a wrong tag would free the wrong object.
- Tags follow the distinct case types after the type arguments are inserted, so `Two<int>` of `union Two<T>(T, int)` has one case. Types are compared as C# compares them: an enum and `int` are two cases.
- A union is a struct for the limit of 1,024 fields.

### 5. No empty union
As decided in ADR-0020. In addition:
- A field or automatic property of a class with a union type needs an initializer in its declaration (SS100 otherwise). ADR-0020 wanted the rule of SS211, that every constructor assigns it before something reads it. The initializer is simpler and never too weak: nothing can run before it.
- If a `switch` expression over a union still finds tag 0, the program ends with `unmatched value` and status 134.

## Consequences
- `examples/v01` needs no other change for its patterns.
- A null proof only comes from a pattern in which `null` is tested. `s is "a"` does not prove that `s` is there (SS212), although the official compiler knows it. After `case null` or an arm `null`, all sections and arms behind it know that the string is there. One before it does not, although C# knows it. ADR-0027 said that a `switch` proves nothing. The analysis is the same as before; it now sees a comparison with `null`.
- `switch` statements use the same code as before for constants, one comparison after the other. LLVM makes tables of them.

## Test coverage
- `ValueRangesTests` compares the operations on sets with sets that hold each value by itself, and tests the ends of the largest types.
- `PatternTests` runs random programs on .NET and natively, with `is`, `switch` statements and `switch` expressions over eight integer types, `char`, `bool`, an enum, strings and unions. Each method gets every constant of its patterns and the values next to it. Four of five faults put into the lowering were found; the fifth, one tag for each of two equal case types, changes no result.
- Differential fixtures: `patterns_and_unions`, `patterns_evaluate_once`, `switch_expression_of_strings`, `unions_generic`, `union_type_test`, `pattern_range` and `string_null_switch_proves`.
- Negative fixtures for everything that sections 1, 2 and 5 reject.
